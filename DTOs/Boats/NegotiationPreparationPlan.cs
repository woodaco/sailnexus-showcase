
namespace SailNexus.DTOs.Boats;

public class NegotiationPreparationPlan
{
    public List<ResearchTask> ResearchNeeded { get; set; } = new();

    public List<DocumentRequirement> DocumentsToGather { get; set; } = new();

    public List<QuestionCategory> QuestionsToAsk { get; set; } = new();

    public List<ExpertConsultation> ExpertsToConsult { get; set; } = new();

    public FinancingPreparation FinancingPreparation { get; set; } = new();

    public InspectionStrategy InspectionStrategy { get; set; } = new();

    public PreparationTimeline Timeline { get; set; } = new();
}