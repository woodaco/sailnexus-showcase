using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class UserGlossaryTermStateMap : IEntityTypeConfiguration<UserGlossaryTermState>
{
    public void Configure(EntityTypeBuilder<UserGlossaryTermState> builder)
    {
        builder.ToTable("Atlas_UserGlossaryTermStates");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedOnAdd();

        builder.Property(s => s.UserId).IsRequired().HasColumnType("int");
        builder.Property(s => s.GlossaryTermId).IsRequired();
        builder.Property(s => s.FirstLearnedAt).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(s => s.GlossaryTerm)
            .WithMany()
            .HasForeignKey(s => s.GlossaryTermId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => new { s.UserId, s.GlossaryTermId })
            .IsUnique()
            .HasDatabaseName("IX_Atlas_UserGlossaryTermStates_User_Term");

        builder.HasIndex(s => s.UserId)
            .HasDatabaseName("IX_Atlas_UserGlossaryTermStates_UserId");
    }
}
