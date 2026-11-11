using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Security;

/// <summary>
/// S20 / FIND-080: <see cref="AccountAccessPolicy"/> is the one account-state truth
/// (ApplicationUser IsActive / IsDeleted / lockout) behind every sign-in path, refresh,
/// OnTokenValidated and share links. The HTTP entry points are pinned in
/// <c>Tests/Integration/Security/AccountAccessTests.cs</c>.
/// </summary>
[Trait("Category", "Unit")]
public sealed class AccountAccessPolicyTests : TestBase
{
    private static readonly DateTimeOffset Now = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    // active, deleted, lockoutEnabled, lockoutEnd(+min), purpose, expected
    [InlineData(true, false, true, null, AccountAccessPurpose.NewSession, AccountAccess.Allowed)]
    [InlineData(true, false, true, null, AccountAccessPurpose.ContinueSession, AccountAccess.Allowed)]
    [InlineData(false, false, true, null, AccountAccessPurpose.NewSession, AccountAccess.Disabled)]
    [InlineData(false, false, true, null, AccountAccessPurpose.ContinueSession, AccountAccess.Disabled)]
    [InlineData(true, true, true, null, AccountAccessPurpose.NewSession, AccountAccess.Deleted)]
    [InlineData(false, true, true, null, AccountAccessPurpose.ContinueSession, AccountAccess.Deleted)]
    [InlineData(true, false, true, 10, AccountAccessPurpose.NewSession, AccountAccess.LockedOut)]
    // A failed-attempt lockout never ends a live session (else a password guesser signs the owner out).
    [InlineData(true, false, true, 10, AccountAccessPurpose.ContinueSession, AccountAccess.Allowed)]
    [InlineData(true, false, true, -10, AccountAccessPurpose.NewSession, AccountAccess.Allowed)]
    [InlineData(true, false, false, 10, AccountAccessPurpose.NewSession, AccountAccess.Allowed)]
    public void Evaluate_DecisionTable(
        bool isActive, bool isDeleted, bool lockoutEnabled, int? lockoutEndMinutes,
        AccountAccessPurpose purpose, AccountAccess expected)
    {
        var state = new AccountAccessPolicy.AccountState(
            isActive, isDeleted, lockoutEnabled,
            lockoutEndMinutes is { } m ? Now.AddMinutes(m) : null);

        AccountAccessPolicy.Evaluate(state, purpose, Now).Should().Be(expected);
    }

    [Fact]
    public void Evaluate_NoUser_IsDeleted()
    {
        AccountAccessPolicy.Evaluate(null, AccountAccessPurpose.ContinueSession, Now).Should().Be(AccountAccess.Deleted);
    }

    [Fact]
    public async Task ById_ReadsTheIdentityRow_IncludingSoftDeletedRows()
    {
        IdentityContext.Users.Add(new ApplicationUser { Id = "active", UserName = "a", IsActive = true });
        IdentityContext.Users.Add(new ApplicationUser { Id = "disabled", UserName = "d", IsActive = false });
        IdentityContext.Users.Add(new ApplicationUser { Id = "tombstoned", UserName = "t", IsActive = false, IsDeleted = true });
        await IdentityContext.SaveChangesAsync();
        var policy = MockHelpers.CreateAccountAccessPolicy(IdentityContext);

        (await policy.CanSignInAsync("active", AccountAccessPurpose.ContinueSession)).Should().Be(AccountAccess.Allowed);
        (await policy.CanSignInAsync("disabled", AccountAccessPurpose.ContinueSession)).Should().Be(AccountAccess.Disabled);
        (await policy.CanSignInAsync("tombstoned", AccountAccessPurpose.ContinueSession)).Should().Be(AccountAccess.Deleted,
            "the soft-delete query filter must not turn a tombstone into 'no row'");
        (await policy.CanSignInAsync("nobody", AccountAccessPurpose.ContinueSession)).Should().Be(AccountAccess.Deleted);
    }

    [Fact]
    public async Task ById_IsCached_UntilInvalidated()
    {
        var user = new ApplicationUser { Id = "cached", UserName = "c", IsActive = true };
        IdentityContext.Users.Add(user);
        await IdentityContext.SaveChangesAsync();
        var policy = MockHelpers.CreateAccountAccessPolicy(IdentityContext);

        (await policy.CanSignInAsync("cached", AccountAccessPurpose.ContinueSession)).Should().Be(AccountAccess.Allowed);

        user.IsActive = false;
        await IdentityContext.SaveChangesAsync();
        (await policy.CanSignInAsync("cached", AccountAccessPurpose.ContinueSession)).Should().Be(AccountAccess.Allowed,
            "the per-request check is cached (60 s) and reads the row at most once per window");

        policy.Invalidate("cached");
        (await policy.CanSignInAsync("cached", AccountAccessPurpose.ContinueSession)).Should().Be(AccountAccess.Disabled);
    }

    [Fact]
    public async Task RevokeAccess_EndsEverySession_SetsACutoff_AndDropsTheCache()
    {
        var user = new ApplicationUser { Id = "revoked", UserName = "r", IsActive = true };
        IdentityContext.Users.Add(user);
        await IdentityContext.SaveChangesAsync();
        var sessions = new Mock<IAuthSessionTrackingService>();
        var jwt = new Mock<IJwtRevocationStore>();
        var policy = MockHelpers.CreateAccountAccessPolicy(IdentityContext, sessions.Object, jwt.Object);
        (await policy.CanSignInAsync("revoked", AccountAccessPurpose.ContinueSession)).Should().Be(AccountAccess.Allowed);

        user.IsActive = false;
        await IdentityContext.SaveChangesAsync();
        await policy.RevokeAccessAsync("revoked", "admin_locked");

        sessions.Verify(s => s.RevokeAllSessionsAsync("revoked", "admin_locked", It.IsAny<CancellationToken>()), Times.Once);
        jwt.Verify(j => j.RevokeAllForUserAsync("revoked", It.IsAny<DateTime>(), "admin_locked", It.IsAny<CancellationToken>()), Times.Once);
        (await policy.CanSignInAsync("revoked", AccountAccessPurpose.ContinueSession)).Should().Be(AccountAccess.Disabled,
            "revoking access drops the cached 'allowed'");
    }

    [Theory]
    [InlineData(false, false, null, SignInRequirement.AccountDisabled)]
    [InlineData(true, true, null, SignInRequirement.AccountDisabled)]
    [InlineData(true, false, 10, SignInRequirement.AccountLocked)]
    [InlineData(true, false, null, SignInRequirement.None)]
    public async Task SignInPolicy_AsksTheAccountPolicy(bool isActive, bool isDeleted, int? lockoutMinutes, SignInRequirement expected)
    {
        // S20: OAuth sign-in (and password login) get IsDeleted and lockout from the one
        // truth; before, the policy read IsActive only, so OAuth signed a locked-out account in.
        var user = new ApplicationUser
        {
            Id = "u1",
            IsActive = isActive,
            IsDeleted = isDeleted,
            LockoutEnabled = true,
            LockoutEnd = lockoutMinutes is { } m ? DateTimeOffset.UtcNow.AddMinutes(m) : null,
        };
        var mfa = new Mock<IMfaService>();
        mfa.Setup(x => x.IsMfaEnabledAsync("u1")).ReturnsAsync(false);
        var policy = new SignInPolicy(
            mfa.Object,
            new Mock<ITrustedDeviceService>().Object,
            new Mock<IJwtTokenService>().Object,
            MockHelpers.CreateAccountAccessPolicy(),
            NullLogger<SignInPolicy>.Instance);

        var decision = await policy.DecideAsync(user, trustedDeviceToken: null);

        decision.Requirement.Should().Be(expected);
        decision.IssuesSession.Should().Be(expected == SignInRequirement.None);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task AuthTokenIssuer_MintsNoSessionForAnInactiveAccount(bool isActive, bool isDeleted)
    {
        // S20 backstop: whatever slips past an entry point (a race with an admin disable)
        // still gets no refresh family and no access token.
        var refreshStore = new Mock<IRefreshTokenStore>();
        var jwt = new Mock<IJwtTokenService>();
        var identity = MockHelpers.CreateMockUserManager();
        identity.Setup(x => x.GetRolesAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(new List<string> { "User" });
        var issuer = new AuthTokenIssuer(
            jwt.Object,
            refreshStore.Object,
            identity.Object,
            new Mock<IAuthSessionTrackingService>().Object,
            MockHelpers.CreateAccountAccessPolicy(),
            Options.Create(new JwtConfiguration()),
            NullLogger<AuthTokenIssuer>.Instance);

        var act = () => issuer.IssueAsync(new IssueAuthTokenRequest
        {
            User = new ApplicationUser { Id = "gone", IsActive = isActive, IsDeleted = isDeleted },
        });

        await act.Should().ThrowAsync<AccountAccessDeniedException>();
        refreshStore.VerifyNoOtherCalls();
        jwt.VerifyNoOtherCalls();
    }
}
