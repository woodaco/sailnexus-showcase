using Moq;
using SailNexus.Services.Notifications;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

public class EmailServiceTests : TestBase
{
    private readonly Mock<ILogger<EmailService>> _mockLogger;

    public EmailServiceTests()
    {
        _mockLogger = CreateMockLogger<EmailService>();
        // Reset static one-shot log guards so each test sees the constructor log
        EmailService.ResetLogGuards();
    }

    private IConfiguration CreateConfiguration(bool enabled = true, string? apiKey = "test-api-key",
        string? fromEmail = "test@sailnexus.com", string? fromName = "SailNexus",
        string? baseUrl = "https://test.sailnexus.com")
    {
        var configValues = new Dictionary<string, string?>();

        if (apiKey != null)
            configValues["SendGrid:ApiKey"] = apiKey;

        if (fromEmail != null)
            configValues["SendGrid:FromEmail"] = fromEmail;

        if (fromName != null)
            configValues["SendGrid:FromName"] = fromName;

        if (baseUrl != null)
            configValues["Application:BaseUrl"] = baseUrl;

        configValues["SendGrid:Enabled"] = enabled.ToString();

        return new ConfigurationBuilder()
            .AddInMemoryCollection(configValues)
            .Build();
    }

    private EmailService CreateService(bool enabled = true, string? apiKey = "test-api-key")
    {
        var configuration = CreateConfiguration(enabled, apiKey);
        return new EmailService(_mockLogger.Object, configuration);
    }

    #region Constructor Tests

    [Fact]
    public void Constructor_WithValidApiKey_InitializesService()
    {
        var service = CreateService();

        // Assert - Service created without exception
        Assert.NotNull(service);
    }

    [Fact]
    public void Constructor_WithNullApiKey_DisablesService()
    {
        var service = CreateService(apiKey: null);

        Assert.NotNull(service);
        _mockLogger.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("SendGrid is not configured")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public void Constructor_WithEmptyApiKey_DisablesService()
    {
        var service = CreateService(apiKey: "");

        Assert.NotNull(service);
        _mockLogger.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("SendGrid is not configured")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    #endregion

    #region SendEmailAsync (Single Recipient) Tests
    //
    // Disabled-mode semantics: a misconfigured channel is a real failure, not
    // simulated success. SendEmailAsync returns false and logs (throttled)
    // an error noting the missing SendGrid:ApiKey. See EmailService.cs.

    [Theory]
    [InlineData("valid@example.com")]
    [InlineData("user.name@example.com")]
    [InlineData("user+tag@example.com")]
    [InlineData("user@subdomain.example.com")]
    public async Task SendEmailAsync_WhenDisabled_WithValidEmail_ReturnsFalse(string email)
    {
        var service = CreateService(enabled: false);

        var result = await service.SendEmailAsync(email, "Test Subject", "<p>Test Body</p>");

        Assert.False(result, $"Disabled-mode SendEmailAsync must report failure (misconfigured channel) even for valid address '{email}'");
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("invalid")]
    [InlineData("invalid@")]
    [InlineData("@example.com")]
    [InlineData("invalid@.com")]
    public async Task SendEmailAsync_WithInvalidEmail_ReturnsFalse(string? email)
    {
        var service = CreateService(enabled: false);

        var result = await service.SendEmailAsync(email!, "Test Subject", "<p>Test Body</p>");

        Assert.False(result, $"SendEmailAsync should reject malformed address '{email}' even in disabled mode");
    }

    [Fact]
    public async Task SendEmailAsync_WithHtmlContent_DisabledReturnsFalse()
    {
        var service = CreateService(enabled: false);

        var result = await service.SendEmailAsync("test@example.com", "Subject", "<h1>HTML Content</h1>", isHtml: true);

        Assert.False(result, "HTML-flagged email send returns false in disabled mode (channel misconfigured)");
    }

    [Fact]
    public async Task SendEmailAsync_WithPlainTextContent_DisabledReturnsFalse()
    {
        var service = CreateService(enabled: false);

        var result = await service.SendEmailAsync("test@example.com", "Subject", "Plain text content", isHtml: false);

        Assert.False(result, "Plain-text email send returns false in disabled mode (channel misconfigured)");
    }

    [Fact]
    public async Task SendEmailAsync_WhenDisabled_LogsThrottledError()
    {
        var service = CreateService(enabled: false);

        var result = await service.SendEmailAsync("test@example.com", "Subject", "Body");

        Assert.False(result, "Disabled email service returns false (delivery is marked failed)");
        _mockLogger.Verify(
            l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Email send attempted but SendGrid:ApiKey is missing")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    #endregion

    #region SendEmailAsync (Multiple Recipients) Tests

    [Fact]
    public async Task SendEmailAsync_BulkWhenDisabled_ReturnsFalse()
    {
        var service = CreateService(enabled: false);
        var recipients = new List<string>
        {
            "user1@example.com",
            "user2@example.com",
            "user3@example.com"
        };

        var result = await service.SendEmailAsync(recipients, "Subject", "Body");

        Assert.False(result, "Bulk SendEmailAsync returns false in disabled mode (channel misconfigured)");
    }

    [Fact]
    public async Task SendEmailAsync_BulkWhenDisabled_MixedRecipients_ReturnsFalse()
    {
        var service = CreateService(enabled: false);
        var recipients = new List<string>
        {
            "valid@example.com",
            "invalid",
            "also.valid@example.com",
            ""
        };

        var result = await service.SendEmailAsync(recipients, "Subject", "Body");

        Assert.False(result, "Bulk SendEmailAsync returns false in disabled mode regardless of recipient mix");
    }

    [Fact]
    public async Task SendEmailAsync_WithAllInvalidRecipients_ReturnsFalse()
    {
        // When enabled, all invalid recipients cause failure after filtering.
        var service = CreateService(enabled: true);
        var recipients = new List<string>
        {
            "invalid",
            "",
            "also-invalid"
        };

        var result = await service.SendEmailAsync(recipients, "Subject", "Body");

        Assert.False(result, "Bulk send must fail when every recipient is malformed (no valid targets after filtering)");
    }

    [Fact]
    public async Task SendEmailAsync_WithEmptyRecipientList_ReturnsFalse()
    {
        var service = CreateService(enabled: false);
        var recipients = new List<string>();

        var result = await service.SendEmailAsync(recipients, "Subject", "Body");

        Assert.False(result, "Bulk send with an empty recipient list should fail");
    }

    [Fact]
    public async Task SendEmailAsync_BulkWhenDisabled_LogsThrottledError()
    {
        var service = CreateService(enabled: false);
        var recipients = new List<string> { "user1@example.com", "user2@example.com" };

        var result = await service.SendEmailAsync(recipients, "Subject", "Body");

        Assert.False(result, "Bulk SendEmailAsync returns false in disabled mode");
        _mockLogger.Verify(
            l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Email send attempted but SendGrid:ApiKey is missing")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    #endregion

    #region SendSecurityAlertAsync Tests

    [Fact]
    public async Task SendSecurityAlertAsync_DisabledWithValidEmail_ReturnsFalse()
    {
        var service = CreateService(enabled: false);

        var result = await service.SendSecurityAlertAsync(
            "user@example.com",
            "Login from new device",
            "IP: 192.168.10.1, Browser: Chrome");

        Assert.False(result, "SendSecurityAlertAsync returns false in disabled mode (delegates to SendEmailAsync)");
    }

    [Fact]
    public async Task SendSecurityAlertAsync_WithInvalidEmail_ReturnsFalse()
    {
        var service = CreateService(enabled: false);

        var result = await service.SendSecurityAlertAsync("invalid", "Alert", "Details");

        Assert.False(result);
    }

    #endregion

    #region SendPasswordResetAsync Tests

    [Fact]
    public async Task SendPasswordResetAsync_DisabledWithValidEmail_ReturnsFalse()
    {
        var service = CreateService(enabled: false);

        var result = await service.SendPasswordResetAsync(
            "user@example.com",
            "reset-token-12345");

        Assert.False(result, "SendPasswordResetAsync returns false in disabled mode (delegates to SendEmailAsync)");
    }

    [Fact]
    public async Task SendPasswordResetAsync_WithInvalidEmail_ReturnsFalse()
    {
        var service = CreateService(enabled: false);

        var result = await service.SendPasswordResetAsync("invalid", "token");

        Assert.False(result);
    }

    #endregion

    #region SendEmailVerificationAsync Tests

    [Fact]
    public async Task SendEmailVerificationAsync_DisabledWithValidData_ReturnsFalse()
    {
        var service = CreateService(enabled: false);

        var result = await service.SendEmailVerificationAsync(
            "user@example.com",
            "verification-token-67890",
            "user-id-123");

        Assert.False(result, "SendEmailVerificationAsync returns false in disabled mode (delegates to SendEmailAsync)");
    }

    [Fact]
    public async Task SendEmailVerificationAsync_DisabledWithSpecialCharsInToken_ReturnsFalse()
    {
        var service = CreateService(enabled: false);
        var tokenWithSpecialChars = "token+with=special&chars";

        var result = await service.SendEmailVerificationAsync(
            "user@example.com",
            tokenWithSpecialChars,
            "user-id-123");

        Assert.False(result, $"SendEmailVerificationAsync returns false in disabled mode regardless of token contents ('{tokenWithSpecialChars}')");
    }

    [Fact]
    public async Task SendEmailVerificationAsync_WithInvalidEmail_ReturnsFalse()
    {
        var service = CreateService(enabled: false);

        var result = await service.SendEmailVerificationAsync("invalid", "token", "user-id-123");

        Assert.False(result);
    }

    #endregion

    #region Email Validation Tests

    [Theory]
    [InlineData("test@example.com")]
    [InlineData("test.user@example.com")]
    [InlineData("test+filter@example.com")]
    [InlineData("test@sub.domain.example.com")]
    [InlineData("t@e.co")]
    [InlineData("test_user@example.com")]
    [InlineData("test-user@example.com")]
    [InlineData("123@example.com")]
    [InlineData("test@123.com")]
    [InlineData("test@example.co.uk")]
    public void IsValidEmail_WithValidEmails_ReturnsTrue(string email)
    {
        Assert.True(EmailService.IsValidEmail(email), $"Expected '{email}' to be accepted as a valid address");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    [InlineData("notanemail")]
    [InlineData("@example.com")]
    [InlineData("test@")]
    [InlineData("test@.com")]
    [InlineData("test@example")]
    [InlineData("test@@example.com")]
    public void IsValidEmail_WithInvalidEmails_ReturnsFalse(string? email)
    {
        Assert.False(EmailService.IsValidEmail(email), $"Expected '{email}' to be rejected as malformed");
    }

    #endregion

    #region Configuration Tests

    [Fact]
    public void EmailService_UsesDefaultFromEmailWhenNotConfigured()
    {
        var configuration = CreateConfiguration(enabled: true, apiKey: "test-key", fromEmail: null, fromName: null);

        var service = new EmailService(_mockLogger.Object, configuration);

        // Assert - Service should be created with defaults
        Assert.NotNull(service);
    }

    #endregion

    #region Logging Tests

    [Fact]
    public async Task SendEmailAsync_LogsInformation()
    {
        var service = CreateService(enabled: false);

        await service.SendEmailAsync("test@example.com", "Subject", "Body");

        _mockLogger.Verify(
            l => l.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Sending email")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task SendEmailAsync_WithInvalidEmail_LogsWarning()
    {
        var service = CreateService(enabled: false);

        await service.SendEmailAsync("invalid-email", "Subject", "Body");

        _mockLogger.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Invalid email address")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    #endregion
}
