using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

/// <summary>
/// Entity Framework configuration for ModelTypeRoute entity
/// </summary>
public class ModelTypeRouteMap : IEntityTypeConfiguration<ModelTypeRoute>
{
    public void Configure(EntityTypeBuilder<ModelTypeRoute> builder)
    {
        builder.ToTable("ModelTypeRoutes");
        builder.HasKey(x => x.Id);

        // Required fields
        builder.Property(x => x.ModelType)
            .IsRequired();

        builder.Property(x => x.TargetType)
            .IsRequired();

        builder.Property(x => x.Priority)
            .IsRequired()
            .HasDefaultValue(10);

        builder.Property(x => x.IsEnabled)
            .HasDefaultValue(true);

        builder.Property(x => x.ModelId)
            .HasMaxLength(200)
            .IsRequired(false);

        // Timestamp defaults
        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.UpdatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Foreign key to LlmServer (for LocalServer targets)
        builder.HasOne(x => x.Server)
            .WithMany()
            .HasForeignKey(x => x.ServerId)
            .OnDelete(DeleteBehavior.Cascade);

        // Foreign key to LlmProvider (for CloudProvider targets)
        builder.HasOne(x => x.Provider)
            .WithMany()
            .HasForeignKey(x => x.ProviderId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes for efficient per-type queries
        builder.HasIndex(x => new { x.ModelType, x.Priority })
            .HasDatabaseName("IX_ModelTypeRoutes_ModelType_Priority");

        builder.HasIndex(x => x.ServerId)
            .HasDatabaseName("IX_ModelTypeRoutes_ServerId");

        builder.HasIndex(x => x.ProviderId)
            .HasDatabaseName("IX_ModelTypeRoutes_ProviderId");
    }
}
