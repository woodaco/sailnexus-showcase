using System;

namespace SailNexus.Models.Support;

/// <summary>
/// A message submitted through the public /contact form. Submissions are
/// accepted anonymously (per-IP rate-limited) and persisted so the team can
/// triage them in the admin console instead of losing them to a mailto link.
/// When the submitter happens to be signed in, <see cref="UserId"/> links the
/// row back to their business user; for anonymous visitors it stays null.
/// </summary>
public class ContactSubmission
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Subject { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public ContactCategory Category { get; set; } = ContactCategory.General;

    public ContactSubmissionStatus Status { get; set; } = ContactSubmissionStatus.New;

    /// <summary>
    /// Business user id (<c>Users.Id</c>) when the submitter was authenticated;
    /// null for anonymous submissions. Set-null on user delete.
    /// </summary>
    public int? UserId { get; set; }

    /// <summary>
    /// Source IP recorded for abuse triage + rate-limit auditing. Best-effort
    /// (proxy-dependent); not used for delivery.
    /// </summary>
    public string? IpAddress { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>When an admin first opened the submission.</summary>
    public DateTime? ReadAt { get; set; }

    /// <summary>Internal triage notes, admin-only.</summary>
    public string? AdminNotes { get; set; }
}

/// <summary>Coarse routing bucket the submitter selects on the form.</summary>
public enum ContactCategory
{
    General,
    Support,
    Sales,
    Partnership,
    Press,
    Feedback,
}

/// <summary>Triage lifecycle for a submission in the admin console.</summary>
public enum ContactSubmissionStatus
{
    New,
    Read,
    Responded,
    Closed,
}
