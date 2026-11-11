using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

using Microsoft.Extensions.Options;
using SailNexus.Constants;
using SailNexus.Infrastructure;
using SailNexus.Models.Auth;
using SailNexus.Models.Configuration;
using SailNexus.Services.Audit;
using SailNexus.Services.Location;
using SailNexus.Services.Users;

namespace SailNexus.Extensions;

public static class SecurityServiceCollectionExtensions
{
    public static IServiceCollection AddSecurityServices(this IServiceCollection services, IConfiguration configuration)
    {
        ConfigureJwtAuthentication(services, configuration);

        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IPasswordPolicyService, PasswordPolicyService>();
        services.AddSingleton<IRevokedTokenRepository, RevokedTokenRepository>();
        // W2-3: per-jti and per-user JWT access-token revocation store
        // (Redis-backed via ICacheService). Wired into OnTokenValidated
        // in Program.cs so every authenticated request checks both
        // scopes before claims hit the controller.
        services.AddScoped<IJwtRevocationStore, JwtRevocationStore>();
        // W2-7: one-time authorization-code exchange so OAuth callbacks
        // no longer ship raw JWTs in the URL fragment.
        services.AddScoped<IOAuthAuthorizationCodeStore, OAuthAuthorizationCodeStore>();
        // S13 / FIND-069: server-side, single-use state binding an OAuth
        // account-link round trip to the user who started it.
        services.AddScoped<IOAuthLinkStateStore, OAuthLinkStateStore>();
        // W2-11: single source for minting access + refresh token pairs.
        // Replaces six duplicated three-step blocks across UserManager,
        // AuthController, MfaController, OAuthSignInService.
        services.AddScoped<IAuthTokenIssuer, AuthTokenIssuer>();

        services.AddHttpClient<IIpGeolocationService, IpGeolocationService>();

        // T-0688: SecurityMonitoringService god-class split into five narrow
        // services + a shared in-memory store (singleton, replaces the
        // previous static-field state shared across partial files).
        // Each narrow service owns one sub-responsibility from the old
        // partial-file split.
        services.AddSingleton<ISecurityEventStore, SecurityEventStore>();
        services.AddScoped<ISecurityAlertService, SecurityAlertService>();
        services.AddScoped<ISecurityEventLogger, SecurityEventLogger>();
        services.AddScoped<ISecurityIpBlockingService, SecurityIpBlockingService>();
        services.AddScoped<ISecurityGeographyService, SecurityGeographyService>();
        services.AddScoped<ISecurityThreatDetector, SecurityThreatDetector>();

        services.AddScoped<IApiKeyService, SailNexus.Infrastructure.ApiKeyService>();
        services.AddScoped<IMfaService, MfaService>();
        services.AddScoped<ITrustedDeviceService, TrustedDeviceService>();
        // S14 / FIND-081: the one post-first-factor decision (MFA challenge,
        // MFA setup, disabled) shared by password login and OAuth sign-in.
        services.AddScoped<ISignInPolicy, SignInPolicy>();
        // S20 / FIND-080: the one "may this account be signed in" decision
        // (ApplicationUser IsActive / IsDeleted / lockout) asked by every
        // sign-in path, refresh and OnTokenValidated.
        services.AddScoped<IAccountAccessPolicy, AccountAccessPolicy>();

        // W2-2: hashed-refresh-token store with rotation + reuse detection.
        services.AddScoped<IRefreshTokenStore, RefreshTokenStore>();

        // T-0687 part 6: extracted out of the AuthController partial-class
        // scheme so both AuthController (login/refresh-token) and
        // AuthSessionsController can share session-tracking helpers without
        // sharing a base class or partial.
        services.AddScoped<IAuthSessionTrackingService, AuthSessionTrackingService>();

        // Singleton: reads wwwroot/dist/index.html ONCE at startup, computes
        // SHA-256 of every inline <script> block, exposes them to
        // SecurityHeadersMiddleware so they can be embedded in the
        // script-src directive. Required because the SvelteKit static
        // build emits inline bootstrap scripts with no nonce attribute,
        // and CSP3 hash sources are how strict CSP allows known-static
        // inline scripts.
        services.AddSingleton<IInlineScriptHashProvider, InlineScriptHashProvider>();

        services.AddScoped<IOAuthConfigurationService, OAuthConfigurationService>();
        services.AddScoped<IOAuthSignInService, OAuthSignInService>();

        // Persist Data Protection keys in DATAPROTECTION_KEYS_PATH when set (Docker),
        // otherwise local app data. Sharing key material lets cookies survive restart.
        var keysDir = Environment.GetEnvironmentVariable("DATAPROTECTION_KEYS_PATH")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SailNexus", "keys");
        services.AddDataProtection()
            .SetApplicationName("SailNexus")
            .PersistKeysToFileSystem(new DirectoryInfo(keysDir));

        // Wire field-level encryption SYNCHRONOUSLY, right after AddDataProtection
        // and BEFORE anything downstream (JWT, OAuth, OAuthRegistrationExtensions)
        // touches a DbContext. The OAuth registration path internally calls
        // services.BuildServiceProvider() which resolves SailboatNexusContext →
        // triggers OnModelCreating → DockerEngineMap/LlmServerMap ask for the
        // converter. If it's missing at that moment EF compiles the model without
        // encryption and permanently caches it, silently writing plaintext to
        // sensitive columns for the rest of the process lifetime. Initialize
        // here so the converter is ready on the VERY first model build.
        using (var tempProvider = services.BuildServiceProvider(validateScopes: false))
        {
            var dpp = tempProvider.GetRequiredService<IDataProtectionProvider>();
            SailNexus.Data.Encryption.FieldEncryption.Initialize(dpp);
        }

        ConfigurePasswordPolicy(services, configuration);
        ConfigureSecurityMonitoring(services, configuration);

        return services;
    }

    public static IServiceCollection AddCsrfProtectionServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        // Double-submit CSRF (CsrfProtectionMiddleware) is self-contained — it
        // mints and validates its own random token cookie and needs no
        // framework IAntiforgery service. Just publish the bound options so
        // the middleware and the /api/auth/csrf-token endpoint share one
        // configuration (cookie/header names, SameSite).
        var csrfSection = configuration.GetSection(ConfigurationKeys.SecurityCsrfProtection);
        var options = new CsrfProtectionOptions();
        csrfSection.Bind(options);

        services.AddSingleton(options);

        return services;
    }

    /// <summary>
    /// W2-13: production-only ratchet of the dev/test Identity options block
    /// (Program.cs lines ~250-263). Intentionally stricter than dev — longer
    /// minimum password, 3 lockout attempts instead of 5, email confirmation
    /// required. This is invoked behind a <c>!IsDevelopment()</c> gate so
    /// the two <c>Configure&lt;IdentityOptions&gt;</c> calls are NOT
    /// duplicates — they stack: dev/test use Program.cs values; production
    /// adds the values below (Configure-options pattern: last write wins,
    /// only the production block is registered in prod).
    /// </summary>
    public static IServiceCollection AddProductionSecurityPolicies(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<IdentityOptions>(options =>
        {
            options.Password.RequireDigit = true;
            options.Password.RequiredLength = 12;
            options.Password.RequireNonAlphanumeric = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Password.RequiredUniqueChars = 4;

            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(30);
            options.Lockout.MaxFailedAccessAttempts = 3;
            options.Lockout.AllowedForNewUsers = true;

            options.User.RequireUniqueEmail = true;
            options.User.AllowedUserNameCharacters =
                "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@";

            options.SignIn.RequireConfirmedEmail = true;
            options.SignIn.RequireConfirmedAccount = true;

            options.Tokens.EmailConfirmationTokenProvider = TokenOptions.DefaultEmailProvider;
            options.Tokens.PasswordResetTokenProvider = TokenOptions.DefaultEmailProvider;
        });

        return services;
    }

    private static void ConfigureJwtAuthentication(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtConfiguration>(configuration.GetSection(ConfigurationKeys.JwtSection));
        services.AddSingleton<IValidateOptions<JwtConfiguration>, JwtConfigurationValidator>();
    }

    private static void ConfigurePasswordPolicy(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PasswordPolicyConfiguration>(
            configuration.GetSection(ConfigurationKeys.SecurityPasswordPolicy));

        services.AddSingleton<IValidateOptions<PasswordPolicyConfiguration>, PasswordPolicyConfigurationValidator>();
    }

    private static void ConfigureSecurityMonitoring(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SecurityMonitoringConfiguration>(
            configuration.GetSection(ConfigurationKeys.SecurityMonitoring));
    }
}

public class JwtConfigurationValidator : IValidateOptions<JwtConfiguration>
{
    public ValidateOptionsResult Validate(string? name, JwtConfiguration options)
    {
        var failures = new List<string>();

        if (string.IsNullOrEmpty(options.Key))
        {
            failures.Add("JWT Key is required");
        }
        else if (options.Key.Length < 32)
        {
            failures.Add("JWT Key must be at least 32 characters long");
        }

        if (string.IsNullOrEmpty(options.Issuer))
        {
            failures.Add("JWT Issuer is required");
        }

        if (string.IsNullOrEmpty(options.Audience))
        {
            failures.Add("JWT Audience is required");
        }

        if (options.AccessTokenExpiry <= TimeSpan.Zero)
        {
            failures.Add("JWT AccessTokenExpiry must be positive");
        }

        if (options.RefreshTokenExpiry <= TimeSpan.Zero)
        {
            failures.Add("JWT RefreshTokenExpiry must be positive");
        }

        if (options.AccessTokenExpiry >= options.RefreshTokenExpiry)
        {
            failures.Add("JWT RefreshTokenExpiry must be longer than AccessTokenExpiry");
        }

        return failures.Any()
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}

public class PasswordPolicyConfigurationValidator : IValidateOptions<PasswordPolicyConfiguration>
{
    public ValidateOptionsResult Validate(string? name, PasswordPolicyConfiguration options)
    {
        var failures = new List<string>();

        if (options.MinimumLength < 8)
        {
            failures.Add("Password minimum length should be at least 8 characters");
        }

        if (options.MaximumLength < options.MinimumLength)
        {
            failures.Add("Password maximum length cannot be less than minimum length");
        }

        if (options.MinimumUniqueCharacters > options.MinimumLength)
        {
            failures.Add("Minimum unique characters cannot exceed minimum length");
        }

        if (options.MinimumStrengthScore < 0 || options.MinimumStrengthScore > 100)
        {
            failures.Add("Minimum strength score must be between 0 and 100");
        }

        if (options.PasswordHistoryCount < 0)
        {
            failures.Add("Password history count cannot be negative");
        }

        return failures.Any()
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}

