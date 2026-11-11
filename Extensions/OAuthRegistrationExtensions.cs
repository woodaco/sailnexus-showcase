using AspNet.Security.OAuth.Apple;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Services.Users;

namespace SailNexus.Extensions;

// ASP.NET external auth handlers must be registered before the service
// provider is built, so this runs at startup: it opens a short-lived scope,
// reads the OAuthConfigurations row, and registers AddGoogle/AddApple only
// when enabled and credentials are complete. Credential rotation requires
// a process restart.
public static class OAuthRegistrationExtensions
{
    public static AuthenticationBuilder AddDatabaseBackedOAuthProviders(
        this AuthenticationBuilder authBuilder,
        IServiceCollection services,
        ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("OAuthRegistration");

        ResolvedOAuthConfiguration? cfg;
        try
        {
            using var temp = services.BuildServiceProvider();
            using var scope = temp.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var dataProtection = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();

            // Synchronous read — single row, startup path. First-run before
            // migrations apply throws SqlException and is caught below.
            var row = dbContext.OAuthConfigurations
                .OrderBy(x => x.Id)
                .AsNoTracking()
                .FirstOrDefault();

            if (row == null)
            {
                logger.LogInformation(
                    "No OAuthConfiguration row found. External providers will remain unregistered until an admin saves credentials and restarts the app.");
                return authBuilder;
            }

            var protector = dataProtection.CreateProtector("SailNexus.OAuth.Secret.v1");
            cfg = Resolve(row, protector, logger);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Could not load OAuth configuration at startup (DB unreachable or migrations not yet applied). External OAuth providers will remain unregistered. This is expected on first-run.");
            return authBuilder;
        }

        if (cfg.IsGoogleReady)
        {
            authBuilder.AddGoogle(GoogleDefaults.AuthenticationScheme, opts =>
            {
                opts.ClientId = cfg.GoogleClientId!;
                opts.ClientSecret = cfg.GoogleClientSecret!;
                opts.CallbackPath = "/api/auth/oauth/google/signin";
                opts.SaveTokens = true;
                opts.Scope.Add("email");
                opts.Scope.Add("profile");
                // Require HTTPS in non-dev so redirect URIs match what's registered in Google Cloud Console.
                opts.CorrelationCookie.SameSite = SameSiteMode.Lax;
            });
            logger.LogInformation("Registered Google OAuth scheme (ClientId={ClientId})", cfg.GoogleClientId);
        }
        else if (cfg.GoogleEnabled)
        {
            logger.LogWarning("Google OAuth is enabled but credentials are incomplete — scheme NOT registered.");
        }

        if (cfg.IsAppleReady)
        {
            authBuilder.AddApple(AppleAuthenticationDefaults.AuthenticationScheme, opts =>
            {
                opts.ClientId = cfg.AppleClientId!;
                opts.TeamId = cfg.AppleTeamId!;
                opts.KeyId = cfg.AppleKeyId!;
                opts.GenerateClientSecret = true;
                var pemChars = cfg.ApplePrivateKeyPem!.AsMemory();
                opts.PrivateKey = (_, _) => Task.FromResult(pemChars);
                opts.CallbackPath = "/api/auth/oauth/apple/signin";
                opts.SaveTokens = true;
                opts.CorrelationCookie.SameSite = SameSiteMode.None; // Apple POSTs the callback cross-site
                opts.CorrelationCookie.SecurePolicy = Microsoft.AspNetCore.Http.CookieSecurePolicy.Always;
                opts.Scope.Add("email");
                opts.Scope.Add("name");
            });
            logger.LogInformation("Registered Apple OAuth scheme (ClientId={ClientId})", cfg.AppleClientId);
        }
        else if (cfg.AppleEnabled)
        {
            logger.LogWarning("Apple OAuth is enabled but credentials are incomplete — scheme NOT registered.");
        }

        return authBuilder;
    }

    private static ResolvedOAuthConfiguration Resolve(
        Models.Configuration.OAuthConfiguration row,
        IDataProtector protector,
        ILogger logger)
    {
        string? googleSecret = null;
        if (!string.IsNullOrEmpty(row.GoogleClientSecretEncrypted))
        {
            try { googleSecret = protector.Unprotect(row.GoogleClientSecretEncrypted); }
            catch (System.Security.Cryptography.CryptographicException ex)
            {
                logger.LogError(ex, "Failed to decrypt Google client secret at startup — Google provider will be skipped.");
            }
        }

        string? applePem = null;
        if (!string.IsNullOrEmpty(row.ApplePrivateKeyEncrypted))
        {
            try { applePem = protector.Unprotect(row.ApplePrivateKeyEncrypted); }
            catch (System.Security.Cryptography.CryptographicException ex)
            {
                logger.LogError(ex, "Failed to decrypt Apple private key at startup — Apple provider will be skipped.");
            }
        }

        return new ResolvedOAuthConfiguration
        {
            GoogleEnabled = row.GoogleEnabled,
            GoogleClientId = row.GoogleClientId,
            GoogleClientSecret = googleSecret,
            AppleEnabled = row.AppleEnabled,
            AppleClientId = row.AppleClientId,
            AppleTeamId = row.AppleTeamId,
            AppleKeyId = row.AppleKeyId,
            ApplePrivateKeyPem = applePem,
            CallbackBaseUrl = row.CallbackBaseUrl ?? string.Empty,
            FrontendCallbackPath = string.IsNullOrWhiteSpace(row.FrontendCallbackPath)
                ? "/auth/oauth/callback"
                : row.FrontendCallbackPath
        };
    }
}
