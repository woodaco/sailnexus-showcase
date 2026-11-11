namespace SailNexus.Infrastructure.Logging;

/// <summary>
/// Helpers for keeping personally-identifiable information out of logs while
/// leaving enough for an operator to recognise a record. Production logs are
/// retained for the configured window, so logging raw emails fails GDPR
/// data-minimisation — mask them at every call site instead.
/// </summary>
public static class LogRedaction
{
    /// <summary>
    /// Mask an email for logging: keeps the first character of the local part
    /// and of the domain label, masks the rest (capped), and never echoes the
    /// full address. E.g. <c>jane.doe@example.com</c> → <c>j***@e***.com</c>.
    /// Returns a stable placeholder for null/blank/malformed input.
    /// </summary>
    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return "(none)";
        }

        var at = email.IndexOf('@');
        if (at <= 0 || at == email.Length - 1)
        {
            // No usable local@domain split — don't leak the raw value.
            return "***";
        }

        var local = email[..at];
        var domain = email[(at + 1)..];

        // Preserve a trailing TLD (".com") so operators can still tell apart
        // gmail.com vs a corporate domain without exposing the full host.
        var dot = domain.LastIndexOf('.');
        if (dot > 0)
        {
            var host = domain[..dot];
            var tld = domain[dot..]; // includes the leading '.'
            return $"{Mask(local)}@{Mask(host)}{tld}";
        }

        return $"{Mask(local)}@{Mask(domain)}";
    }

    private static string Mask(string s)
    {
        if (s.Length <= 1)
        {
            return "*";
        }
        var stars = Math.Min(s.Length - 1, 4);
        return s[0] + new string('*', stars);
    }
}
