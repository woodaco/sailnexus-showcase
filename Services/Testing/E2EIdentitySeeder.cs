using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models;
using SailNexus.Models.Auth;
using SailNexus.Testing.Contracts;
using static SailNexus.Services.Testing.E2ETestFixtureConstants;

namespace SailNexus.Services.Testing;

/// <summary>
/// First seeder in the pipeline (Order=100). Creates the canonical
/// E2E roles and the six fixture users (Standard, Admin, Pro, Basic,
/// Disabled, Unverified) with deterministic IDs and a shared
/// well-known password. Drops both into the carry-bag so downstream
/// seeders can attribute boats / alerts / favorites without re-querying.
/// </summary>
public sealed class E2EIdentitySeeder : IE2EPartialSeeder
{
    public int Order => 100;

    /// <summary>
    /// Every scenario that seeds the e2e user accounts. Seeders whose rows hang
    /// off those users (subscriptions, activity) share this set so a scenario
    /// never ends up with users but no plan tier — that gap left the Deals
    /// scenario's standard user on the Free tier and the deals page gated.
    /// </summary>
    public static readonly IReadOnlySet<E2ESeedScenario> UserScenarios = new HashSet<E2ESeedScenario>
    {
        E2ESeedScenario.Default,
        E2ESeedScenario.BasicUsersOnly,
        E2ESeedScenario.SearchTesting,
        E2ESeedScenario.AdminAnalytics,
        E2ESeedScenario.Subscription,
        E2ESeedScenario.EnrichmentModeration,
        E2ESeedScenario.PageHealth,
        E2ESeedScenario.BoatAudit,
        E2ESeedScenario.ScraperManagement,
        E2ESeedScenario.Deals,
        E2ESeedScenario.Journey,
        E2ESeedScenario.AtlasContent,
        // The limit-test scenario swaps the standard user's plan; it still
        // needs the users every later seeder keys off (the user-id map).
        E2ESeedScenario.UserFavoritesLimitTest,
        // Empty intentionally absent — that scenario seeds nothing.
    };

    public IReadOnlySet<E2ESeedScenario> Scenarios => UserScenarios;

    private readonly ILogger<E2EIdentitySeeder> _logger;

    public E2EIdentitySeeder(ILogger<E2EIdentitySeeder> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Carry-bag key the identity seeder writes after saving — maps
    /// each seeded user's <c>AspNetUserId</c> string to its
    /// auto-generated <c>User.Id</c> int. Downstream seeders
    /// (favorites, alerts, views) read this to build foreign-key
    /// references without requerying the DB.
    /// </summary>
    public const string CarryUserIdMap = "E2E:UserIdMap";

    public async Task SeedAsync(E2ESeedContext ctx, SnapshotBuilder snapshot, CancellationToken ct)
    {
        // ── Roles ────────────────────────────────────────────────────
        // These role names MUST match SailNexus.Constants.RoleNames and
        // what the production code expects. Listed in dependency-free
        // order; CreateAsync is idempotent against the role manager.
        foreach (var role in new[] { "SuperAdmin", "Admin", "Moderator", "User", "Pro" })
        {
            if (!await ctx.RoleManager.RoleExistsAsync(role))
            {
                var result = await ctx.RoleManager.CreateAsync(new IdentityRole(role));
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Failed to create role {role}: {string.Join(", ", result.Errors.Select(e => e.Description))}");
                }
            }
        }

        // ── Users ────────────────────────────────────────────────────
        // PageHealth wants only the admin user (it tests pages with
        // empty content); every other scenario gets the full set.
        // Tuple shape: (id, email, displayName, roles, isActive, emailConfirmed, plan).
        // `plan` is the SUBSCRIPTION-tier label that lands in the
        // snapshot DTO. It is NOT the same as the Identity role —
        // a Pro user has Identity roles {"User","Pro"} (granting them
        // both base access and the Pro-only feature toggle) while
        // their Plan is "Pro". Use the explicit field; do NOT
        // re-derive Plan from `roles[0]`.
        var users = ctx.Scenario == E2ESeedScenario.PageHealth
            ? new[] { (AdminUserId, AdminUserEmail, "Admin", new[] { "Admin", "SuperAdmin" }, true, true, "Admin") }
            : new[]
            {
                (StandardUserId,   StandardUserEmail,   "User",       new[] { "User" },                true,  true,  "Standard"),
                (AdminUserId,      AdminUserEmail,      "Admin",      new[] { "Admin", "SuperAdmin" }, true,  true,  "Admin"),
                (ProUserId,        ProUserEmail,        "Pro",        new[] { "User", "Pro" },         true,  true,  "Pro"),
                (BasicUserId,      BasicUserEmail,      "Basic",      new[] { "User" },                true,  true,  "Basic"),
                (DisabledUserId,   DisabledUserEmail,   "Disabled",   new[] { "User" },                false, true,  "Standard"),
                (UnverifiedUserId, UnverifiedUserEmail, "Unverified", new[] { "User" },                true,  false, "Standard"),
            };

        foreach (var (id, email, displayName, roles, isActive, emailConfirmed, plan) in users)
        {
            // Guard against double-seed if reset-all somehow leaks an
            // existing row through (shouldn't happen — reset-all drops
            // the schema — but defense-in-depth).
            if (await ctx.UserManager.FindByIdAsync(id) is not null)
            {
                _logger.LogWarning("E2E user {UserId} already exists; skipping creation", id);
                continue;
            }

            var appUser = new ApplicationUser
            {
                Id = id,
                UserName = email,
                Email = email,
                EmailConfirmed = emailConfirmed,
                IsActive = isActive,
            };

            var createResult = await ctx.UserManager.CreateAsync(appUser, DefaultPassword);
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to create E2E user {email}: " +
                    string.Join(", ", createResult.Errors.Select(e => e.Description)));
            }

            foreach (var role in roles)
            {
                var roleResult = await ctx.UserManager.AddToRoleAsync(appUser, role);
                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Failed to attach role {role} to {email}: " +
                        string.Join(", ", roleResult.Errors.Select(er => er.Description)));
                }
            }

            // The "primary role" we surface in the snapshot DTO is the
            // most-specific Identity role on the user, picked by
            // priority (SuperAdmin > Admin > Pro > Moderator > User).
            // This is what step files care about when they filter by
            // role; the raw IdentityRole rows in the database stay
            // untouched.
            var primaryRole = PrimaryRoleByPriority(roles);
            snapshot.Users.Add(new E2ESeededUser(
                Id: id,
                Email: email,
                DisplayName: $"E2E {displayName}",
                Role: primaryRole,
                Plan: plan,
                IsActive: isActive,
                EmailVerified: emailConfirmed));

            // ── Application-side User row ────────────────────────────
            // SailboatNexusContext.Users is a separate table referenced
            // by every other seeded entity via AspNetUserId. Create
            // alongside the Identity row so downstream seeders
            // (favorites, alerts, scraper-runs ownership) can foreign-
            // key against it without an extra round-trip.
            //
            // Plan-driven preference profiles match the legacy
            // SeedUsersAsync defaults from the fixture, just constructed
            // directly here instead of via TestDataBuilder.
            var profile = ResolveProfile(plan);
            var appSideUser = new User
            {
                AspNetUserId = id,
                Email = email,
                DisplayName = $"E2E {displayName}",
                FirstName = "E2E",
                LastName = displayName,
                IsActive = isActive,
                MinPrice = profile.MinPrice,
                MaxPrice = profile.MaxPrice,
                MinLength = profile.MinLength,
                MaxLength = profile.MaxLength,
                PreferredMakes = profile.PreferredMakes,
                PreferredLocations = profile.PreferredLocations,
                EmailAlerts = profile.EmailAlerts,
                SMSAlerts = profile.SMSAlerts,
                PushNotifications = profile.PushNotifications,
                AlertFrequency = profile.AlertFrequency,
                OnlyBluewaterCapable = profile.OnlyBluewaterCapable,
                MinBluewaterRating = profile.MinBluewaterRating,
                CreatedDate = ctx.Builder.UtcNow,
            };
            // Defense-in-depth idempotency: if a row with this AspNetUserId
            // already exists (e.g. partial truncate, parallel reset race),
            // update in place instead of insert. Without this, the unique
            // index AK_Users_AspNetUserId throws a duplicate-key on the
            // SaveChangesAsync below.
            var existingAppUser = await ctx.Db.Users
                .FirstOrDefaultAsync(u => u.AspNetUserId == id, ct);
            if (existingAppUser is null)
            {
                ctx.Db.Users.Add(appSideUser);
            }
            else
            {
                existingAppUser.Email = appSideUser.Email;
                existingAppUser.DisplayName = appSideUser.DisplayName;
                existingAppUser.FirstName = appSideUser.FirstName;
                existingAppUser.LastName = appSideUser.LastName;
                existingAppUser.IsActive = appSideUser.IsActive;
                existingAppUser.MinPrice = appSideUser.MinPrice;
                existingAppUser.MaxPrice = appSideUser.MaxPrice;
                existingAppUser.MinLength = appSideUser.MinLength;
                existingAppUser.MaxLength = appSideUser.MaxLength;
                existingAppUser.PreferredMakes = appSideUser.PreferredMakes;
                existingAppUser.PreferredLocations = appSideUser.PreferredLocations;
                existingAppUser.EmailAlerts = appSideUser.EmailAlerts;
                existingAppUser.SMSAlerts = appSideUser.SMSAlerts;
                existingAppUser.PushNotifications = appSideUser.PushNotifications;
                existingAppUser.AlertFrequency = appSideUser.AlertFrequency;
                existingAppUser.OnlyBluewaterCapable = appSideUser.OnlyBluewaterCapable;
                existingAppUser.MinBluewaterRating = appSideUser.MinBluewaterRating;
            }
        }

        // Persist application-side User rows now so their auto-
        // generated int IDs are available to downstream seeders. The
        // orchestrator already calls SaveChangesAsync after our return,
        // but doing it here lets us read the IDs back into the carry-
        // bag as a single AspNetUserId→int map.
        //
        // Client-wins concurrency: api requests (e.g. AlertSubscriptionsController
        // → UserService.GetOrCreateUserAsync) can touch User rows while we're
        // mid-seed. The seed state is authoritative, so on conflict we refresh
        // OriginalValues from the DB and re-save with our values.
        await SaveChangesClientWinsAsync(ctx.Db, ct);

        var userIdMap = await ctx.Db.Users
            .Where(u => u.AspNetUserId.StartsWith("e2e-"))
            .ToDictionaryAsync(u => u.AspNetUserId, u => u.Id, ct);
        ctx.Carry[CarryUserIdMap] = userIdMap;
        ctx.Carry["IdentityUsersSeeded"] = true;
    }

    /// <summary>
    /// Saves with client-wins concurrency: if EF reports a row was
    /// modified between Read and SaveChanges (typical when API requests
    /// touch User rows mid-seed), refresh OriginalValues from the DB and
    /// re-issue the save with our intended state. Caps at a few attempts
    /// so we don't spin if the DB is in a genuinely bad state.
    /// </summary>
    private static async Task SaveChangesClientWinsAsync(SailboatNexusContext db, CancellationToken ct)
    {
        const int maxAttempts = 8;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await db.SaveChangesAsync(ct);
                return;
            }
            catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException ex) when (attempt < maxAttempts)
            {
                foreach (var entry in ex.Entries)
                {
                    var dbValues = await entry.GetDatabaseValuesAsync(ct);
                    if (dbValues == null)
                    {
                        // Row was deleted — accept that and detach so the next save inserts fresh.
                        entry.State = Microsoft.EntityFrameworkCore.EntityState.Detached;
                        continue;
                    }
                    entry.OriginalValues.SetValues(dbValues);
                }
            }
            catch (Microsoft.EntityFrameworkCore.DbUpdateException ex) when (attempt < maxAttempts && IsUniqueConstraintViolation(ex))
            {
                // Unique-constraint collision: an API request inserted a
                // row with the same alternate-key (e.g. AspNetUserId on
                // Users) between our existence check and SaveChanges.
                // GetDatabaseValuesAsync returns null for an Added entry
                // because the PK Id hasn't been assigned yet — the
                // collision is on the AK, not the PK. Resolve by looking
                // up the existing row via its AK, copying our intended
                // mutations onto the existing tracked entity, and
                // detaching our duplicate Added entry.
                foreach (var entry in db.ChangeTracker.Entries().ToList())
                {
                    if (entry.State != Microsoft.EntityFrameworkCore.EntityState.Added) continue;
                    if (entry.Entity is not Models.User addedUser) continue;
                    var existing = await db.Users
                        .FirstOrDefaultAsync(u => u.AspNetUserId == addedUser.AspNetUserId, ct);
                    if (existing == null) continue;
                    existing.Email = addedUser.Email;
                    existing.DisplayName = addedUser.DisplayName;
                    existing.FirstName = addedUser.FirstName;
                    existing.LastName = addedUser.LastName;
                    existing.IsActive = addedUser.IsActive;
                    existing.MinPrice = addedUser.MinPrice;
                    existing.MaxPrice = addedUser.MaxPrice;
                    existing.MinLength = addedUser.MinLength;
                    existing.MaxLength = addedUser.MaxLength;
                    existing.PreferredMakes = addedUser.PreferredMakes;
                    existing.PreferredLocations = addedUser.PreferredLocations;
                    existing.EmailAlerts = addedUser.EmailAlerts;
                    existing.SMSAlerts = addedUser.SMSAlerts;
                    existing.PushNotifications = addedUser.PushNotifications;
                    existing.AlertFrequency = addedUser.AlertFrequency;
                    existing.OnlyBluewaterCapable = addedUser.OnlyBluewaterCapable;
                    existing.MinBluewaterRating = addedUser.MinBluewaterRating;
                    entry.State = Microsoft.EntityFrameworkCore.EntityState.Detached;
                    db.Entry(existing).State = Microsoft.EntityFrameworkCore.EntityState.Modified;
                }
                await Task.Delay(200 * attempt, ct);
            }
        }
    }

    private static bool IsUniqueConstraintViolation(Microsoft.EntityFrameworkCore.DbUpdateException ex)
    {
        // SQL Server unique-constraint or unique-index violation is
        // exception number 2627 or 2601.
        var inner = ex.InnerException;
        while (inner != null)
        {
            var typeName = inner.GetType().FullName ?? string.Empty;
            if (typeName.Contains("SqlException", StringComparison.OrdinalIgnoreCase))
            {
                var msg = inner.Message;
                if (msg.Contains("UNIQUE KEY", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("duplicate key", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("unique constraint", StringComparison.OrdinalIgnoreCase)
                    || msg.Contains("unique index", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            inner = inner.InnerException;
        }
        return false;
    }

    private record UserProfile(
        decimal MinPrice,
        decimal MaxPrice,
        decimal MinLength,
        decimal MaxLength,
        string? PreferredMakes,
        string? PreferredLocations,
        bool EmailAlerts,
        bool SMSAlerts,
        bool PushNotifications,
        int AlertFrequency,
        bool OnlyBluewaterCapable,
        decimal MinBluewaterRating);

    /// <summary>
    /// Pick the most-specific Identity role for snapshot reporting.
    /// Higher-priority roles win even if they appear later in the
    /// user's role array (a user with [User, Pro] reports as Pro).
    /// </summary>
    private static string PrimaryRoleByPriority(IReadOnlyList<string> roles)
    {
        // Order matters — most-specific first. "User" is the catch-all.
        foreach (var candidate in new[] { "SuperAdmin", "Admin", "Moderator", "Pro" })
        {
            if (roles.Contains(candidate)) return candidate;
        }
        return roles.Count > 0 ? roles[0] : "User";
    }

    private static UserProfile ResolveProfile(string plan) => plan switch
    {
        "Pro" => new UserProfile(
            MinPrice: 100_000m, MaxPrice: 500_000m,
            MinLength: 40m, MaxLength: 60m,
            PreferredMakes: null, PreferredLocations: null,
            EmailAlerts: true, SMSAlerts: true, PushNotifications: true,
            AlertFrequency: 1,
            OnlyBluewaterCapable: true, MinBluewaterRating: 3.5m),

        "Admin" => new UserProfile(
            MinPrice: 0m, MaxPrice: 1_000_000m,
            MinLength: 0m, MaxLength: 100m,
            PreferredMakes: null, PreferredLocations: null,
            EmailAlerts: true, SMSAlerts: false, PushNotifications: true,
            AlertFrequency: 24,
            OnlyBluewaterCapable: false, MinBluewaterRating: 0m),

        "Basic" => new UserProfile(
            MinPrice: 0m, MaxPrice: 100_000m,
            MinLength: 25m, MaxLength: 35m,
            PreferredMakes: null, PreferredLocations: null,
            EmailAlerts: true, SMSAlerts: false, PushNotifications: true,
            AlertFrequency: 24,
            OnlyBluewaterCapable: false, MinBluewaterRating: 0m),

        // Standard (default) / unrecognized plans fall through here.
        _ => new UserProfile(
            MinPrice: 50_000m, MaxPrice: 300_000m,
            MinLength: 30m, MaxLength: 50m,
            PreferredMakes: """["Catalina","Beneteau","Hunter"]""",
            PreferredLocations: """["San Diego, CA","Annapolis, MD"]""",
            EmailAlerts: true, SMSAlerts: false, PushNotifications: true,
            AlertFrequency: 24,
            OnlyBluewaterCapable: false, MinBluewaterRating: 0m),
    };
}
