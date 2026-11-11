using System.Globalization;
using System.Text;
using System.Text.Json;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Boats;

/// <summary>
/// LLM-driven per-listing analysis: condition, negotiation, authenticity.
/// Behavior-preserving lift from <c>BoatListingsManager.Details.cs</c>
/// (AI section) as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatListingAIAnalysisManager : IBoatListingAIAnalysisManager
{
    private readonly IListingRepository _listingRepository;
    private readonly ILLMEngine _llmEngine;

    public BoatListingAIAnalysisManager(
        IListingRepository listingRepository,
        ILLMEngine llmEngine)
    {
        _listingRepository = listingRepository;
        _llmEngine = llmEngine;
    }

    public async Task<BoatConditionAnalysis> AnalyzeBoatConditionAsync(int id, List<string>? imageUrls, string? description, CancellationToken ct = default)
    {
        var boat = await _listingRepository.GetByIdAsync(id);
        if (boat == null)
        {
            throw new ArgumentException($"BoatListing with ID {id} not found.");
        }

        // Source the listing's own images when the caller supplied none. The
        // orchestrated Hangfire ListingAnalysisComponentJob passes null, and
        // boat.Images is eager-loaded by the repository — without this every
        // condition analysis reached Python with an empty image_urls list and
        // 422'd, regardless of whether the boat actually had images.
        var urls = imageUrls is { Count: > 0 } ? imageUrls : ResolveListingImageUrls(boat);

        return await _llmEngine.AnalyzeBoatConditionFromImagesAsync(urls, description ?? boat.Description, ct);
    }

    private static List<string> ResolveListingImageUrls(BoatListing boat)
    {
        var urls = (boat.Images ?? Enumerable.Empty<ListingImage>())
            .Where(i => i.IsActive && !string.IsNullOrWhiteSpace(i.Url))
            .OrderByDescending(i => i.IsPrimary)
            .ThenBy(i => i.DisplayOrder)
            .Select(i => i.Url)
            .Take(10)
            .ToList();

        if (urls.Count == 0 && !string.IsNullOrWhiteSpace(boat.MainImageUrl))
        {
            urls.Add(boat.MainImageUrl);
        }

        return urls;
    }

    public async Task<NegotiationStrategy> GenerateNegotiationStrategyAsync(int id, decimal? marketValue, CancellationToken ct = default)
    {
        var boat = await _listingRepository.GetByIdAsync(id);
        if (boat == null)
        {
            throw new ArgumentException($"BoatListing with ID {id} not found.");
        }

        var estimateResult = marketValue.HasValue
            ? new DTOs.Common.MarketValueEstimateResult { EstimatedValue = marketValue.Value, IsEstimated = false }
            : await _llmEngine.EstimateMarketValueAsync(boat, new List<BoatListing>(), ct);
        return await _llmEngine.GenerateNegotiationStrategyAsync(boat, estimateResult.EstimatedValue, ct);
    }

    public async Task<ListingAuthenticityScore> CheckListingAuthenticityAsync(int id, CancellationToken ct = default)
    {
        var boat = await _listingRepository.GetByIdAsync(id);
        if (boat == null)
        {
            throw new ArgumentException($"BoatListing with ID {id} not found.");
        }

        return await _llmEngine.VerifyListingAuthenticityAsync(boat, ct);
    }

    public async Task<BoatListingComparisonAnalysis> GenerateComparisonAnalysisAsync(IReadOnlyList<int> boatIds, CancellationToken ct = default)
    {
        if (boatIds == null || boatIds.Count < 2 || boatIds.Count > 5)
        {
            throw new ArgumentException("Please provide 2–5 boat IDs for an AI comparison.");
        }

        var distinctIds = boatIds.Distinct().ToList();
        var boats = await _listingRepository.GetByIdsAsync(distinctIds);
        if (boats.Count != distinctIds.Count)
        {
            throw new ArgumentException("One or more boat IDs are invalid or inactive.");
        }

        // Preserve the caller's ordering so "Boat 1/2/3" in the narrative lines
        // up with the on-screen comparison columns.
        var ordered = distinctIds
            .Select(id => boats.First(b => b.Id == id))
            .ToList();

        var prompt = BuildComparisonPrompt(ordered);
        var raw = await _llmEngine.GenerateTextAsync(prompt, maxTokens: 900, temperature: 0.4f, ct);

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException("The AI service returned no comparison analysis.");
        }

        var parsed = ParseComparisonResponse(raw, ordered);
        return parsed;
    }

    private static string BuildComparisonPrompt(List<BoatListing> boats)
    {
        var sb = new StringBuilder();
        sb.AppendLine("You are an expert yacht broker advising a buyer who is comparing the following sailboat listings side by side.");
        sb.AppendLine("Compare them objectively on price, value (price per foot), size and capability, age, condition, and likely intended use.");
        sb.AppendLine();
        sb.AppendLine("Listings under consideration:");

        for (var i = 0; i < boats.Count; i++)
        {
            var b = boats[i];
            sb.Append("Boat ").Append(i + 1).Append(" — listing ID ").Append(b.Id).Append(": ");
            sb.AppendLine(DescribeBoat(b));
        }

        sb.AppendLine();
        sb.AppendLine("Respond with STRICT JSON only (no markdown, no prose outside the JSON) in exactly this shape:");
        sb.AppendLine("{");
        sb.AppendLine("  \"analysis\": \"2-4 short paragraphs of plain-text comparison, separated by \\n\\n\",");
        sb.AppendLine("  \"recommendedChoice\": \"one or two sentences naming the best overall boat and why\",");
        sb.AppendLine("  \"recommendedListingId\": <the listing ID you recommend, or null if conditional>,");
        sb.AppendLine("  \"keyDifferentiators\": [\"3-5 short bullet phrases of the most decision-relevant differences\"]");
        sb.AppendLine("}");
        sb.AppendLine("Base every statement on the data above. Do not invent specifications that were not provided.");
        return sb.ToString();
    }

    private static string DescribeBoat(BoatListing b)
    {
        var ci = CultureInfo.InvariantCulture;
        var parts = new List<string>
        {
            $"{b.Year?.ToString(ci) ?? "year unknown"} {b.Make ?? "Unknown make"} {b.Model ?? string.Empty}".Trim(),
            $"price ${b.Price.ToString("N0", ci)}"
        };

        if (b.LengthOverall is > 0)
        {
            parts.Add($"LOA {b.LengthOverall.Value.ToString("0.#", ci)} ft");
            if (b.Price > 0)
            {
                var perFoot = b.Price / b.LengthOverall.Value;
                parts.Add($"${perFoot.ToString("N0", ci)}/ft");
            }
        }
        if (b.Beam is > 0) parts.Add($"beam {b.Beam.Value.ToString("0.#", ci)} ft");
        if (b.Draft is > 0) parts.Add($"draft {b.Draft.Value.ToString("0.#", ci)} ft");
        if (b.Displacement is > 0) parts.Add($"displacement {b.Displacement.Value.ToString("N0", ci)} lb");
        if (!string.IsNullOrWhiteSpace(b.HullMaterial)) parts.Add($"hull {b.HullMaterial}");
        if (!string.IsNullOrWhiteSpace(b.RigType)) parts.Add($"rig {b.RigType}");
        if (b.EngineHorsepower is > 0) parts.Add($"{b.EngineHorsepower} hp {b.EngineType ?? "engine"}");
        if (b.EngineHours is > 0) parts.Add($"{b.EngineHours} engine hours");
        if (b.Berths is > 0) parts.Add($"{b.Berths} berths");
        if (b.DealScore is > 0) parts.Add($"deal score {b.DealScore.Value.ToString("0", ci)}/100");
        if (!string.IsNullOrWhiteSpace(b.City) || !string.IsNullOrWhiteSpace(b.State))
        {
            parts.Add($"located {string.Join(", ", new[] { b.City, b.State }.Where(s => !string.IsNullOrWhiteSpace(s)))}");
        }

        return string.Join("; ", parts) + ".";
    }

    private static BoatListingComparisonAnalysis ParseComparisonResponse(string raw, List<BoatListing> boats)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            throw new InvalidOperationException("The AI comparison response was not valid JSON.");
        }

        var json = raw.Substring(start, end - start + 1);

        ComparisonLlmPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<ComparisonLlmPayload>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("The AI comparison response could not be parsed.", ex);
        }

        if (payload == null || string.IsNullOrWhiteSpace(payload.Analysis))
        {
            throw new InvalidOperationException("The AI comparison response was empty.");
        }

        var validIds = boats.Select(b => b.Id).ToHashSet();
        var recommendedId = payload.RecommendedListingId is int id && validIds.Contains(id)
            ? payload.RecommendedListingId
            : null;

        return new BoatListingComparisonAnalysis
        {
            Analysis = payload.Analysis.Trim(),
            RecommendedChoice = payload.RecommendedChoice?.Trim() ?? string.Empty,
            RecommendedListingId = recommendedId,
            KeyDifferentiators = (payload.KeyDifferentiators ?? new List<string>())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Take(6)
                .ToList(),
            GeneratedAt = DateTime.UtcNow
        };
    }

    private sealed class ComparisonLlmPayload
    {
        public string? Analysis { get; set; }
        public string? RecommendedChoice { get; set; }
        public int? RecommendedListingId { get; set; }
        public List<string>? KeyDifferentiators { get; set; }
    }
}
