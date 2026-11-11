#nullable enable
using System.Diagnostics.Metrics;
using SailNexus.Models.Enrichment;

namespace SailNexus.Services.Enrichment;

/// <summary>Canonical metrics for the enrichment pipeline. Exposed on /metrics.</summary>
public sealed class EnrichmentMetrics : IDisposable
{
    public const string MeterName = "SailNexus.Enrichment";

    private const string TagStage = "stage";
    private const string TagOutcome = "outcome";
    private const string TagScope = "scope";
    private const string TagTerminalStatus = "terminal_status";

    private readonly Meter _meter;
    private readonly Histogram<double> _stageDurationMs;
    private readonly Counter<long> _stageTotal;
    private readonly Counter<long> _jobsTotal;
    private readonly Histogram<double> _roundtripMs;
    private readonly Counter<long> _dlqTotal;
    private readonly EnrichmentStageDurationCollector _durationCollector;

    public EnrichmentMetrics(IMeterFactory factory, EnrichmentStageDurationCollector durationCollector)
    {
        _meter = factory.Create(MeterName);
        _stageDurationMs = _meter.CreateHistogram<double>("enrichment_stage_duration_ms", "ms", "Duration of a single enrichment stage");
        _stageTotal = _meter.CreateCounter<long>("enrichment_stage_total", description: "Count of stage completions");
        _jobsTotal = _meter.CreateCounter<long>("enrichment_jobs_total", description: "Count of terminal job outcomes");
        _roundtripMs = _meter.CreateHistogram<double>("enrichment_roundtrip_ms", "ms", "Python round-trip duration");
        _dlqTotal = _meter.CreateCounter<long>("enrichment_dlq_total", description: "Messages moved to DLQ");
        _durationCollector = durationCollector;
    }

    public void RecordStage(EnrichmentStage stage, string outcome, double durationMs)
    {
        _stageDurationMs.Record(durationMs,
            new KeyValuePair<string, object?>(TagStage, stage.ToString()),
            new KeyValuePair<string, object?>(TagOutcome, outcome));
        _stageTotal.Add(1,
            new KeyValuePair<string, object?>(TagStage, stage.ToString()),
            new KeyValuePair<string, object?>(TagOutcome, outcome));

        // Feed the in-process sliding-window collector used by the admin
        // dashboard. Skipped stages (durationMs == 0, outcome == idempotent_skip)
        // are excluded so they don't drag p50 down.
        if (outcome != "idempotent_skip")
        {
            _durationCollector.Record(stage, durationMs);
        }
    }

    public void RecordJob(EnrichmentScope scope, EnrichmentStatus terminal)
    {
        _jobsTotal.Add(1,
            new KeyValuePair<string, object?>(TagScope, scope.ToString()),
            new KeyValuePair<string, object?>(TagTerminalStatus, terminal.ToString()));
    }

    public void RecordRoundtrip(double durationMs) => _roundtripMs.Record(durationMs);

    public void RecordDeadLetter() => _dlqTotal.Add(1);

    public void Dispose() => _meter.Dispose();
}
