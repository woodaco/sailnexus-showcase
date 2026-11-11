namespace SailNexus.Models.Enums;

/// <summary>
/// Fields available for sorting boat listing search results
/// </summary>
public enum SortField
{
    /// <summary>Sort by listing price</summary>
    Price = 0,
    /// <summary>Sort by year of manufacture</summary>
    Year = 1,
    /// <summary>Sort by overall length</summary>
    Length = 2,
    /// <summary>Sort by date listed (default)</summary>
    DateListed = 3
}
