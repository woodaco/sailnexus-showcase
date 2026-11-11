namespace SailNexus.Testing.Contracts;

/// <summary>Application-side projection of a seeded boat listing.</summary>
public sealed record E2ESeededBoat(
    int Id,
    string Title,
    string Make,
    string Model,
    int Year,
    decimal Price,
    string Currency,
    double LengthOverall,
    string City,
    string State,
    string Country,
    string Source,
    string SourceUrl,
    string? HullMaterial,
    string? RigType,
    string Condition,
    bool IsActive);
