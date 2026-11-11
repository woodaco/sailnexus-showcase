using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace SailNexus.Data.Encryption;

/// <summary>
/// Holds the application-wide <see cref="IDataProtector"/> used for
/// at-rest field encryption in EF Core value converters. Initialized
/// exactly once from <c>Program.cs</c> right after the host is built,
/// before any DbContext scope is created.
///
/// Static accessor rather than DI constructor-injection into DbContext
/// is deliberate: EF's design-time tooling (migrations) constructs the
/// context via a factory that doesn't resolve arbitrary services, so
/// a ctor param for <see cref="IDataProtectionProvider"/> would break
/// <c>dotnet ef migrations add</c>. OnModelCreating runs during model
/// building — a well-defined boot phase — and by then Initialize has
/// been called.
///
/// Failure to call Initialize throws <see cref="InvalidOperationException"/>
/// at model-build time. No silent fallback to plaintext.
/// </summary>
public static class FieldEncryption
{
    private const string ProtectorPurpose = "SailNexus.FieldEncryption.v1";

    private static ProtectedStringConverter? _converter;
    private static bool _testModePassThrough;

    /// <summary>
    /// Wire the real data protector. Call once at startup from
    /// <c>Program.cs</c> BEFORE any migration runs or any DbContext
    /// scope is created.
    /// </summary>
    public static void Initialize(IDataProtectionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        var protector = provider.CreateProtector(ProtectorPurpose);
        _converter = new ProtectedStringConverter(protector);
        _testModePassThrough = false;
    }

    /// <summary>
    /// Test-only: use null (pass-through) semantics so SQLite / InMemory
    /// tests that don't stand up Data Protection can still build the
    /// model.
    /// </summary>
    public static void InitializeForTests()
    {
        _converter = null;
        _testModePassThrough = true;
    }

    /// <summary>
    /// Returns the configured converter, or null when tests have opted
    /// into pass-through. Throws when Initialize was never called in a
    /// non-test context — the failure must be loud.
    /// </summary>
    public static ValueConverter<string?, string?>? GetConverterOrNull()
    {
        if (_testModePassThrough) return null;
        if (_converter is null)
        {
            throw new InvalidOperationException(
                "FieldEncryption has not been initialized. " +
                "Call FieldEncryption.Initialize(IDataProtectionProvider) from Program.cs " +
                "before the first DbContext scope, or FieldEncryption.InitializeForTests() in test setup.");
        }
        return _converter;
    }
}
