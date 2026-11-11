using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class QuizMap : IEntityTypeConfiguration<Quiz>
{
    public void Configure(EntityTypeBuilder<Quiz> builder)
    {
        builder.ToTable("Atlas_Quizzes");

        builder.HasKey(q => q.Id);
        builder.Property(q => q.Id).ValueGeneratedOnAdd();

        builder.Property(q => q.Slug).IsRequired().HasMaxLength(128);
        builder.Property(q => q.Title).IsRequired().HasMaxLength(256);
        builder.Property(q => q.Description).HasMaxLength(1024);
        builder.Property(q => q.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(q => q.CodexEntry)
            .WithMany()
            .HasForeignKey(q => q.CodexEntryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(q => q.Slug)
            .IsUnique()
            .HasDatabaseName("IX_Atlas_Quizzes_Slug");

        builder.HasIndex(q => q.CodexEntryId)
            .HasDatabaseName("IX_Atlas_Quizzes_CodexEntryId");
    }
}
