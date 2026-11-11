namespace SailNexus.Services.Audit;

/// <summary>
/// Stateless IP-classification helpers used across the SecurityMonitoring
/// family (alerts, geography, IP blocking). Extracted from the old
/// SecurityMonitoringService god-class so multiple narrow services can
/// share the same private-IP detection without coupling to one class.
/// </summary>
internal static class SecurityIpUtilities
{
    public static bool IsPrivateIpAddress(string ipAddress)
    {
        if (!System.Net.IPAddress.TryParse(ipAddress, out var ip)) return false;

        var bytes = ip.GetAddressBytes();
        return bytes[0] == 10 ||
               (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
               (bytes[0] == 192 && bytes[1] == 168);
    }
}
