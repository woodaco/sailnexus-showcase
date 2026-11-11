namespace SailNexus.DTOs.Users;

public class ForgotPasswordRequest
{
    public string Email { get; set; } = string.Empty;
}

public class VerifyEmailRequest
{
    public string UserId { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

public class ResendVerificationRequest
{
    public string Email { get; set; } = string.Empty;
}

public class TwoFactorSetupDto
{
    public string QrCodeUri { get; set; } = string.Empty;
    public string ManualEntryKey { get; set; } = string.Empty;
    public List<string> BackupCodes { get; set; } = new();
    public bool IsEnabled { get; set; }
}

public class Enable2FaRequest
{
    public string Code { get; set; } = string.Empty;
}

public class Verify2FaRequest
{
    public string Code { get; set; } = string.Empty;
}

public class Disable2FaRequest
{
    public string Code { get; set; } = string.Empty;
}

public class Generate2FaBackupCodesRequest
{
    public string Code { get; set; } = string.Empty;
}


public class SecuritySettingsDto
{
    public bool TwoFactorEnabled { get; set; }
    public bool EmailNotifications { get; set; }
    public bool SmsNotifications { get; set; }
    public DateTime LastPasswordChange { get; set; }
    public int BackupCodesRemaining { get; set; }
    public List<LoginHistoryDto> RecentLogins { get; set; } = new();
}

public class LoginHistoryDto
{
    public DateTime Timestamp { get; set; }
    public string IpAddress { get; set; } = string.Empty;
    public string UserAgent { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public bool IsSuccessful { get; set; }
}

public class UpdateSecuritySettingsRequest
{
    public bool? EmailNotifications { get; set; }
    public bool? SmsNotifications { get; set; }
}

/// <summary>
/// Request to delete a user account. Requires confirmation text "DELETE" to proceed.
/// </summary>
public class DeleteAccountRequest
{
    /// <summary>
    /// Must be exactly "DELETE" to confirm account deletion
    /// </summary>
    public string ConfirmationText { get; set; } = string.Empty;
}

/// <summary>
/// Response DTO for user data export
/// </summary>
public class UserDataExportDto
{
    public UserProfileExportDto Profile { get; set; } = new();
    public List<FavoriteExportDto> Favorites { get; set; } = new();
    public List<SavedSearchExportDto> SavedSearches { get; set; } = new();
    public List<PriceAlertExportDto> PriceAlerts { get; set; } = new();
    public DateTime ExportedAt { get; set; } = DateTime.UtcNow;
}

public class UserProfileExportDto
{
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? Bio { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? LastLoginDate { get; set; }
}

public class FavoriteExportDto
{
    public int BoatListingId { get; set; }
    public string? BoatName { get; set; }
    public DateTime AddedDate { get; set; }
}

public class SavedSearchExportDto
{
    public string Name { get; set; } = string.Empty;
    public string? SearchCriteria { get; set; }
    public DateTime CreatedDate { get; set; }
}

public class PriceAlertExportDto
{
    public int? BoatListingId { get; set; }
    public string? BoatName { get; set; }
    public decimal? TargetPrice { get; set; }
    public DateTime CreatedDate { get; set; }
}

/// <summary>
/// Response DTO for connected OAuth accounts
/// </summary>
public class ConnectedAccountDto
{
    public string Provider { get; set; } = string.Empty;
    public bool IsConnected { get; set; }
    public string? Email { get; set; }
    public DateTime? ConnectedAt { get; set; }
}