using System.Text.Json;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// A single GPU (or MIG slice) exposed by a Docker engine. <see cref="Ref"/>
/// is whatever the scheduler passes to Docker's <c>DeviceIDs</c> — "0", "1",
/// or a MIG UUID.
/// </summary>
public record GpuCapacitySlot(string Ref, string Name, long TotalMemoryMB);

/// <summary>
/// Single source of truth for parsing <see cref="Models.Configuration.DockerEngine.GpusJson"/>.
/// Both the scheduler and the controller read from the same shape; never
/// duplicate this parsing.
/// </summary>
public static class GpuInventory
{
    public static IReadOnlyList<GpuCapacitySlot> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "[]")
            return Array.Empty<GpuCapacitySlot>();

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return Array.Empty<GpuCapacitySlot>();

            var list = new List<GpuCapacitySlot>();
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var refKey = ExtractRef(el);
                if (string.IsNullOrEmpty(refKey)) continue;

                var name = el.TryGetProperty("name", out var nameProp)
                    && nameProp.ValueKind == JsonValueKind.String
                        ? nameProp.GetString() ?? ""
                        : "";

                long totalMb = 0;
                if (el.TryGetProperty("totalMemoryMB", out var memProp))
                {
                    if (memProp.ValueKind == JsonValueKind.Number && memProp.TryGetInt64(out var m))
                        totalMb = m;
                    else if (memProp.ValueKind == JsonValueKind.String
                             && long.TryParse(memProp.GetString(), out var ms))
                        totalMb = ms;
                }
                if (totalMb <= 0) continue;

                list.Add(new GpuCapacitySlot(refKey, name, totalMb));
            }
            return list;
        }
        catch
        {
            return Array.Empty<GpuCapacitySlot>();
        }
    }

    private static string? ExtractRef(JsonElement el)
    {
        // MIG UUID wins when present — scheduler passes it straight through.
        if (el.TryGetProperty("migUuid", out var migProp)
            && migProp.ValueKind == JsonValueKind.String)
        {
            var mig = migProp.GetString();
            if (!string.IsNullOrEmpty(mig)) return mig;
        }

        if (!el.TryGetProperty("index", out var idxProp)) return null;
        return idxProp.ValueKind switch
        {
            JsonValueKind.Number when idxProp.TryGetInt32(out var i) => i.ToString(),
            JsonValueKind.String => idxProp.GetString(),
            _ => null,
        };
    }
}
