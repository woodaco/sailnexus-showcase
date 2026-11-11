using System.Text.RegularExpressions;
using Twilio;
using Twilio.Rest.Api.V2010.Account;
using Twilio.Types;

namespace SailNexus.Services.Notifications;

public partial class SmsService : ISmsService
{
    [GeneratedRegex(@"[^\d]")]
    private static partial Regex NonDigitsRegex();

    // Static one-shot guards so constructor diagnostics fire once per process,
    // not on every scoped DI resolution (i.e. every authenticated request).
    private static int s_initLogged;
    private static int s_notConfiguredLogged;

    // Per-call "unconfigured send" error log throttle.
    private static long s_lastUnconfiguredSendLogTicks;
    private static readonly TimeSpan UnconfiguredSendLogInterval = TimeSpan.FromMinutes(1);

    // Twilio concatenates messages over 160 chars; cap at a sane upper bound so
    // a runaway template can't turn into a 30-segment bill.
    private const int MaxMessageLength = 1600;
    private const string TruncationSuffix = "...";
    private const int TruncatedBodyLength = MaxMessageLength - 3; // 1597
    private const int LogPreviewLength = 50;
    private const int UsNumberDigits = 10;
    private const int UsCountryCodeDigits = 11;
    private const int MaxE164Digits = 15;
    private const string PhoneMask = "****";
    private const int PhoneMaskVisibleDigits = 4;
    private const string UsCountryCodePrefix = "+1";

    /// <summary>Reset one-shot log guards for unit testing.</summary>
    internal static void ResetLogGuards()
    {
        Interlocked.Exchange(ref s_initLogged, 0);
        Interlocked.Exchange(ref s_notConfiguredLogged, 0);
        Interlocked.Exchange(ref s_lastUnconfiguredSendLogTicks, 0);
    }

    private void LogUnconfiguredSendThrottled(string phoneNumber)
    {
        var nowTicks = DateTime.UtcNow.Ticks;
        var lastTicks = Interlocked.Read(ref s_lastUnconfiguredSendLogTicks);
        if (nowTicks - lastTicks < UnconfiguredSendLogInterval.Ticks) return;
        if (Interlocked.CompareExchange(ref s_lastUnconfiguredSendLogTicks, nowTicks, lastTicks) != lastTicks) return;
        _logger.LogError(
            "SMS send attempted but Twilio is missing AccountSid/AuthToken/PhoneNumber. Delivery will be marked failed. To: {To}",
            MaskPhoneNumber(phoneNumber));
    }

    private readonly ILogger<SmsService> _logger;
    private readonly IConfiguration _configuration;
    private readonly string _twilioAccountSid;
    private readonly string _twilioAuthToken;
    private readonly string _twilioPhoneNumber;
    private readonly bool _isEnabled;

    public SmsService(ILogger<SmsService> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;

        _twilioAccountSid = _configuration["Twilio:AccountSid"] ?? "";
        _twilioAuthToken = _configuration["Twilio:AuthToken"] ?? "";
        _twilioPhoneNumber = _configuration["Twilio:PhoneNumber"] ?? "";
        _isEnabled = !string.IsNullOrEmpty(_twilioAccountSid) &&
                    !string.IsNullOrEmpty(_twilioAuthToken) &&
                    !string.IsNullOrEmpty(_twilioPhoneNumber) &&
                    _configuration.GetValue<bool>("Twilio:Enabled", true);

        if (_isEnabled)
        {
            TwilioClient.Init(_twilioAccountSid, _twilioAuthToken);
            if (Interlocked.Exchange(ref s_initLogged, 1) == 0)
                _logger.LogInformation("Twilio SMS service initialized");
        }
        else
        {
            if (Interlocked.Exchange(ref s_notConfiguredLogged, 1) == 0)
                _logger.LogWarning("Twilio is not configured. SMS messages will not be sent.");
        }
    }

    public async Task<bool> SendSmsAsync(string phoneNumber, string message)
    {
        try
        {
            _logger.LogInformation("Sending SMS to {PhoneNumber}", MaskPhoneNumber(phoneNumber));

            var formattedPhone = FormatPhoneNumber(phoneNumber);
            if (string.IsNullOrWhiteSpace(formattedPhone))
            {
                _logger.LogWarning("Invalid phone number format: {PhoneNumber}", MaskPhoneNumber(phoneNumber));
                return false;
            }

            // Validate message length (SMS typically limited to 160 characters, but Twilio handles concatenation)
            if (message.Length > MaxMessageLength)
            {
                _logger.LogWarning("SMS message too long ({Length} characters), truncating", message.Length);
                message = string.Concat(message.AsSpan(0, TruncatedBodyLength), TruncationSuffix);
            }

            if (!_isEnabled)
            {
                LogUnconfiguredSendThrottled(phoneNumber);
                return false; // Misconfigured channel = real failure, not simulated success.
            }

            var messageResource = await MessageResource.CreateAsync(
                body: message,
                from: new PhoneNumber(_twilioPhoneNumber),
                to: new PhoneNumber(formattedPhone)
            );

            if (messageResource.Status == MessageResource.StatusEnum.Failed ||
                messageResource.Status == MessageResource.StatusEnum.Undelivered)
            {
                _logger.LogError("SMS failed to send. Status: {Status}, Error: {Error}",
                    messageResource.Status, messageResource.ErrorMessage);
                return false;
            }

            _logger.LogInformation("SMS sent successfully. MessageSid: {MessageSid}, Status: {Status}",
                messageResource.Sid, messageResource.Status);
            return true;
        }
        catch (Twilio.Exceptions.ApiException ex)
        {
            _logger.LogError(ex, "Twilio API error sending SMS to {PhoneNumber}", MaskPhoneNumber(phoneNumber));
            return false;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error sending SMS to {PhoneNumber}", MaskPhoneNumber(phoneNumber));
            return false;
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogError(ex, "Timeout sending SMS to {PhoneNumber}", MaskPhoneNumber(phoneNumber));
            return false;
        }
    }

    public async Task<bool> SendSecurityAlertAsync(string phoneNumber, string alertType)
    {
        _logger.LogInformation("Sending security alert SMS to {PhoneNumber}, type: {AlertType}",
            MaskPhoneNumber(phoneNumber), alertType);

        var message = $"SECURITY ALERT: {alertType} detected on your SailNexus account at {DateTime.UtcNow:HH:mm} UTC. " +
                     "If this wasn't you, please contact support immediately.";

        return await SendSmsAsync(phoneNumber, message);
    }

    public async Task<bool> Send2FACodeAsync(string phoneNumber, string code)
    {
        _logger.LogInformation("Sending 2FA code SMS to {PhoneNumber}", MaskPhoneNumber(phoneNumber));

        var message = $"Your SailNexus verification code is: {code}. " +
                     "This code will expire in 10 minutes. Do not share this code with anyone.";

        return await SendSmsAsync(phoneNumber, message);
    }

    private static string MaskPhoneNumber(string phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(phoneNumber) || phoneNumber.Length < PhoneMaskVisibleDigits)
        {
            return PhoneMask;
        }

        // Show only last 4 digits for privacy
        return PhoneMask + phoneNumber[^PhoneMaskVisibleDigits..];
    }

    private string FormatPhoneNumber(string phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(phoneNumber))
            return "";

        var digitsOnly = NonDigitsRegex().Replace(phoneNumber, "");

        // Check if it's a valid US phone number (10 digits)
        if (digitsOnly.Length == UsNumberDigits)
        {
            return $"{UsCountryCodePrefix}{digitsOnly}";
        }

        // Check if it's already in E.164 format with country code
        if (digitsOnly.Length == UsCountryCodeDigits && digitsOnly.StartsWith('1'))
        {
            return $"+{digitsOnly}";
        }

        if (phoneNumber.StartsWith('+'))
        {
            return phoneNumber;
        }

        // For other international numbers
        if (digitsOnly.Length > UsNumberDigits && digitsOnly.Length <= MaxE164Digits)
        {
            return $"+{digitsOnly}";
        }

        _logger.LogWarning("Unable to format phone number: {PhoneNumber}", MaskPhoneNumber(phoneNumber));
        return "";
    }
}
