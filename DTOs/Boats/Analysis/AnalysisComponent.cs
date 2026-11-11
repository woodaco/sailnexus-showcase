namespace SailNexus.DTOs.Boats.Analysis;

/// <summary>
/// One of the four AI analysis components run per boat listing. Used as a
/// dictionary key on AIAnalysisBundle.ComponentState and as the payload
/// discriminator on SignalR progress events.
/// </summary>
public enum AnalysisComponent
{
    Condition,
    Market,
    Negotiation,
    Authenticity
}
