namespace SailNexus.Models.Enums;

/// <summary>
/// Lifecycle action recorded for an
/// <see cref="SailNexus.Models.SemanticIntelligence.AdaptiveLearningInsightDismissal"/>
/// row.
///
/// <list type="bullet">
///   <item><see cref="Dismissed"/> — admin clicked Dismiss; row gets
///         <c>ExpiresAt = now + AdaptiveLearningConfiguration.DismissalTtlDays</c>
///         so a still-true signal can re-surface eventually.</item>
///   <item><see cref="Accepted"/> — admin clicked Accept on a recommendation;
///         <c>ExpiresAt = null</c> (permanent suppression — once acted on,
///         don't keep nagging).</item>
///   <item><see cref="CreatedRule"/> — admin opened the Create-Rule modal
///         from an insight and submitted; permanent suppression (the rule
///         exists now).</item>
/// </list>
/// </summary>
public enum LearningInsightAction
{
    Dismissed = 0,
    Accepted = 1,
    CreatedRule = 2,
}
