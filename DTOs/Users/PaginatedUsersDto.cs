namespace SailNexus.DTOs.Users;

/// <summary>
/// Paginated user listing for the admin user management grid. Server
/// applies the sort/filter/page parameters and returns only the slice
/// the UI needs plus a total count for the pager.
/// </summary>
public class PaginatedUsersDto
{
    public List<UserDto> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => PageSize > 0
        ? (int)Math.Ceiling((double)TotalCount / PageSize)
        : 0;
}
