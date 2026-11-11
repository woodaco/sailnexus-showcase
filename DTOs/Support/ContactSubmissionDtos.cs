using System;
using SailNexus.Models.Support;

namespace SailNexus.DTOs.Support;

/// <summary>Acknowledgement returned to the submitter after a successful POST.</summary>
public record ContactSubmissionResultDto(int Id, string Message);

/// <summary>Admin-console view of a stored submission.</summary>
public record ContactSubmissionDto(
    int Id,
    string Name,
    string Email,
    string Subject,
    string Message,
    ContactCategory Category,
    ContactSubmissionStatus Status,
    int? UserId,
    string? IpAddress,
    DateTime CreatedAt,
    DateTime? ReadAt,
    string? AdminNotes);

/// <summary>Admin status/notes update (PATCH).</summary>
public class UpdateContactSubmissionStatusRequest
{
    public ContactSubmissionStatus Status { get; set; }
    public string? AdminNotes { get; set; }
}
