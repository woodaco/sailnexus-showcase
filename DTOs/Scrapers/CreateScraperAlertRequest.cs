using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// DTO for creating scraper alerts
/// </summary>
public class CreateScraperAlertRequest : IValidatableObject
{
    public int ScraperConfigurationId { get; set; }
    public string Name { get; set; } = "";
    public string AlertType { get; set; } = "";
    public string? Condition { get; set; }
    public int ThresholdValue { get; set; }
    public bool IsActive { get; set; } = true;

    [MaxLength(500)]
    public string NotificationEmails { get; set; } = "";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(NotificationEmails))
        {
            var emails = NotificationEmails.Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (var rawEmail in emails)
            {
                var email = rawEmail.Trim();
                if (string.IsNullOrWhiteSpace(email))
                    continue;

                if (!new EmailAddressAttribute().IsValid(email))
                {
                    yield return new ValidationResult(
                        $"'{email}' is not a valid email address.",
                        new[] { nameof(NotificationEmails) });
                }
            }
        }
    }
}