namespace SailNexus.DTOs.Boats;

/// <summary>
/// Status information for a user submission
/// </summary>
public class SubmissionStatusDto
{
    /// <summary>
    /// Current status: Pending, Approved, Rejected
    /// </summary>
    public string Status { get; set; } = "Pending";

    /// <summary>
    /// Date the submission was created
    /// </summary>
    public DateTime SubmittedDate { get; set; }

    /// <summary>
    /// Date the submission was approved/rejected (null if pending)
    /// </summary>
    public DateTime? ApprovedDate { get; set; }

    /// <summary>
    /// Moderation notes (typically set when rejected)
    /// </summary>
    public string? ModerationNotes { get; set; }

    /// <summary>
    /// Whether the user can still edit this submission
    /// </summary>
    public bool CanEdit { get; set; }

    /// <summary>
    /// Whether the user can delete this submission
    /// </summary>
    public bool CanDelete { get; set; }

    /// <summary>
    /// Display message for the user
    /// </summary>
    public string StatusMessage => Status switch
    {
        "Pending" => "Your submission is awaiting review",
        "Approved" => "Your submission has been approved and is now live",
        "Rejected" => $"Your submission was not approved{(string.IsNullOrEmpty(ModerationNotes) ? "" : $": {ModerationNotes}")}",
        _ => "Unknown status"
    };
}

/// <summary>
/// User's submission summary for dashboard
/// </summary>
public class UserSubmissionSummaryDto
{
    /// <summary>
    /// Total number of listings submitted
    /// </summary>
    public int TotalListings { get; set; }

    /// <summary>
    /// Number of approved listings
    /// </summary>
    public int ApprovedListings { get; set; }

    /// <summary>
    /// Number of pending listings
    /// </summary>
    public int PendingListings { get; set; }

    /// <summary>
    /// Number of rejected listings
    /// </summary>
    public int RejectedListings { get; set; }

    /// <summary>
    /// Total number of boat models submitted
    /// </summary>
    public int TotalBoatModels { get; set; }

    /// <summary>
    /// Number of approved boat models
    /// </summary>
    public int ApprovedBoatModels { get; set; }

    /// <summary>
    /// Whether user is a verified submitter (auto-approve)
    /// </summary>
    public bool IsVerifiedSubmitter { get; set; }

    /// <summary>
    /// Number of approvals needed to become auto-approved
    /// </summary>
    public int ApprovalsUntilTrusted { get; set; }
}

/// <summary>
/// Response when a submission is created
/// </summary>
public class SubmissionResultDto
{
    /// <summary>
    /// Whether the submission was successful
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// ID of the created entity (listing or boat model)
    /// </summary>
    public int? EntityId { get; set; }

    /// <summary>
    /// Submission status
    /// </summary>
    public SubmissionStatusDto? Status { get; set; }

    /// <summary>
    /// Message for the user
    /// </summary>
    public string Message { get; set; } = "";

    /// <summary>
    /// Validation errors if any
    /// </summary>
    public Dictionary<string, string[]>? ValidationErrors { get; set; }
}
