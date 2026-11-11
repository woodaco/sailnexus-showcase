namespace SailNexus.DTOs.Analytics;

/// <summary>
/// DTO representing a summary of user activity for audit reports.
/// </summary>
public class UserActivityDto
{
    public string UserId { get; set; } = "";

    /// <summary>
    /// The email address of the user.
    /// </summary>
    public string UserEmail { get; set; } = "";

    /// <summary>
    /// Total number of actions performed by the user.
    /// </summary>
    public int ActionCount { get; set; }
}