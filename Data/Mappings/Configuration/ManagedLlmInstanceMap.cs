using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class ManagedLlmInstanceMap : IEntityTypeConfiguration<ManagedLlmInstance>
{
    public void Configure(EntityTypeBuilder<ManagedLlmInstance> builder)
    {
        builder.ToTable("ManagedLlmInstances");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.Variant)
            .HasDefaultValue(LlmRuntimeVariant.Cpu);

        builder.Property(x => x.ContextSize)
            .HasDefaultValue(8192);

        builder.Property(x => x.Parallel)
            .HasDefaultValue(2);

        builder.Property(x => x.GpuLayers)
            .HasDefaultValue(0);

        builder.Property(x => x.EmbeddingMode)
            .HasDefaultValue(false);

        builder.Property(x => x.RerankerMode)
            .HasDefaultValue(false);

        builder.Property(x => x.Capabilities)
            .HasDefaultValue(LlmModelType.TextGeneration);

        builder.Property(x => x.AdditionalArgs)
            .HasMaxLength(4000);

        builder.Property(x => x.CacheTypeK).HasDefaultValue(KvCacheType.F16);
        builder.Property(x => x.CacheTypeV).HasDefaultValue(KvCacheType.F16);
        builder.Property(x => x.FlashAttention).HasDefaultValue(false);
        builder.Property(x => x.Threads).HasDefaultValue(0);
        builder.Property(x => x.ThreadsBatch).HasDefaultValue(0);
        builder.Property(x => x.BatchSize).HasDefaultValue(0);
        builder.Property(x => x.UBatchSize).HasDefaultValue(0);
        builder.Property(x => x.TensorSplit).HasMaxLength(200);
        builder.Property(x => x.UseMlock).HasDefaultValue(false);
        builder.Property(x => x.NoMmap).HasDefaultValue(false);

        builder.Property(x => x.Status)
            .HasDefaultValue(ManagedInstanceStatus.Stopped);

        builder.Property(x => x.ContainerId)
            .HasMaxLength(128);

        builder.Property(x => x.LastError)
            .HasMaxLength(4000);

        builder.Property(x => x.CpuLimit)
            .HasPrecision(8, 2);

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.UpdatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.HasIndex(x => x.Name)
            .IsUnique()
            .HasDatabaseName("IX_ManagedLlmInstances_Name_Unique");

        builder.HasIndex(x => x.LlmServerId)
            .IsUnique()
            .HasDatabaseName("IX_ManagedLlmInstances_LlmServerId_Unique");

        builder.HasIndex(x => x.LlmModelFileId)
            .HasDatabaseName("IX_ManagedLlmInstances_LlmModelFileId");

        builder.HasIndex(x => x.HostPort)
            .IsUnique()
            .HasDatabaseName("IX_ManagedLlmInstances_HostPort_Unique");

        builder.HasIndex(x => x.Status)
            .HasDatabaseName("IX_ManagedLlmInstances_Status");

        // 1:1 with LlmServer. Managed instance owns the FK; deleting the
        // managed instance cascade-deletes the LlmServer row it created.
        builder.HasOne(x => x.LlmServer)
            .WithOne(s => s.ManagedInstance!)
            .HasForeignKey<ManagedLlmInstance>(x => x.LlmServerId)
            .OnDelete(DeleteBehavior.Cascade);

        // Many-to-one with LlmModelFile. Restrict delete so a file that's
        // in use by an instance can't be removed until the instance is gone.
        builder.HasOne(x => x.LlmModelFile)
            .WithMany(f => f.Instances)
            .HasForeignKey(x => x.LlmModelFileId)
            .OnDelete(DeleteBehavior.Restrict);

        // Optional companion mmproj file — second LlmModelFile pointer.
        // NoAction on delete because Restrict would conflict with the primary
        // FK above (SQL Server doesn't allow multiple cascade paths to the
        // same table). Manual cleanup in controller handles the invariant.
        builder.HasOne(x => x.MmprojModelFile)
            .WithMany()
            .HasForeignKey(x => x.MmprojModelFileId)
            .OnDelete(DeleteBehavior.NoAction)
            .IsRequired(false);

        builder.HasIndex(x => x.MmprojModelFileId)
            .HasDatabaseName("IX_ManagedLlmInstances_MmprojModelFileId");

        builder.HasOne(x => x.Engine)
            .WithMany(e => e.Instances)
            .HasForeignKey(x => x.EngineId)
            .OnDelete(DeleteBehavior.SetNull)
            .IsRequired(false);

        builder.Property(x => x.TensorSplitGpuRefs).HasMaxLength(400);
    }
}
