using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace SailNexus.Data.Encryption;

/// <summary>
/// EF Core value converter that encrypts string columns at rest using
/// ASP.NET Data Protection. Null values pass through unchanged so
/// optional fields (nullable columns) stay nullable in SQL.
/// Ciphertext is base64 (DataProtection's default output), stored in the
/// same nvarchar(max) column — no schema change needed.
///
/// Keys are persisted to the directory configured in
/// <c>SecurityServiceCollectionExtensions.ConfigureAuthentication</c>
/// (via <c>DATAPROTECTION_KEYS_PATH</c> env var or LocalApplicationData).
/// Rotating the key ring is transparent: old keys stay in the ring for
/// decrypt-only use, new writes use the latest active key.
/// </summary>
public sealed class ProtectedStringConverter : ValueConverter<string?, string?>
{
    public ProtectedStringConverter(IDataProtector protector)
        : base(
            plaintext => plaintext == null ? null : protector.Protect(plaintext),
            ciphertext => ciphertext == null ? null : protector.Unprotect(ciphertext))
    {
    }
}
