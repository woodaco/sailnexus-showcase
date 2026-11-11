using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Notifications;

public class PushUnsubscribeRequest
{
    [Required, MaxLength(500)]
    public string Endpoint { get; set; } = "";
}
