using SailNexus.Attributes;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Notifications;

public class NotificationRequest
{
    [Required(ErrorMessage = "Title is required")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Title must be between 1 and 100 characters")]
    [SafeContent]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Message is required")]
    [StringLength(500, MinimumLength = 1, ErrorMessage = "Message must be between 1 and 500 characters")]
    [SafeContent]
    public string Message { get; set; } = "";

    [MinItems(1)]
    public List<string> UserIds { get; set; } = new();

    [StringLength(50)]
    public string? NotificationType { get; set; }

    public Dictionary<string, string>? Data { get; set; }
}