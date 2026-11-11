using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class UserInteractiveLabStateMap : IEntityTypeConfiguration<UserInteractiveLabState>
{
    public void Configure(EntityTypeBuilder<UserInteractiveLabState> builder)
    {
        builder.ToTable("Atlas_UserLabStates");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedOnAdd();

        builder.Property(s => s.UserId).IsRequired().HasColumnType("int");
        builder.Property(s => s.InteractiveLabId).IsRequired();
        builder.Property(s => s.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(s => s.InteractiveLab)
            .WithMany()
            .HasForeignKey(s => s.InteractiveLabId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => new { s.UserId, s.InteractiveLabId })
            .IsUnique()
            .HasDatabaseName("IX_Atlas_UserLabStates_User_Lab");

        builder.HasIndex(s => s.UserId)
            .HasDatabaseName("IX_Atlas_UserLabStates_UserId");
    }
}
