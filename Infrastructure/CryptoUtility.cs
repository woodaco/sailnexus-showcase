using System.Security.Cryptography;
using System.Text;

namespace SailNexus.Infrastructure;

/// <summary>
/// Single source of truth for SHA-256 hashing in SailNexus.
///
/// The repo had ~20 ad-hoc call sites that each reimplemented the
/// <c>SHA256.Create() → ComputeHash → Convert.To{Hex|Base64}String</c>
/// dance with subtle variations (uppercase vs lowercase hex, full vs
/// truncated, hex vs Base64, string vs byte[] vs Stream).  All of
/// them now route through the four overloads here.
/// </summary>
public static class CryptoUtility
{
    /// <summary>SHA-256 a UTF-8 string; return lowercase hex.</summary>
    public static string ComputeSha256(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return ComputeSha256(Encoding.UTF8.GetBytes(input));
    }

    /// <summary>
    /// SHA-256 a UTF-8 string; return raw bytes.
    ///
    /// Used where the caller needs to do byte-level operations on the
    /// digest (e.g., constant-time equality via
    /// <c>CryptographicOperations.FixedTimeEquals</c>).
    /// </summary>
    public static byte[] ComputeSha256Bytes(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return SHA256.HashData(Encoding.UTF8.GetBytes(input));
    }

    /// <summary>SHA-256 a byte array; return lowercase hex.</summary>
    public static string ComputeSha256(byte[] input)
    {
        ArgumentNullException.ThrowIfNull(input);
        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(input);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>SHA-256 a UTF-8 string; return Base64.</summary>
    public static string ComputeSha256Base64(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
        return Convert.ToBase64String(bytes);
    }

    /// <summary>SHA-256 a stream; return lowercase hex.  Used by backup integrity.</summary>
    public static async Task<string> ComputeSha256Async(Stream input, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        using var sha = SHA256.Create();
        var bytes = await sha.ComputeHashAsync(input, ct);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
