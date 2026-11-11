using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Shape of a prospective GPU scheduling decision. <see cref="Feasible"/>
/// false means the scheduler would throw at Allocate time; the caller
/// decides whether to surface <see cref="Reason"/> or retry with different
/// inputs.
/// </summary>
public record GpuPlan(
    bool Feasible,
    string? Reason,
    IReadOnlyList<GpuPlanSlot> Slots);

public record GpuPlanSlot(
    string GpuRef,
    string GpuName,
    long ReservedMemoryMB,
    long FreeAfterMB);

/// <summary>
/// Inputs for a placement decision — a neutral shape so both the live
/// scheduler (passing a <see cref="ManagedLlmInstance"/>) and the preview
/// endpoint (passing a prospective DTO) can call the same planner.
/// </summary>
public record GpuPlanRequest(
    LlmRuntimeVariant Variant,
    long ModelSizeBytes,
    int ContextSize,
    int Parallel,
    int? MainGpuIndex,
    string? TensorSplit,
    string? TensorSplitGpuRefs);

/// <summary>
/// Pure placement math. No DB, no Docker. Given an engine's GPU inventory,
/// the allocations already on it from OTHER instances, and a prospective
/// request, decide where the request lands and how much VRAM it reserves
/// per GPU.
/// </summary>
public static class GpuPlanner
{
    public static GpuPlan Plan(
        GpuPlanRequest request,
        IReadOnlyList<GpuCapacitySlot> gpus,
        IReadOnlyDictionary<string, long> usedByOthers)
    {
        if (request.Variant != LlmRuntimeVariant.Cuda)
        {
            return new GpuPlan(Feasible: true, Reason: null, Slots: Array.Empty<GpuPlanSlot>());
        }

        if (gpus.Count == 0)
        {
            // "Let Docker pick" — same fallback the scheduler takes today.
            // Feasible but with no slot rows; caller won't write allocations.
            return new GpuPlan(
                Feasible: true,
                Reason: "Engine has no GPU capacity data yet (probe pending) — Docker will choose at runtime.",
                Slots: Array.Empty<GpuPlanSlot>());
        }

        var totalMB = EstimateVramMB(request);

        // Tensor-split across a named set of GPUs.
        if (!string.IsNullOrWhiteSpace(request.TensorSplit)
            && !string.IsNullOrWhiteSpace(request.TensorSplitGpuRefs))
        {
            var splits = ParseSplits(request.TensorSplit!);
            var refs = request.TensorSplitGpuRefs!
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (refs.Length != splits.Length)
            {
                return new GpuPlan(Feasible: false,
                    Reason: $"TensorSplit has {splits.Length} values but TensorSplitGpuRefs has {refs.Length}",
                    Slots: Array.Empty<GpuPlanSlot>());
            }
            var sum = 0.0; foreach (var s in splits) sum += s;
            if (sum <= 0)
            {
                return new GpuPlan(Feasible: false,
                    Reason: "TensorSplit values must sum > 0",
                    Slots: Array.Empty<GpuPlanSlot>());
            }

            var slots = new List<GpuPlanSlot>(refs.Length);
            for (var i = 0; i < refs.Length; i++)
            {
                var slice = (long)(totalMB * (splits[i] / sum));
                var gpu = gpus.FirstOrDefault(g => g.Ref == refs[i]);
                if (gpu is null)
                {
                    return new GpuPlan(Feasible: false,
                        Reason: $"Engine has no GPU ref '{refs[i]}'",
                        Slots: Array.Empty<GpuPlanSlot>());
                }
                var free = gpu.TotalMemoryMB - usedByOthers.GetValueOrDefault(refs[i]);
                if (free < slice)
                {
                    return new GpuPlan(Feasible: false,
                        Reason: $"Insufficient VRAM on GPU {refs[i]}: need {slice} MB, {free} MB free",
                        Slots: Array.Empty<GpuPlanSlot>());
                }
                slots.Add(new GpuPlanSlot(refs[i], gpu.Name, slice, free - slice));
            }
            return new GpuPlan(Feasible: true, Reason: null, Slots: slots);
        }

        // Explicit single-GPU pin.
        if (request.MainGpuIndex.HasValue)
        {
            var pinRef = request.MainGpuIndex.Value.ToString();
            var gpu = gpus.FirstOrDefault(g => g.Ref == pinRef);
            if (gpu is null)
            {
                return new GpuPlan(Feasible: false,
                    Reason: $"Engine has no GPU at index {pinRef}",
                    Slots: Array.Empty<GpuPlanSlot>());
            }
            var free = gpu.TotalMemoryMB - usedByOthers.GetValueOrDefault(pinRef);
            if (free < totalMB)
            {
                return new GpuPlan(Feasible: false,
                    Reason: $"Insufficient VRAM on GPU {pinRef}: need {totalMB} MB, {free} MB free",
                    Slots: Array.Empty<GpuPlanSlot>());
            }
            return new GpuPlan(Feasible: true, Reason: null,
                Slots: new[] { new GpuPlanSlot(pinRef, gpu.Name, totalMB, free - totalMB) });
        }

        // Auto: pick the GPU with the most free memory that still fits.
        GpuCapacitySlot? bestGpu = null;
        var bestFree = -1L;
        foreach (var g in gpus)
        {
            var free = g.TotalMemoryMB - usedByOthers.GetValueOrDefault(g.Ref);
            if (free >= totalMB && free > bestFree)
            {
                bestFree = free;
                bestGpu = g;
            }
        }
        if (bestGpu is null)
        {
            var largest = 0L;
            foreach (var g in gpus)
            {
                var f = g.TotalMemoryMB - usedByOthers.GetValueOrDefault(g.Ref);
                if (f > largest) largest = f;
            }
            return new GpuPlan(Feasible: false,
                Reason: $"Insufficient GPU memory: need {totalMB} MB, largest free slot is {largest} MB",
                Slots: Array.Empty<GpuPlanSlot>());
        }

        return new GpuPlan(Feasible: true, Reason: null,
            Slots: new[] { new GpuPlanSlot(bestGpu.Ref, bestGpu.Name, totalMB, bestFree - totalMB) });
    }

    /// <summary>
    /// Rough VRAM estimate matching the historical GpuScheduler formula:
    /// model file size × 1.2 + (context × parallel × 2) / 1024 KV cache.
    /// Local-disk imports may have size 0 — fall back to a 4 GB guess.
    /// </summary>
    public static long EstimateVramMB(GpuPlanRequest request)
    {
        var modelMB = request.ModelSizeBytes > 0
            ? (long)Math.Ceiling(request.ModelSizeBytes * 1.2 / 1_048_576.0)
            : 4096;
        var kvMB = (long)Math.Ceiling(
            request.ContextSize * Math.Max(1, request.Parallel) * 2.0 / 1024);
        return modelMB + kvMB;
    }

    public static GpuPlanRequest FromInstance(ManagedLlmInstance instance) => new(
        Variant: instance.Variant,
        ModelSizeBytes: instance.LlmModelFile?.SizeBytes ?? 0,
        ContextSize: instance.ContextSize,
        Parallel: instance.Parallel,
        MainGpuIndex: instance.MainGpuIndex,
        TensorSplit: instance.TensorSplit,
        TensorSplitGpuRefs: instance.TensorSplitGpuRefs);

    private static double[] ParseSplits(string csv)
    {
        var parts = csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var result = new double[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            result[i] = double.TryParse(parts[i],
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out var v) ? v : 0;
        }
        return result;
    }
}
