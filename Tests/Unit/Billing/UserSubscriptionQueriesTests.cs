using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Subscription;
using Xunit;

namespace SailNexus.Tests.Unit.Billing;

/// <summary>
/// S02 (FIND-095): the shared subscription predicates translate on the production
/// SQL Server provider, and the in-memory <see cref="UserSubscription.IsActive"/>
/// gives exactly the same answer as the translated query.
/// </summary>
public sealed class UserSubscriptionQueriesTests
{
    private static readonly string[] AllStatuses =
    {
        SubscriptionStatus.Active, SubscriptionStatus.Trialing, SubscriptionStatus.PastDue,
        SubscriptionStatus.Canceled, SubscriptionStatus.Incomplete, SubscriptionStatus.IncompleteExpired,
        SubscriptionStatus.Unpaid,
    };

    [Fact]
    public void ActiveSubscriptions_TranslatesOnSqlServer_OverPersistedColumns()
    {
        using var db = SqlServerModelOnly();

        var sql = db.UserSubscriptions.Where(s => s.UserId == 7).ActiveSubscriptions().ToQueryString();

        sql.Should().Contain("[Status] IN (N'active', N'trialing')").And.Contain("[CurrentPeriodEnd] >");
    }

    [Fact]
    public void LiveSubscriptions_TranslatesOnSqlServer_OverPersistedColumns()
    {
        using var db = SqlServerModelOnly();

        var sql = db.UserSubscriptions
            .Where(s => s.UserId == 7 && s.Source == SubscriptionSource.Stripe)
            .LiveSubscriptions()
            .ToQueryString();

        sql.Should().Contain("N'past_due'").And.Contain("N'unpaid'").And.Contain("[EndedAt] IS NULL");
        sql.Should().NotContain("N'canceled'");
    }

    [Fact]
    public void StripeCustomerRows_TranslatesOnSqlServer_StripeOnlyNewestFirst()
    {
        using var db = SqlServerModelOnly();

        var sql = db.UserSubscriptions.Where(s => s.UserId == 7).StripeCustomerRows().ToQueryString();

        sql.Should().Contain("[Source] = N'stripe'").And.Contain("[StripeCustomerId]")
            .And.Contain("ORDER BY [u].[CreatedAt] DESC, [u].[Id] DESC");
    }

    [Fact]
    public async Task StripeCustomerRows_SkipAdminGrantsAndBlankCustomers_NewestFirst()
    {
        await using var db = InMemory();
        var grant = Row(1, SubscriptionStatus.Active, DateTime.UtcNow.AddDays(9), null);
        grant.Source = SubscriptionSource.AdminGrant;
        grant.StripeCustomerId = "admin_u";
        grant.CreatedAt = DateTime.UtcNow;
        var blank = Row(2, SubscriptionStatus.Active, DateTime.UtcNow.AddDays(9), null);
        blank.StripeCustomerId = "";
        blank.CreatedAt = DateTime.UtcNow;
        var older = Row(3, SubscriptionStatus.Canceled, DateTime.UtcNow.AddDays(-9), DateTime.UtcNow.AddDays(-9));
        older.StripeCustomerId = "cus_old";
        older.CreatedAt = DateTime.UtcNow.AddDays(-30);
        var newer = Row(4, SubscriptionStatus.Active, DateTime.UtcNow.AddDays(9), null);
        newer.StripeCustomerId = "cus_new";
        newer.CreatedAt = DateTime.UtcNow.AddDays(-1);
        db.UserSubscriptions.AddRange(grant, blank, older, newer);
        await db.SaveChangesAsync();

        var ids = await db.UserSubscriptions.StripeCustomerRows().Select(s => s.StripeCustomerId).ToListAsync();

        ids.Should().Equal("cus_new", "cus_old");
    }

    [Fact]
    public void TheComputedIsActive_StillCannotBeQueried_SoReadersMustUseTheExtension()
    {
        // Guards the reason the extension exists: if someone "fixes" this by mapping IsActive,
        // this test tells them the shared predicate is the contract instead.
        using var db = SqlServerModelOnly();

        var act = () => db.UserSubscriptions.Where(s => s.IsActive).ToQueryString();

        act.Should().Throw<InvalidOperationException>().WithMessage("*IsActive*could not be translated*");
    }

    [Fact]
    public async Task IsActive_AndActiveSubscriptions_AgreeForEveryStatusAndPeriodEdge()
    {
        await using var db = InMemory();
        var now = DateTime.UtcNow;
        var id = 0;
        foreach (var status in AllStatuses)
        {
            foreach (var offset in new[] { TimeSpan.FromDays(-1), TimeSpan.FromMinutes(5), TimeSpan.FromDays(30) })
            {
                db.UserSubscriptions.Add(Row(++id, status, now + offset, endedAt: null));
            }
        }
        await db.SaveChangesAsync();

        var queried = await db.UserSubscriptions.ActiveSubscriptions().Select(s => s.Id).ToListAsync();
        var computed = (await db.UserSubscriptions.ToListAsync()).Where(s => s.IsActive).Select(s => s.Id);

        queried.Should().BeEquivalentTo(computed);
        queried.Should().HaveCount(4, "active and trialing, each with two future period ends");
    }

    [Fact]
    public async Task IsLive_AndLiveSubscriptions_Agree_AndEndedRowsAreNeverLive()
    {
        await using var db = InMemory();
        var id = 0;
        foreach (var status in AllStatuses)
        {
            db.UserSubscriptions.Add(Row(++id, status, DateTime.UtcNow.AddDays(10), endedAt: null));
            db.UserSubscriptions.Add(Row(++id, status, DateTime.UtcNow.AddDays(10), endedAt: DateTime.UtcNow));
        }
        await db.SaveChangesAsync();

        var queried = await db.UserSubscriptions.LiveSubscriptions().Select(s => s.Id).ToListAsync();
        var computed = (await db.UserSubscriptions.ToListAsync())
            .Where(s => UserSubscriptionQueries.IsLive(s.Status, s.EndedAt)).Select(s => s.Id);

        queried.Should().BeEquivalentTo(computed);
        var statuses = await db.UserSubscriptions.Where(s => queried.Contains(s.Id)).Select(s => s.Status).ToListAsync();
        statuses.Should().BeEquivalentTo(UserSubscriptionQueries.LiveStatuses);
    }

    private static SailboatNexusContext SqlServerModelOnly() =>
        new(new DbContextOptionsBuilder<SailboatNexusContext>().UseSqlServer("Server=none").Options);

    private static SailboatNexusContext InMemory() =>
        new(new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"S02Queries_{Guid.NewGuid():N}").Options);

    private static UserSubscription Row(int id, string status, DateTime periodEnd, DateTime? endedAt) => new()
    {
        Id = id,
        AspNetUserId = "u",
        UserId = 1,
        StripeSubscriptionId = $"sub_{id}",
        StripeCustomerId = "cus",
        StripePriceId = "price",
        PlanId = "pro",
        Status = status,
        CurrentPeriodStart = periodEnd.AddMonths(-1),
        CurrentPeriodEnd = periodEnd,
        EndedAt = endedAt,
    };
}
