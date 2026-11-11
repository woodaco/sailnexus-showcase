#nullable enable
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;

namespace SailNexus.Tests.Unit.Enrichment;

/// <summary>
/// Shared builders/helpers for enrichment pipeline tests. All enrichment-suite
/// tests use these so fixture drift is centralised.
/// </summary>
internal static class EnrichmentTestFactory
{
    public static SailboatDataSpecs Catalina27Specs() => new(
        LengthOverallFt: 26.83m,
        LengthWaterlineFt: 21.83m,
        BeamFt: 8.83m,
        DraftFt: 4.00m,
        DisplacementLbs: 6350m,
        BallastLbs: 2700m,
        SailAreaSqFt: 340m,
        HullType: "Monohull",
        RigType: "Masthead Sloop",
        Designer: "Frank Butler",
        Builder: "Catalina Yachts",
        FirstYearBuilt: 1971,
        LastYearBuilt: 1991);

    public static SailboatDataMatchDto Match(
        int id = 1,
        double confidence = 0.95,
        int rank = 1,
        SailboatDataSpecs? specs = null,
        string canonical = "Catalina 27") => new(
            Id: id,
            CanonicalName: canonical,
            SourceUrl: $"https://sailboatdata.com/sailboat/{canonical.Replace(' ', '-').ToLowerInvariant()}",
            SourceSlug: canonical.Replace(' ', '-').ToLowerInvariant(),
            Confidence: confidence,
            Rank: rank,
            Specs: specs ?? Catalina27Specs(),
            DomCaptureId: null);

    public static BoatEnrichmentJob Job(
        int id = 0,
        EnrichmentScope scope = EnrichmentScope.SingleBoat,
        EnrichmentStatus status = EnrichmentStatus.Pending,
        string? make = "Catalina",
        string? model = "27",
        int? year = 1985,
        int maxAttempts = 3) => new()
        {
            Id = id,
            Scope = scope,
            Status = status,
            Make = make,
            Model = model,
            Year = year,
            MaxAttempts = maxAttempts,
        };

    public static SailboatNexusContext NewInMemoryDb()
    {
        var opts = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"enrichment_{Guid.NewGuid()}")
            .Options;
        var db = new SailboatNexusContext(opts);
        db.Database.EnsureCreated();
        return db;
    }

    /// <summary>
    /// SQLite in-memory DbContext. Used by PersistenceStage tests that exercise
    /// the write path — EF Core's InMemory provider does not support
    /// transactions, but SQLite does.
    /// The returned context owns the connection; dispose the context to close it.
    /// SQL Server-specific column types (e.g. <c>nvarchar(max)</c>) are
    /// rewritten to SQLite equivalents at model-building time.
    /// </summary>
    public static SailboatNexusContext NewSqliteDb(params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] interceptors)
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var opts = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseSqlite(connection)
            .AddInterceptors(interceptors)
            .Options;
        var db = new SqliteSailboatNexusContext(opts);
        db.Database.EnsureCreated();
        return db;
    }

    /// <summary>
    /// Test-only subclass that rewrites SQL Server-specific column types on
    /// the model so <c>EnsureCreated</c> produces valid SQLite DDL.
    /// </summary>
    private sealed class SqliteSailboatNexusContext : SailboatNexusContext
    {
        public SqliteSailboatNexusContext(DbContextOptions<SailboatNexusContext> options)
            : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            foreach (var entity in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entity.GetProperties())
                {
                    // SQL Server fills a rowversion column itself; SQLite has no such type, so
                    // give it a default or the insert violates NOT NULL.
                    if (property.IsConcurrencyToken
                        && property.ValueGenerated == Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAddOrUpdate
                        && property.ClrType == typeof(byte[]))
                    {
                        property.SetDefaultValueSql("randomblob(8)");
                    }
                    // Strip SQL Server-specific computed column SQL — SQLite
                    // cannot execute HASHBYTES/CONVERT etc.
                    if (!string.IsNullOrEmpty(property.GetComputedColumnSql()))
                    {
                        property.SetComputedColumnSql(null);
                    }
                    var defaultSql = property.GetDefaultValueSql();
                    if (!string.IsNullOrEmpty(defaultSql))
                    {
                        var ds = defaultSql.ToUpperInvariant();
                        if (ds.Contains("GETUTCDATE") || ds.Contains("GETDATE") || ds.Contains("SYSUTCDATETIME") || ds.Contains("NEWID") || ds.Contains("NEWSEQUENTIALID"))
                        {
                            property.SetDefaultValueSql(null);
                        }
                    }
                    var columnType = property.GetColumnType();
                    if (string.IsNullOrEmpty(columnType)) continue;
                    var lower = columnType.ToLowerInvariant();
                    if (lower.Contains("(max)") || lower is "nvarchar" or "varchar" or "ntext" or "text")
                    {
                        property.SetColumnType("TEXT");
                    }
                    else if (lower.StartsWith("datetime") || lower == "smalldatetime")
                    {
                        property.SetColumnType("TEXT");
                    }
                    else if (lower.StartsWith("varbinary") || lower == "image" || lower == "rowversion" || lower == "timestamp")
                    {
                        property.SetColumnType("BLOB");
                    }
                    else if (lower == "bigint" || lower == "int" || lower == "smallint" || lower == "tinyint")
                    {
                        property.SetColumnType("INTEGER");
                    }
                    else if (lower == "bit")
                    {
                        property.SetColumnType("INTEGER");
                    }
                    else if (lower.StartsWith("decimal") || lower.StartsWith("numeric") || lower == "money" || lower == "smallmoney" || lower == "float" || lower == "real")
                    {
                        property.SetColumnType("REAL");
                    }
                    else if (lower == "uniqueidentifier")
                    {
                        property.SetColumnType("TEXT");
                    }
                }
            }
        }
    }
}
