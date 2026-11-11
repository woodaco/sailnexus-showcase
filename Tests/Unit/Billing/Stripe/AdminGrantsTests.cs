using System.Security.Claims;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Controllers.Admin;
using SailNexus.Controllers.Users;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Managers.Concrete.Admin;
using SailNexus.Models;
using SailNexus.Models.Analytics;
using SailNexus.Models.Subscription;
using SailNexus.Monitoring;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Users;
using SailNexus.Tests.Unit.Enrichment;
using Xunit;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S12 (FIND-105, absorbs FIND-066): admin grants are explicit and audited.
/// <list type="bullet">
/// <item>A grant never mutates a <c>Source = stripe</c> row: a paying user is refused with
/// 409 <c>STRIPE_SUBSCRIPTION_ACTIVE</c> (the old endpoint rewrote the paid row's PlanId in place).</item>
/// <item>A grant row carries null Stripe ids (the old endpoint minted <c>admin_…</c> / <c>price_…</c> fakes).</item>
/// <item>Every grant, change, revocation and refusal lands in the admin audit log (the old endpoint
/// wrote only a log line) — asserted through the real <see cref="AdminAuditWriter"/>.</item>
/// <item>The user's complimentary plan refuses Stripe actions (409 <c>COMPLIMENTARY_PLAN</c>) and
/// reads <c>complimentary = true</c> on /api/subscription/status.</item>
/// </list>
/// Rows live in SQLite so the (filtered) unique index and nullability are real constraints.
/// </summary>
public sealed class AdminGrantsTests : IDisposable
{
    private const string AdminId = "admin-aspnet-id";
    private const string AdminEmail = "admin@sailnexus.test";

    private readonly List<SailboatNexusContext> _dbs = new();
    private readonly List<AdminAudit> _audits = new();

    public void Dispose()
    {
        foreach (var db in _dbs)
        {
            db.Database.GetDbConnection().Dispose();
            db.Dispose();
        }
    }

    // ------------------------------------------------------------------
    // A Stripe row is never rewritten: 409 STRIPE_SUBSCRIPTION_ACTIVE
    // ------------------------------------------------------------------

    [Fact]
    public async Task Grant_ForAPayingUser_Is409_AndLeavesTheStripeRowUntouched()
    {
        var db = NewDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var paid = StripeRow(user, "sub_real_105", "pro");
        db.UserSubscriptions.Add(paid);
        await db.SaveChangesAsync();

        var result = await Admin(db).UpdateUserPlan(user.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "enterprise" });

        var conflict = result.Should().BeOfType<ConflictObjectResult>().Subject;
        var body = conflict.Value.Should().BeOfType<ApiResponse<object>>().Subject;
        body.Error!.Code.Should().Be(AdminSubscriptionsController.StripeSubscriptionActiveCode);
        body.Message.Should().Contain("Stripe", "the refusal tells the admin where the subscription is managed");

        var rows = await db.UserSubscriptions.AsNoTracking().Where(r => r.UserId == user.Id).ToListAsync();
        rows.Should().ContainSingle("no complimentary row is added beside a paid subscription");
        rows[0].Should().Match<UserSubscription>(r =>
            r.Id == paid.Id && r.PlanId == "pro" && r.Source == SubscriptionSource.Stripe
            && r.StripeSubscriptionId == "sub_real_105" && r.Status == SubscriptionStatus.Active);

        _audits.Should().ContainSingle().Which.Should().Match<AdminAudit>(a =>
            a.Action == AdminSubscriptionsController.GrantAuditActions.Refused
            && !a.IsSuccessful
            && a.ErrorMessage == AdminSubscriptionsController.StripeSubscriptionActiveCode
            && a.EntityId == paid.Id
            && a.UserId == AdminId && a.UserEmail == AdminEmail);
    }

    [Fact]
    public async Task Revoke_ForAPayingUser_Is409_Too()
    {
        var db = NewDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        db.UserSubscriptions.Add(StripeRow(user, "sub_real_free", "basic"));
        await db.SaveChangesAsync();

        var result = await Admin(db).UpdateUserPlan(user.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "free" });

        result.Should().BeOfType<ConflictObjectResult>("ending a paid subscription happens at Stripe");
        (await db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.UserId == user.Id))
            .Should().Match<UserSubscription>(r => r.Status == SubscriptionStatus.Active && r.EndedAt == null);
    }

    // ------------------------------------------------------------------
    // Grant → null Stripe ids plus an audit row
    // ------------------------------------------------------------------

    [Fact]
    public async Task Grant_ForAFreeUser_CreatesAComplimentaryRowWithNullStripeIds_AndAuditsIt()
    {
        var db = NewDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);

        var result = await Admin(db).UpdateUserPlan(user.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "Pro" });

        result.Should().BeOfType<OkObjectResult>();
        var grant = await db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.UserId == user.Id);
        grant.Source.Should().Be(SubscriptionSource.AdminGrant);
        grant.PlanId.Should().Be("pro", "the plan id is normalized to the catalog key");
        grant.StripeSubscriptionId.Should().BeNull();
        grant.StripeCustomerId.Should().BeNull();
        grant.StripePriceId.Should().BeNull();
        grant.AmountCents.Should().Be(0);
        (await db.UserSubscriptions.Where(r => r.UserId == user.Id).ActiveSubscriptions().AnyAsync())
            .Should().BeTrue("the grant entitles the user");

        var audit = _audits.Should().ContainSingle().Subject;
        audit.Action.Should().Be(AdminSubscriptionsController.GrantAuditActions.Granted);
        audit.EntityType.Should().Be("UserSubscription");
        audit.EntityId.Should().Be(grant.Id);
        audit.IsSuccessful.Should().BeTrue();
        audit.UserId.Should().Be(AdminId);
        audit.UserEmail.Should().Be(AdminEmail);
        audit.Details.Should().Contain(user.Email!).And.Contain("pro");
        audit.OldValues.Should().BeNull();
        using var newValues = JsonDocument.Parse(audit.NewValues!);
        newValues.RootElement.GetProperty("PlanId").GetString().Should().Be("pro");
        newValues.RootElement.GetProperty("Source").GetString().Should().Be(SubscriptionSource.AdminGrant);
    }

    [Fact]
    public async Task Grants_ForTwoUsers_CoexistUnderTheUniqueStripeSubscriptionIdIndex()
    {
        var db = NewDb();
        var first = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var second = await StripeSimulatorSmokeTests.SeedUserAsync(db);

        (await Admin(db).UpdateUserPlan(first.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "pro" })).Should().BeOfType<OkObjectResult>();
        (await Admin(db).UpdateUserPlan(second.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "basic" })).Should().BeOfType<OkObjectResult>();

        (await db.UserSubscriptions.CountAsync(r => r.StripeSubscriptionId == null)).Should().Be(2);
    }

    [Fact]
    public void StripeSubscriptionIdIndex_OnSqlServer_IsUniqueOnlyOverNonNullIds()
    {
        using var db = new SailboatNexusContext(new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseSqlServer("Server=none").Options);
        var entity = db.Model.FindEntityType(typeof(UserSubscription))!;

        foreach (var name in new[] { nameof(UserSubscription.StripeSubscriptionId), nameof(UserSubscription.StripeCustomerId), nameof(UserSubscription.StripePriceId) })
        {
            entity.FindProperty(name)!.IsNullable.Should().BeTrue($"{name} is null on an admin grant");
        }

        var index = entity.GetIndexes().Single(i => i.GetDatabaseName() == "IX_UserSubscriptions_StripeSubscriptionId");
        index.IsUnique.Should().BeTrue();
        index.GetFilter().Should().Be("[StripeSubscriptionId] IS NOT NULL",
            "SQL Server treats NULLs as equal in a unique index; unfiltered, a second grant would violate it");
    }

    // ------------------------------------------------------------------
    // Change and end a grant
    // ------------------------------------------------------------------

    [Fact]
    public async Task Grant_OnAnExistingGrant_ChangesItInPlace_AndAuditsOldAndNew()
    {
        var db = NewDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        await Admin(db).UpdateUserPlan(user.AspNetUserId, new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "basic" });
        _audits.Clear();

        var result = await Admin(db).UpdateUserPlan(user.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "enterprise" });

        result.Should().BeOfType<OkObjectResult>();
        var grant = await db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.UserId == user.Id);
        grant.PlanId.Should().Be("enterprise");
        grant.Source.Should().Be(SubscriptionSource.AdminGrant);
        var audit = _audits.Should().ContainSingle().Subject;
        audit.Action.Should().Be(AdminSubscriptionsController.GrantAuditActions.Changed);
        audit.EntityId.Should().Be(grant.Id);
        JsonDocument.Parse(audit.OldValues!).RootElement.GetProperty("PlanId").GetString().Should().Be("basic");
        JsonDocument.Parse(audit.NewValues!).RootElement.GetProperty("PlanId").GetString().Should().Be("enterprise");
    }

    [Fact]
    public async Task Free_EndsTheGrant_AndAuditsTheRevocation()
    {
        var db = NewDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        await Admin(db).UpdateUserPlan(user.AspNetUserId, new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "pro" });
        _audits.Clear();

        var result = await Admin(db).UpdateUserPlan(user.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "free" });

        result.Should().BeOfType<OkObjectResult>();
        var grant = await db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.UserId == user.Id);
        grant.Status.Should().Be(SubscriptionStatus.Canceled);
        grant.EndedAt.Should().NotBeNull();
        grant.PlanId.Should().Be("pro", "an ended grant keeps what it granted, as history");
        (await db.UserSubscriptions.Where(r => r.UserId == user.Id).LiveSubscriptions().AnyAsync()).Should().BeFalse();
        _audits.Should().ContainSingle().Which.Should().Match<AdminAudit>(a =>
            a.Action == AdminSubscriptionsController.GrantAuditActions.Revoked && a.EntityId == grant.Id && a.IsSuccessful);
    }

    [Fact]
    public async Task Free_WithNoGrant_ChangesNothing_AndWritesNoAudit()
    {
        var db = NewDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);

        var result = await Admin(db).UpdateUserPlan(user.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "free" });

        result.Should().BeOfType<OkObjectResult>();
        (await db.UserSubscriptions.AnyAsync()).Should().BeFalse("free is not a row");
        _audits.Should().BeEmpty();
    }

    [Theory]
    [InlineData("platinum")]
    [InlineData("")]
    public async Task UnknownPlan_Is400_AndWritesNothing(string planId)
    {
        var db = NewDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);

        var result = await Admin(db).UpdateUserPlan(user.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = planId });

        result.Should().BeOfType<BadRequestObjectResult>();
        (await db.UserSubscriptions.AnyAsync()).Should().BeFalse();
        _audits.Should().BeEmpty();
    }

    // ------------------------------------------------------------------
    // The user's side: complimentary view, Stripe actions refused
    // ------------------------------------------------------------------

    [Fact]
    public async Task ComplimentaryUser_StatusReadsComplimentary_AndStripeActionsAre409()
    {
        var sim = new StripeSimulator();
        var db = NewDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        await Admin(db).UpdateUserPlan(user.AspNetUserId, new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "pro" });
        var (lifecycle, billing, checkout) = Services(sim, db);
        var controller = UserController(sim, db, user, lifecycle, billing, checkout);

        var status = (await controller.GetSubscriptionStatus()).Result.Should().BeOfType<OkObjectResult>().Subject
            .Value.Should().BeOfType<ApiResponse<UserSubscriptionDto>>().Subject.Data!;
        status.Plan.Should().Be("pro");
        status.Complimentary.Should().BeTrue();

        var cancel = await controller.CancelSubscription(new CancelSubscriptionRequestDto { CancelImmediately = false });
        var cancelConflict = cancel.Result.Should().BeOfType<ConflictObjectResult>().Subject;
        cancelConflict.Value.Should().BeOfType<ApiResponse<CancellationResultDto>>()
            .Which.Error!.Code.Should().Be(ComplimentaryPlanException.ErrorCode);

        var update = await controller.UpdateSubscription(new UpdateSubscriptionRequestDto { NewPlanId = "basic" });
        update.Result.Should().BeOfType<ConflictObjectResult>().Which.Value.Should()
            .BeOfType<ApiResponse<SubscriptionResultDto>>().Which.Error!.Code.Should().Be(ComplimentaryPlanException.ErrorCode);

        sim.Handler.Requests.Should().NotContain(r => r.Path.StartsWith("/v1/subscriptions"),
            "a complimentary plan has nothing at Stripe to read, change or cancel");
        (await db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.UserId == user.Id))
            .Should().Match<UserSubscription>(r => r.PlanId == "pro" && !r.CancelAtPeriodEnd && r.Status == SubscriptionStatus.Active);
    }

    [Fact]
    public async Task PayingUser_StatusIsNotComplimentary()
    {
        var sim = new StripeSimulator();
        var db = NewDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        db.UserSubscriptions.Add(StripeRow(user, "sub_paying_status", "pro"));
        await db.SaveChangesAsync();
        var (lifecycle, billing, checkout) = Services(sim, db);

        var status = (await UserController(sim, db, user, lifecycle, billing, checkout).GetSubscriptionStatus())
            .Result.Should().BeOfType<OkObjectResult>().Subject
            .Value.Should().BeOfType<ApiResponse<UserSubscriptionDto>>().Subject.Data!;

        status.Plan.Should().Be("pro");
        status.Complimentary.Should().BeFalse();
    }

    // ------------------------------------------------------------------

    private SailboatNexusContext NewDb()
    {
        var db = EnrichmentTestFactory.NewSqliteDb();
        _dbs.Add(db);
        return db;
    }

    /// <summary>The real audit writer over a repository that records what it is asked to store.</summary>
    private IAdminAuditWriter AuditWriter()
    {
        var repo = new Mock<IAdminRepository>();
        repo.Setup(r => r.CreateAuditLogAsync(It.IsAny<AdminAudit>(), It.IsAny<CancellationToken>()))
            .Callback<AdminAudit, CancellationToken>((a, _) => _audits.Add(a))
            .ReturnsAsync((AdminAudit a, CancellationToken _) => a);
        return new AdminAuditWriter(repo.Object, NullLogger<AdminAuditWriter>.Instance);
    }

    private AdminSubscriptionsController Admin(SailboatNexusContext db) => new(
        db, new Mock<ISubscriptionPlanService>().Object, AuditWriter(), NullLogger<AdminSubscriptionsController>.Instance)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, AdminId),
                    new Claim(ClaimTypes.Email, AdminEmail),
                    new Claim(ClaimTypes.Role, "Admin"),
                }, "test")),
            },
        },
    };

    private static (SubscriptionLifecycleService Lifecycle, BillingAndUsageService Billing, SubscriptionCheckoutService Checkout)
        Services(StripeSimulator sim, SailboatNexusContext db)
    {
        var (context, checkout) = StripeSimulatorSmokeTests.CreateStack(sim, db);
        var lifecycle = new SubscriptionLifecycleService(
            NullLogger<SubscriptionLifecycleService>.Instance,
            new Mock<IStructuredLoggingService>().Object,
            db,
            new Mock<ICacheService>().Object,
            new Mock<IMetricsService>().Object,
            context);
        var billing = new BillingAndUsageService(
            NullLogger<BillingAndUsageService>.Instance,
            new Mock<IStructuredLoggingService>().Object,
            db,
            new Mock<IMetricsService>().Object,
            context,
            lifecycle,
            new Mock<ISubscriptionUsageTracker>().Object);
        return (lifecycle, billing, checkout);
    }

    private static SubscriptionController UserController(
        StripeSimulator sim, SailboatNexusContext db, User user,
        SubscriptionLifecycleService lifecycle, BillingAndUsageService billing, SubscriptionCheckoutService checkout)
    {
        var users = new Mock<IUserService>();
        users.Setup(u => u.GetUserIdAsync(user.AspNetUserId, It.IsAny<CancellationToken>())).ReturnsAsync(user.Id);
        var plans = new Mock<ISubscriptionPlanService>();
        plans.Setup(p => p.GetPlanFeatures(It.IsAny<string>())).Returns(new List<string>());
        return new SubscriptionController(
            null!,
            plans.Object,
            lifecycle,
            checkout,
            billing,
            new Mock<IStripeWebhookHandler>().Object,
            users.Object,
            db,
            NullLogger<SubscriptionController>.Instance,
            sim.Settings)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        new[] { new Claim(ClaimTypes.NameIdentifier, user.AspNetUserId) }, "test")),
                },
            },
        };
    }

    private static UserSubscription StripeRow(User user, string stripeSubscriptionId, string planId) => new()
    {
        AspNetUserId = user.AspNetUserId,
        UserId = user.Id,
        PlanId = planId,
        Status = SubscriptionStatus.Active,
        CurrentPeriodStart = DateTime.UtcNow.AddDays(-3),
        CurrentPeriodEnd = DateTime.UtcNow.AddDays(27),
        StripeSubscriptionId = stripeSubscriptionId,
        StripeCustomerId = "cus_" + stripeSubscriptionId,
        StripePriceId = "price_" + planId,
        AmountCents = 2900,
        Source = SubscriptionSource.Stripe,
        CreatedAt = DateTime.UtcNow.AddDays(-3),
    };
}
