namespace SailNexus.DTOs.Common;

/// <summary>
/// DTO representing an action type and its occurrence count.
/// </summary>
public class ActionCountDto
{
    /// <summary>
    /// The name or type of the action.
    /// </summary>
    public string Action { get; set; } = "";

    /// <summary>
    /// Number of times this action was performed.
    /// </summary>
    public int Count { get; set; }
}