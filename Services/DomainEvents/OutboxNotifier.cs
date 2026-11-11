using System.Threading;

namespace SailNexus.Services.DomainEvents;

public sealed class OutboxNotifier : IOutboxNotifier
{
    private readonly ManualResetEventSlim _signal = new(initialState: false);

    public WaitHandle WaitHandle => _signal.WaitHandle;

    public void KickDrain() => _signal.Set();

    public void Consume() => _signal.Reset();
}
