using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Upsert helpers for <see cref="ModelFileEnginePresence"/> rows, shared
/// between the model-file lifecycle service and any future engine-presence
/// reconciler.
/// </summary>
internal static class ModelFilePresenceHelpers
{
    public static async Task<ModelFileEnginePresence> UpsertPresenceAsync(
        SailboatNexusContext db,
        int modelFileId,
        int engineId,
        ModelFilePresenceStatus status,
        long sizeBytes,
        string? error,
        CancellationToken ct)
    {
        var row = await db.ModelFileEnginePresences
            .FirstOrDefaultAsync(p => p.ModelFileId == modelFileId && p.EngineId == engineId, ct);
        if (row is null)
        {
            row = new ModelFileEnginePresence
            {
                ModelFileId = modelFileId,
                EngineId = engineId,
                Status = status,
                SizeBytes = sizeBytes,
                Error = error,
                SyncedAt = status == ModelFilePresenceStatus.Present ? DateTime.UtcNow : null,
                UpdatedAt = DateTime.UtcNow,
            };
            db.ModelFileEnginePresences.Add(row);
        }
        else
        {
            row.Status = status;
            row.SizeBytes = sizeBytes > 0 ? sizeBytes : row.SizeBytes;
            row.Error = error;
            if (status == ModelFilePresenceStatus.Present) row.SyncedAt = DateTime.UtcNow;
            row.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);
        return row;
    }
}
