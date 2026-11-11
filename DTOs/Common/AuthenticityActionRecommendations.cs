
namespace SailNexus.DTOs.Common;

public class AuthenticityActionRecommendations
{
    public List<VerificationStep> VerificationSteps { get; set; } = new();

    public List<AuthenticityQuestion> QuestionsToAsk { get; set; } = new();

    public List<DocumentRequest> DocumentsToRequest { get; set; } = new();

    public List<WarningSign> WarningSignsToWatch { get; set; } = new();

    public List<ResearchRecommendation> AdditionalResearch { get; set; } = new();

    public List<ProfessionalServiceRecommendation> ProfessionalServices { get; set; } = new();

    public List<RiskMitigationAction> RiskMitigation { get; set; } = new();

    public AuthenticityDecisionFramework DecisionFramework { get; set; } = new();
}