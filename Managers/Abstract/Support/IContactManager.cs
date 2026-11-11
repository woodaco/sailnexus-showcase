using SailNexus.DTOs.Common;
using SailNexus.DTOs.Support;
using SailNexus.Models.Support;

namespace SailNexus.Managers.Abstract.Support;

/// <summary>
/// Persistence + triage surface for public contact-form submissions. Create is
/// reachable anonymously (rate-limited); read/update are admin-only.
/// </summary>
public interface IContactManager
{
    /// <summary>
    /// Persist a submission. Enforces a per-IP hourly cap; throws
    /// <see cref="ContactRateLimitExceededException"/> when exceeded so the
    /// controller can return 429.
    /// </summary>
    Task<ContactSubmissionResultDto> CreateAsync(
        ContactSubmissionRequest request,
        int? userId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<PagedResult<ContactSubmissionDto>> GetSubmissionsAsync(
        int page,
        int pageSize,
        ContactSubmissionStatus? status = null,
        CancellationToken cancellationToken = default);

    /// <summary>Returns null if no submission with that id exists.</summary>
    Task<ContactSubmissionDto?> UpdateStatusAsync(
        int id,
        ContactSubmissionStatus status,
        string? adminNotes,
        CancellationToken cancellationToken = default);
}

/// <summary>Thrown when a client exceeds the per-IP contact-submission rate cap.</summary>
public sealed class ContactRateLimitExceededException : Exception
{
    public ContactRateLimitExceededException(string message) : base(message) { }
}
