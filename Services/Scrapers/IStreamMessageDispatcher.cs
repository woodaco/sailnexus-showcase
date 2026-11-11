namespace SailNexus.Services.Scrapers;

/// <summary>
/// Per-message dispatch surface owned by <see cref="ScraperStreamConsumerService"/>.
/// The hosted-service polling loop calls <see cref="DispatchAsync"/> from
/// inside a per-message DI scope so payload handlers (callback manager,
/// semantic broadcaster, adaptive-learning consumer) can be resolved with
/// the correct scoped lifetime.
///
/// Extracted from the old <c>ScraperStreamConsumerService.Dispatch /
/// Dlq</c> partial pair (T-0688 Wave D) so the hosted service owns
/// polling + ACK + DLQ semantics and the dispatcher owns envelope parsing
/// + per-stream/per-kind routing — same code, separated responsibilities.
///
/// Dispatcher is registered as scoped because it resolves the narrow
/// scraper-callback services (status / semantic / fixture) and other
/// scoped collaborators from the active <see cref="IServiceScope"/>.
/// </summary>
public interface IStreamMessageDispatcher
{
    /// <summary>
    /// Parse the envelope, look up the handler for <paramref name="stream"/>
    /// + <c>kind</c>, and invoke it. Throws on parsing failure or handler
    /// error — the caller (<see cref="ScraperStreamConsumerService.ProcessMessageAsync"/>)
    /// catches and decides whether to ACK, DLQ, or leave pending based on
    /// delivery count.
    /// </summary>
    Task DispatchAsync(
        string stream,
        Dictionary<string, string> fields,
        CancellationToken cancellationToken);
}
