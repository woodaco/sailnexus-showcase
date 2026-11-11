using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class ServiceUrlConfigurationMap : IEntityTypeConfiguration<ServiceUrlConfiguration>
{
    public void Configure(EntityTypeBuilder<ServiceUrlConfiguration> builder)
    {
        builder.ToTable("ServiceUrlConfigurations");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.QdrantUrl)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("http://localhost:6333");

        builder.Property(x => x.FlareSolverrUrl)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("http://localhost:8191");

        builder.Property(x => x.BackendUrl)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("http://localhost:5000");

        builder.Property(x => x.RedisUrl)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("redis://localhost:6379");

        // External URLs (for ASP.NET on host - used for health checks)
        builder.Property(x => x.QdrantUrlExternal)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("http://localhost:6333");

        builder.Property(x => x.FlareSolverrUrlExternal)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("http://localhost:8191");

        builder.Property(x => x.RedisUrlExternal)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("redis://localhost:6379");

        builder.Property(x => x.QdrantEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.FlareSolverrEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.RedisEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.ConnectionTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(30);

        builder.Property(x => x.ReadTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(60);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();
    }
}
