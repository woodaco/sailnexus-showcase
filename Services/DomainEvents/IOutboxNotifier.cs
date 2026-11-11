using System.Threading;

namespace SailNexus.Services.DomainEvents;

/// <summary>
/// Cross-process signal that lets a caller wake the alert matcher immediately
/// after staging a domain event, instead of waiting for the matcher's next
/// polling tick. This preserves the sub-second latency characteristic of the
/// legacy <c>NotificationService.ProcessImmediatePriceChangeAsync</c> fast path.
///
/// Backed by a <see cref="ManualResetEventSlim"/>. Registered as a singleton.
/// The matcher service (Phase C) waits on <see cref="WaitHandle"/> with a
/// polling timeout; callers invoke <see cref="KickDrain"/> after their
/// <c>SaveChangesAsync</c> to set the signal.
/// </summary>
public interface IOutboxNotifier
{
    /// <summary>
    /// Signal that new outbox rows are ready. Idempotent — multiple calls
    /// before the matcher picks up collapse to a single wake.
    /// </summary>
    void KickDrain();

    /// <summary>
    /// The wait handle the matcher blocks on.
    /// </summary>
    WaitHandle WaitHandle { get; }

    void Consume();
}
