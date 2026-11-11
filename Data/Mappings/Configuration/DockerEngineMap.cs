using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Data.Encryption;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class DockerEngineMap : IEntityTypeConfiguration<DockerEngine>
{
    public void Configure(EntityTypeBuilder<DockerEngine> builder)
    {
        builder.ToTable("DockerEngines");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Uri).IsRequired().HasMaxLength(500);
        builder.Property(x => x.TlsCaCertPem).HasColumnType("nvarchar(max)");
        builder.Property(x => x.TlsClientCertPem).HasColumnType("nvarchar(max)");
        builder.Property(x => x.TlsClientKeyPem).HasColumnType("nvarchar(max)");
        builder.Property(x => x.LastError).HasMaxLength(2000);
        builder.Property(x => x.GpusJson).IsRequired().HasDefaultValue("[]").HasColumnType("nvarchar(max)");
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(x => x.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");

        // TLS material is sensitive (private keys in particular) — encrypt
        // at rest via ASP.NET Data Protection. Ciphertext is base64 and
        // still fits nvarchar(max) so no schema change is needed.
        var encryptedConverter = FieldEncryption.GetConverterOrNull();
        if (encryptedConverter is not null)
        {
            builder.Property(x => x.TlsCaCertPem).HasConversion(encryptedConverter);
            builder.Property(x => x.TlsClientCertPem).HasConversion(encryptedConverter);
            builder.Property(x => x.TlsClientKeyPem).HasConversion(encryptedConverter);
        }

        builder.HasIndex(x => x.Name).IsUnique().HasDatabaseName("IX_DockerEngines_Name_Unique");
        // At most one default. Filtered unique index on the default flag.
        builder.HasIndex(x => x.IsDefault)
            .IsUnique()
            .HasFilter("[IsDefault] = 1")
            .HasDatabaseName("IX_DockerEngines_IsDefault_Unique");
    }
}

public class ModelFileEnginePresenceMap : IEntityTypeConfiguration<ModelFileEnginePresence>
{
    public void Configure(EntityTypeBuilder<ModelFileEnginePresence> builder)
    {
        builder.ToTable("ModelFileEnginePresences");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Error).HasMaxLength(2000);
        builder.Property(x => x.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(x => x.ModelFile)
            .WithMany()
            .HasForeignKey(x => x.ModelFileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Engine)
            .WithMany(e => e.ModelPresences)
            .HasForeignKey(x => x.EngineId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ModelFileId, x.EngineId })
            .IsUnique()
            .HasDatabaseName("IX_ModelFileEnginePresences_File_Engine_Unique");
    }
}

public class ManagedGpuAllocationMap : IEntityTypeConfiguration<ManagedGpuAllocation>
{
    public void Configure(EntityTypeBuilder<ManagedGpuAllocation> builder)
    {
        builder.ToTable("ManagedGpuAllocations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.GpuRef).IsRequired().HasMaxLength(100);
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(x => x.Engine)
            .WithMany()
            .HasForeignKey(x => x.EngineId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ManagedInstance)
            .WithMany(i => i.GpuAllocations)
            .HasForeignKey(x => x.ManagedInstanceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.EngineId, x.GpuRef, x.ManagedInstanceId })
            .IsUnique()
            .HasDatabaseName("IX_ManagedGpuAllocations_Engine_Gpu_Instance_Unique");
    }
}
