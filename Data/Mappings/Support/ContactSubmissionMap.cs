using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Support;

namespace SailNexus.Data.Mappings.Support;

public class ContactSubmissionMap : IEntityTypeConfiguration<ContactSubmission>
{
    public void Configure(EntityTypeBuilder<ContactSubmission> builder)
    {
        builder.ToTable("ContactSubmissions");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedOnAdd();

        builder.Property(e => e.Name)
            .IsRequired()
            .HasMaxLength(200)
            .HasColumnType("nvarchar(200)");

        builder.Property(e => e.Email)
            .IsRequired()
            .HasMaxLength(256)
            .HasColumnType("nvarchar(256)");

        builder.Property(e => e.Subject)
            .IsRequired()
            .HasMaxLength(200)
            .HasColumnType("nvarchar(200)");

        builder.Property(e => e.Message)
            .IsRequired()
            .HasMaxLength(5000)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.Category)
            .IsRequired()
            .HasConversion<int>();

        builder.Property(e => e.Status)
            .IsRequired()
            .HasConversion<int>()
            .HasDefaultValue(ContactSubmissionStatus.New);

        builder.Property(e => e.IpAddress)
            .HasMaxLength(64)
            .HasColumnType("nvarchar(64)");

        builder.Property(e => e.AdminNotes)
            .HasMaxLength(2000)
            .HasColumnType("nvarchar(2000)");

        builder.Property(e => e.CreatedAt)
            .IsRequired()
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.ReadAt)
            .HasColumnType("datetime2");

        // Optional link to the business user when the submitter was signed in.
        // Set-null on delete so triage history survives an account deletion.
        builder.HasOne<SailNexus.Models.User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        // Admin console filters by status and orders by recency.
        builder.HasIndex(e => e.Status)
            .HasDatabaseName("IX_ContactSubmissions_Status");
        builder.HasIndex(e => e.CreatedAt)
            .HasDatabaseName("IX_ContactSubmissions_CreatedAt");
    }
}
