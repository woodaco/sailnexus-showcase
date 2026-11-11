using System.Threading;

namespace SailNexus.Services.AdaptiveLearning;

/// <summary>
/// In-memory health probe for <see cref="ILearningRulePublisher"/>'s Redis-side
/// reliability. Singleton — observers and publishers share one instance per
/// process so the admin diagnostics endpoint sees the same numbers the
/// publisher writes.
///
/// <para>
/// W4-10 Escalate strategy. The publisher writes to the
/// <c>scraper:learning_rules</c> stream on rule mutations; if Redis is
/// unreachable the publish is lost, and the rule's DB state diverges from
/// the picture downstream consumers (Python-side and the AdaptiveLearningEventConsumer)
/// see. Instead of an outbox table, we surface the divergence loudly:
/// structured error log + metric counter + this in-process tracker the
/// admin UI can poll. Operators see "12 publishes failed in the last
/// hour" and re-broadcast manually (admin tool) or fix the underlying
/// Redis outage.
/// </para>
///
/// <para>
/// Counters reset only on process restart — they're a "since boot" view
/// and pair with the rate metrics emitted via <see cref="Monitoring.IMetricsService"/>.
/// </para>
/// </summary>
public interface ILearningRulePublishHealth
{
    /// <summary>Total successful XADDs since process start.</summary>
    long SuccessCount { get; }

    /// <summary>Total failed XADDs since process start (Redis exceptions).</summary>
    long FailureCount { get; }

    /// <summary>UTC timestamp of the most recent successful publish, or null.</summary>
    DateTime? LastSuccessUtc { get; }

    /// <summary>UTC timestamp of the most recent failed publish, or null.</summary>
    DateTime? LastFailureUtc { get; }

    /// <summary>
    /// Most recent failure's exception message (truncated to 500 chars).
    /// Cleared when a subsequent publish succeeds.
    /// </summary>
    string? LastFailureMessage { get; }

    /// <summary>
    /// Most recent failure's envelope kind (e.g. "rule_proposed"). Cleared
    /// on subsequent success.
    /// </summary>
    string? LastFailureKind { get; }

    /// <summary>Record a successful publish.</summary>
    void RecordSuccess();

    /// <summary>Record a failed publish.</summary>
    void RecordFailure(string kind, Exception ex);

    /// <summary>Snapshot for admin diagnostics endpoint.</summary>
    LearningRulePublishHealthSnapshot Snapshot();
}

public sealed record LearningRulePublishHealthSnapshot(
    long SuccessCount,
    long FailureCount,
    DateTime? LastSuccessUtc,
    DateTime? LastFailureUtc,
    string? LastFailureMessage,
    string? LastFailureKind,
    DateTime AsOfUtc);

/// <summary>
/// Thread-safe in-memory implementation. Uses <see cref="Interlocked"/>
/// counters and a lock for the failure-message string assignment.
/// </summary>
public sealed class LearningRulePublishHealth : ILearningRulePublishHealth
{
    private const int MaxMessageLength = 500;

    private long _successCount;
    private long _failureCount;
    private DateTime? _lastSuccessUtc;
    private DateTime? _lastFailureUtc;
    private string? _lastFailureMessage;
    private string? _lastFailureKind;
    private readonly object _msgLock = new();

    public long SuccessCount => Interlocked.Read(ref _successCount);
    public long FailureCount => Interlocked.Read(ref _failureCount);

    public DateTime? LastSuccessUtc
    {
        get { lock (_msgLock) return _lastSuccessUtc; }
    }

    public DateTime? LastFailureUtc
    {
        get { lock (_msgLock) return _lastFailureUtc; }
    }

    public string? LastFailureMessage
    {
        get { lock (_msgLock) return _lastFailureMessage; }
    }

    public string? LastFailureKind
    {
        get { lock (_msgLock) return _lastFailureKind; }
    }

    public void RecordSuccess()
    {
        Interlocked.Increment(ref _successCount);
        lock (_msgLock)
        {
            _lastSuccessUtc = DateTime.UtcNow;
            // Successful publish clears the last-failure flag so operators
            // can tell "stuck" from "recovered" at a glance.
            _lastFailureMessage = null;
            _lastFailureKind = null;
        }
    }

    public void RecordFailure(string kind, Exception ex)
    {
        Interlocked.Increment(ref _failureCount);
        var msg = ex.Message ?? ex.GetType().Name;
        if (msg.Length > MaxMessageLength) msg = msg[..MaxMessageLength];
        lock (_msgLock)
        {
            _lastFailureUtc = DateTime.UtcNow;
            _lastFailureMessage = msg;
            _lastFailureKind = kind;
        }
    }

    public LearningRulePublishHealthSnapshot Snapshot()
    {
        lock (_msgLock)
        {
            return new LearningRulePublishHealthSnapshot(
                SuccessCount: Interlocked.Read(ref _successCount),
                FailureCount: Interlocked.Read(ref _failureCount),
                LastSuccessUtc: _lastSuccessUtc,
                LastFailureUtc: _lastFailureUtc,
                LastFailureMessage: _lastFailureMessage,
                LastFailureKind: _lastFailureKind,
                AsOfUtc: DateTime.UtcNow);
        }
    }
}
