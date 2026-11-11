using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class UserCodexEntryStateMap : IEntityTypeConfiguration<UserCodexEntryState>
{
    public void Configure(EntityTypeBuilder<UserCodexEntryState> builder)
    {
        builder.ToTable("Atlas_UserCodexEntryStates");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedOnAdd();

        builder.Property(s => s.UserId).IsRequired().HasColumnType("int");
        builder.Property(s => s.CodexEntryId).IsRequired();
        builder.Property(s => s.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(s => s.CodexEntry)
            .WithMany()
            .HasForeignKey(s => s.CodexEntryId)
            .OnDelete(DeleteBehavior.Cascade);

        // One state row per (user, entry).
        builder.HasIndex(s => new { s.UserId, s.CodexEntryId })
            .IsUnique()
            .HasDatabaseName("IX_Atlas_UserCodexEntryStates_User_Entry");

        builder.HasIndex(s => s.UserId)
            .HasDatabaseName("IX_Atlas_UserCodexEntryStates_UserId");

        builder.HasIndex(s => new { s.UserId, s.State })
            .HasDatabaseName("IX_Atlas_UserCodexEntryStates_User_State");

        builder.HasIndex(s => new { s.UserId, s.MasteredAt })
            .HasDatabaseName("IX_Atlas_UserCodexEntryStates_User_MasteredAt");
    }
}
