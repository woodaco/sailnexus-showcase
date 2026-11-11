namespace SailNexus.Models.Configuration;

/// <summary>
/// Strategy for selecting LLM servers from the routing chain.
/// Matches Python ServerSelectionStrategy in llm_server_balancer.py.
/// </summary>
public enum LlmServerSelectionStrategy
{
    /// <summary>Try entries in strict priority order (default)</summary>
    PriorityFailover = 0,
    /// <summary>Rotate across healthy entries</summary>
    RoundRobin = 1,
    /// <summary>Round-robin weighted by priority</summary>
    WeightedRoundRobin = 2,
    /// <summary>Pick entry with lowest load score</summary>
    LeastLoaded = 3,
    /// <summary>Pick entry with fewest active connections</summary>
    LeastConnections = 4,
    /// <summary>Pick entry with fastest recent response time</summary>
    FastestResponse = 5,
    /// <summary>Random selection among healthy entries</summary>
    Random = 6,
}
