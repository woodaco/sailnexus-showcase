using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

/// <summary>
/// Entity Framework configuration for LlmRequestLog entity
/// </summary>
public class LlmRequestLogMap : IEntityTypeConfiguration<LlmRequestLog>
{
    public void Configure(EntityTypeBuilder<LlmRequestLog> builder)
    {
        builder.ToTable("LlmRequestLogs");
        builder.HasKey(x => x.Id);

        // Required fields
        builder.Property(x => x.RequestId)
            .IsRequired();

        builder.Property(x => x.ServerUrl)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(x => x.Model)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.OperationType)
            .IsRequired()
            .HasMaxLength(50)
            .HasDefaultValue("generate");

        builder.Property(x => x.RequestTimestamp)
            .IsRequired();

        // Optional string fields with max lengths
        builder.Property(x => x.ServerName)
            .HasMaxLength(200);

        builder.Property(x => x.PromptHash)
            .HasMaxLength(64);

        builder.Property(x => x.PromptPreview)
            .HasMaxLength(500);

        builder.Property(x => x.ResponsePreview)
            .HasMaxLength(500);

        builder.Property(x => x.ErrorMessage)
            .HasMaxLength(2000);

        builder.Property(x => x.ErrorCode)
            .HasMaxLength(50);

        // Large text fields - NVARCHAR(MAX)
        builder.Property(x => x.FullPrompt)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.SystemPrompt)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.FullResponse)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.TriedServers)
            .HasColumnType("nvarchar(max)");

        // Timeout diagnostics fields
        builder.Property(x => x.TimeoutPhase)
            .HasMaxLength(50);

        builder.Property(x => x.ElapsedBeforeTimeoutMs)
            .HasColumnType("float");

        builder.Property(x => x.ConfiguredTimeoutMs)
            .HasColumnType("float");

        builder.Property(x => x.ModelLoadingStatus)
            .HasMaxLength(50);

        builder.Property(x => x.ServerState)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ErrorDetails)
            .HasMaxLength(2000);

        // Helm — origin of the call + cross-system correlation + router attempts.
        builder.Property(x => x.Caller)
            .HasMaxLength(100);

        builder.Property(x => x.CorrelationId)
            .HasMaxLength(100);

        // Use float column type for double properties (SQL Server float = C# double)
        builder.Property(x => x.Temperature)
            .HasColumnType("float");

        builder.Property(x => x.TopP)
            .HasColumnType("float");

        builder.Property(x => x.QueueWaitMs)
            .HasColumnType("float");

        builder.Property(x => x.GenerationMs)
            .HasColumnType("float");

        builder.Property(x => x.TotalDurationMs)
            .HasColumnType("float");

        // Default values
        builder.Property(x => x.RetryAttempt)
            .HasDefaultValue(1);

        builder.Property(x => x.Success)
            .HasDefaultValue(false);

        // Foreign key relationship
        builder.HasOne(x => x.Server)
            .WithMany()
            .HasForeignKey(x => x.ServerId)
            .OnDelete(DeleteBehavior.SetNull);

        // Indexes for efficient queries
        builder.HasIndex(x => x.RequestTimestamp)
            .HasDatabaseName("IX_LlmRequestLogs_RequestTimestamp");

        builder.HasIndex(x => new { x.ServerId, x.RequestTimestamp })
            .HasDatabaseName("IX_LlmRequestLogs_ServerId_RequestTimestamp");

        builder.HasIndex(x => new { x.Model, x.RequestTimestamp })
            .HasDatabaseName("IX_LlmRequestLogs_Model_RequestTimestamp");

        builder.HasIndex(x => new { x.Success, x.RequestTimestamp })
            .HasDatabaseName("IX_LlmRequestLogs_Success_RequestTimestamp");

        builder.HasIndex(x => new { x.OperationType, x.RequestTimestamp })
            .HasDatabaseName("IX_LlmRequestLogs_OperationType_RequestTimestamp");

        builder.HasIndex(x => x.RequestId)
            .IsUnique()
            .HasDatabaseName("IX_LlmRequestLogs_RequestId_Unique");

        builder.HasIndex(x => x.PromptHash)
            .HasDatabaseName("IX_LlmRequestLogs_PromptHash");

        // Filter logs by which subsystem invoked the LLM ("Enrichment.Description",
        // "LLMEngine.Score", "Bosun.RAG", "Fixture.Extract", …) — fast caller
        // breakdowns on the Helm Theatre and request-logs tab.
        builder.HasIndex(x => new { x.Caller, x.RequestTimestamp })
            .HasDatabaseName("IX_LlmRequestLogs_Caller_RequestTimestamp");

        builder.HasIndex(x => x.CorrelationId)
            .HasDatabaseName("IX_LlmRequestLogs_CorrelationId");
    }
}
