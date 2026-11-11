namespace SailNexus.Models.Extractions;

/// <summary>
/// Status of an extraction review in the moderation queue
/// </summary>
public enum ReviewStatus
{
    /// <summary>
    /// Awaiting moderator review
    /// </summary>
    Pending = 0,

    /// <summary>
    /// Approved by moderator, listing created
    /// </summary>
    Approved = 1,

    /// <summary>
    /// Rejected by moderator, no listing created
    /// </summary>
    Rejected = 2,

    /// <summary>
    /// Needs editing before approval
    /// </summary>
    NeedsEdit = 3,

    /// <summary>
    /// Auto-approved based on quality and source trust
    /// </summary>
    AutoApproved = 4
}
