namespace SailNexus.DTOs.Users;

/// <summary>
/// Flattened favorite row for the admin user-detail Saved Boats tab.
/// </summary>
public class AdminUserFavoriteDto
{
    public int FavoriteId { get; set; }
    public int BoatListingId { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public decimal Price { get; set; }
    public string? ThumbnailUrl { get; set; }
    public string Status { get; set; } = "Watching"; // Watching | Pursuing | Passed
    public DateTime CreatedDate { get; set; }
    public string? Notes { get; set; }
}

public class AdminUserFavoritesResponseDto
{
    public List<AdminUserFavoriteDto> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => PageSize > 0
        ? (int)Math.Ceiling((double)TotalCount / PageSize)
        : 0;
}
