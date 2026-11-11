# MarketAnalysisRepository partial-class split

`MarketAnalysisRepository` was 2023 LOC: 15 public methods on
`IMarketAnalysisRepository` + ~50 private helpers, all sharing
`SailboatNexusContext` + `ILogger`.

Splitting into multiple repositories would have required either splitting the
interface (cascading 20+ caller-file changes) or building a facade layer.
Partial classes preserve the single interface and DI registration while
letting each domain region live in its own file.

## Files

| File | LOC | Owns |
|------|-----|------|
| `Repositories/Concrete/MarketAnalysisRepository.cs` | 22 | Class declaration, fields, ctor |
| `Market/MarketAnalysisRepository.Comparables.cs` | 145 | `GetComparablesForListingAsync`, `AddOrUpdateComparableAsync`, `RemoveOldComparablesAsync`, `GetMostSimilarListingsAsync` |
| `Market/MarketAnalysisRepository.Trends.cs` | 365 | `GetMarketTrendsAsync`, `GetOverallMarketTrendsAsync`, `CreateOrUpdateMarketTrendAsync`, `GetTrendingBoatsAsync` |
| `Market/MarketAnalysisRepository.Pricing.cs` | 428 | `GetPriceAnalysisAsync`, `GetPriceDistributionAsync`, `GetMarketValueEstimationAsync`, `GetRegionalPriceAnalysisAsync`, `GetRegionalMarketActivityAsync` |
| `Market/MarketAnalysisRepository.Seasonal.cs` | 179 | `GetSeasonalPatternsAsync`, `GetDaysOnMarketAnalysisAsync` |
| `Market/MarketAnalysisRepository.SimilarityHelpers.cs` | 295 | Listing-similarity scoring, factor weighting, region/state heuristics, comparable lookup helpers |
| `Market/MarketAnalysisRepository.StatsHelpers.cs` | 666 | Linear regression, demand/seasonal/velocity scores, depreciation, market activity composite scores, growth/competitiveness/diversity calculations, generic statistics (median, std-dev, trimmed-mean) |

Total: 2100 LOC across 7 files (overhead is per-partial namespace + using
directives + class header). All 15 public methods preserved verbatim. Single
DI registration unchanged.

The largest file (`StatsHelpers.cs` at 666 LOC) holds purely-mathematical
helpers that share input shapes (lists of `BoatListing`, lists of `decimal`)
and have no obvious internal seam. Splitting further would scatter related
calculations across files without improving readability.
