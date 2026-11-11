using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace SailNexus.Services.Migrations;

/// <summary>
/// Static analyzer that inspects pending EF Core migrations for destructive
/// operations (column/table drops, renames) and refuses to let the host start
/// unless the operator has explicitly opted in via <c>Migrations:AllowDataLoss=true</c>.
///
/// Runs after the database is reachable but BEFORE any auto-apply call to
/// <see cref="DatabaseFacade.MigrateAsync"/>. Bypassed entirely in the
/// <c>Testing</c> ASP.NET environment and when <c>PYTHON_TEST_MODE=true</c>.
/// </summary>
public sealed class MigrationSafetyValidator
{
    public const string AllowDataLossConfigKey = "Migrations:AllowDataLoss";

    private readonly ILogger<MigrationSafetyValidator> _logger;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    public MigrationSafetyValidator(
        ILogger<MigrationSafetyValidator> logger,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        _logger = logger;
        _configuration = configuration;
        _environment = environment;
    }

    /// <summary>
    /// Validates pending migrations on the supplied <paramref name="context"/>.
    /// Throws <see cref="DataLossMigrationException"/> if destructive
    /// operations are pending without the opt-in flag set.
    /// </summary>
    public async Task ValidateAsync(DbContext context, CancellationToken ct = default)
    {
        // Bypass in Testing env / Python test mode — E2E + unit suites manage their own schemas.
        if (_environment.IsEnvironment("Testing"))
        {
            _logger.LogDebug("MigrationSafetyValidator: skipped (Testing environment).");
            return;
        }

        if (string.Equals(
                Environment.GetEnvironmentVariable("PYTHON_TEST_MODE"),
                "true",
                StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogDebug("MigrationSafetyValidator: skipped (PYTHON_TEST_MODE=true).");
            return;
        }

        var contextName = context.GetType().Name;

        IEnumerable<string> pendingNames;
        try
        {
            pendingNames = await context.Database.GetPendingMigrationsAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "MigrationSafetyValidator: could not enumerate pending migrations for {Context}; skipping safety check.",
                contextName);
            return;
        }

        var pendingList = pendingNames.ToList();
        if (pendingList.Count == 0)
        {
            _logger.LogDebug("MigrationSafetyValidator: no pending migrations on {Context}.", contextName);
            return;
        }

        var migrationsAssembly = context.GetService<IMigrationsAssembly>();
        var allMigrations = migrationsAssembly.Migrations;

        var destructive = new List<DestructiveFinding>();

        foreach (var name in pendingList)
        {
            var match = allMigrations.FirstOrDefault(kvp =>
                kvp.Key.Equals(name, StringComparison.Ordinal) ||
                kvp.Key.EndsWith("." + name, StringComparison.Ordinal));

            if (match.Value is null)
            {
                continue;
            }

            Migration migration;
            try
            {
                migration = migrationsAssembly.CreateMigration(match.Value, context.Database.ProviderName!);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "MigrationSafetyValidator: could not instantiate migration {Migration} on {Context}; skipping.",
                    name, contextName);
                continue;
            }

            // Pre-scan UpOperations for reshape pairs — drop+create of the
            // same object name in the same migration is a no-data-loss
            // metadata change (e.g. adding a filter predicate or a covering
            // column to an existing index, replacing a constraint with the
            // same name and shape, etc). Skip those drops when classifying.
            var recreatedIndexes = migration.UpOperations
                .OfType<CreateIndexOperation>()
                .Select(o => (o.Table, o.Name))
                .ToHashSet();
            var recreatedFKs = migration.UpOperations
                .OfType<AddForeignKeyOperation>()
                .Select(o => (o.Table, o.Name))
                .ToHashSet();
            var recreatedPKs = migration.UpOperations
                .OfType<AddPrimaryKeyOperation>()
                .Select(o => (o.Table, o.Name))
                .ToHashSet();
            var recreatedUniques = migration.UpOperations
                .OfType<AddUniqueConstraintOperation>()
                .Select(o => (o.Table, o.Name))
                .ToHashSet();
            var recreatedChecks = migration.UpOperations
                .OfType<AddCheckConstraintOperation>()
                .Select(o => (o.Table, o.Name))
                .ToHashSet();

            foreach (var op in migration.UpOperations)
            {
                if (IsReshapePair(op, recreatedIndexes, recreatedFKs, recreatedPKs, recreatedUniques, recreatedChecks))
                {
                    continue;
                }

                var kind = ClassifyDestructive(op);
                if (kind is null)
                {
                    continue;
                }

                destructive.Add(new DestructiveFinding(
                    Context: contextName,
                    Migration: name,
                    OperationKind: kind,
                    Detail: DescribeOperation(op)));
            }
        }

        if (destructive.Count == 0)
        {
            _logger.LogInformation(
                "MigrationSafetyValidator: {Count} pending migration(s) on {Context} contain no destructive operations.",
                pendingList.Count, contextName);
            return;
        }

        var allowed = _configuration.GetValue<bool>(AllowDataLossConfigKey);

        var report = BuildReport(destructive);

        if (allowed)
        {
            _logger.LogWarning(
                "MigrationSafetyValidator: destructive migration operations detected on {Context} but {Key}=true — proceeding.\n{Report}",
                contextName, AllowDataLossConfigKey, report);
            return;
        }

        _logger.LogCritical(
            "MigrationSafetyValidator: destructive migration operations detected on {Context} and {Key} is not set. Refusing to apply migrations.\n{Report}",
            contextName, AllowDataLossConfigKey, report);

        throw new DataLossMigrationException(contextName, destructive, report);
    }

    /// <summary>
    /// True if <paramref name="op"/> is a Drop* whose object is recreated
    /// (by name + table) elsewhere in the same migration. Such drop+create
    /// pairs are metadata reshapes — adding a filter predicate to an index,
    /// changing a check-constraint expression, etc. — and don't lose row
    /// data.
    /// </summary>
    private static bool IsReshapePair(
        MigrationOperation op,
        HashSet<(string Table, string Name)> recreatedIndexes,
        HashSet<(string Table, string Name)> recreatedFKs,
        HashSet<(string Table, string Name)> recreatedPKs,
        HashSet<(string Table, string Name)> recreatedUniques,
        HashSet<(string Table, string Name)> recreatedChecks) => op switch
    {
        DropIndexOperation o            => recreatedIndexes.Contains((o.Table, o.Name)),
        DropForeignKeyOperation o       => recreatedFKs.Contains((o.Table, o.Name)),
        DropPrimaryKeyOperation o       => recreatedPKs.Contains((o.Table, o.Name)),
        DropUniqueConstraintOperation o => recreatedUniques.Contains((o.Table, o.Name)),
        DropCheckConstraintOperation o  => recreatedChecks.Contains((o.Table, o.Name)),
        _ => false
    };

    private static string? ClassifyDestructive(MigrationOperation op) => op switch
    {
        DropColumnOperation       => "DropColumn",
        DropTableOperation        => "DropTable",
        DropSchemaOperation       => "DropSchema",
        DropPrimaryKeyOperation   => "DropPrimaryKey",
        DropForeignKeyOperation   => "DropForeignKey",
        DropIndexOperation        => "DropIndex",
        DropUniqueConstraintOperation => "DropUniqueConstraint",
        DropCheckConstraintOperation  => "DropCheckConstraint",
        DropSequenceOperation     => "DropSequence",
        RenameColumnOperation     => "RenameColumn",
        RenameTableOperation      => "RenameTable",
        RenameIndexOperation      => "RenameIndex",
        RenameSequenceOperation   => "RenameSequence",
        AlterColumnOperation alter when IsNarrowingAlter(alter) => "AlterColumn(narrowing)",
        _ => null
    };

    private static bool IsNarrowingAlter(AlterColumnOperation alter)
    {
        // Only flag widened-to-narrowed nullability (NOT NULL added on a previously nullable column).
        // Type narrowings would require schema diffing we don't have here; nullability flip is the
        // common silent-data-loss case worth catching.
        return alter.OldColumn is not null
               && alter.OldColumn.IsNullable
               && !alter.IsNullable;
    }

    private static string DescribeOperation(MigrationOperation op) => op switch
    {
        DropColumnOperation o          => $"table={o.Table} column={o.Name}",
        DropTableOperation o           => $"table={o.Name}",
        DropSchemaOperation o          => $"schema={o.Name}",
        DropPrimaryKeyOperation o      => $"table={o.Table} pk={o.Name}",
        DropForeignKeyOperation o      => $"table={o.Table} fk={o.Name}",
        DropIndexOperation o           => $"table={o.Table} index={o.Name}",
        DropUniqueConstraintOperation o=> $"table={o.Table} constraint={o.Name}",
        DropCheckConstraintOperation o => $"table={o.Table} constraint={o.Name}",
        DropSequenceOperation o        => $"sequence={o.Name}",
        RenameColumnOperation o        => $"table={o.Table} {o.Name} -> {o.NewName}",
        RenameTableOperation o         => $"{o.Name} -> {o.NewName}",
        RenameIndexOperation o         => $"table={o.Table} {o.Name} -> {o.NewName}",
        RenameSequenceOperation o      => $"{o.Name} -> {o.NewName}",
        AlterColumnOperation o         => $"table={o.Table} column={o.Name} (NULL -> NOT NULL)",
        _                              => op.GetType().Name
    };

    private static string BuildReport(IReadOnlyList<DestructiveFinding> findings)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"  Detected {findings.Count} destructive operation(s):");
        foreach (var f in findings)
        {
            sb.AppendLine($"    - [{f.Context}] {f.Migration}: {f.OperationKind} ({f.Detail})");
        }
        sb.AppendLine($"  To proceed, set \"{AllowDataLossConfigKey}\": true in configuration");
        sb.Append("  (or env var Migrations__AllowDataLoss=true). Verify backups first.");
        return sb.ToString();
    }

    public sealed record DestructiveFinding(
        string Context,
        string Migration,
        string OperationKind,
        string Detail);
}

/// <summary>
/// Thrown when pending migrations contain destructive operations and the
/// <c>Migrations:AllowDataLoss</c> opt-in flag is not set.
/// </summary>
public sealed class DataLossMigrationException : Exception
{
    public string ContextName { get; }
    public IReadOnlyList<MigrationSafetyValidator.DestructiveFinding> Findings { get; }

    public DataLossMigrationException(
        string contextName,
        IReadOnlyList<MigrationSafetyValidator.DestructiveFinding> findings,
        string report)
        : base($"Refusing to apply migrations on {contextName}: destructive operations pending without {MigrationSafetyValidator.AllowDataLossConfigKey}=true.\n{report}")
    {
        ContextName = contextName;
        Findings = findings;
    }
}
