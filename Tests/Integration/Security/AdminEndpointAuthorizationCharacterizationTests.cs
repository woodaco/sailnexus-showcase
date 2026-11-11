using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;
using SailNexus.Tests.Integration.Fixtures;
using Xunit;

namespace SailNexus.Tests.Integration.Security;

/// <summary>
/// Phase 3 characterization of the HTTP authorization gate on admin write endpoints.
///
/// <c>CURRENT_*</c> tests pin today's INSECURE behaviour: a principal whose role should
/// not reach the endpoint passes authorization (status is neither 401 nor 403). Each one
/// is expected to flip to 403 when its fix slice lands — the fix changes the assertion.
///
/// <c>FIXED_*</c> tests are flipped pins: the fix slice landed and the assertion now
/// demands the secure behaviour.
///
/// <c>CONTRAST_*</c> tests prove the harness can observe 401/403 at all and must stay
/// green forever.
///
/// Runs in-process via <see cref="TestWebApplicationFactory"/> (in-memory EF, mocked
/// externals) — no docker stack. Ids like 999999 are nonexistent, so business logic
/// answers 400/404/500 without side effects; any of those proves authorization passed.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public sealed class AdminEndpointAuthorizationCharacterizationTests : IClassFixture<TestWebApplicationFactory>, IAsyncLifetime
{
    private const string PlainUserId = "w1-authz-plain-user";
    private const string ModeratorUserId = "w1-authz-moderator";
    private const string AdminOnlyUserId = "w1-authz-admin-only";
    private const string RoleTargetUserId = "w1-authz-role-target";
    private const string SuperAdminActorUserId = "s17-superadmin-actor";

    private readonly TestWebApplicationFactory _factory;

    public AdminEndpointAuthorizationCharacterizationTests(TestWebApplicationFactory factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync()
    {
        await _factory.SeedTestDataAsync();
        await _factory.EnsureIdentityUserAsync(PlainUserId);
        await _factory.EnsureIdentityUserAsync(ModeratorUserId);
        await _factory.EnsureIdentityUserAsync(AdminOnlyUserId);
        await _factory.EnsureIdentityUserAsync(RoleTargetUserId);
        await _factory.EnsureIdentityUserAsync(SuperAdminActorUserId);

        using var scope = _factory.Services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { RoleNames.SuperAdmin, RoleNames.Admin, RoleNames.Moderator, RoleNames.User })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                (await roleManager.CreateAsync(new IdentityRole(role))).Succeeded.Should().BeTrue();
            }
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ============================================================
    // FIND-001 (fixed by S15) — scraper and adaptive-learning admin surfaces
    // are role-gated. Each row is called as a plain User (must be 403) and as
    // an Admin (must reach the action: neither 401, 403 nor 415). The Admin
    // half proves the gate is a role gate, not a blanket deny.
    // ============================================================

    public static TheoryData<string, string> Find001AdminEndpoints() => new()
    {
        // ScraperManagementController — config CRUD, bulk, lifecycle
        { "GET", "/api/scrapers" },
        { "GET", "/api/scrapers/999999" },
        { "PUT", "/api/scrapers/999999" },
        { "DELETE", "/api/scrapers/999999" },
        { "POST", "/api/scrapers/bulk" },
        { "POST", "/api/scrapers/999999/toggle" },
        { "POST", "/api/scrapers/999999/clone" },
        { "POST", "/api/scrapers/999999/force-reset" },
        { "GET", "/api/scrapers/heartbeats" },
        // ScraperAdminController — direct start/stop/pause
        { "POST", "/api/scrapers/admin/scrapers/999999/start" },
        { "POST", "/api/scrapers/admin/scrapers/999999/stop" },
        { "POST", "/api/scrapers/admin/scrapers/999999/pause" },
        { "GET", "/api/scrapers/admin/workers/status" },
        // ScraperPythonController — Python worker control and logs
        { "POST", "/api/scrapers/python-workers/stop-all" },
        { "POST", "/api/scrapers/python-workers/pause-all" },
        { "POST", "/api/scrapers/python-workers/resume-all" },
        { "POST", "/api/scrapers/python-workers/999999/stop" },
        { "GET", "/api/scrapers/python-logs" },
        // SemanticIntelligenceLearningController — admin reads and the optimize write
        { "POST", "/api/semanticintelligence/learning/scrapers/999999/optimize" },
        { "GET", "/api/semanticintelligence/learning/statistics" },
        { "GET", "/api/semanticintelligence/learning/configuration" },
        { "GET", "/api/semanticintelligence/learning/scrapers/profiles" },
        { "GET", "/api/semanticintelligence/learning/scrapers/999999/rules" },
        { "GET", "/api/semanticintelligence/learning/rules/999999/performance" },
        { "GET", "/api/semanticintelligence/adaptive-learning/rules/999999" },
        // Semantic admin/core reads
        { "GET", "/api/semanticintelligence/configuration" },
        { "GET", "/api/semanticintelligence/validate-setup" },
        { "GET", "/api/semanticintelligence/optimization/status" },
        { "GET", "/api/semanticintelligence/analysis/w1-authz-nonexistent/progress" },
    };

    [Theory]
    [MemberData(nameof(Find001AdminEndpoints))]
    public async Task FIXED_Find001AdminEndpoint_UserRole_Returns403(string verb, string url)
    {
        // FIND-001 (fixed by S15): these used to pass authorization for any signed-in user.
        using var client = UserClient();
        var response = await SendAsync(client, verb, url);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden,
            "{0} {1} as User must be forbidden (actual {2})", verb, url, (int)response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Find001AdminEndpoints))]
    public async Task FIXED_Find001AdminEndpoint_AdminRole_PassesAuthorization(string verb, string url)
    {
        using var client = AdminOnlyClient();
        var response = await SendAsync(client, verb, url);
        AssertAuthorizationPassed(response, $"{verb} {url} as Admin");
    }

    [Fact]
    public async Task FIXED_SemanticIntelligence_CancelAnalysis_IsDeleted()
    {
        // FIND-001 / S15: the caller-less cancel endpoint is removed, not merely gated.
        using var client = AdminOnlyClient();
        var response = await PostEmptyJsonAsync(client, "/api/semanticintelligence/analysis/w1-authz-nonexistent/cancel");
        response.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task FIXED_LearningRuntimeConfiguration_PythonApiKey_StillPassesClassRoleGate()
    {
        // The Python service reaches the learning surface with X-API-Key only; its
        // principal carries the Admin role, so the new class-level gate must not lock it out.
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-API-Key", "test-api-key-for-integration-tests");
        foreach (var url in new[]
                 {
                     "/api/semanticintelligence/learning/configuration/runtime",
                     "/api/semanticintelligence/learning/rules/active",
                 })
        {
            var response = await client.GetAsync(url);
            AssertAuthorizationPassed(response, $"GET {url} with the Python API key");
        }
    }

    [Fact]
    public async Task CONTRAST_SemanticReadiness_UserRole_StaysOpen()
    {
        // /app/market-map reads readiness as a plain user; S15 deliberately leaves it authenticated-only.
        using var client = UserClient();
        var response = await client.GetAsync("/api/semanticintelligence/readiness");
        AssertAuthorizationPassed(response, "GET /api/semanticintelligence/readiness as User");
    }

    [Theory]
    [InlineData("/api/listings/market-stats")]
    [InlineData("/api/listings/filter-options")]
    [InlineData("/api/listings/top-deals")]
    public async Task CONTRAST_PublicMarketReads_Anonymous_StayOpen(string url)
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync(url);
        AssertAuthorizationPassed(response, $"GET {url} anonymously");
    }

    // ============================================================
    // FIND-070 (fixed by S17) — Moderator may read the job summary but
    // not trigger, retry or delete a Hangfire job.
    // ============================================================

    public static TheoryData<string, string> SystemJobWrites() => new()
    {
        { "POST", "/api/admin/system-jobs/trigger" },
        { "POST", "/api/admin/system-jobs/w1-authz-nonexistent-job/retry" },
        { "DELETE", "/api/admin/system-jobs/w1-authz-nonexistent-job" },
    };

    [Theory]
    [MemberData(nameof(SystemJobWrites))]
    public async Task FIXED_Find070SystemJobWrite_ModeratorRole_Returns403(string verb, string url)
    {
        using var client = ModeratorClient();
        var response = await SendAsync(client, verb, url);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden,
            "{0} {1} as Moderator must be forbidden (actual {2})", verb, url, (int)response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(SystemJobWrites))]
    public async Task FIXED_Find070SystemJobWrite_AdminRole_PassesAuthorization(string verb, string url)
    {
        using var client = AdminOnlyClient();
        var response = await SendAsync(client, verb, url);
        AssertAuthorizationPassed(response, $"{verb} {url} as Admin");
    }

    [Fact]
    public async Task CONTRAST_SystemJobs_Summary_ModeratorRole_PassesAuthorization()
    {
        using var client = ModeratorClient();
        var response = await client.GetAsync("/api/admin/system-jobs/summary");
        AssertAuthorizationPassed(response, "GET /api/admin/system-jobs/summary as Moderator");
    }

    // ============================================================
    // FIND-088 (fixed by S17) — role hierarchy. Only a SuperAdmin grants or
    // revokes Admin/SuperAdmin or touches a SuperAdmin account; nobody adds
    // roles to themselves. Denials are 403 ROLE_HIERARCHY + an audit row.
    // Request bodies mirror the SPA (frontend/src/lib/services/apiService.ts
    // updateUser/deleteUser/bulkDeleteUsers/resetUserPassword/
    // sendPasswordResetEmail/lockUser/unlockUser/reset2fa).
    // ============================================================

    [Fact]
    public async Task FIXED_UserRoles_UpdateUserRoles_AdminRole_CannotGrantSuperAdmin()
    {
        using var client = AdminOnlyClient();

        var response = await client.PostAsJsonAsync($"/api/user/{RoleTargetUserId}/roles", new[] { RoleNames.SuperAdmin });

        await AssertRoleHierarchyDeniedAsync(response, RoleTargetUserId);
        (await IsInRoleAsync(RoleTargetUserId, RoleNames.SuperAdmin)).Should().BeFalse();
    }

    [Theory]
    [InlineData(RoleNames.Admin)]
    [InlineData("superadmin")] // Identity normalises role names; lower case is the same grant
    [InlineData("\u017FuperAdmin")] // U+017F LONG S: Normalize().ToUpperInvariant() -> SUPERADMIN, not OrdinalIgnoreCase-equal
    public async Task FIXED_UserRoles_UpdateUserRoles_AdminRole_CannotGrantPrivilegedRole(string role)
    {
        var targetId = $"s17-grant-{Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(role)).ToLowerInvariant()}";
        await _factory.EnsureIdentityUserAsync(targetId);
        using var client = AdminOnlyClient();

        var response = await client.PostAsJsonAsync($"/api/user/{targetId}/roles", new[] { RoleNames.User, role });

        await AssertRoleHierarchyDeniedAsync(response, targetId);
        (await IsInRoleAsync(targetId, role)).Should().BeFalse();
        (await IsInRoleAsync(targetId, RoleNames.SuperAdmin)).Should().BeFalse();
    }

    [Fact]
    public async Task FIXED_UserRoles_UpdateUserRoles_AdminRole_CannotRaiseOwnRole()
    {
        const string selfId = "s17-self-admin";
        await SeedRoleAsync(selfId, RoleNames.Admin);
        using var client = _factory.CreateAuthenticatedClient(selfId, $"{selfId}@test.local", new[] { RoleNames.Admin });

        var response = await client.PostAsJsonAsync($"/api/user/{selfId}/roles", new[] { RoleNames.Admin, RoleNames.Pro });

        await AssertRoleHierarchyDeniedAsync(response, selfId);
        (await IsInRoleAsync(selfId, RoleNames.Pro)).Should().BeFalse();
    }

    [Fact]
    public async Task CONTRAST_UserRoles_UpdateUserRoles_AdminRole_GrantsNonPrivilegedRole()
    {
        const string targetId = "s17-grant-pro";
        await _factory.EnsureIdentityUserAsync(targetId);
        await EnsureRoleAsync(RoleNames.Pro);
        using var client = AdminOnlyClient();

        var response = await client.PostAsJsonAsync($"/api/user/{targetId}/roles", new[] { RoleNames.Pro });

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await response.Content.ReadAsStringAsync());
        (await IsInRoleAsync(targetId, RoleNames.Pro)).Should().BeTrue();
    }

    [Fact]
    public async Task CONTRAST_UserRoles_UpdateUserRoles_SuperAdminRole_GrantsSuperAdmin()
    {
        const string targetId = "s17-superadmin-grants";
        await _factory.EnsureIdentityUserAsync(targetId);
        using var client = SuperAdminClient();

        var response = await client.PostAsJsonAsync($"/api/user/{targetId}/roles", new[] { RoleNames.SuperAdmin });

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await response.Content.ReadAsStringAsync());
        (await IsInRoleAsync(targetId, RoleNames.SuperAdmin)).Should().BeTrue();
    }

    [Fact]
    public async Task FIXED_User_UpdateUser_AdminRole_CannotGrantSuperAdmin_AndWritesNothing()
    {
        const string targetId = "w1-authz-update-target";
        await _factory.EnsureIdentityUserAsync(targetId);
        var originalEmail = (await FindUserAsync(targetId))!.Email;
        using var client = AdminOnlyClient();

        var response = await client.PutAsJsonAsync($"/api/user/{targetId}",
            new { email = "s17-changed@test.local", roles = new[] { RoleNames.SuperAdmin } });

        await AssertRoleHierarchyDeniedAsync(response, targetId);
        (await IsInRoleAsync(targetId, RoleNames.SuperAdmin)).Should().BeFalse();
        (await FindUserAsync(targetId))!.Email.Should().Be(originalEmail, "a denied update must not apply its profile half");
    }

    [Fact]
    public async Task FIXED_User_UpdateUser_AdminRole_CannotGrantUnicodeSpelledSuperAdmin()
    {
        const string targetId = "s17-update-unicode-superadmin";
        await _factory.EnsureIdentityUserAsync(targetId);
        using var client = AdminOnlyClient();

        var response = await client.PutAsJsonAsync($"/api/user/{targetId}",
            new { roles = new[] { RoleNames.User, "\u017FuperAdmin" } });

        await AssertRoleHierarchyDeniedAsync(response, targetId);
        (await IsInRoleAsync(targetId, RoleNames.SuperAdmin)).Should().BeFalse();
    }

    [Fact]
    public async Task FIXED_User_UpdateUser_AdminRole_CannotChangeSuperAdminEmail()
    {
        const string targetId = "s17-email-superadmin";
        await SeedSuperAdminAsync(targetId);
        var originalEmail = (await FindUserAsync(targetId))!.Email;
        using var client = AdminOnlyClient();

        var response = await client.PutAsJsonAsync($"/api/user/{targetId}", new { email = "s17-takeover@test.local" });

        await AssertRoleHierarchyDeniedAsync(response, targetId);
        (await FindUserAsync(targetId))!.Email.Should().Be(originalEmail);
    }

    [Theory]
    [InlineData(RoleNames.Admin, "s17-created-admin@test.local")]
    [InlineData("\u017FuperAdmin", "s17-created-unicode-superadmin@test.local")] // U+017F LONG S -> SUPERADMIN
    public async Task FIXED_User_CreateUser_AdminRole_CannotCreateAPrivilegedAccount(string role, string email)
    {
        using var client = AdminOnlyClient();

        var response = await client.PostAsJsonAsync("/api/user", new
        {
            email,
            firstName = "S17",
            lastName = "Created",
            password = "S17-Created-Pass-99!",
            roles = new[] { role },
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, "body: {0}", await response.Content.ReadAsStringAsync());
        (await response.Content.ReadAsStringAsync()).Should().Contain(RoleHierarchyDecision.ErrorCode);
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        (await userManager.FindByEmailAsync(email)).Should().BeNull("a denied create must not create the account");
    }

    [Fact]
    public async Task FIXED_User_DeleteUser_AdminRole_CannotDeleteSuperAdmin()
    {
        const string targetId = "w1-authz-delete-superadmin";
        await SeedSuperAdminAsync(targetId);
        using var client = AdminOnlyClient();

        var response = await client.DeleteAsync($"/api/user/{targetId}");

        await AssertRoleHierarchyDeniedAsync(response, targetId);
        (await FindUserAsync(targetId)).Should().NotBeNull();
    }

    [Fact]
    public async Task FIXED_UserBulk_BulkDeleteUsers_AdminRole_SuperAdminSkippedByGuard()
    {
        const string superAdminId = "w1-authz-bulk-superadmin";
        const string plainId = "w1-authz-bulk-plain";
        await SeedSuperAdminAsync(superAdminId);
        await _factory.EnsureIdentityUserAsync(plainId);
        using var client = AdminOnlyClient();

        var response = await client.PostAsJsonAsync("/api/user/bulk/delete", new { userIds = new[] { superAdminId, plainId } });

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await response.Content.ReadAsStringAsync());
        (await response.Content.ReadAsStringAsync()).Should().Contain("Only a SuperAdmin may delete a SuperAdmin account");
        (await FindUserAsync(superAdminId)).Should().NotBeNull("the guard skips SuperAdmin targets for an Admin caller");
        (await FindUserAsync(plainId)).Should().BeNull("non-SuperAdmin members of the batch are deleted");
        (await DenialAuditCountAsync(superAdminId)).Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task FIXED_UserRoles_LockUser_AdminRole_CannotLockSuperAdmin()
    {
        const string targetId = "w1-authz-lock-superadmin";
        await SeedSuperAdminAsync(targetId);
        using var client = AdminOnlyClient();

        var response = await PostEmptyJsonAsync(client, $"/api/user/{targetId}/lock");

        await AssertRoleHierarchyDeniedAsync(response, targetId);
        var target = await FindUserAsync(targetId);
        target!.IsActive.Should().BeTrue();
        target.LockoutEnd.Should().BeNull();
    }

    [Fact]
    public async Task FIXED_UserRoles_UnlockUser_AdminRole_CannotUnlockSuperAdmin()
    {
        const string targetId = "w1-authz-unlock-superadmin";
        await SeedSuperAdminAsync(targetId);
        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var seeded = await userManager.FindByIdAsync(targetId);
            seeded!.IsActive = false;
            (await userManager.UpdateAsync(seeded)).Succeeded.Should().BeTrue();
            (await userManager.SetLockoutEndDateAsync(seeded, DateTimeOffset.MaxValue)).Succeeded.Should().BeTrue();
        }
        using var client = AdminOnlyClient();

        var response = await PostEmptyJsonAsync(client, $"/api/user/{targetId}/unlock");

        await AssertRoleHierarchyDeniedAsync(response, targetId);
        var target = await FindUserAsync(targetId);
        target!.IsActive.Should().BeFalse();
        target.LockoutEnd.Should().Be(DateTimeOffset.MaxValue);
    }

    [Fact]
    public async Task FIXED_UserRoles_ResetPassword_AdminRole_CannotSetSuperAdminPassword()
    {
        const string targetId = "w1-authz-resetpw-superadmin";
        const string newPassword = "W1-Authz-Reset-Pass-99!";
        await SeedSuperAdminAsync(targetId);
        using var client = AdminOnlyClient();

        var response = await client.PostAsJsonAsync($"/api/user/{targetId}/reset-password", new { newPassword });

        await AssertRoleHierarchyDeniedAsync(response, targetId);
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        (await userManager.CheckPasswordAsync((await userManager.FindByIdAsync(targetId))!, newPassword)).Should().BeFalse();
    }

    [Fact]
    public async Task FIXED_UserRoles_SendPasswordResetEmail_AdminRole_DeniedForSuperAdmin()
    {
        const string targetId = "w1-authz-sendreset-superadmin";
        await SeedSuperAdminAsync(targetId);
        using var client = AdminOnlyClient();

        var response = await PostEmptyJsonAsync(client, $"/api/user/{targetId}/send-password-reset");

        await AssertRoleHierarchyDeniedAsync(response, targetId);
    }

    [Theory]
    [InlineData("reset")]
    [InlineData("require")]
    [InlineData("remove-requirement")]
    public async Task FIXED_UserMfa_AdminRole_CannotChangeSuperAdminSecondFactor(string verb)
    {
        var targetId = $"s17-2fa-{verb}-superadmin";
        await SeedSuperAdminAsync(targetId);
        using var client = AdminOnlyClient();

        var response = await PostEmptyJsonAsync(client, $"/api/user/{targetId}/2fa/{verb}");

        await AssertRoleHierarchyDeniedAsync(response, targetId);
    }

    [Fact]
    public async Task CONTRAST_UserRoles_LockUser_AdminRole_LocksPlainUser()
    {
        const string targetId = "s17-lock-plain";
        await _factory.EnsureIdentityUserAsync(targetId);
        using (var scope = _factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            (await userManager.SetLockoutEnabledAsync((await userManager.FindByIdAsync(targetId))!, true)).Succeeded.Should().BeTrue();
        }
        using var client = AdminOnlyClient();

        var response = await PostEmptyJsonAsync(client, $"/api/user/{targetId}/lock");

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await response.Content.ReadAsStringAsync());
        (await FindUserAsync(targetId))!.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task CONTRAST_UserRoles_LockUser_SuperAdminRole_LocksSuperAdmin()
    {
        const string targetId = "s17-lock-superadmin-by-superadmin";
        await SeedSuperAdminAsync(targetId);
        using var client = SuperAdminClient();

        var response = await PostEmptyJsonAsync(client, $"/api/user/{targetId}/lock");

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await response.Content.ReadAsStringAsync());
        (await FindUserAsync(targetId))!.IsActive.Should().BeFalse();
    }

    // ============================================================
    // CONTRAST — must stay green forever
    // ============================================================

    [Fact]
    public async Task CONTRAST_ScraperManagement_DeleteScraper_Anonymous_Returns401()
    {
        using var client = AnonymousClientWithCsrf();
        var response = await client.DeleteAsync("/api/scrapers/999999");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized,
            "an anonymous caller must be challenged (actual {0})", (int)response.StatusCode);
    }

    [Fact]
    public async Task CONTRAST_FeatureFlags_List_UserRole_Returns403()
    {
        // FeatureFlagsController is class-gated [Authorize(Roles = RoleNames.AdminOrSuperAdmin)].
        using var client = UserClient();
        var response = await client.GetAsync("/api/admin/feature-flags");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden,
            "a User-role caller must be forbidden on a role-gated admin endpoint (actual {0})", (int)response.StatusCode);
    }

    // ============================================================
    // Helpers
    // ============================================================

    private HttpClient UserClient() =>
        _factory.CreateAuthenticatedClient(PlainUserId, $"{PlainUserId}@test.local", new[] { RoleNames.User });

    private HttpClient ModeratorClient() =>
        _factory.CreateAuthenticatedClient(ModeratorUserId, $"{ModeratorUserId}@test.local", new[] { RoleNames.Moderator });

    private HttpClient AdminOnlyClient() =>
        _factory.CreateAuthenticatedClient(AdminOnlyUserId, $"{AdminOnlyUserId}@test.local", new[] { RoleNames.Admin });

    private HttpClient SuperAdminClient() =>
        _factory.CreateAuthenticatedClient(SuperAdminActorUserId, $"{SuperAdminActorUserId}@test.local", new[] { RoleNames.SuperAdmin });

    private async Task EnsureRoleAsync(string role)
    {
        using var scope = _factory.Services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roleManager.RoleExistsAsync(role))
        {
            (await roleManager.CreateAsync(new IdentityRole(role))).Succeeded.Should().BeTrue();
        }
    }

    private async Task SeedRoleAsync(string userId, string role)
    {
        await _factory.EnsureIdentityUserAsync(userId);
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(userId);
        if (!await userManager.IsInRoleAsync(user!, role))
        {
            (await userManager.AddToRoleAsync(user!, role)).Succeeded.Should().BeTrue();
        }
    }

    private async Task<int> DenialAuditCountAsync(string targetId)
    {
        using var scope = _factory.Services.CreateScope();
        var identity = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        return await identity.AdminAuditLogs.CountAsync(a =>
            a.Action == RoleHierarchyGuard.AuditAction && !a.IsSuccessful && a.Details != null && a.Details.Contains(targetId));
    }

    /// <summary>403, the ROLE_HIERARCHY envelope, and an audit row naming the target.</summary>
    private async Task AssertRoleHierarchyDeniedAsync(HttpResponseMessage response, string targetId)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, "body: {0}", body);
        body.Should().Contain(RoleHierarchyDecision.ErrorCode);
        (await DenialAuditCountAsync(targetId)).Should().BeGreaterThan(0, "every role-hierarchy denial is audited");
    }

    private async Task SeedSuperAdminAsync(string userId)
    {
        await _factory.EnsureIdentityUserAsync(userId);
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(userId);
        user.Should().NotBeNull();
        // Identity enables lockout for users it creates (Lockout.AllowedForNewUsers);
        // EnsureIdentityUserAsync inserts the row directly, so mirror that here.
        (await userManager.SetLockoutEnabledAsync(user!, true)).Succeeded.Should().BeTrue();
        if (!await userManager.IsInRoleAsync(user!, RoleNames.SuperAdmin))
        {
            (await userManager.AddToRoleAsync(user!, RoleNames.SuperAdmin)).Succeeded.Should().BeTrue();
        }
    }

    private async Task<ApplicationUser?> FindUserAsync(string userId)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await userManager.FindByIdAsync(userId);
    }

    private async Task<bool> IsInRoleAsync(string userId, string role)
    {
        var user = await FindUserAsync(userId);
        if (user is null) return false;
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await userManager.IsInRoleAsync(user, role);
    }

    private HttpClient AnonymousClientWithCsrf()
    {
        // Attach a valid double-submit pair so the CSRF middleware cannot be the
        // thing that rejects the request — only authentication is under test.
        var client = _factory.CreateClient();
        var csrf = CsrfDoubleSubmit.GenerateToken();
        client.DefaultRequestHeaders.Add("Cookie", $"XSRF-TOKEN={csrf}");
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", csrf);
        return client;
    }

    /// <summary>
    /// Mirrors apiService.ts post(): the SPA always sends a JSON body with
    /// Content-Type application/json, even for body-less commands.
    /// RequestValidationMiddleware answers 415 to a POST without it.
    /// </summary>
    private static Task<HttpResponseMessage> PostEmptyJsonAsync(HttpClient client, string url) =>
        client.PostAsJsonAsync(url, new { });

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string verb, string url) => verb switch
    {
        "GET" => client.GetAsync(url),
        "DELETE" => client.DeleteAsync(url),
        "PUT" => client.PutAsJsonAsync(url, new { name = "w1-authz" }),
        "POST" => PostEmptyJsonAsync(client, url),
        _ => throw new ArgumentOutOfRangeException(nameof(verb), verb, null),
    };

    private static void AssertAuthorizationPassed(HttpResponseMessage response, string request)
    {
        var status = (int)response.StatusCode;
        response.StatusCode.Should()
            .NotBe(HttpStatusCode.Forbidden, "{0} currently passes authorization (actual status {1})", request, status)
            .And.NotBe(HttpStatusCode.Unauthorized, "{0} currently passes authentication (actual status {1})", request, status)
            // 415 comes from RequestValidationMiddleware, not the action: it would not prove the
            // authorization gate was evaluated and passed.
            .And.NotBe(HttpStatusCode.UnsupportedMediaType, "{0} must reach the action, not be rejected for content type (actual status {1})", request, status);
    }
}
