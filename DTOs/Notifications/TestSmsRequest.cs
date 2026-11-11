namespace SailNexus.DTOs.Notifications;

public class TestSmsRequest
{
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Message { get; set; }
}
