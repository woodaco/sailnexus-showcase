using System.ComponentModel.DataAnnotations;
using SailNexus.Models.Support;

namespace SailNexus.DTOs.Support;

/// <summary>
/// Public contact-form payload. Accepted anonymously (per-IP rate-limited).
/// Server-side validation mirrors the form so a scripted client can't bypass it.
/// </summary>
public class ContactSubmissionRequest
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Subject { get; set; } = string.Empty;

    [Required]
    [StringLength(5000, MinimumLength = 10)]
    public string Message { get; set; } = string.Empty;

    public ContactCategory Category { get; set; } = ContactCategory.General;
}
