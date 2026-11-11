namespace SailNexus.Services.Configuration;

/// <summary>
/// Provides a list of known boat makes. Loads from the database (distinct Make values
/// from BoatListings) with a cache, falling back to a hardcoded list on failure.
/// </summary>
public interface IBoatMakeProvider
{
    Task<IReadOnlyList<string>> GetKnownMakesAsync();
}
