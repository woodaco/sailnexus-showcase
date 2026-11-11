using SailNexus.Models.Configuration;

namespace SailNexus.Services.Configuration;

/// <summary>
/// Fans out LLM-server configuration + per-server metrics changes over
/// the <c>ScraperHub</c>. Extracted from <c>LlmServerController</c> during
/// the T-0687 split so the new per-resource controllers (Servers,
/// Discovery, Operations, Models) can broadcast without partial-class
/// inheritance.
/// </summary>
public interface ILlmServerBroadcaster
{
    Task BroadcastConfigurationChangeAsync(CancellationToken cancellationToken = default);
    Task BroadcastMetricsUpdateAsync(LlmServer server, CancellationToken cancellationToken = default);
}
