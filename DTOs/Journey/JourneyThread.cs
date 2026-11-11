namespace SailNexus.DTOs.Journey;

/// <summary>
/// A grouped "story arc" — all events that touch a single boat or all events
/// spawned by a single saved search. Threads turn the linear logbook into
/// micro-journeys users can replay individually.
/// </summary>
public class JourneyThread
{
    /// <summary>Stable key: <c>boat:{id}</c> or <c>search:{id}</c>.</summary>
    public string ThreadKey { get; set; } = string.Empty;

    /// <summary><c>boat</c> or <c>search</c>.</summary>
    public string ThreadKind { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    /// <summary>Event ids belonging to this thread, newest first.</summary>
    public List<string> EventIds { get; set; } = new();

    /// <summary>How far along the buyer funnel this particular thread is.</summary>
    public JourneyStageCode? StageCode { get; set; }

    public string Summary { get; set; } = string.Empty;

    public int EventCount { get; set; }
}
