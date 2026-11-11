using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class UserAtlasProgressMap : IEntityTypeConfiguration<UserAtlasProgress>
{
    public void Configure(EntityTypeBuilder<UserAtlasProgress> builder)
    {
        builder.ToTable("Atlas_UserProgress");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedOnAdd();

        builder.Property(p => p.UserId).IsRequired().HasColumnType("int");

        // PillarProgressJson is nvarchar(max); PreferencesJson bounded.
        builder.Property(p => p.PreferencesJson).HasMaxLength(4000);

        builder.Property(p => p.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        // One progress row per user.
        builder.HasIndex(p => p.UserId)
            .IsUnique()
            .HasDatabaseName("IX_Atlas_UserProgress_UserId");
    }
}
