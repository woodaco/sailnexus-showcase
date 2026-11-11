using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SailNexus.Data;
using SailNexus.Models.Auth;
using SailNexus.Models.Security;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// MFA / Identity-user fixture endpoints used by the E2E
/// <c>TestDataHelper</c> to create users with TOTP + recovery codes,
/// rotate recovery codes, etc., without holding any in-process EF or
/// Identity handles.
/// </summary>
public sealed partial class TestFixturesController
{
    private const string MfaProtectorPurpose = "SailNexus.MFA.SecretKey.v1";

    public sealed record CreateMfaUserBody(string Email, string Password);

    public sealed record CreateMfaUserResponse(
        string Id,
        string Email,
        string TotpSecret,
        IReadOnlyList<string> RecoveryCodes);

    [HttpPost("mfa/users")]
    public async Task<IActionResult> CreateMfaUser(
        [FromBody] CreateMfaUserBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        var protector = scope.ServiceProvider
            .GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(MfaProtectorPurpose);

        var totpSecret = GenerateTestTotpSecret();
        var recoveryCodes = GenerateTestRecoveryCodes();
        var hashedCodes = recoveryCodes.Select(HashRecoveryCode).ToArray();
        var encryptedSecret = protector.Protect(totpSecret);

        var existing = await userManager.FindByEmailAsync(body.Email);
        ApplicationUser appUser;
        if (existing is not null)
        {
            appUser = existing;
            if (!appUser.TwoFactorEnabled)
            {
                appUser.TwoFactorEnabled = true;
                await userManager.UpdateAsync(appUser);
            }
        }
        else
        {
            // Use a raw GUID for the user Id so the MFA-pending JWT's `sub`
            // claim parses cleanly via Guid.TryParse in JwtTokenService
            // .ValidateMfaToken. The previous "mfa-test-{guid:N}" prefix
            // failed that check with "MFA token contains an invalid user ID
            // format" — production users get GUIDs from Identity, so the
            // validator is correct; the fixture was generating non-GUID Ids.
            appUser = new ApplicationUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = body.Email,
                Email = body.Email,
                EmailConfirmed = true,
                TwoFactorEnabled = true,
            };
            var create = await userManager.CreateAsync(appUser, body.Password);
            if (!create.Succeeded)
                return BadRequest(new { errors = create.Errors.Select(e => e.Description).ToArray() });
            await userManager.AddToRoleAsync(appUser, "User");
        }

        var setup = await identityContext.Set<MfaSetup>()
            .FirstOrDefaultAsync(m => m.UserId == appUser.Id, ct);
        if (setup is null)
        {
            identityContext.Set<MfaSetup>().Add(new MfaSetup
            {
                UserId = appUser.Id,
                EncryptedSecretKey = encryptedSecret,
                RecoveryCodesJson = JsonSerializer.Serialize(hashedCodes),
                RemainingRecoveryCodes = recoveryCodes.Count,
                IsEnabled = true,
                EnabledAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                AuthenticatorType = "TestAuthenticator",
            });
        }
        else
        {
            setup.EncryptedSecretKey = encryptedSecret;
            setup.RecoveryCodesJson = JsonSerializer.Serialize(hashedCodes);
            setup.RemainingRecoveryCodes = recoveryCodes.Count;
            setup.IsEnabled = true;
            setup.EnabledAt = DateTime.UtcNow;
            setup.UpdatedAt = DateTime.UtcNow;
            // W2-12: DB row-state lockout columns dropped. Lockout state lives
            // exclusively in Redis (cleared below by ClearMfaLockoutAsync).
        }
        await identityContext.SaveChangesAsync(ct);

        // Reset MFA lockout state for this user. CreateMfaUser is idempotent on
        // email — when a prior scenario locked out the same user (e.g. the
        // "Account locks after 5 failed MFA attempts" flow), the cache-backed
        // lockout key `mfa-lockout:{userId}` persists in Redis with a 15-minute
        // TTL and leaks into the next scenario's first MFA attempt, masking
        // legitimate "invalid recovery code" responses with a lockout response.
        // Recreating the MFA user is the test's signal that we want a clean
        // slate, so clear the cache here too.
        var mfaService = scope.ServiceProvider.GetRequiredService<IMfaService>();
        await mfaService.ClearMfaLockoutAsync(appUser.Id, ct);

        return Ok(new CreateMfaUserResponse(appUser.Id, body.Email, totpSecret, recoveryCodes));
    }

    public sealed record CreateBasicUserBody(string Email, string Password);

    [HttpPost("users/basic")]
    public async Task<IActionResult> CreateBasicUser(
        [FromBody] CreateBasicUserBody body,
        CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var existing = await userManager.FindByEmailAsync(body.Email);
        if (existing is not null)
            return Ok(new { id = existing.Id, email = body.Email, reused = true });

        var appUser = new ApplicationUser
        {
            Id = $"test-user-{Guid.NewGuid():N}",
            UserName = body.Email,
            Email = body.Email,
            EmailConfirmed = true,
        };
        var result = await userManager.CreateAsync(appUser, body.Password);
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors.Select(e => e.Description).ToArray() });
        await userManager.AddToRoleAsync(appUser, "User");
        return Ok(new { id = appUser.Id, email = body.Email, reused = false });
    }

    [HttpGet("users/exists")]
    public async Task<IActionResult> UserExists([FromQuery] string email, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var u = await userManager.FindByEmailAsync(email);
        return Ok(new { exists = u != null });
    }

    public sealed record SetRecoveryCodesBody(int Count);

    [HttpPost("mfa/users/{userId}/recovery-codes/set-count")]
    public async Task<IActionResult> SetRemainingRecoveryCodes(
        string userId, [FromBody] SetRecoveryCodesBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        var setup = await identityContext.Set<MfaSetup>()
            .FirstOrDefaultAsync(m => m.UserId == userId, ct);
        if (setup is null) return NotFound(new { userId });

        var newCodes = new List<string>();
        for (var i = 0; i < body.Count; i++)
            newCodes.Add(HashRecoveryCode(GenerateSingleRecoveryCode()));
        setup.RecoveryCodesJson = JsonSerializer.Serialize(newCodes.ToArray());
        setup.RemainingRecoveryCodes = body.Count;
        setup.UpdatedAt = DateTime.UtcNow;
        await identityContext.SaveChangesAsync(ct);
        return Ok(new { userId, count = body.Count });
    }

    public sealed record MarkRecoveryUsedBody(string RecoveryCode);

    [HttpPost("mfa/users/{userId}/recovery-codes/mark-used")]
    public async Task<IActionResult> MarkRecoveryCodeUsed(
        string userId, [FromBody] MarkRecoveryUsedBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        var setup = await identityContext.Set<MfaSetup>()
            .FirstOrDefaultAsync(m => m.UserId == userId, ct);
        if (setup is null || string.IsNullOrEmpty(setup.RecoveryCodesJson))
            return NotFound(new { userId });

        var hashed = HashRecoveryCode(body.RecoveryCode);
        var stored = JsonSerializer.Deserialize<string[]>(setup.RecoveryCodesJson) ?? Array.Empty<string>();
        var updated = stored.Where(c => c != hashed).ToArray();
        setup.RecoveryCodesJson = JsonSerializer.Serialize(updated);
        setup.RemainingRecoveryCodes = updated.Length;
        setup.UpdatedAt = DateTime.UtcNow;
        await identityContext.SaveChangesAsync(ct);
        return Ok(new { userId, remaining = updated.Length });
    }

    [HttpPost("mfa/users/{userId}/recovery-codes/issue-fresh")]
    public async Task<IActionResult> IssueFreshRecoveryCode(string userId, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        var setup = await identityContext.Set<MfaSetup>()
            .FirstOrDefaultAsync(m => m.UserId == userId, ct);

        var newCode = GenerateSingleRecoveryCode();
        if (setup is null)
            return Ok(new { userId, recoveryCode = newCode, persisted = false });

        var hashed = HashRecoveryCode(newCode);
        var existing = !string.IsNullOrEmpty(setup.RecoveryCodesJson)
            ? JsonSerializer.Deserialize<string[]>(setup.RecoveryCodesJson) ?? Array.Empty<string>()
            : Array.Empty<string>();
        var updated = existing.Append(hashed).ToArray();
        setup.RecoveryCodesJson = JsonSerializer.Serialize(updated);
        setup.RemainingRecoveryCodes = updated.Length;
        setup.UpdatedAt = DateTime.UtcNow;
        await identityContext.SaveChangesAsync(ct);
        return Ok(new { userId, recoveryCode = newCode, persisted = true });
    }

    [HttpGet("mfa/users/{userId}/recovery-codes/check")]
    public async Task<IActionResult> CheckRecoveryCode(
        string userId, [FromQuery] string code, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        var setup = await identityContext.Set<MfaSetup>()
            .FirstOrDefaultAsync(m => m.UserId == userId, ct);
        if (setup is null || string.IsNullOrEmpty(setup.RecoveryCodesJson))
            return Ok(new { valid = false });
        var hashed = HashRecoveryCode(code);
        var stored = JsonSerializer.Deserialize<string[]>(setup.RecoveryCodesJson) ?? Array.Empty<string>();
        return Ok(new { valid = stored.Contains(hashed) });
    }

    [HttpGet("mfa/users/{userId}/recovery-codes/count")]
    public async Task<IActionResult> GetRecoveryCodeCount(string userId, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        var setup = await identityContext.Set<MfaSetup>()
            .FirstOrDefaultAsync(m => m.UserId == userId, ct);
        return Ok(new { count = setup?.RemainingRecoveryCodes ?? 0 });
    }

    [HttpPost("mfa/users/{userId}/enable")]
    public async Task<IActionResult> EnableMfaForUser(string userId, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        var protector = scope.ServiceProvider
            .GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(MfaProtectorPurpose);

        var totpSecret = GenerateTestTotpSecret();
        var encryptedSecret = protector.Protect(totpSecret);
        var recoveryCodes = GenerateTestRecoveryCodes();
        var hashedCodes = recoveryCodes.Select(HashRecoveryCode).ToArray();

        var setup = await identityContext.Set<MfaSetup>()
            .FirstOrDefaultAsync(m => m.UserId == userId, ct);
        if (setup is null)
        {
            identityContext.Set<MfaSetup>().Add(new MfaSetup
            {
                UserId = userId,
                EncryptedSecretKey = encryptedSecret,
                RecoveryCodesJson = JsonSerializer.Serialize(hashedCodes),
                RemainingRecoveryCodes = recoveryCodes.Count,
                IsEnabled = true,
                EnabledAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                AuthenticatorType = "TestAuthenticator",
            });
        }
        else
        {
            setup.EncryptedSecretKey = encryptedSecret;
            setup.RecoveryCodesJson = JsonSerializer.Serialize(hashedCodes);
            setup.RemainingRecoveryCodes = recoveryCodes.Count;
            setup.IsEnabled = true;
            setup.EnabledAt = DateTime.UtcNow;
            setup.UpdatedAt = DateTime.UtcNow;
        }
        await identityContext.SaveChangesAsync(ct);
        return Ok(new { userId, totpSecret });
    }

    [HttpPost("mfa/users/{userId}/disable")]
    public async Task<IActionResult> DisableMfaForUser(string userId, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        var setup = await identityContext.Set<MfaSetup>()
            .FirstOrDefaultAsync(m => m.UserId == userId, ct);
        if (setup is null) return Ok(new { userId, disabled = false });
        setup.IsEnabled = false;
        setup.UpdatedAt = DateTime.UtcNow;
        setup.RemainingRecoveryCodes = 0;
        setup.RecoveryCodesJson = null;
        await identityContext.SaveChangesAsync(ct);
        return Ok(new { userId, disabled = true });
    }

    // ── Trusted devices ──────────────────────────────────────────────

    public sealed record CreateTrustedDevicesBody(string UserId, int Count);

    [HttpPost("mfa/trusted-devices")]
    public async Task<IActionResult> CreateTrustedDevices(
        [FromBody] CreateTrustedDevicesBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        if (body is null || string.IsNullOrWhiteSpace(body.UserId) || body.Count <= 0)
            return BadRequest(new { error = "userId and positive count required" });

        await using var scope = _services.CreateAsyncScope();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();

        var now = DateTime.UtcNow;
        var ids = new List<Guid>(body.Count);
        for (var i = 0; i < body.Count; i++)
        {
            // Each fixture row gets a unique random "raw" string whose
            // SHA-256 is stored — mirrors the production code path so
            // unique-index conflicts can't surface from fixture data.
            var raw = $"e2e-trusted-{Guid.NewGuid():N}";
            var hash = TrustedDeviceService.HashToken(raw);
            var device = new Models.Auth.TrustedDevice
            {
                Id = Guid.NewGuid(),
                UserId = body.UserId,
                DeviceTokenHash = hash,
                UserAgent = $"E2E-Test-Agent/{i + 1}",
                IpAddressFirstSeen = "127.0.0.1",
                CreatedAt = now.AddMinutes(-i),
                LastUsedAt = now.AddMinutes(-i),
                ExpiresAt = now.AddDays(30),
                RevokedAt = null,
            };
            identityContext.Set<Models.Auth.TrustedDevice>().Add(device);
            ids.Add(device.Id);
        }
        await identityContext.SaveChangesAsync(ct);
        return Ok(new { userId = body.UserId, count = body.Count, ids });
    }

    public sealed record DeleteIdentityUsersBody(IReadOnlyList<string> UserIds);

    [HttpPost("mfa/users/cleanup")]
    public async Task<IActionResult> CleanupIdentityUsers(
        [FromBody] DeleteIdentityUsersBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var identityContext = scope.ServiceProvider.GetRequiredService<IdentityContext>();

        var deleted = 0;
        foreach (var id in body.UserIds)
        {
            try
            {
                var setup = await identityContext.Set<MfaSetup>()
                    .FirstOrDefaultAsync(m => m.UserId == id, ct);
                if (setup is not null)
                {
                    identityContext.Set<MfaSetup>().Remove(setup);
                    await identityContext.SaveChangesAsync(ct);
                }
                var u = await userManager.FindByIdAsync(id);
                if (u is not null)
                {
                    await userManager.DeleteAsync(u);
                    deleted++;
                }
            }
            catch
            {
                // best-effort cleanup
            }
        }
        return Ok(new { deleted });
    }

    private static string GenerateTestTotpSecret()
    {
        const string base32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var random = new Random();
        return new string(Enumerable.Repeat(base32, 32)
            .Select(s => s[random.Next(s.Length)]).ToArray());
    }

    private static List<string> GenerateTestRecoveryCodes()
    {
        var codes = new List<string>();
        var rnd = new Random();
        for (var i = 0; i < 10; i++) codes.Add(GenerateSingleRecoveryCode(rnd));
        return codes;
    }

    private static string GenerateSingleRecoveryCode(Random? rnd = null)
    {
        rnd ??= new Random();
        return $"{rnd.Next(10000, 99999):D5}-{rnd.Next(10000, 99999):D5}";
    }

    private static string HashRecoveryCode(string code)
    {
        var normalized = code.Replace("-", "").ToUpperInvariant();
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(normalized)));
    }
}
