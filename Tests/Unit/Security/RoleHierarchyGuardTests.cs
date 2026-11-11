using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Constants;
using SailNexus.Controllers.Admin;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Security;

/// <summary>
/// S17 (FIND-088, FIND-070): the role-hierarchy rules, the guard's audit-on-deny, the 403
/// envelope, and the Hangfire job-write gate. One assertion per rule so a relaxed rule fails
/// with the rule in its name.
/// </summary>
[Trait("Category", "Unit")]
public class RoleHierarchyGuardTests
{
    private const string ActorId = "actor-1";
    private const string TargetId = "target-1";

    private static readonly RoleHierarchyRules.Actor Admin = new(ActorId, IsSuperAdmin: false);
    private static readonly RoleHierarchyRules.Actor SuperAdmin = new(ActorId, IsSuperAdmin: true);

    // ── Target protection ────────────────────────────────────────────────

    public static TheoryData<RoleHierarchyOperation> AllOperations()
    {
        var data = new TheoryData<RoleHierarchyOperation>();
        foreach (var op in Enum.GetValues<RoleHierarchyOperation>()) data.Add(op);
        return data;
    }

    [Theory]
    [MemberData(nameof(AllOperations))]
    public void Admin_ActingOnSuperAdmin_IsDenied(RoleHierarchyOperation operation)
    {
        var decision = RoleHierarchyRules.EvaluateTarget(Admin, new[] { RoleNames.SuperAdmin }, operation);

        Assert.False(decision.Allowed);
        Assert.Contains("Only a SuperAdmin", decision.Reason);
    }

    [Theory]
    [MemberData(nameof(AllOperations))]
    public void SuperAdmin_ActingOnSuperAdmin_IsAllowed(RoleHierarchyOperation operation)
    {
        Assert.True(RoleHierarchyRules.EvaluateTarget(SuperAdmin, new[] { RoleNames.SuperAdmin }, operation).Allowed);
    }

    [Theory]
    [InlineData(RoleNames.Admin)]
    [InlineData(RoleNames.Moderator)]
    [InlineData(RoleNames.Pro)]
    [InlineData(RoleNames.User)]
    public void Admin_ActingOnNonSuperAdmin_IsAllowed(string targetRole)
    {
        Assert.True(RoleHierarchyRules.EvaluateTarget(Admin, new[] { targetRole }, RoleHierarchyOperation.Lock).Allowed);
    }

    [Fact]
    public void TargetRoleMatch_IsCaseInsensitive()
    {
        Assert.False(RoleHierarchyRules.EvaluateTarget(Admin, new[] { "superadmin" }, RoleHierarchyOperation.Delete).Allowed);
    }

    // ── Role assignment ──────────────────────────────────────────────────

    [Theory]
    [InlineData(RoleNames.SuperAdmin)]
    [InlineData(RoleNames.Admin)]
    [InlineData("superadmin")] // Identity normalises names: lower case still lands in the role
    [InlineData("ADMIN")]
    public void Admin_GrantingPrivilegedRole_IsDenied(string role)
    {
        var decision = RoleHierarchyRules.EvaluateAssignment(Admin, TargetId, new[] { RoleNames.User }, new[] { RoleNames.User, role });

        Assert.False(decision.Allowed);
        Assert.Contains("grant or revoke", decision.Reason);
    }

    // Review of cd50b324: Identity resolves role names with ILookupNormalizer
    // (Normalize().ToUpperInvariant()), under which these all ARE the privileged role even though
    // none is OrdinalIgnoreCase-equal to it. Each must be treated as the role Identity grants.
    [Theory]
    [InlineData("\u017FuperAdmin")] // U+017F LATIN SMALL LETTER LONG S -> "S"
    [InlineData("\u017FUPERADMIN")]
    [InlineData("\u017Fuperadmin")]
    public void Admin_GrantingPrivilegedRoleSpelledWithUnicodeFoldings_IsDenied(string role)
    {
        // Precondition: Identity's normaliser really does land these in a privileged role.
        var key = new UpperInvariantLookupNormalizer().NormalizeName(role);
        Assert.Contains(key, new[] { "ADMIN", "SUPERADMIN" });

        var decision = RoleHierarchyRules.EvaluateAssignment(Admin, TargetId, new[] { RoleNames.User }, new[] { RoleNames.User, role });

        Assert.False(decision.Allowed);
        Assert.Contains("grant or revoke", decision.Reason);
    }

    [Fact]
    public void Admin_CreatingAnAccountWithUnicodeSuperAdmin_IsDenied()
    {
        Assert.False(RoleHierarchyRules.EvaluateAssignment(Admin, null, Array.Empty<string>(), new[] { "\u017FuperAdmin" }).Allowed);
    }

    [Fact]
    public void TargetRoleMatch_UsesIdentityNormalisation()
    {
        Assert.False(RoleHierarchyRules.EvaluateTarget(Admin, new[] { "\u017FuperAdmin" }, RoleHierarchyOperation.Delete).Allowed);
    }

    [Fact]
    public void Admin_ReplacingAdminWithAWhitespacePaddedSpelling_IsARevocation()
    {
        // The controllers hand the raw string to Identity: " Admin" is no role, so posting it on an
        // Admin target strips Admin. That is a revocation and must be refused for a non-SuperAdmin.
        Assert.False(RoleHierarchyRules.EvaluateAssignment(
            Admin, TargetId, new[] { RoleNames.Admin, RoleNames.User }, new[] { " Admin", RoleNames.User }).Allowed);
    }

    [Fact]
    public void Rules_UseTheSuppliedNormalizer()
    {
        // A normaliser that maps "boss" onto SuperAdmin's key: the rules must follow it, not a
        // hard-coded comparison, because it is what RoleManager resolves names with.
        var normalizer = new Mock<ILookupNormalizer>();
        normalizer.Setup(n => n.NormalizeName(It.IsAny<string>()))
            .Returns<string>(n => n == "boss" ? "SUPERADMIN" : n.ToUpperInvariant());

        Assert.False(RoleHierarchyRules.EvaluateAssignment(
            Admin, TargetId, new[] { RoleNames.User }, new[] { "boss" }, normalizer.Object).Allowed);
    }

    [Fact]
    public void Admin_RevokingAdmin_IsDenied()
    {
        var decision = RoleHierarchyRules.EvaluateAssignment(Admin, TargetId, new[] { RoleNames.Admin, RoleNames.User }, new[] { RoleNames.User });

        Assert.False(decision.Allowed);
    }

    [Fact]
    public void Admin_ChangingNonPrivilegedRoles_IsAllowed()
    {
        Assert.True(RoleHierarchyRules.EvaluateAssignment(
            Admin, TargetId, new[] { RoleNames.User }, new[] { RoleNames.User, RoleNames.Pro, RoleNames.Moderator }).Allowed);
    }

    [Fact]
    public void Admin_ResubmittingAnExistingAdminTargetUnchanged_IsAllowed()
    {
        // The SPA's edit dialog posts the whole role list; keeping Admin on an Admin is no grant.
        Assert.True(RoleHierarchyRules.EvaluateAssignment(
            Admin, TargetId, new[] { RoleNames.Admin, RoleNames.User }, new[] { RoleNames.User, RoleNames.Admin, RoleNames.Pro }).Allowed);
    }

    [Fact]
    public void Admin_ChangingAnyRoleOfASuperAdmin_IsDenied()
    {
        Assert.False(RoleHierarchyRules.EvaluateAssignment(
            Admin, TargetId, new[] { RoleNames.SuperAdmin }, new[] { RoleNames.SuperAdmin, RoleNames.Pro }).Allowed);
    }

    [Fact]
    public void Admin_CreatingAnAccountWithAdmin_IsDenied()
    {
        Assert.False(RoleHierarchyRules.EvaluateAssignment(Admin, null, Array.Empty<string>(), new[] { RoleNames.Admin }).Allowed);
    }

    [Fact]
    public void Admin_CreatingAPlainAccount_IsAllowed()
    {
        Assert.True(RoleHierarchyRules.EvaluateAssignment(Admin, null, Array.Empty<string>(), new[] { RoleNames.User }).Allowed);
    }

    [Theory]
    [InlineData(RoleNames.SuperAdmin)]
    [InlineData(RoleNames.Admin)]
    public void SuperAdmin_GrantingAndRevokingPrivilegedRoles_IsAllowed(string role)
    {
        Assert.True(RoleHierarchyRules.EvaluateAssignment(SuperAdmin, TargetId, new[] { RoleNames.User }, new[] { role }).Allowed);
        Assert.True(RoleHierarchyRules.EvaluateAssignment(SuperAdmin, TargetId, new[] { role }, new[] { RoleNames.User }).Allowed);
    }

    [Fact]
    public void Admin_RaisingOwnRole_IsDenied()
    {
        var decision = RoleHierarchyRules.EvaluateAssignment(Admin, ActorId, new[] { RoleNames.Admin }, new[] { RoleNames.Admin, RoleNames.Pro });

        Assert.False(decision.Allowed);
        Assert.Contains("your own account", decision.Reason);
    }

    [Fact]
    public void SuperAdmin_AddingARoleToSelf_IsDenied()
    {
        // "No actor raises their own role" binds the top of the hierarchy too.
        Assert.False(RoleHierarchyRules.EvaluateAssignment(
            SuperAdmin, ActorId, new[] { RoleNames.SuperAdmin }, new[] { RoleNames.SuperAdmin, RoleNames.Pro }).Allowed);
    }

    [Fact]
    public void Actor_DroppingANonPrivilegedOwnRole_IsAllowed()
    {
        Assert.True(RoleHierarchyRules.EvaluateAssignment(
            Admin, ActorId, new[] { RoleNames.Admin, RoleNames.Pro }, new[] { RoleNames.Admin }).Allowed);
    }

    [Fact]
    public void Actor_FromPrincipal_ReadsIdAndSuperAdminRole()
    {
        var principal = Principal(ActorId, RoleNames.SuperAdmin);

        var actor = RoleHierarchyRules.Actor.From(principal);

        Assert.Equal(ActorId, actor.UserId);
        Assert.True(actor.IsSuperAdmin);
        Assert.False(RoleHierarchyRules.Actor.From(Principal(ActorId, RoleNames.Admin)).IsSuperAdmin);
    }

    // ── The guard service: audit on deny, silence on allow ───────────────

    [Fact]
    public async Task Guard_Denial_WritesAuditEntry()
    {
        var target = new ApplicationUser { Id = TargetId, Email = "sa@test.local" };
        var (guard, audit) = CreateGuard(target, RoleNames.SuperAdmin);

        var decision = await guard.CheckTargetAsync(Principal(ActorId, RoleNames.Admin), target, RoleHierarchyOperation.ResetPassword);

        Assert.False(decision.Allowed);
        audit.Verify(a => a.LogAdminActionAsync(
            ActorId, It.IsAny<string>(), RoleHierarchyGuard.AuditAction, "User",
            It.IsAny<int?>(), It.Is<string?>(d => d!.Contains(TargetId) && d.Contains("ResetPassword")),
            It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>(),
            false, RoleHierarchyDecision.ErrorCode), Times.Once);
    }

    [Fact]
    public async Task Guard_AssignmentDenial_AuditsRequestedRoles()
    {
        var target = new ApplicationUser { Id = TargetId, Email = "u@test.local" };
        var (guard, audit) = CreateGuard(target, RoleNames.User);

        var decision = await guard.CheckRoleAssignmentAsync(Principal(ActorId, RoleNames.Admin), target, new[] { RoleNames.SuperAdmin });

        Assert.False(decision.Allowed);
        audit.Verify(a => a.LogAdminActionAsync(
            ActorId, It.IsAny<string>(), RoleHierarchyGuard.AuditAction, "User",
            It.IsAny<int?>(), It.Is<string?>(d => d!.Contains(RoleNames.SuperAdmin)),
            It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>(),
            false, RoleHierarchyDecision.ErrorCode), Times.Once);
    }

    [Fact]
    public async Task Guard_UnicodeSuperAdminGrant_IsDeniedAndAudited()
    {
        var target = new ApplicationUser { Id = TargetId, Email = "u@test.local" };
        var (guard, audit) = CreateGuard(target, RoleNames.User);

        var decision = await guard.CheckRoleAssignmentAsync(Principal(ActorId, RoleNames.Admin), target, new[] { "\u017FuperAdmin" });

        Assert.False(decision.Allowed);
        audit.Verify(a => a.LogAdminActionAsync(
            ActorId, It.IsAny<string>(), RoleHierarchyGuard.AuditAction, "User",
            It.IsAny<int?>(), It.IsAny<string?>(),
            It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<string?>(),
            false, RoleHierarchyDecision.ErrorCode), Times.Once);
    }

    [Fact]
    public async Task Guard_Allow_WritesNoAuditEntry()
    {
        var target = new ApplicationUser { Id = TargetId, Email = "u@test.local" };
        var (guard, audit) = CreateGuard(target, RoleNames.User);

        var decision = await guard.CheckTargetAsync(Principal(ActorId, RoleNames.Admin), target, RoleHierarchyOperation.Lock);

        Assert.True(decision.Allowed);
        audit.VerifyNoOtherCalls();
    }

    [Fact]
    public void Denial_RendersAs403WithRoleHierarchyCode()
    {
        var result = RoleHierarchyDecision.Deny("nope").ToForbiddenResult();

        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
        var body = Assert.IsType<ApiResponse<object>>(result.Value);
        Assert.False(body.Success);
        Assert.Equal(RoleHierarchyDecision.ErrorCode, body.Error?.Code);
    }

    // ── FIND-070: Hangfire job writes are Admin/SuperAdmin only ──────────

    [Theory]
    [InlineData(nameof(SystemJobsController.TriggerJob))]
    [InlineData(nameof(SystemJobsController.RetryJob))]
    [InlineData(nameof(SystemJobsController.DeleteJob))]
    public void SystemJobWrite_ExcludesModerator(string action)
    {
        var method = typeof(SystemJobsController).GetMethod(action, BindingFlags.Public | BindingFlags.Instance);
        Assert.NotNull(method);

        // Class and method gates are ANDed: the method gate must exist and must not admit Moderator.
        var methodGates = method!.GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToList();
        Assert.Contains(methodGates, a => a.Roles == RoleNames.AdminOrSuperAdmin);
        Assert.DoesNotContain(methodGates, a => (a.Roles ?? "").Split(',').Contains(RoleNames.Moderator));
    }

    [Fact]
    public void SystemJobSummary_StaysReadableByModerator()
    {
        var method = typeof(SystemJobsController).GetMethod(nameof(SystemJobsController.GetJobsSummary));
        Assert.NotNull(method);
        Assert.Empty(method!.GetCustomAttributes<AuthorizeAttribute>(inherit: true));
        Assert.Contains(typeof(SystemJobsController).GetCustomAttributes<AuthorizeAttribute>(inherit: true),
            a => a.Roles == RoleNames.AdminSuperAdminOrModerator);
    }

    // ── helpers ──────────────────────────────────────────────────────────

    private static ClaimsPrincipal Principal(string userId, params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId), new(ClaimTypes.Email, $"{userId}@test.local") };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    private static (RoleHierarchyGuard Guard, Mock<IAdminAuditWriter> Audit) CreateGuard(ApplicationUser target, params string[] targetRoles)
    {
        var userManager = MockHelpers.CreateMockUserManager();
        userManager.Setup(m => m.GetRolesAsync(target)).ReturnsAsync(targetRoles.ToList());
        var audit = new Mock<IAdminAuditWriter>();
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns(new DefaultHttpContext());
        var guard = new RoleHierarchyGuard(
            userManager.Object, new UpperInvariantLookupNormalizer(), audit.Object, accessor.Object, NullLogger<RoleHierarchyGuard>.Instance);
        return (guard, audit);
    }
}
