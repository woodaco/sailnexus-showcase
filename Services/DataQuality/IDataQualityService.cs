using SailNexus.Models.DataQuality;
using SailNexus.Models.Listings;

namespace SailNexus.Services.DataQuality;

public interface IDataQualityService
{
    Task<DataQualityReport> ValidateListingAsync(BoatListing listing);
    Task<List<DataQualityReport>> ValidateListingBatchAsync(List<BoatListing> listings);
    Task FixCommonQualityIssuesAsync();
}
