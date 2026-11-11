using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Users;

/// <summary>
/// Pure listing-field copy helpers shared by SubmitListing and
/// UpdateListing paths. Internal static (T-0688 Wave A/B/C convention:
/// pure-function helpers stay static, not interfaces).
/// </summary>
internal static class UserSubmissionListingHelpers
{
    public static void ApplyRequestToListing(BoatListing listing, UserSubmittedListingRequest request)
    {
        listing.Title = request.Title;
        listing.Description = request.Description;
        listing.Price = request.Price;
        listing.Make = request.Make;
        listing.Model = request.Model;
        listing.Year = request.Year;
        listing.LengthOverall = request.LengthOverall;
        listing.Beam = request.Beam;
        listing.Draft = request.Draft;
        listing.Displacement = request.Displacement;
        listing.EngineType = request.EngineType;
        listing.EngineMake = request.EngineMake;
        listing.EngineHorsepower = request.EngineHorsepower;
        listing.EngineHours = request.EngineHours;
        listing.EngineYear = request.EngineYear;
        listing.HullMaterial = request.HullMaterial;
        listing.HullConfiguration = request.HullConfiguration;
        listing.RigType = request.RigType;
        listing.KeelType = request.KeelType;
        listing.Berths = request.Berths;
        listing.Heads = request.Heads;
        listing.Cabins = request.Cabins;
        listing.FuelCapacity = request.FuelCapacity;
        listing.WaterCapacity = request.WaterCapacity;
        listing.HoldingTankCapacity = request.HoldingTankCapacity;
        listing.City = request.City;
        listing.State = request.State;
        listing.Country = request.Country;
        listing.MarinaId = request.MarinaId;
        listing.Condition = request.Condition;
        listing.SellerType = Infrastructure.EnumExtensions.TryParseInsensitive<Models.Enums.SellerType>(request.SellerType, out var parsedSellerType) ? parsedSellerType : null;
        listing.ContactName = request.ContactName;
        listing.ContactEmail = request.ContactEmail;
        listing.ContactPhone = request.ContactPhone;
        listing.ShowContactPublicly = request.ShowContactPublicly;
        listing.Equipment = request.Equipment;
        listing.Electronics = request.Electronics;
        listing.Safety = request.Safety;
    }
}
