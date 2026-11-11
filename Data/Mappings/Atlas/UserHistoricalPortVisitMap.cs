using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class UserHistoricalPortVisitMap : IEntityTypeConfiguration<UserHistoricalPortVisit>
{
    public void Configure(EntityTypeBuilder<UserHistoricalPortVisit> builder)
    {
        builder.ToTable("Atlas_UserHistoricalPortVisits");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedOnAdd();

        builder.Property(s => s.UserId).IsRequired().HasColumnType("int");
        builder.Property(s => s.HistoricalPortId).IsRequired();
        builder.Property(s => s.FirstVisitedAt).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(s => s.HistoricalPort)
            .WithMany()
            .HasForeignKey(s => s.HistoricalPortId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.UserId, s.HistoricalPortId })
            .IsUnique()
            .HasDatabaseName("IX_Atlas_UserHistoricalPortVisits_User_Port");

        builder.HasIndex(s => s.UserId)
            .HasDatabaseName("IX_Atlas_UserHistoricalPortVisits_UserId");
    }
}
