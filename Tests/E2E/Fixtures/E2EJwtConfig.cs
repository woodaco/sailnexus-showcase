using System;
using System.IO;
using System.Text.Json;

namespace SailNexus.Tests.E2E.Fixtures;

/// <summary>
/// Resolves the JWT (Issuer, Audience, Key) triple used by the E2E test
/// process to mint tokens. Single source of truth so test-minted JWTs are
/// always validated by the running backend.
///
/// Resolution order:
///   1. Environment variables Jwt__Issuer / Jwt__Audience / Jwt__Key
///      (matches the docker-compose.e2e.yml backend container).
///   2. appsettings.Testing.json next to the test assembly / project root.
///
/// No hard-coded fallback constants. If neither source provides values, we
/// throw — silent drift between signer and validator is what this helper
/// exists to prevent.
/// </summary>
internal static class E2EJwtConfig
{
    private static readonly Lazy<(string Issuer, string Audience, string Key)> _cached =
        new(LoadFromAllSources);

    public static (string Issuer, string Audience, string Key) Resolve() => _cached.Value;

    private static (string Issuer, string Audience, string Key) LoadFromAllSources()
    {
        var envIssuer = Environment.GetEnvironmentVariable("Jwt__Issuer");
        var envAudience = Environment.GetEnvironmentVariable("Jwt__Audience");
        var envKey = Environment.GetEnvironmentVariable("Jwt__Key");

        if (!string.IsNullOrWhiteSpace(envIssuer)
            && !string.IsNullOrWhiteSpace(envAudience)
            && !string.IsNullOrWhiteSpace(envKey))
        {
            return (envIssuer!, envAudience!, envKey!);
        }

        var fileValues = TryLoadFromAppSettings();
        if (fileValues is { } v)
        {
            return (
                envIssuer ?? v.Issuer,
                envAudience ?? v.Audience,
                envKey ?? v.Key);
        }

        throw new InvalidOperationException(
            "E2E JWT config not found. Set Jwt__Issuer, Jwt__Audience, Jwt__Key env vars " +
            "(docker-compose.e2e.yml does this) or provide a Jwt section in appsettings.Testing.json.");
    }

    private static (string Issuer, string Audience, string Key)? TryLoadFromAppSettings()
    {
        foreach (var path in CandidateSettingsPaths())
        {
            if (!File.Exists(path)) continue;

            try
            {
                using var stream = File.OpenRead(path);
                using var doc = JsonDocument.Parse(stream);
                if (!doc.RootElement.TryGetProperty("Jwt", out var jwt)) continue;

                var issuer = jwt.TryGetProperty("Issuer", out var i) ? i.GetString() : null;
                var audience = jwt.TryGetProperty("Audience", out var a) ? a.GetString() : null;
                var key = jwt.TryGetProperty("Key", out var k) ? k.GetString() : null;

                if (!string.IsNullOrWhiteSpace(issuer)
                    && !string.IsNullOrWhiteSpace(audience)
                    && !string.IsNullOrWhiteSpace(key))
                {
                    return (issuer!, audience!, key!);
                }
            }
            catch
            {
                // Try next candidate path.
            }
        }

        return null;
    }

    private static IEnumerable<string> CandidateSettingsPaths()
    {
        // Test assembly directory (xUnit copies content files here).
        var baseDir = AppContext.BaseDirectory;
        yield return Path.Combine(baseDir, "appsettings.Testing.json");

        // Walk up from base directory looking for the repo root copy.
        var dir = new DirectoryInfo(baseDir);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "appsettings.Testing.json");
            if (File.Exists(candidate))
            {
                yield return candidate;
            }
            dir = dir.Parent;
        }
    }
}
