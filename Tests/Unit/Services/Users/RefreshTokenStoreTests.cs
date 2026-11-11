using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Data;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Users;

/// <summary>
/// Hermetic coverage of <see cref="RefreshTokenStore"/> — the session-security core
/// (OAuth 2.0 refresh-token rotation with reuse detection).
///
/// WHY SQLITE AND NOT <see cref="TestBase"/>: <see cref="RefreshTokenStore.RotateAsync"/>
/// opens a real transaction (<c>BeginTransactionAsync</c>) and the two revoke-all methods
/// use <c>ExecuteUpdateAsync</c>. Neither is supported by the EF InMemory provider, which
/// is exactly why the four <c>Tests/Integration/Auth/AuthHardeningTests</c> refresh-token
/// methods error out before they assert anything. A Sqlite <c>DataSource=:memory:</c>
/// connection held open for the lifetime of the test supports both, stays in-process, and
/// needs no docker. Those existing tests are deliberately left untouched.
///
/// Every assertion here is exact (status enum value, exact revoke-reason string, exact
/// affected-row counts, exact token shape) so a swapped branch order, a dropped family
/// revoke, or a raw-token-instead-of-hash write fails loudly.
/// </summary>
[Trait("Category", "Unit")]
public sealed class RefreshTokenStoreTests : IDisposable
{
    private const string ReuseReason = "reuse_detected_family_revoked";

    private readonly SqliteConnection _connection;
    private readonly IdentityContext _context;
    private readonly RefreshTokenStore _store;

    public RefreshTokenStoreTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<IdentityContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new IdentityContext(options);
        _context.Database.EnsureCreated();

        _store = new RefreshTokenStore(_context, NullLogger<RefreshTokenStore>.Instance);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // ---------------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------------

    /// <summary>Reference SHA-256 hex implementation, independent of the production one.</summary>
    private static string Sha256Hex(string raw)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        var sb = new StringBuilder(64);
        foreach (var b in hash) sb.Append(b.ToString("x2"));
        return sb.ToString();
    }

    /// <summary>
    /// ExecuteUpdateAsync bypasses the change tracker, so re-reads must come from a
    /// cleared tracker or they return stale in-memory instances.
    /// </summary>
    private async Task<List<RefreshTokenRecord>> ReloadAllAsync()
    {
        _context.ChangeTracker.Clear();
        return await _context.RefreshTokenRecords.OrderBy(r => r.Id).ToListAsync();
    }

    // ---------------------------------------------------------------------
    // IssueAsync
    // ---------------------------------------------------------------------

    [Fact]
    public async Task IssueAsync_PersistsSha256HexOfRawToken_AndNeverTheRawToken()
    {
        var issued = await _store.IssueAsync("u1", TimeSpan.FromDays(7));

        var rows = await ReloadAllAsync();
        var row = Assert.Single(rows);

        Assert.Equal(Sha256Hex(issued.RawToken), row.TokenHash);
        Assert.Equal(64, row.TokenHash.Length);
        Assert.Matches("^[0-9a-f]{64}$", row.TokenHash);
        Assert.NotEqual(issued.RawToken, row.TokenHash);

        // No row anywhere holds the raw value.
        Assert.DoesNotContain(rows, r => r.TokenHash == issued.RawToken);

        Assert.Equal("u1", row.AspNetUserId);
        Assert.Equal(issued.FamilyId, row.FamilyId);
        Assert.Null(row.ConsumedAt);
        Assert.Null(row.RevokedAt);
        Assert.Null(row.RevokedReason);
        Assert.Null(row.ReplacedById);
        Assert.Null(row.CreatedIpAddress);
    }

    [Fact]
    public async Task IssueAsync_ReturnedExpiresAt_MatchesPersistedExpiresAt_AndIsTtlAheadOfIssuedAt()
    {
        var issued = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var row = (await ReloadAllAsync()).Single();

        Assert.Equal(issued.ExpiresAt, row.ExpiresAt);
        // IssuedAt and ExpiresAt are both stamped from UtcNow inside the same call,
        // so the gap is the ttl to within a scheduling tolerance.
        var delta = (row.ExpiresAt - row.IssuedAt) - TimeSpan.FromDays(7);
        Assert.True(delta.Duration() < TimeSpan.FromSeconds(5), $"ExpiresAt - IssuedAt drifted by {delta}.");
    }

    [Fact]
    public async Task IssueAsync_HonoursExplicitFamilyIdAndIpAddress()
    {
        var family = Guid.NewGuid();
        var issued = await _store.IssueAsync("u1", TimeSpan.FromMinutes(5), family, "203.0.113.7");

        Assert.Equal(family, issued.FamilyId);
        var row = (await ReloadAllAsync()).Single();
        Assert.Equal(family, row.FamilyId);
        Assert.Equal("203.0.113.7", row.CreatedIpAddress);
    }

    [Fact]
    public async Task IssueAsync_WithoutFamilyId_MintsADistinctNonEmptyFamilyPerCall()
    {
        var a = await _store.IssueAsync("u1", TimeSpan.FromMinutes(5));
        var b = await _store.IssueAsync("u1", TimeSpan.FromMinutes(5));

        Assert.NotEqual(Guid.Empty, a.FamilyId);
        Assert.NotEqual(Guid.Empty, b.FamilyId);
        Assert.NotEqual(a.FamilyId, b.FamilyId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-86400)]
    public async Task IssueAsync_NonPositiveTtl_ThrowsArgumentOutOfRangeOnTtl(int seconds)
    {
        var ex = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => _store.IssueAsync("u1", TimeSpan.FromSeconds(seconds)));

        Assert.Equal("ttl", ex.ParamName);
        Assert.Empty(await ReloadAllAsync());
    }

    [Fact]
    public async Task IssueAsync_NullUserId_ThrowsArgumentNullExceptionOnAspNetUserId()
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(
            () => _store.IssueAsync(null!, TimeSpan.FromDays(1)));

        Assert.Equal("aspNetUserId", ex.ParamName);
        Assert.Empty(await ReloadAllAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public async Task IssueAsync_BlankUserId_ThrowsArgumentExceptionOnAspNetUserId(string userId)
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(
            () => _store.IssueAsync(userId, TimeSpan.FromDays(1)));

        Assert.Equal("aspNetUserId", ex.ParamName);
        Assert.Empty(await ReloadAllAsync());
    }

    // ---------------------------------------------------------------------
    // GenerateRawToken — property test over the observable output
    // ---------------------------------------------------------------------

    [Fact]
    public async Task IssueAsync_RawToken_IsAlways43CharBase64Url_AndUnique_Over1000Draws()
    {
        const int draws = 1000;
        var shape = new Regex("^[A-Za-z0-9_-]{43}$", RegexOptions.Compiled);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < draws; i++)
        {
            var issued = await _store.IssueAsync("u1", TimeSpan.FromDays(1));
            var raw = issued.RawToken;

            Assert.Equal(43, raw.Length);
            Assert.Matches(shape, raw);
            Assert.DoesNotContain('+', raw);
            Assert.DoesNotContain('/', raw);
            Assert.DoesNotContain('=', raw);
            Assert.True(seen.Add(raw), $"CSPRNG collision at draw {i}: '{raw}' repeated.");
        }

        Assert.Equal(draws, seen.Count);
        // Every draw is also a distinct stored hash.
        Assert.Equal(draws, (await ReloadAllAsync()).Select(r => r.TokenHash).Distinct().Count());
    }

    // ---------------------------------------------------------------------
    // RotateAsync — happy path
    // ---------------------------------------------------------------------

    [Fact]
    public async Task RotateAsync_HappyPath_ConsumesOldLinksReplacement_AndKeepsTheFamily()
    {
        var first = await _store.IssueAsync("u1", TimeSpan.FromDays(7), ipAddress: "10.0.0.1");
        var firstId = (await ReloadAllAsync()).Single().Id;

        var result = await _store.RotateAsync(first.RawToken, TimeSpan.FromDays(7), "10.0.0.2");

        Assert.Equal(RefreshRotationStatus.Rotated, result.Status);
        Assert.Equal("u1", result.AspNetUserId);
        Assert.NotNull(result.NewToken);
        Assert.Equal(first.FamilyId, result.NewToken!.FamilyId);
        Assert.NotEqual(first.RawToken, result.NewToken.RawToken);

        var rows = await ReloadAllAsync();
        Assert.Equal(2, rows.Count);
        Assert.Equal(2, rows.Count(r => r.FamilyId == first.FamilyId));

        var oldRow = rows.Single(r => r.Id == firstId);
        var newRow = rows.Single(r => r.Id != firstId);

        Assert.NotNull(oldRow.ConsumedAt);
        Assert.Equal(newRow.Id, oldRow.ReplacedById);
        Assert.Null(oldRow.RevokedAt);

        Assert.Equal(Sha256Hex(result.NewToken.RawToken), newRow.TokenHash);
        Assert.Equal("u1", newRow.AspNetUserId);
        Assert.Equal("10.0.0.2", newRow.CreatedIpAddress);
        Assert.Null(newRow.ConsumedAt);
        Assert.Null(newRow.RevokedAt);
        Assert.Null(newRow.ReplacedById);
    }

    [Fact]
    public async Task RotateAsync_ThreeGenerationChain_KeepsOneFamily_AndOnlyTheTailIsActive()
    {
        var g1 = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var r2 = await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));
        var r3 = await _store.RotateAsync(r2.NewToken!.RawToken, TimeSpan.FromDays(7));

        Assert.Equal(RefreshRotationStatus.Rotated, r3.Status);

        var rows = await ReloadAllAsync();
        Assert.Equal(3, rows.Count);
        Assert.Single(rows.Select(r => r.FamilyId).Distinct());
        Assert.Equal(g1.FamilyId, rows[0].FamilyId);

        Assert.Equal(2, rows.Count(r => r.ConsumedAt != null));
        Assert.Equal(new[] { rows[1].Id, rows[2].Id }, rows.Where(r => r.ConsumedAt != null).Select(r => r.ReplacedById!.Value).ToArray());
        Assert.Null(rows[2].ConsumedAt);
        Assert.True(rows[2].IsActive);
    }

    [Fact]
    public async Task RotateAsync_HappyPath_NewTokenExpiryComesFromTheNewTtl_NotTheOldRow()
    {
        var first = await _store.IssueAsync("u1", TimeSpan.FromDays(30));
        var before = DateTime.UtcNow;

        var result = await _store.RotateAsync(first.RawToken, TimeSpan.FromMinutes(10));

        Assert.Equal(RefreshRotationStatus.Rotated, result.Status);
        var expiry = result.NewToken!.ExpiresAt;
        Assert.InRange(expiry, before.AddMinutes(10).AddSeconds(-5), DateTime.UtcNow.AddMinutes(10).AddSeconds(5));
        Assert.True(expiry < first.ExpiresAt, "New token must use the ttl passed to RotateAsync, not the original expiry.");
    }

    // ---------------------------------------------------------------------
    // RotateAsync — reuse detection
    // ---------------------------------------------------------------------

    [Fact]
    public async Task RotateAsync_ReplayOfConsumedToken_RevokesEveryUnrevokedRowInTheFamily_WithExactReason()
    {
        var g1 = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var r2 = await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));
        await _store.RotateAsync(r2.NewToken!.RawToken, TimeSpan.FromDays(7));

        // A second family for a different user must be untouched.
        var other = await _store.IssueAsync("u2", TimeSpan.FromDays(7));

        var replay = await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));

        Assert.Equal(RefreshRotationStatus.ReuseDetected, replay.Status);
        Assert.Null(replay.NewToken);
        Assert.Equal("u1", replay.AspNetUserId);

        var rows = await ReloadAllAsync();
        Assert.Equal(4, rows.Count); // no replacement was minted

        var family = rows.Where(r => r.FamilyId == g1.FamilyId).ToList();
        Assert.Equal(3, family.Count);
        Assert.All(family, r =>
        {
            Assert.NotNull(r.RevokedAt);
            Assert.Equal(ReuseReason, r.RevokedReason);
        });

        var untouched = rows.Single(r => r.FamilyId == other.FamilyId);
        Assert.Null(untouched.RevokedAt);
        Assert.Null(untouched.RevokedReason);
    }

    [Fact]
    public async Task RotateAsync_ReuseDetection_LeavesAnAlreadyRevokedRowsOriginalReasonIntact()
    {
        var g1 = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var r2 = await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));

        // Revoke the tail explicitly first; the reuse sweep filters on RevokedAt == null,
        // so this row keeps "logout" rather than being overwritten.
        await _store.RevokeAsync(r2.NewToken!.RawToken, "logout");

        var replay = await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));
        Assert.Equal(RefreshRotationStatus.ReuseDetected, replay.Status);

        var rows = await ReloadAllAsync();
        Assert.Equal(ReuseReason, rows[0].RevokedReason);
        Assert.Equal("logout", rows[1].RevokedReason);
    }

    [Fact]
    public async Task RotateAsync_ReuseIsIdempotent_ASecondReplayReportsReuseAndAddsNoRows()
    {
        var g1 = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));

        var first = await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));
        var second = await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));

        Assert.Equal(RefreshRotationStatus.ReuseDetected, first.Status);
        Assert.Equal(RefreshRotationStatus.ReuseDetected, second.Status);
        Assert.Equal(2, (await ReloadAllAsync()).Count);
    }

    /// <summary>
    /// NOTE — branch-ordering lock, not an incidental assertion. <c>RotateAsync</c> checks
    /// <c>ConsumedAt</c> BEFORE <c>ExpiresAt</c>, so a replayed token that has also expired
    /// still triggers full family revocation. Reordering those two checks would silently
    /// downgrade an attacker replay to a benign "Expired" and skip the family nuke; this
    /// test makes such a reorder a deliberate, visible change.
    /// </summary>
    [Fact]
    public async Task RotateAsync_TokenBothConsumedAndExpired_ReportsReuseDetected_NotExpired()
    {
        var g1 = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));

        var oldRow = (await ReloadAllAsync())[0];
        Assert.NotNull(oldRow.ConsumedAt);
        oldRow.ExpiresAt = DateTime.UtcNow.AddSeconds(-1);
        await _context.SaveChangesAsync();

        var replay = await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));

        Assert.Equal(RefreshRotationStatus.ReuseDetected, replay.Status);
        Assert.Equal("u1", replay.AspNetUserId);
        Assert.All(await ReloadAllAsync(), r => Assert.Equal(ReuseReason, r.RevokedReason));
    }

    /// <summary>
    /// NOTE — branch-ordering lock. A consumed row that was ALSO explicitly revoked still
    /// reports ReuseDetected, because ConsumedAt is checked before RevokedAt.
    /// </summary>
    [Fact]
    public async Task RotateAsync_TokenBothConsumedAndRevoked_ReportsReuseDetected_NotRevoked()
    {
        var g1 = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));

        var oldRow = (await ReloadAllAsync())[0];
        oldRow.RevokedAt = DateTime.UtcNow;
        oldRow.RevokedReason = "logout";
        await _context.SaveChangesAsync();

        var replay = await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));

        Assert.Equal(RefreshRotationStatus.ReuseDetected, replay.Status);
        Assert.Null(replay.NewToken);
    }

    // ---------------------------------------------------------------------
    // RotateAsync — rejection paths
    // ---------------------------------------------------------------------

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public async Task RotateAsync_BlankToken_ReturnsUnknownWithoutTouchingTheDatabase(string presented)
    {
        await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var before = await ReloadAllAsync();

        var result = await _store.RotateAsync(presented, TimeSpan.FromDays(7));

        Assert.Equal(RefreshRotationStatus.Unknown, result.Status);
        Assert.Null(result.NewToken);
        Assert.Null(result.AspNetUserId);

        var after = await ReloadAllAsync();
        Assert.Equal(before.Count, after.Count);
        Assert.All(after, r => Assert.Null(r.ConsumedAt));
        Assert.All(after, r => Assert.Null(r.RevokedAt));
    }

    [Fact]
    public async Task RotateAsync_NullToken_ReturnsUnknownWithoutThrowing()
    {
        await _store.IssueAsync("u1", TimeSpan.FromDays(7));

        var result = await _store.RotateAsync(null!, TimeSpan.FromDays(7));

        Assert.Equal(RefreshRotationStatus.Unknown, result.Status);
        Assert.Null(result.NewToken);
        Assert.Null(result.AspNetUserId);
        Assert.Single(await ReloadAllAsync());
    }

    [Fact]
    public async Task RotateAsync_WellFormedButUnknownToken_ReturnsUnknownWithNullUserId()
    {
        await _store.IssueAsync("u1", TimeSpan.FromDays(7));

        var result = await _store.RotateAsync("Zm9vYmFyYmF6cXV1eGZvb2JhcmJhenF1dXhmb28", TimeSpan.FromDays(7));

        Assert.Equal(RefreshRotationStatus.Unknown, result.Status);
        Assert.Null(result.NewToken);
        Assert.Null(result.AspNetUserId);
        Assert.Single(await ReloadAllAsync());
    }

    [Fact]
    public async Task RotateAsync_RevokedButNotConsumedToken_ReturnsRevokedWithOwner_AndMintsNothing()
    {
        var issued = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        await _store.RevokeAsync(issued.RawToken, "logout");

        var result = await _store.RotateAsync(issued.RawToken, TimeSpan.FromDays(7));

        Assert.Equal(RefreshRotationStatus.Revoked, result.Status);
        Assert.Null(result.NewToken);
        Assert.Equal("u1", result.AspNetUserId);

        var row = Assert.Single(await ReloadAllAsync());
        Assert.Null(row.ConsumedAt);
        Assert.Equal("logout", row.RevokedReason);
    }

    [Fact]
    public async Task RotateAsync_ExpiredToken_ReturnsExpiredWithOwner_AndMintsNothing()
    {
        var issued = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var row = (await ReloadAllAsync()).Single();
        row.ExpiresAt = DateTime.UtcNow.AddSeconds(-1);
        await _context.SaveChangesAsync();

        var result = await _store.RotateAsync(issued.RawToken, TimeSpan.FromDays(7));

        Assert.Equal(RefreshRotationStatus.Expired, result.Status);
        Assert.Null(result.NewToken);
        Assert.Equal("u1", result.AspNetUserId);

        var after = Assert.Single(await ReloadAllAsync());
        Assert.Null(after.ConsumedAt);
        Assert.Null(after.RevokedAt);
    }

    /// <summary>
    /// Pins BOTH sides of the expiry predicate to <c>UtcNow</c> with no slack in either
    /// direction: one millisecond past is already Expired, and two seconds in the future
    /// still rotates. Any grace window (<c>ExpiresAt &lt;= UtcNow.AddSeconds(-n)</c>) fails
    /// the first half; any early-expiry window (<c>… UtcNow.AddSeconds(+n)</c>) fails the
    /// second. Exact equality with <c>UtcNow</c> is not reachable from a test — the clock
    /// has always advanced by the time the predicate runs — so the millisecond either side
    /// is the tightest observable boundary, and the previous far-past value (one minute)
    /// was loose enough to survive a grace-window mutation.
    /// </summary>
    [Fact]
    public async Task RotateAsync_ExpiryBoundaryIsExclusive_ExpiresAtEqualToNowIsExpired()
    {
        var issued = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var row = (await ReloadAllAsync()).Single();
        row.ExpiresAt = DateTime.UtcNow.AddMilliseconds(-1);
        await _context.SaveChangesAsync();

        Assert.Equal(RefreshRotationStatus.Expired,
            (await _store.RotateAsync(issued.RawToken, TimeSpan.FromDays(7))).Status);

        // ...and nothing that has not yet reached UtcNow is treated as expired.
        var stillValid = await _store.IssueAsync("u2", TimeSpan.FromDays(7));
        var freshRow = (await ReloadAllAsync()).Single(r => r.AspNetUserId == "u2");
        freshRow.ExpiresAt = DateTime.UtcNow.AddSeconds(2);
        await _context.SaveChangesAsync();

        Assert.Equal(RefreshRotationStatus.Rotated,
            (await _store.RotateAsync(stillValid.RawToken, TimeSpan.FromDays(7))).Status);
    }

    [Fact]
    public async Task RotateAsync_LooksUpByHashNotRawValue_AStoredHashPresentedAsATokenIsUnknown()
    {
        var issued = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var storedHash = (await ReloadAllAsync()).Single().TokenHash;

        var result = await _store.RotateAsync(storedHash, TimeSpan.FromDays(7));

        Assert.Equal(RefreshRotationStatus.Unknown, result.Status);
        // ...while the genuine raw token still rotates.
        Assert.Equal(RefreshRotationStatus.Rotated,
            (await _store.RotateAsync(issued.RawToken, TimeSpan.FromDays(7))).Status);
    }

    // ---------------------------------------------------------------------
    // RevokeAsync
    // ---------------------------------------------------------------------

    [Fact]
    public async Task RevokeAsync_SetsRevokedAtAndReason_AndIsIdempotentOnTheFirstReason()
    {
        var issued = await _store.IssueAsync("u1", TimeSpan.FromDays(7));

        await _store.RevokeAsync(issued.RawToken, "logout");
        var afterFirst = (await ReloadAllAsync()).Single();
        Assert.NotNull(afterFirst.RevokedAt);
        Assert.Equal("logout", afterFirst.RevokedReason);
        var firstRevokedAt = afterFirst.RevokedAt;

        await _store.RevokeAsync(issued.RawToken, "admin_reset");

        var afterSecond = (await ReloadAllAsync()).Single();
        Assert.Equal(firstRevokedAt, afterSecond.RevokedAt);
        Assert.Equal("logout", afterSecond.RevokedReason);
    }

    /// <summary>
    /// Blank and unknown are pinned in ONE method on purpose. A blank token short-circuits
    /// on the guard clause while an unknown token falls through to a hash lookup that misses,
    /// and the two are observationally identical from outside: nothing is revoked either way.
    /// Split across two methods the blank rows could not be killed by any single mutation
    /// (the guard's only observable effect is the one the miss already produces), so the
    /// well-formed-but-unknown row lives here too and makes the whole method bite — dropping
    /// the <c>TokenHash == hash</c> predicate revokes an unrelated row and fails it.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Zm9vYmFyYmF6cXV1eGZvb2JhcmJhenF1dXhmb28")] // well-formed, never issued
    public async Task RevokeAsync_UnknownToken_IsANoOpAndDoesNotThrow(string presented)
    {
        await _store.IssueAsync("u1", TimeSpan.FromDays(7));

        await _store.RevokeAsync(presented, "logout");

        var row = (await ReloadAllAsync()).Single();
        Assert.Null(row.RevokedAt);
        Assert.Null(row.RevokedReason);
    }

    [Fact]
    public async Task RevokeAsync_ConsumedButUnrevokedToken_StillGetsRevoked()
    {
        var g1 = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));

        await _store.RevokeAsync(g1.RawToken, "admin_reset");

        var oldRow = (await ReloadAllAsync())[0];
        Assert.NotNull(oldRow.ConsumedAt);
        Assert.NotNull(oldRow.RevokedAt);
        Assert.Equal("admin_reset", oldRow.RevokedReason);
    }

    // ---------------------------------------------------------------------
    // RevokeAllForUserAsync vs RevokeFamilyAsync — the deliberate disagreement
    // ---------------------------------------------------------------------

    /// <summary>
    /// NOTE — the two revoke-many methods use DIFFERENT filters on purpose:
    /// <c>RevokeAllForUserAsync</c> adds <c>ConsumedAt == null</c> (a consumed row is
    /// already spent, so "log me out everywhere" skips it), while
    /// <c>RevokeFamilyAsync</c> revokes every unrevoked row including consumed ones
    /// (the whole chain is compromised). Both counts and both reasons are pinned so
    /// aligning the filters becomes a visible change.
    /// </summary>
    [Fact]
    public async Task RevokeAllForUser_SkipsConsumedRows_WhileRevokeFamily_RevokesThem()
    {
        var g1 = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var r2 = await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7)); // g1 now consumed, tail active
        var family = r2.NewToken!.FamilyId;

        var affectedByUser = await _store.RevokeAllForUserAsync("u1", "logout_all");

        Assert.Equal(1, affectedByUser); // only the un-consumed tail
        var afterUserRevoke = await ReloadAllAsync();
        Assert.Null(afterUserRevoke[0].RevokedAt);          // consumed row untouched
        Assert.Null(afterUserRevoke[0].RevokedReason);
        Assert.NotNull(afterUserRevoke[1].RevokedAt);
        Assert.Equal("logout_all", afterUserRevoke[1].RevokedReason);

        var affectedByFamily = await _store.RevokeFamilyAsync(family, "admin");

        Assert.Equal(1, affectedByFamily); // the consumed row the user-sweep skipped
        var afterFamilyRevoke = await ReloadAllAsync();
        Assert.NotNull(afterFamilyRevoke[0].RevokedAt);
        Assert.Equal("admin", afterFamilyRevoke[0].RevokedReason);
        Assert.Equal("logout_all", afterFamilyRevoke[1].RevokedReason); // not overwritten
    }

    [Fact]
    public async Task RevokeAllForUserAsync_OnlyTouchesTheNamedUser_AndReturnsTheExactRowCount()
    {
        await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var other = await _store.IssueAsync("u2", TimeSpan.FromDays(7));

        var affected = await _store.RevokeAllForUserAsync("u1", "logout_all");

        Assert.Equal(3, affected);
        var rows = await ReloadAllAsync();
        Assert.Equal(3, rows.Count(r => r.AspNetUserId == "u1" && r.RevokedReason == "logout_all"));
        Assert.Null(rows.Single(r => r.FamilyId == other.FamilyId).RevokedAt);
    }

    [Fact]
    public async Task RevokeAllForUserAsync_IsIdempotent_SecondSweepAffectsZeroRows()
    {
        await _store.IssueAsync("u1", TimeSpan.FromDays(7));

        Assert.Equal(1, await _store.RevokeAllForUserAsync("u1", "logout_all"));
        Assert.Equal(0, await _store.RevokeAllForUserAsync("u1", "admin_reset"));
        Assert.Equal("logout_all", (await ReloadAllAsync()).Single().RevokedReason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RevokeAllForUserAsync_BlankUserId_ReturnsZeroAndChangesNothing(string userId)
    {
        await _store.IssueAsync("u1", TimeSpan.FromDays(7));

        Assert.Equal(0, await _store.RevokeAllForUserAsync(userId, "logout_all"));
        Assert.Null((await ReloadAllAsync()).Single().RevokedAt);
    }

    [Fact]
    public async Task RevokeAllForUserAsync_UnknownUser_ReturnsZero()
    {
        await _store.IssueAsync("u1", TimeSpan.FromDays(7));

        Assert.Equal(0, await _store.RevokeAllForUserAsync("nobody", "logout_all"));
        Assert.Null((await ReloadAllAsync()).Single().RevokedAt);
    }

    [Fact]
    public async Task RevokeAllForUserAsync_UserIdMatchIsExact_NotAPrefix()
    {
        await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        await _store.IssueAsync("u10", TimeSpan.FromDays(7));

        Assert.Equal(1, await _store.RevokeAllForUserAsync("u1", "logout_all"));
        Assert.Null((await ReloadAllAsync()).Single(r => r.AspNetUserId == "u10").RevokedAt);
    }

    [Fact]
    public async Task RevokeFamilyAsync_RevokesEveryUnrevokedRowInOneFamilyOnly()
    {
        var g1 = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var r2 = await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));
        await _store.RotateAsync(r2.NewToken!.RawToken, TimeSpan.FromDays(7));
        var otherFamily = await _store.IssueAsync("u1", TimeSpan.FromDays(7));

        var affected = await _store.RevokeFamilyAsync(g1.FamilyId, "session_kill");

        Assert.Equal(3, affected);
        var rows = await ReloadAllAsync();
        Assert.All(rows.Where(r => r.FamilyId == g1.FamilyId), r =>
        {
            Assert.NotNull(r.RevokedAt);
            Assert.Equal("session_kill", r.RevokedReason);
        });
        Assert.Null(rows.Single(r => r.FamilyId == otherFamily.FamilyId).RevokedAt);
    }

    [Fact]
    public async Task RevokeFamilyAsync_IsIdempotent_AndUnknownFamilyReturnsZero()
    {
        var issued = await _store.IssueAsync("u1", TimeSpan.FromDays(7));

        Assert.Equal(1, await _store.RevokeFamilyAsync(issued.FamilyId, "session_kill"));
        Assert.Equal(0, await _store.RevokeFamilyAsync(issued.FamilyId, "again"));
        Assert.Equal(0, await _store.RevokeFamilyAsync(Guid.NewGuid(), "session_kill"));
        Assert.Equal("session_kill", (await ReloadAllAsync()).Single().RevokedReason);
    }

    [Fact]
    public async Task RevokeFamilyAsync_DoesNotSkipExpiredRows()
    {
        var issued = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var row = (await ReloadAllAsync()).Single();
        row.ExpiresAt = DateTime.UtcNow.AddDays(-1);
        await _context.SaveChangesAsync();

        Assert.Equal(1, await _store.RevokeFamilyAsync(issued.FamilyId, "session_kill"));
    }

    // ---------------------------------------------------------------------
    // End-to-end invariant: a revoked family cannot mint anything further
    // ---------------------------------------------------------------------

    [Fact]
    public async Task AfterReuseDetection_NeitherTheStolenNorTheLegitimateTokenCanRotateAgain()
    {
        var g1 = await _store.IssueAsync("u1", TimeSpan.FromDays(7));
        var r2 = await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7));
        var legitimateTail = r2.NewToken!.RawToken;

        // Attacker replays the already-consumed g1.
        Assert.Equal(RefreshRotationStatus.ReuseDetected,
            (await _store.RotateAsync(g1.RawToken, TimeSpan.FromDays(7))).Status);

        // The victim's still-active token is now dead too.
        var victim = await _store.RotateAsync(legitimateTail, TimeSpan.FromDays(7));
        Assert.Equal(RefreshRotationStatus.Revoked, victim.Status);
        Assert.Null(victim.NewToken);
        Assert.Equal("u1", victim.AspNetUserId);

        Assert.Equal(2, (await ReloadAllAsync()).Count);
    }
}
