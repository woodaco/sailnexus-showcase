namespace SailNexus.Models.LlmTemplates;

public enum LlmTemplateStatus
{
    Generated = 0,
    ValidationPending = 1,
    ValidationInProgress = 2,
    ValidationFailed = 3,
    ValidationSuccessful = 4,
    RequiresRefinement = 5,
    ProductionReady = 6,
    Promoted = 7,
    Deprecated = 8,
    Archived = 9
}
