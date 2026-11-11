#nullable enable
using SailNexus.Engines.Abstract;
using SailNexus.Models.Enrichment;
using SailNexus.Services.Enrichment.Sanitization;

namespace SailNexus.Services.Enrichment.Stages;

/// <summary>
/// Generates a factual 2-3 sentence description via the LLM. No fallback
/// template — failure is a proper Fail outcome so the pipeline can retry or
/// dead-letter.
/// </summary>
public sealed class DescriptionStage : IEnrichmentStage
{
    private readonly ILLMEngine _llm;
    private readonly ILogger<DescriptionStage> _logger;
    private readonly TimeSpan _timeout;

    public DescriptionStage(ILLMEngine llm, ILogger<DescriptionStage> logger)
    {
        _llm = llm;
        _logger = logger;
        _timeout = TimeSpan.FromSeconds(60);
    }

    public EnrichmentStage Stage => EnrichmentStage.Description;

    public async Task<StageOutcome> ExecuteAsync(EnrichmentContext ctx, CancellationToken ct)
    {
        if (ctx.ResolvedSpecs is not { } specs)
        {
            return new StageOutcome.Fail("description stage requires resolved specs", Retryable: false);
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(_timeout);

        string text;
        try
        {
            text = await _llm.GenerateTextAsync(
                EnrichmentPrompts.BoatDescription(ctx.WorkingBoat, specs),
                maxTokens: 300,
                temperature: 0.3f,
                cancellationToken: cts.Token);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            return new StageOutcome.Fail("llm generation timed out", Retryable: true);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // External cancellation — surface to the orchestrator, do not convert
            // to a Fail outcome.
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "llm generation failed for job {JobId}", ctx.JobId);
            return new StageOutcome.Fail($"llm generation failed: {ex.Message}", Retryable: true);
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return new StageOutcome.Fail("llm returned empty response", Retryable: true);
        }

        var sanitized = DescriptionSanitizer.Sanitize(text);
        if (string.IsNullOrWhiteSpace(sanitized))
        {
            return new StageOutcome.Fail("llm response contained no usable text after sanitization", Retryable: true);
        }

        ctx.WorkingBoat.HistoricalNotes = sanitized;
        return new StageOutcome.Continue(ctx.WithDescription(sanitized));
    }
}
