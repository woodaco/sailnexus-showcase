using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class UserFamousVoyageVisitMap : IEntityTypeConfiguration<UserFamousVoyageVisit>
{
    public void Configure(EntityTypeBuilder<UserFamousVoyageVisit> builder)
    {
        builder.ToTable("Atlas_UserFamousVoyageVisits");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedOnAdd();

        builder.Property(s => s.UserId).IsRequired().HasColumnType("int");
        builder.Property(s => s.FamousVoyageId).IsRequired();
        builder.Property(s => s.FirstExploredAt).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(s => s.FamousVoyage)
            .WithMany()
            .HasForeignKey(s => s.FamousVoyageId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.UserId, s.FamousVoyageId })
            .IsUnique()
            .HasDatabaseName("IX_Atlas_UserFamousVoyageVisits_User_Voyage");

        builder.HasIndex(s => s.UserId)
            .HasDatabaseName("IX_Atlas_UserFamousVoyageVisits_UserId");
    }
}
