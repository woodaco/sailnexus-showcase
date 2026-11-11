using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data.Mappings.Auth;
using SailNexus.Models.Analytics;
using SailNexus.Models.Auth;
using SailNexus.Models.Security;

namespace SailNexus.Data;

/// <summary>
/// Separate database context for Identity management
/// This provides better security isolation for authentication data
/// </summary>
public class IdentityContext : IdentityDbContext<ApplicationUser, IdentityRole, string>
{
    public IdentityContext(DbContextOptions<IdentityContext> options) : base(options)
    {
    }

    /// <summary>
    /// Admin audit log for tracking admin actions
    /// </summary>
    public DbSet<AdminAudit> AdminAuditLogs { get; set; }

    /// <summary>
    /// System configuration settings managed through admin panel
    /// </summary>
    public DbSet<SystemConfiguration> SystemConfigurations { get; set; }

    /// <summary>
    /// MFA setup configuration for users
    /// </summary>
    public DbSet<MfaSetup> MfaSetups { get; set; }

    /// <summary>
    /// Devices the user has marked as "remembered" during MFA so a
    /// trust cookie can skip the MFA challenge on subsequent logins.
    /// </summary>
    public DbSet<TrustedDevice> TrustedDevices { get; set; }

    /// <summary>
    /// W2-2: hashed refresh tokens with rotation + reuse detection.
    /// </summary>
    public DbSet<RefreshTokenRecord> RefreshTokenRecords { get; set; }

    // NOTE: Notification entities removed - they belong in SailboatNexusContext only
    // This avoids duplicate tables and schema conflicts between the two databases

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Apply ApplicationUser configuration (indexes, default values, max lengths).
        // Previously this lived under Data/Mappings/Auth/* and was auto-scanned into
        // SailboatNexusContext (then Ignored), so its indexes were never actually
        // created in any DB. Wiring it here ensures IdentityContext applies it.
        builder.ApplyConfiguration(new ApplicationUserMap());
        builder.ApplyConfiguration(new SailNexus.Data.Mappings.Auth.RefreshTokenRecordMap());

        // Soft-delete global query filter — mirrors the SailboatNexusContext
        // pattern so deleted users are excluded from every Identity lookup
        // (UserManager, admin queries, sign-in, etc.) without callers needing
        // to remember to filter. Use IgnoreQueryFilters() to bypass when
        // operating on tombstoned rows (e.g. permanent purge jobs).
        builder.Entity<ApplicationUser>().HasQueryFilter(u => !u.IsDeleted);

        // Seed default roles
        var adminRoleId = "admin-role-id";
        var superAdminRoleId = "super-admin-role-id";
        var moderatorRoleId = "moderator-role-id";
        var proRoleId = "pro-role-id";

        builder.Entity<IdentityRole>().HasData(
            new IdentityRole
            {
                Id = superAdminRoleId,
                Name = "SuperAdmin",
                NormalizedName = "SUPERADMIN",
                ConcurrencyStamp = "b7539694-97e7-4dbf-a3a0-ef11dc00af7f"
            },
            new IdentityRole
            {
                Id = adminRoleId,
                Name = "Admin",
                NormalizedName = "ADMIN",
                ConcurrencyStamp = "c8709124-2365-4e9e-b3a0-df11dc00bf8e"
            },
            new IdentityRole
            {
                Id = moderatorRoleId,
                Name = "Moderator",
                NormalizedName = "MODERATOR",
                ConcurrencyStamp = "d9818235-3476-4faf-c4b1-ef11dc00cf9d"
            },
            new IdentityRole
            {
                Id = proRoleId,
                Name = "Pro",
                NormalizedName = "PRO",
                ConcurrencyStamp = "a1b2c3d4-e5f6-7890-1234-567890abcdef"
            }
        );

        // Configure AdminAudit
        builder.Entity<AdminAudit>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Action).IsRequired().HasMaxLength(100);
            entity.Property(e => e.EntityType).HasMaxLength(100);
            entity.Property(e => e.EntityId).HasMaxLength(50);
            entity.Property(e => e.UserId).IsRequired().HasMaxLength(450);
            entity.Property(e => e.UserEmail).HasMaxLength(256);
            entity.Property(e => e.IpAddress).HasMaxLength(45);
            entity.Property(e => e.UserAgent).HasMaxLength(500);
            entity.Property(e => e.Timestamp).IsRequired();
            entity.HasIndex(e => e.Timestamp);
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.Action);
        });

        // Configure SystemConfiguration
        builder.Entity<SystemConfiguration>(entity =>
        {
            entity.HasKey(e => e.Key);
            entity.Property(e => e.Key).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Value).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.Category).HasMaxLength(50);
            entity.Property(e => e.IsEncrypted).HasDefaultValue(false);
            entity.Property(e => e.LastModified).IsRequired();
            entity.Property(e => e.ModifiedBy).HasMaxLength(450);
            entity.HasIndex(e => e.Category);
        });

        // Configure MfaSetup
        builder.Entity<MfaSetup>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.UserId).IsRequired().HasMaxLength(450);
            entity.Property(e => e.EncryptedSecretKey).IsRequired().HasMaxLength(500);
            entity.Property(e => e.RecoveryCodesJson).HasMaxLength(2000);
            entity.Property(e => e.AuthenticatorType).HasMaxLength(100);
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.HasIndex(e => e.UserId).IsUnique();
        });

        // Configure TrustedDevice — opaque cookie token is hashed
        // (SHA-256, base64url) before storage; we never persist the
        // raw token. Lookups are by hash, so it is the unique index.
        builder.Entity<TrustedDevice>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.UserId).IsRequired().HasMaxLength(450);
            entity.Property(e => e.DeviceTokenHash).IsRequired().HasMaxLength(128);
            entity.Property(e => e.UserAgent).HasMaxLength(512);
            entity.Property(e => e.IpAddressFirstSeen).HasMaxLength(64);
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.Property(e => e.ExpiresAt).IsRequired();
            entity.Property(e => e.LastUsedAt).IsRequired();
            entity.HasIndex(e => e.DeviceTokenHash).IsUnique();
            entity.HasIndex(e => e.UserId);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}

/// <summary>
/// System configuration that can be managed through admin panel
/// </summary>
public class SystemConfiguration
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public string? Description { get; set; }
    public string? Category { get; set; }
    public bool IsEncrypted { get; set; } = false;
    public DateTime LastModified { get; set; } = DateTime.UtcNow;
    public string? ModifiedBy { get; set; }
}