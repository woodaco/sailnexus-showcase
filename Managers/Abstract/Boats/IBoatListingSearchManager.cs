using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Search-side reads against the BoatListings table: paged catalog,
/// listings-by-boat-model, suggestions, NL search, hybrid (SQL + semantic)
/// search, similar-boats, exports, and filter options. Extracted from the
/// IBoatListingsManager god-interface as part of T-0688 (Wave G).
/// </summary>
public interface IBoatListingSearchManager
{
    Task<PagedResult<BoatListingDto>> GetBoatsAsync(BoatListingSearchRequest searchRequest, CancellationToken ct = default);

    Task<PagedResult<BoatListingDto>> GetListingsByBoatIdAsync(int boatId, int page = 1, int pageSize = 20, CancellationToken ct = default);

    Task<List<SearchSuggestionDto>> GetSearchSuggestionsAsync(string query, CancellationToken ct = default);

    Task<NaturalLanguageSearchResult> ProcessNaturalLanguageSearchAsync(string query, string userId, CancellationToken ct = default);

    Task<List<BoatListingDto>> GetSimilarBoatsAsync(int boatId, CancellationToken ct = default);

    Task<HybridSearchResponse> HybridSearchAsync(HybridSearchRequest request, CancellationToken ct = default);

    Task<byte[]> ExportSearchResultsAsync(ExportRequest request, CancellationToken ct = default);

    Task<FilterOptionsDto> GetFilterOptionsAsync(CancellationToken ct = default);
}
