using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Services.Extraction;

namespace SailNexus.Data;

/// <summary>
/// One-shot, idempotent cleanup that rewrites Equipment / Electronics / Safety
/// values on existing <c>BoatListings</c> rows into the canonical JSON-array-of-strings
/// form (<c>["Windlass","Bimini"]</c>) expected by the value converter.
///
/// Existing rows may hold any of:
/// <list type="bullet">
///  <item><description><c>[{"description":"..."}]</c> — buggy shape from prior Python normalizer</description></item>
///  <item><description>CSV / plain text from user submissions</description></item>
///  <item><description>Already-canonical <c>["a","b"]</c> — left untouched</description></item>
/// </list>
/// </summary>
public class BoatFeatureListMigrator
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<BoatFeatureListMigrator> _logger;

    public BoatFeatureListMigrator(SailboatNexusContext context, ILogger<BoatFeatureListMigrator> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// Scans all listings with a raw Equipment/Electronics/Safety value and rewrites
    /// any row that isn't already in canonical form. Safe to run repeatedly.
    /// </summary>
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        // Query the raw string values directly via EF.Property so we bypass the
        // value converter on the entity — we need to see the raw DB text to decide
        // whether it's already canonical.
        var connection = _context.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);

        try
        {
            var rowsToFix = new List<(int Id, string? Equipment, string? Electronics, string? Safety)>();

            await using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT Id, Equipment, Electronics, Safety FROM BoatListings " +
                                  "WHERE Equipment IS NOT NULL OR Electronics IS NOT NULL OR Safety IS NOT NULL";
                await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    rowsToFix.Add((
                        reader.GetInt32(0),
                        reader.IsDBNull(1) ? null : reader.GetString(1),
                        reader.IsDBNull(2) ? null : reader.GetString(2),
                        reader.IsDBNull(3) ? null : reader.GetString(3)));
                }
            }

            var updated = 0;
            foreach (var row in rowsToFix)
            {
                var newEquipment = Canonicalize(row.Equipment);
                var newElectronics = Canonicalize(row.Electronics);
                var newSafety = Canonicalize(row.Safety);

                var needsUpdate =
                    !string.Equals(newEquipment, row.Equipment, StringComparison.Ordinal) ||
                    !string.Equals(newElectronics, row.Electronics, StringComparison.Ordinal) ||
                    !string.Equals(newSafety, row.Safety, StringComparison.Ordinal);

                if (!needsUpdate)
                {
                    continue;
                }

                await using var updateCmd = connection.CreateCommand();
                updateCmd.CommandText = "UPDATE BoatListings SET Equipment = @eq, Electronics = @el, Safety = @sa WHERE Id = @id";
                AddParam(updateCmd, "@eq", (object?)newEquipment ?? DBNull.Value);
                AddParam(updateCmd, "@el", (object?)newElectronics ?? DBNull.Value);
                AddParam(updateCmd, "@sa", (object?)newSafety ?? DBNull.Value);
                AddParam(updateCmd, "@id", row.Id);
                await updateCmd.ExecuteNonQueryAsync(cancellationToken);
                updated++;
            }

            if (updated > 0)
            {
                _logger.LogInformation(
                    "BoatFeatureListMigrator: canonicalized {Updated} of {Scanned} boat listing feature rows.",
                    updated, rowsToFix.Count);
            }
            else
            {
                _logger.LogDebug(
                    "BoatFeatureListMigrator: no rows needed cleanup (scanned {Scanned}).",
                    rowsToFix.Count);
            }
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    private static string? Canonicalize(string? raw)
    {
        var parsed = BoatFeatureListSerializer.Deserialize(raw);
        return BoatFeatureListSerializer.Serialize(parsed);
    }

    private static void AddParam(System.Data.Common.DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
