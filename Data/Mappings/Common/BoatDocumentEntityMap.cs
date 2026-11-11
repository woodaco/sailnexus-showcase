using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Common;

namespace SailNexus.Data.Mappings.Common;

public class BoatDocumentEntityMap : IEntityTypeConfiguration<BoatDocumentEntity>
{
    public void Configure(EntityTypeBuilder<BoatDocumentEntity> builder)
    {
        builder.ToTable("BoatDocuments");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.BoatId)
               .IsRequired();

        builder.Property(x => x.UserId)
               .IsRequired()
               .HasColumnType("int"); // References User.Id in main database context

        builder.Property(x => x.Title)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(x => x.Description)
               .HasMaxLength(1000);

        builder.Property(x => x.Category)
               .HasMaxLength(50);

        builder.Property(x => x.FileName)
               .HasMaxLength(255);

        builder.Property(x => x.FilePath)
               .HasMaxLength(500);

        builder.Property(x => x.ContentType)
               .HasMaxLength(100);

        builder.Property(x => x.FileSize)
               .IsRequired();

        builder.Property(x => x.DocumentDate)
               .IsRequired();

        builder.Property(x => x.UploadedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.UploadedBy)
               .HasMaxLength(450);

        builder.Property(x => x.IsPublic)
               .HasDefaultValue(false);

        builder.Property(x => x.MetadataJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.TagsJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.RelatedCost)
               .HasPrecision(18, 2);

        builder.Property(x => x.RelatedVendor)
               .HasMaxLength(200);

        builder.Property(x => x.ExpirationDate);

        // Foreign key relationships
        builder.HasOne(x => x.Boat)
               .WithMany()
               .HasForeignKey(x => x.BoatId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.User)
               .WithMany(u => u.BoatDocuments)
               .HasForeignKey(x => x.UserId)
               .OnDelete(DeleteBehavior.Restrict);

        // Indexes
        builder.HasIndex(x => x.BoatId)
               .HasDatabaseName("IX_BoatDocuments_BoatId");

        builder.HasIndex(x => x.UserId)
               .HasDatabaseName("IX_BoatDocuments_UserId");

        builder.HasIndex(x => x.Category)
               .HasDatabaseName("IX_BoatDocuments_Category");

        builder.HasIndex(x => x.DocumentDate)
               .HasDatabaseName("IX_BoatDocuments_DocumentDate");

        builder.HasIndex(x => x.UploadedAt)
               .HasDatabaseName("IX_BoatDocuments_UploadedAt");
    }
}
