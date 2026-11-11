using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class QuizQuestionMap : IEntityTypeConfiguration<QuizQuestion>
{
    public void Configure(EntityTypeBuilder<QuizQuestion> builder)
    {
        builder.ToTable("Atlas_QuizQuestions");

        builder.HasKey(q => q.Id);
        builder.Property(q => q.Id).ValueGeneratedOnAdd();

        builder.Property(q => q.Prompt).IsRequired().HasMaxLength(2000);
        builder.Property(q => q.ChoicesJson).IsRequired().HasMaxLength(4000);
        builder.Property(q => q.Explanation).HasMaxLength(2000);
        builder.Property(q => q.ImageUrl).HasMaxLength(1024);
        builder.Property(q => q.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(q => q.Quiz)
            .WithMany(q => q.Questions)
            .HasForeignKey(q => q.QuizId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(q => q.QuizId)
            .HasDatabaseName("IX_Atlas_QuizQuestions_QuizId");
    }
}
