using SailNexus.Models.Listings;

namespace SailNexus.Engines.Abstract;

public interface IBlueWaterRatingEngine
{
    BlueWaterRating ComputeRating(BoatListing listing);
}
