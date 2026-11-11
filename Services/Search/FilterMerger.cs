using SailNexus.DTOs.Boats;

namespace SailNexus.Services.Search;

/// <summary>
/// Merges LLM-extracted filters (<see cref="ExtractedSearchFilters"/>) into the user's
/// explicit <see cref="BoatListingSearchRequest"/>. Core rule: <b>user-explicit values
/// always win</b> on conflict. LLM extraction is only additive — it fills in fields
/// the user didn't specify and never overrides something they typed themselves.
///
/// Also honors <c>excludedExtractedFields</c> so removing an interpretation chip in
/// the UI sticks across re-searches of the same query.
///
/// The merge is driven by a single declarative <see cref="Rules"/> table. Adding a new
/// merge-able field means adding one row — both the merge step and the chip-annotation
/// pipeline (via <see cref="RulePaths"/>) pick it up automatically.
/// </summary>
public static class FilterMerger
{
    internal sealed record FilterRule(
        string Path,
        Func<BoatListingSearchRequest, bool> UserHasValue,
        Func<ExtractedSearchFilters, bool> LlmHasValue,
        Action<BoatListingSearchRequest, ExtractedSearchFilters> Apply);

    // Path strings MUST match the keys the frontend sends in `excludedExtractedFields`
    // (i.e. `nameof(ExtractedSearchFilters.X)`). Do not rename without updating the
    // frontend chip remove handler.
    internal static readonly IReadOnlyList<FilterRule> Rules = new FilterRule[]
    {
        new(
            nameof(ExtractedSearchFilters.MinPrice),
            u => u.MinPrice.HasValue,
            l => l.MinPrice.HasValue,
            (u, l) => u.MinPrice = l.MinPrice),

        new(
            nameof(ExtractedSearchFilters.MaxPrice),
            u => u.MaxPrice.HasValue,
            l => l.MaxPrice.HasValue,
            (u, l) => u.MaxPrice = l.MaxPrice),

        new(
            nameof(ExtractedSearchFilters.MinLength),
            u => u.MinLength.HasValue,
            l => l.MinLength.HasValue,
            (u, l) => u.MinLength = l.MinLength),

        new(
            nameof(ExtractedSearchFilters.MaxLength),
            u => u.MaxLength.HasValue,
            l => l.MaxLength.HasValue,
            (u, l) => u.MaxLength = l.MaxLength),

        new(
            nameof(ExtractedSearchFilters.MinYear),
            u => u.MinYear.HasValue,
            l => l.MinYear.HasValue,
            (u, l) => u.MinYear = l.MinYear),

        new(
            nameof(ExtractedSearchFilters.MaxYear),
            u => u.MaxYear.HasValue,
            l => l.MaxYear.HasValue,
            (u, l) => u.MaxYear = l.MaxYear),

        new(
            nameof(ExtractedSearchFilters.Makes),
            u => !IsEmpty(u.Makes),
            l => l.Makes.Count > 0,
            (u, l) => u.Makes = new List<string>(l.Makes)),

        new(
            nameof(ExtractedSearchFilters.HullMaterials),
            u => !IsEmpty(u.HullMaterials),
            l => l.HullMaterials.Count > 0,
            (u, l) => u.HullMaterials = new List<string>(l.HullMaterials)),

        new(
            nameof(ExtractedSearchFilters.RigTypes),
            u => !IsEmpty(u.RigTypes),
            l => l.RigTypes.Count > 0,
            (u, l) => u.RigTypes = new List<string>(l.RigTypes)),

        new(
            nameof(ExtractedSearchFilters.KeelTypes),
            u => !IsEmpty(u.KeelTypes),
            l => l.KeelTypes.Count > 0,
            (u, l) => u.KeelTypes = new List<string>(l.KeelTypes)),

        // Path string is "Condition" (singular) to match ExtractedSearchFilters.Condition,
        // even though we write into the plural BoatListingSearchRequest.Conditions. The
        // frontend chip key is the LLM property name.
        new(
            nameof(ExtractedSearchFilters.Condition),
            u => !IsEmpty(u.Conditions),
            l => l.Condition.Count > 0,
            (u, l) => u.Conditions = new List<string>(l.Condition)),

        new(
            nameof(ExtractedSearchFilters.Features),
            u => !IsEmpty(u.Features),
            l => l.Features.Count > 0,
            (u, l) => u.Features = l.Features
                .Where(f => !string.IsNullOrWhiteSpace(f.Feature))
                .Select(f => f.Feature)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList()),

        // Locations: LLM emits rich LocationFilter objects with a Type discriminator
        // ("state" / "city" / "country" / freeform). SearchFilterService consumes the
        // simple City/State/Country strings, so we flatten the highest-priority location
        // into whichever scalar field matches its Type. User wins if any of the three
        // scalars are already populated. Freeform locations fall back to State (the most
        // common discriminator the LLM emits when uncertain).
        new(
            nameof(ExtractedSearchFilters.Locations),
            u => !string.IsNullOrEmpty(u.State)
                 || !string.IsNullOrEmpty(u.City)
                 || !string.IsNullOrEmpty(u.Country),
            l => l.Locations.Count > 0,
            (u, l) =>
            {
                var primary = l.Locations[0];
                switch (primary.Type?.ToLowerInvariant())
                {
                    case "city":
                        u.City = primary.Value;
                        break;
                    case "country":
                        u.Country = primary.Value;
                        break;
                    case "state":
                    default:
                        // Freeform locations fall back to State (the most common
                        // discriminator the LLM emits when uncertain).
                        u.State = primary.Value;
                        break;
                }
            }),
    };

    /// <summary>
    /// Ordered list of merge-rule path keys. Consumers like <c>MatchReasonBuilder</c>
    /// iterate these to stay in sync with the merger automatically — adding a rule
    /// here surfaces in the UI chip stream without further changes.
    /// </summary>
    public static IReadOnlyList<string> RulePaths { get; } =
        Rules.Select(r => r.Path).ToList();

    public static BoatListingSearchRequest Merge(
        BoatListingSearchRequest userFilters,
        ExtractedSearchFilters? llmFilters,
        IEnumerable<string>? excludedFields = null)
    {
        var merged = Clone(userFilters);

        if (llmFilters is null) return merged;

        var skip = new HashSet<string>(
            excludedFields ?? [],
            StringComparer.OrdinalIgnoreCase);

        foreach (var rule in Rules)
        {
            if (skip.Contains(rule.Path)) continue;
            if (rule.UserHasValue(merged)) continue;
            if (!rule.LlmHasValue(llmFilters)) continue;
            rule.Apply(merged, llmFilters);
        }

        return merged;
    }

    private static bool IsEmpty<T>(IReadOnlyCollection<T>? list) => list == null || list.Count == 0;

    private static List<string>? CopyList(List<string>? source) =>
        source is null ? null : new List<string>(source);

    /// <summary>
    /// Shallow clone of BoatListingSearchRequest. Lists the merger may mutate are
    /// copied; everything else is a value-type or string and copies cheaply by value.
    /// </summary>
    private static BoatListingSearchRequest Clone(BoatListingSearchRequest source)
    {
        return new BoatListingSearchRequest
        {
            Query = source.Query,
            MinPrice = source.MinPrice,
            MaxPrice = source.MaxPrice,
            MinLength = source.MinLength,
            MaxLength = source.MaxLength,
            MinYear = source.MinYear,
            MaxYear = source.MaxYear,
            Makes = CopyList(source.Makes),
            Model = source.Model,
            Country = source.Country,
            State = source.State,
            City = source.City,
            HullMaterials = CopyList(source.HullMaterials),
            RigTypes = CopyList(source.RigTypes),
            Features = CopyList(source.Features),
            Conditions = CopyList(source.Conditions),
            MinBlueWaterRating = source.MinBlueWaterRating,
            BluewaterOnly = source.BluewaterOnly,
            Latitude = source.Latitude,
            Longitude = source.Longitude,
            MaxDistance = source.MaxDistance,
            NorthLat = source.NorthLat,
            SouthLat = source.SouthLat,
            EastLon = source.EastLon,
            WestLon = source.WestLon,
            Sources = CopyList(source.Sources),
            SortBy = source.SortBy,
            SortDirection = source.SortDirection,
            Page = source.Page,
            PageSize = source.PageSize,
            HasImages = source.HasImages,
            RecentlyReduced = source.RecentlyReduced,
            DaysOnMarket = source.DaysOnMarket,
            MinEngineHours = source.MinEngineHours,
            MaxEngineHours = source.MaxEngineHours,
            MinEngineHP = source.MinEngineHP,
            MaxEngineHP = source.MaxEngineHP,
            MinBerths = source.MinBerths,
            MinCabins = source.MinCabins,
            MinHeads = source.MinHeads,
            SellerTypes = CopyList(source.SellerTypes),
            KeelTypes = CopyList(source.KeelTypes),
            FuelTypes = CopyList(source.FuelTypes),
            MinDisplacement = source.MinDisplacement,
            MaxDisplacement = source.MaxDisplacement,
            MinDraft = source.MinDraft,
            MaxDraft = source.MaxDraft,
            MinBeam = source.MinBeam,
            MaxBeam = source.MaxBeam,
            MinFuelCapacity = source.MinFuelCapacity,
            MaxFuelCapacity = source.MaxFuelCapacity,
            MinWaterCapacity = source.MinWaterCapacity,
            MaxWaterCapacity = source.MaxWaterCapacity,
            Designers = CopyList(source.Designers),
            Builders = CopyList(source.Builders),
            Categories = CopyList(source.Categories),
            DealsOnly = source.DealsOnly,
            MinDealScore = source.MinDealScore,
            MinComfortRating = source.MinComfortRating,
            MaxComfortRating = source.MaxComfortRating,
            MinSeaworthinessScore = source.MinSeaworthinessScore,
            MinSelfSufficiencyScore = source.MinSelfSufficiencyScore,
            MinHandlingScore = source.MinHandlingScore,
            MinSafetyScore = source.MinSafetyScore,
            HasWatermaker = source.HasWatermaker,
            HasSSBRadio = source.HasSSBRadio,
            HasSolarPanels = source.HasSolarPanels,
            HasWindVane = source.HasWindVane,
            HasLiferaft = source.HasLiferaft,
            HasEPIRB = source.HasEPIRB,
            HasRadar = source.HasRadar,
            HasAIS = source.HasAIS,
            HasAutopilot = source.HasAutopilot,
            MinHullSpeed = source.MinHullSpeed,
            MaxHullSpeed = source.MaxHullSpeed,
            MinCapsizeScreening = source.MinCapsizeScreening,
            MaxCapsizeScreening = source.MaxCapsizeScreening,
            MinDisplacementLengthRatio = source.MinDisplacementLengthRatio,
            MaxDisplacementLengthRatio = source.MaxDisplacementLengthRatio,
        };
    }
}
