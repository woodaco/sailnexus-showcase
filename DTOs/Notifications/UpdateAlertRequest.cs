using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Notifications;

/// <summary>
/// Request DTO for updating an existing search-based alert.
/// Inherits all filter criteria from CreateAlertRequest.
/// </summary>
public class UpdateAlertRequest : CreateAlertRequest
{
    /// <summary>
    /// The unique identifier of the alert to update.
    /// </summary>
    [Required]
    public int Id { get; set; }
}