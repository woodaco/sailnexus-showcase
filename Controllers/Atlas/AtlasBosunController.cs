using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Models.Atlas;

namespace SailNexus.Controllers.Atlas;

/// <summary>
/// "Ask the Bosun" — RAG-powered Q&amp;A over the atlas codex.
/// Forwards the user's question to the Python semantic service which
/// performs vector retrieval over embedded codex entries and generates
/// a natural-language answer via the local LLM.
///
/// Falls back to keyword search over the SQL codex table when the
/// Python service is unreachable, so the feature degrades gracefully
/// instead of failing entirely.
/// </summary>
[ApiController]
[Route("api/atlas/bosun")]
[Authorize]
public class AtlasBosunController : ApiControllerBase
{
    private readonly SailboatNexusContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AtlasBosunController> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
    };

    public AtlasBosunController(
        SailboatNexusContext context,
        IHttpClientFactory httpClientFactory,
        ILogger<AtlasBosunController> logger)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public class AskRequest
    {
        public string Question { get; set; } = string.Empty;
    }

    public class BosunAnswerDto
    {
        public string Question { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
        public List<BosunCitationDto> Citations { get; set; } = new();
    }

    public class BosunCitationDto
    {
        public int CodexEntryId { get; set; }
        public string Slug { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public double RelevanceScore { get; set; }
    }

    [HttpPost("ask")]
    public async Task<ActionResult<ApiResponse<BosunAnswerDto>>> Ask(
        [FromBody] AskRequest request,
        CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Question))
            {
                return BadRequest(ApiResponse<BosunAnswerDto>.BadRequest("Question is required."));
            }

            var question = request.Question.Trim();

            // Try the Python RAG endpoint first.
            var ragResult = await TryPythonRagAsync(question, ct);
            if (ragResult is not null)
            {
                return Ok(ApiResponse<BosunAnswerDto>.Ok(ragResult));
            }

            // Python unavailable — fall back to keyword search.
            _logger.LogDebug("Python RAG unavailable, falling back to keyword search for Bosun");
            var keywordResult = await KeywordFallbackAsync(question, ct);
            return Ok(ApiResponse<BosunAnswerDto>.Ok(keywordResult));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Bosun ask failed for question: {Q}", request.Question);
            return StatusCode(500, ApiResponse<BosunAnswerDto>.InternalError(
                "The Bosun encountered an error. Try again."));
        }
    }

    private async Task<BosunAnswerDto?> TryPythonRagAsync(string question, CancellationToken ct)
    {
        try
        {
            var httpClient = _httpClientFactory.CreateClient("python-bosun-client");
            var payload = new { question, max_citations = 5 };
            var response = await httpClient.PostAsJsonAsync(
                "api/v1/semantic/bosun/ask", payload, JsonOptions, ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Python Bosun RAG returned {StatusCode}", response.StatusCode);
                return null;
            }

            var body = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            if (!root.TryGetProperty("success", out var successEl) || !successEl.GetBoolean())
                return null;

            if (!root.TryGetProperty("data", out var data))
                return null;

            var dto = new BosunAnswerDto
            {
                Question = question,
                Answer = data.TryGetProperty("answer", out var ans) ? ans.GetString() ?? "" : "",
                Citations = new(),
            };

            if (data.TryGetProperty("citations", out var citationsEl)
                && citationsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var c in citationsEl.EnumerateArray())
                {
                    dto.Citations.Add(new BosunCitationDto
                    {
                        CodexEntryId = c.TryGetProperty("entry_id", out var eid) && eid.ValueKind == JsonValueKind.Number
                            ? eid.GetInt32() : 0,
                        Slug = c.TryGetProperty("slug", out var s) ? s.GetString() ?? "" : "",
                        Title = c.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "",
                        Summary = c.TryGetProperty("summary", out var sm) ? sm.GetString() ?? "" : "",
                        RelevanceScore = c.TryGetProperty("relevance_score", out var rs) && rs.ValueKind == JsonValueKind.Number
                            ? rs.GetDouble() : 0,
                    });
                }
            }

            return dto;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogDebug(ex, "Python service unreachable for Bosun RAG");
            return null;
        }
        catch (TaskCanceledException)
        {
            // Timeout — treat as unavailable.
            return null;
        }
    }

    /// <summary>
    /// Keyword-only fallback: split the question into words and score
    /// codex entries by keyword overlap in title + summary + tags.
    /// </summary>
    private async Task<BosunAnswerDto> KeywordFallbackAsync(string question, CancellationToken ct)
    {
        var words = question
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(w => w.Length > 2)
            .Select(w => w.ToLowerInvariant())
            .Distinct()
            .ToList();

        if (words.Count == 0)
        {
            return new BosunAnswerDto
            {
                Question = question,
                Answer = "I need a more specific question to search the atlas. Try asking about a sailing topic, knot, rule, or piece of history.",
                Citations = new(),
            };
        }

        var entries = await _context.AtlasCodexEntries
            .AsNoTracking()
            .Where(e => e.Status == CodexStatus.Published)
            .Select(e => new
            {
                e.Id, e.Slug, e.Title, e.Summary,
                SearchText = (e.Title + " " + e.Summary + " " + e.TagsJson).ToLower(),
            })
            .ToListAsync(ct);

        var scored = entries
            .Select(e =>
            {
                var score = words.Count(w => e.SearchText.Contains(w));
                if (e.Title.Contains(question, StringComparison.OrdinalIgnoreCase))
                    score += 5;
                return new { e.Id, e.Slug, e.Title, e.Summary, Score = score };
            })
            .Where(e => e.Score > 0)
            .OrderByDescending(e => e.Score)
            .Take(5)
            .ToList();

        var citations = scored
            .Select(e => new BosunCitationDto
            {
                CodexEntryId = e.Id,
                Slug = e.Slug,
                Title = e.Title,
                Summary = e.Summary,
                RelevanceScore = e.Score,
            })
            .ToList();

        string answer;
        if (citations.Count == 0)
        {
            answer = $"I don't have a strong source for '{question}' in the atlas yet. Try rephrasing your question, or browse the Glossary for term definitions.";
        }
        else if (citations.Count == 1)
        {
            answer = $"The best match in the atlas is **{citations[0].Title}**: {citations[0].Summary}";
        }
        else
        {
            var top = citations[0];
            var others = string.Join(", ", citations.Skip(1).Select(c => $"**{c.Title}**"));
            answer = $"The most relevant chapter is **{top.Title}**: {top.Summary}\n\nAlso see: {others}";
        }

        return new BosunAnswerDto
        {
            Question = question,
            Answer = answer,
            Citations = citations,
        };
    }
}
