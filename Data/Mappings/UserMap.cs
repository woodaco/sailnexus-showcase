using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models;

namespace SailNexus.Data.Mappings;

public class UserMap : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        // Table configuration
        builder.ToTable("Users");

        // Primary key
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedOnAdd();

        // AspNetUserId - unique reference to Identity database
        builder.Property(u => u.AspNetUserId)
            .IsRequired()
            .HasMaxLength(450); // Standard ASP.NET Identity Id length

        builder.HasIndex(u => u.AspNetUserId)
            .IsUnique()
            .HasDatabaseName("IX_Users_AspNetUserId");

        // String properties with appropriate lengths
        builder.Property(u => u.Email).HasMaxLength(256);
        builder.Property(u => u.DisplayName).HasMaxLength(100);
        builder.Property(u => u.FirstName).HasMaxLength(100);
        builder.Property(u => u.LastName).HasMaxLength(100);
        builder.Property(u => u.TimeZone).HasMaxLength(50);
        builder.Property(u => u.ProfileImageUrl).HasMaxLength(500);
        builder.Property(u => u.PreferredLocations).HasMaxLength(500);
        builder.Property(u => u.PreferredMakes).HasMaxLength(200);
        builder.Property(u => u.PreferredCurrency).HasMaxLength(10);
        builder.Property(u => u.Location).HasMaxLength(200);
        builder.Property(u => u.Bio).HasMaxLength(1000);

        // Decimal properties with explicit precision/scale
        builder.Property(u => u.MinPrice).HasPrecision(18, 2);
        builder.Property(u => u.MaxPrice).HasPrecision(18, 2);
        builder.Property(u => u.MinLength).HasPrecision(8, 2);
        builder.Property(u => u.MaxLength).HasPrecision(8, 2);
        builder.Property(u => u.MinBluewaterRating).HasPrecision(5, 2);

        // Default values
        builder.Property(u => u.IsActive).HasDefaultValue(true);
        builder.Property(u => u.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        // Navigation properties are configured in the related entity maps
        // No explicit configuration needed here since they reference User.Id
    }
}
