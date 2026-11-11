using SailNexus.Models.Auth;

namespace SailNexus.Services.Users;

/// <summary>
/// S14 / FIND-081: the one decision about what a user must still prove after
/// their first factor succeeded. Password login and OAuth sign-in both ask
/// this policy after resolving the user and before minting a session, so a
/// sign-in route can never be a way around the second factor.
/// </summary>
public interface ISignInPolicy
{
    /// <summary>
    /// Decide what <paramref name="user"/> still owes. Side-effect free: it
    /// mints nothing. <paramref name="trustedDeviceToken"/> is the raw
    /// trusted-device cookie the browser presented, if any; a valid one
    /// satisfies the MFA challenge exactly as it does for password login.
    /// </summary>
    Task<SignInDecision> DecideAsync(ApplicationUser user, string? trustedDeviceToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mint the limited MFA-pending token (no roles, MFA-validation audience
    /// only) for a <see cref="SignInRequirement.MfaChallenge"/> decision.
    /// It is the only artefact a caller hands out before the second factor.
    /// </summary>
    Task<string> CreateMfaChallengeTokenAsync(ApplicationUser user);
}

public enum SignInRequirement
{
    /// <summary>Nothing more to prove — issue the session.</summary>
    None,

    /// <summary>MFA is enrolled — issue only an MFA-pending token.</summary>
    MfaChallenge,

    /// <summary>An administrator requires MFA and none is enrolled yet — no session.</summary>
    MfaSetup,

    /// <summary>The account is deactivated or deleted — no session.</summary>
    AccountDisabled,

    /// <summary>S20: the Identity lockout is in force — no session.</summary>
    AccountLocked,
}

public sealed record SignInDecision(SignInRequirement Requirement, bool SatisfiedByTrustedDevice = false)
{
    public static readonly SignInDecision Allow = new(SignInRequirement.None);
    public static readonly SignInDecision AllowTrustedDevice = new(SignInRequirement.None, SatisfiedByTrustedDevice: true);
    public static readonly SignInDecision Challenge = new(SignInRequirement.MfaChallenge);
    public static readonly SignInDecision SetupRequired = new(SignInRequirement.MfaSetup);
    public static readonly SignInDecision Disabled = new(SignInRequirement.AccountDisabled);
    public static readonly SignInDecision Locked = new(SignInRequirement.AccountLocked);

    public bool IssuesSession => Requirement == SignInRequirement.None;
}

/// <summary>
/// Default <see cref="ISignInPolicy"/>. "MFA enrolled" means the enabled
/// <c>MfaSetup</c> row that <see cref="IMfaService.IsMfaEnabledAsync"/> reads —
/// the same record <c>/api/mfa/validate</c> requires before it completes a
/// challenge — so the policy never challenges for a factor that cannot be
/// verified, and never skips one that can.
/// </summary>
public sealed class SignInPolicy : ISignInPolicy
{
    private readonly IMfaService _mfaService;
    private readonly ITrustedDeviceService _trustedDeviceService;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IAccountAccessPolicy _accountAccess;
    private readonly ILogger<SignInPolicy> _logger;

    public SignInPolicy(
        IMfaService mfaService,
        ITrustedDeviceService trustedDeviceService,
        IJwtTokenService jwtTokenService,
        IAccountAccessPolicy accountAccess,
        ILogger<SignInPolicy> logger)
    {
        _mfaService = mfaService;
        _trustedDeviceService = trustedDeviceService;
        _jwtTokenService = jwtTokenService;
        _accountAccess = accountAccess;
        _logger = logger;
    }

    public async Task<SignInDecision> DecideAsync(ApplicationUser user, string? trustedDeviceToken, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        // S20 / FIND-080: the one account-state truth (IsActive, IsDeleted, lockout).
        switch (await _accountAccess.CanSignInAsync(user, AccountAccessPurpose.NewSession, cancellationToken))
        {
            case AccountAccess.Disabled:
            case AccountAccess.Deleted:
                return SignInDecision.Disabled;
            case AccountAccess.LockedOut:
                return SignInDecision.Locked;
        }

        if (await _mfaService.IsMfaEnabledAsync(user.Id))
        {
            if (!string.IsNullOrWhiteSpace(trustedDeviceToken)
                && await _trustedDeviceService.IsTrustedAsync(user.Id, trustedDeviceToken, cancellationToken))
            {
                _logger.LogInformation("Trusted-device cookie matched for user {UserId}; MFA challenge satisfied", user.Id);
                return SignInDecision.AllowTrustedDevice;
            }

            return SignInDecision.Challenge;
        }

        // Admin-required MFA with nothing enrolled. The Identity flag is kept
        // as a second "enrolled" signal so this never blocks a user the
        // pre-S14 check let through.
        if (user.TwoFactorRequired && !user.TwoFactorEnabled)
        {
            return SignInDecision.SetupRequired;
        }

        return SignInDecision.Allow;
    }

    public Task<string> CreateMfaChallengeTokenAsync(ApplicationUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return _jwtTokenService.GenerateMfaTokenAsync(user);
    }
}
