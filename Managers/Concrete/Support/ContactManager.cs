using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Support;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Support;
using SailNexus.Models.Support;

namespace SailNexus.Managers.Concrete.Support;

public class ContactManager : IContactManager
{
    private readonly SailboatNexusContext _context;
    private readonly ICacheService _cache;
    private readonly ILogger<ContactManager> _logger;

    /// <summary>Max public submissions accepted per source IP per window.</summary>
    private const int RateLimitPerWindow = 5;
    private static readonly TimeSpan RateLimitWindow = TimeSpan.FromHours(1);

    public ContactManager(
        SailboatNexusContext context,
        ICacheService cache,
        ILogger<ContactManager> logger)
    {
        _context = context;
        _cache = cache;
        _logger = logger;
    }

    public async Task<ContactSubmissionResultDto> CreateAsync(
        ContactSubmissionRequest request,
        int? userId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await EnforceRateLimitAsync(ipAddress, cancellationToken);

        var submission = new ContactSubmission
        {
            Name = request.Name.Trim(),
            Email = request.Email.Trim(),
            Subject = request.Subject.Trim(),
            Message = request.Message.Trim(),
            Category = request.Category,
            Status = ContactSubmissionStatus.New,
            UserId = userId,
            IpAddress = ipAddress,
            CreatedAt = DateTime.UtcNow,
        };

        _context.ContactSubmissions.Add(submission);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Contact submission {Id} stored (category={Category}, authenticated={Authenticated})",
            submission.Id, submission.Category, userId.HasValue);

        return new ContactSubmissionResultDto(
            submission.Id,
            "Thanks for reaching out — we've received your message and will get back to you soon.");
    }

    /// <summary>
    /// Per-IP sliding-window cap backed by a Redis counter with the window as
    /// its TTL. A missing/unknown IP shares one bucket — conservative on
    /// purpose so a stripped X-Forwarded-For can't unlock unlimited posting.
    /// </summary>
    private async Task EnforceRateLimitAsync(string? ipAddress, CancellationToken cancellationToken)
    {
        var key = $"contact:ratelimit:{(string.IsNullOrWhiteSpace(ipAddress) ? "unknown" : ipAddress)}";
        long count;
        try
        {
            count = await _cache.IncrementAsync(key, 1, RateLimitWindow, cancellationToken);
        }
        catch (Exception ex)
        {
            // Fail OPEN if the cache is unavailable — a contact form must not go
            // dark because Redis hiccuped. The DB is still the source of truth.
            _logger.LogWarning(ex, "Contact rate-limit check failed; allowing submission");
            return;
        }

        if (count > RateLimitPerWindow)
        {
            _logger.LogInformation(
                "Contact submission rate-limited for {Ip} ({Count}/{Limit} in window)",
                ipAddress, count, RateLimitPerWindow);
            throw new ContactRateLimitExceededException(
                "Too many messages from this connection. Please try again later.");
        }
    }

    public async Task<PagedResult<ContactSubmissionDto>> GetSubmissionsAsync(
        int page,
        int pageSize,
        ContactSubmissionStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 25;

        var query = _context.ContactSubmissions.AsNoTracking();
        if (status.HasValue) query = query.Where(s => s.Status == status.Value);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(s => s.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => MapToDto(s))
            .ToListAsync(cancellationToken);

        return PagedResult<ContactSubmissionDto>.Create(items, totalCount, page, pageSize);
    }

    public async Task<ContactSubmissionDto?> UpdateStatusAsync(
        int id,
        ContactSubmissionStatus status,
        string? adminNotes,
        CancellationToken cancellationToken = default)
    {
        var submission = await _context.ContactSubmissions
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (submission is null) return null;

        submission.Status = status;
        if (adminNotes is not null)
            submission.AdminNotes = string.IsNullOrWhiteSpace(adminNotes) ? null : adminNotes.Trim();

        // First time it leaves "New" we stamp when it was triaged.
        if (status != ContactSubmissionStatus.New && submission.ReadAt is null)
            submission.ReadAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return MapToDto(submission);
    }

    private static ContactSubmissionDto MapToDto(ContactSubmission s) => new(
        s.Id, s.Name, s.Email, s.Subject, s.Message, s.Category, s.Status,
        s.UserId, s.IpAddress, s.CreatedAt, s.ReadAt, s.AdminNotes);
}
