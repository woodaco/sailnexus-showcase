using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Auth;

namespace SailNexus.Data.Mappings.Auth;

/// <summary>
/// Entity configuration for ApplicationUser.
/// ApplicationUser contains ONLY authentication-related data.
/// User preferences and profile data are stored in the User entity.
/// </summary>
public class ApplicationUserMap : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        // W2-2: RefreshToken property mapping removed — column dropped.

        // Default values
        builder.Property(au => au.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(au => au.IsActive).HasDefaultValue(true);
        builder.Property(au => au.IsDeleted).HasDefaultValue(false);

        // Indexes for performance
        builder.HasIndex(au => au.CreatedAt)
            .HasDatabaseName("IX_AspNetUsers_CreatedAt");

        builder.HasIndex(au => au.LastLoginDate)
            .HasDatabaseName("IX_AspNetUsers_LastLoginDate");

        builder.HasIndex(au => au.IsActive)
            .HasDatabaseName("IX_AspNetUsers_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(au => au.IsDeleted)
            .HasDatabaseName("IX_AspNetUsers_IsDeleted");
    }
}
