using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace SailNexus.Infrastructure.Boot;

/// <summary>
/// Default <see cref="IBootGate"/>. Thread-safe via
/// <see cref="ConcurrentDictionary{TKey,TValue}"/> for signal storage and
/// <see cref="TaskCompletionSource"/> with
/// <see cref="TaskCreationOptions.RunContinuationsAsynchronously"/> for
/// awaiters (so a completion callback never inlines onto the thread that
/// fired the signal). Registered as a singleton.
/// </summary>
public sealed class BootGate : IBootGate
{
    private readonly DateTime _bootStarted = DateTime.UtcNow;
    private readonly BootGateOptions _options;
    private readonly ILogger<BootGate> _logger;

    /// <summary>Backing store. Pre-populated with one TCS per CoreSignal.</summary>
    private readonly ConcurrentDictionary<string, TaskCompletionSource> _signals =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, DateTime> _signalTimes =
        new(StringComparer.OrdinalIgnoreCase);

    public BootGate(IOptions<BootGateOptions> options, ILogger<BootGate> logger)
    {
        _options = options.Value;
        _logger = logger;

        foreach (var name in _options.CoreSignals)
        {
            _signals[name] = NewTcs();
        }

        _logger.LogInformation(
            "BootGate initialized — enabled={Enabled}, coreSignals=[{Signals}], downgradeWarnings={Downgrade}",
            _options.Enabled,
            string.Join(",", _options.CoreSignals),
            _options.DowngradeWarningsDuringGrace);
    }

    public DateTime BootStartedAtUtc => _bootStarted;
    public TimeSpan SinceBoot => DateTime.UtcNow - _bootStarted;

    public BootPhase Phase
    {
        get
        {
            if (_options.CoreSignals.Length == 0) return BootPhase.Ready;
            var signaled = 0;
            foreach (var name in _options.CoreSignals)
            {
                if (IsSignaled(name)) signaled++;
            }
            if (signaled == 0) return BootPhase.Cold;
            if (signaled < _options.CoreSignals.Length) return BootPhase.Warming;
            return BootPhase.Ready;
        }
    }

    public Task WaitForSignalAsync(string name, CancellationToken ct)
    {
        var tcs = _signals.GetOrAdd(name, static _ => NewTcs());
        if (tcs.Task.IsCompleted) return tcs.Task;
        return ct.CanBeCanceled ? tcs.Task.WaitAsync(ct) : tcs.Task;
    }

    public bool IsSignaled(string name) =>
        _signals.TryGetValue(name, out var tcs) && tcs.Task.IsCompletedSuccessfully;

    public void Signal(string name)
    {
        var tcs = _signals.GetOrAdd(name, static _ => NewTcs());
        if (tcs.TrySetResult())
        {
            _signalTimes[name] = DateTime.UtcNow;
            _logger.LogInformation("BootGate signal fired: {Name} (SinceBoot={SinceBoot})", name, SinceBoot);
        }
    }

    public bool IsInGrace(string graceKey)
    {
        if (!_options.Enabled) return false;
        var window = ResolveGrace(graceKey);
        return SinceBoot < window.Initial;
    }

    public bool IsInPerInstanceGrace(string graceKey, DateTime? instanceStartedAtUtc)
    {
        if (!_options.Enabled) return false;
        if (instanceStartedAtUtc is null) return false;
        var window = ResolveGrace(graceKey);
        if (window.PerInstanceLoad is null) return false;
        return (DateTime.UtcNow - instanceStartedAtUtc.Value) < window.PerInstanceLoad.Value;
    }

    public bool ShouldLogAsWarning(string graceKey)
    {
        if (!_options.Enabled) return true;
        if (!_options.DowngradeWarningsDuringGrace) return true;
        return !IsInGrace(graceKey);
    }

    public IReadOnlyDictionary<string, BootSignalStatus> AllSignals
    {
        get
        {
            var snapshot = new Dictionary<string, BootSignalStatus>(_signals.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var (name, tcs) in _signals)
            {
                var signaled = tcs.Task.IsCompletedSuccessfully;
                _signalTimes.TryGetValue(name, out var t);
                snapshot[name] = new BootSignalStatus(signaled, signaled ? t : null);
            }
            return snapshot;
        }
    }

    /// <summary>
    /// Resolve a grace window: explicit key first, then
    /// <see cref="BootGateOptions.DefaultGraceKey"/>, then a built-in default
    /// (1 min) so callers never crash on a missing config entry.
    /// </summary>
    private GraceWindow ResolveGrace(string graceKey)
    {
        if (_options.Grace.TryGetValue(graceKey, out var window)) return window;
        if (_options.Grace.TryGetValue(_options.DefaultGraceKey, out var fallback)) return fallback;
        return new GraceWindow();
    }

    private static TaskCompletionSource NewTcs() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
