using System.Net;
using System.Net.Sockets;

namespace SailNexus.Services.Security;

/// <summary>
/// SSRF guard — refuses URLs whose hostname resolves to an address on
/// any private, loopback, link-local, CGN, or multicast range. Used by
/// the model download path to prevent an admin from pasting a URL that
/// points at internal services (cloud metadata endpoints at
/// 169.254.169.254, LAN hosts at 10.0.0.0/8, loopback admin UIs, etc.)
/// and smuggling their responses into the model library.
///
/// Every hostname is resolved via DNS right before the HTTP request
/// fires, and every redirect hop is re-resolved — both to prevent TOCTOU
/// rebinding attacks and to catch redirects to private hosts.
/// </summary>
public static class PrivateIpGuard
{
    // IPv4 range boundaries
    private const byte Ipv4PrivateClassA = 10;            // 10.0.0.0/8
    private const byte Ipv4PrivateClassBPrefix = 172;     // 172.16.0.0/12
    private const byte Ipv4PrivateClassBLow = 16;
    private const byte Ipv4PrivateClassBHigh = 31;
    private const byte Ipv4PrivateClassCPrefix = 192;     // 192.168.0.0/16
    private const byte Ipv4PrivateClassCSecond = 168;
    private const byte Ipv4LinkLocalPrefix = 169;         // 169.254.0.0/16
    private const byte Ipv4LinkLocalSecond = 254;
    private const byte Ipv4CgnPrefix = 100;               // 100.64.0.0/10
    private const byte Ipv4CgnLow = 64;
    private const byte Ipv4CgnHigh = 127;
    private const byte Ipv4MulticastLow = 224;            // 224.0.0.0/4
    private const byte Ipv4MulticastHigh = 239;
    private const byte Ipv4ThisNetwork = 0;               // 0.0.0.0/8

    // IPv6 range boundaries
    private const byte Ipv6UlaMask = 0xFE;                // fc00::/7
    private const byte Ipv6UlaPrefix = 0xFC;
    private const int Ipv4MappedFfffByte = 10;            // octets 10..11 are 0xFF for ::ffff:0:0/96
    private const byte Ipv4MappedFfffValue = 0xFF;
    private const int Ipv4MappedV4Octet0 = 12;
    private const int Ipv4MappedV4Octet3 = 15;

    /// <summary>
    /// Resolve the hostname and return true when ANY of its addresses
    /// falls into a disallowed range. A hostname with mixed public +
    /// private A records is rejected — attackers use DNS rebinding to
    /// flip public → private mid-request, so the safe posture is
    /// "all public or nothing".
    /// </summary>
    public static async Task<bool> IsDisallowedHostAsync(string host, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host)) return true;

        // Literal IP — no DNS lookup.
        if (IPAddress.TryParse(host, out var literal))
        {
            return IsDisallowed(literal);
        }

        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(host, ct);
        }
        catch
        {
            // Unresolvable — treat as disallowed. The download would fail
            // anyway; failing loud here gives a cleaner error.
            return true;
        }

        if (addresses.Length == 0) return true;
        return addresses.Any(IsDisallowed);
    }

    /// <summary>
    /// Address-range classifier. Keep inline — the set is small, stable,
    /// and only ever consumed from this helper.
    /// </summary>
    public static bool IsDisallowed(IPAddress addr)
    {
        if (IPAddress.IsLoopback(addr)) return true;

        if (addr.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = addr.GetAddressBytes();
            // 10.0.0.0/8
            if (b[0] == Ipv4PrivateClassA) return true;
            // 172.16.0.0/12
            if (b[0] == Ipv4PrivateClassBPrefix && b[1] >= Ipv4PrivateClassBLow && b[1] <= Ipv4PrivateClassBHigh) return true;
            // 192.168.0.0/16
            if (b[0] == Ipv4PrivateClassCPrefix && b[1] == Ipv4PrivateClassCSecond) return true;
            // 169.254.0.0/16 — link-local (covers AWS/GCE metadata 169.254.169.254)
            if (b[0] == Ipv4LinkLocalPrefix && b[1] == Ipv4LinkLocalSecond) return true;
            // 100.64.0.0/10 — Carrier-grade NAT
            if (b[0] == Ipv4CgnPrefix && b[1] >= Ipv4CgnLow && b[1] <= Ipv4CgnHigh) return true;
            // 224.0.0.0/4 — multicast
            if (b[0] >= Ipv4MulticastLow && b[0] <= Ipv4MulticastHigh) return true;
            // 0.0.0.0/8 — "this network"
            if (b[0] == Ipv4ThisNetwork) return true;
            // 127.0.0.0/8 already caught by IsLoopback
            return false;
        }

        if (addr.AddressFamily == AddressFamily.InterNetworkV6)
        {
            // ::1 caught by IsLoopback
            if (addr.IsIPv6LinkLocal) return true;   // fe80::/10
            if (addr.IsIPv6SiteLocal) return true;   // deprecated fec0::/10
            if (addr.IsIPv6Multicast) return true;   // ff00::/8
            var b = addr.GetAddressBytes();
            // fc00::/7 — Unique Local Address
            if ((b[0] & Ipv6UlaMask) == Ipv6UlaPrefix) return true;
            // ::ffff:0:0/96 — IPv4-mapped; recurse into v4 check
            if (b[0] == 0 && b[1] == 0 && b[2] == 0 && b[3] == 0 &&
                b[4] == 0 && b[5] == 0 && b[6] == 0 && b[7] == 0 &&
                b[8] == 0 && b[9] == 0 && b[Ipv4MappedFfffByte] == Ipv4MappedFfffValue && b[Ipv4MappedFfffByte + 1] == Ipv4MappedFfffValue)
            {
                var v4 = new IPAddress(new[] { b[Ipv4MappedV4Octet0], b[Ipv4MappedV4Octet0 + 1], b[Ipv4MappedV4Octet0 + 2], b[Ipv4MappedV4Octet3] });
                return IsDisallowed(v4);
            }
            return false;
        }

        // Anything else (IPX, AppleTalk, …) — refuse.
        return true;
    }
}
