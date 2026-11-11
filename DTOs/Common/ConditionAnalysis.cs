using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class BoatConditionAnalysis
{
    public string OverallCondition { get; set; } = "";

    [JsonPropertyName("conditionScore")]
    [Range(0, 100)]
    public int ConditionScore { get; set; }

    public HullConditionDetail HullCondition { get; set; } = new();

    public SailsRiggingDetail SailsRigging { get; set; } = new();

    public EngineConditionDetail EngineCondition { get; set; } = new();

    public ElectronicsDetail Electronics { get; set; } = new();

    public InteriorDetail Interior { get; set; } = new();

    public SystemsDetail Systems { get; set; } = new();

    public decimal EstimatedMaintenanceCost { get; set; }

    public decimal EstimatedUpgradeCost { get; set; }

    public decimal PriceAdjustmentRecommendation { get; set; }

    public string DealQuality { get; set; } = "";

    public List<string> RedFlags { get; set; } = new();

    public List<string> HiddenCosts { get; set; } = new();

    public List<string> NegotiationPoints { get; set; } = new();

    public List<string> InspectionRecommendations { get; set; } = new();

    public MaintenanceScheduleDetail MaintenanceSchedule { get; set; } = new();

    [JsonPropertyName("confidenceScore")]
    [Range(0, 100)]
    public int ConfidenceScore { get; set; }

    public DateTime AnalysisDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// True when the result is a fallback/estimate because the LLM analysis failed.
    /// Callers and UI should treat these values as unreliable.
    /// </summary>
    public bool IsEstimated { get; set; }

}

public class HullConditionDetail
{
    public string OverallRating { get; set; } = "";

    public string Rating { get; set; } = "";

    [JsonPropertyName("structuralIntegrity")]
    [Range(0, 10)]
    public int StructuralIntegrity { get; set; }

    [JsonPropertyName("cosmeticCondition")]
    [Range(0, 10)]
    public int CosmeticCondition { get; set; }

    public List<string> Issues { get; set; } = new();

    public string OsmosisRisk { get; set; } = "";

    public decimal EstimatedRepairCost { get; set; }
}

public class SailsRiggingDetail
{
    public string OverallRating { get; set; } = "";

    public string Rating { get; set; } = "";

    [JsonPropertyName("sailsCondition")]
    [Range(0, 10)]
    public int SailsCondition { get; set; }

    [JsonPropertyName("riggingCondition")]
    [Range(0, 10)]
    public int RiggingCondition { get; set; }

    public List<string> Issues { get; set; } = new();

    public decimal EstimatedReplacementCost { get; set; }
}

public class SailDetail
{
    public string SailType { get; set; } = "";

    public string Condition { get; set; } = "";

    public int Age { get; set; }

    public decimal ReplacementCost { get; set; }
}

public class EngineConditionDetail
{
    public string OverallRating { get; set; } = "";

    public string Rating { get; set; } = "";

    [JsonPropertyName("mechanicalCondition")]
    [Range(0, 10)]
    public int MechanicalCondition { get; set; }

    public string HoursEstimate { get; set; } = "";

    public List<string> Issues { get; set; } = new();

    public decimal EstimatedRepairCost { get; set; }
}

public class ElectronicsDetail
{
    public string OverallRating { get; set; } = "";

    public string Rating { get; set; } = "";

    [JsonPropertyName("functionality")]
    [Range(0, 10)]
    public int Functionality { get; set; }

    [JsonPropertyName("modernization")]
    [Range(0, 10)]
    public int Modernization { get; set; }

    public List<string> Issues { get; set; } = new();

    public decimal EstimatedUpgradeCost { get; set; }
}

public class ElectronicEquipment
{
    public string ItemType { get; set; } = "";

    public string Brand { get; set; } = "";

    public string Model { get; set; } = "";

    public string Condition { get; set; } = "";

    public int Age { get; set; }

    public decimal ReplacementValue { get; set; }
}

public class InteriorDetail
{
    public string OverallRating { get; set; } = "";

    public string Rating { get; set; } = "";

    public decimal EstimatedCost { get; set; }

    public List<string> Issues { get; set; } = new();
}

public class InteriorAreaDetail
{
    public string AreaName { get; set; } = "";

    public string Condition { get; set; } = "";

    public List<string> Issues { get; set; } = new();

    public decimal ImprovementCost { get; set; }
}

public class SystemsDetail
{
    public string OverallRating { get; set; } = "";

    public string Electrical { get; set; } = "";

    public string Plumbing { get; set; } = "";

    public decimal EstimatedSystemsCost { get; set; }

    public List<string> Issues { get; set; } = new();
}

public class HiddenCostItem
{
    public string CostType { get; set; } = "";

    public string Description { get; set; } = "";

    public decimal EstimatedCost { get; set; }

    public string Urgency { get; set; } = "";

    public string RiskLevel { get; set; } = "";
}

public class InspectionItem
{
    public string Area { get; set; } = "";

    public string Priority { get; set; } = "";

    public string SpecialistRequired { get; set; } = "";

    public decimal EstimatedCost { get; set; }

    public string Description { get; set; } = "";
}

public class MaintenanceScheduleDetail
{
    public List<MaintenanceTask> Immediate { get; set; } = new();

    public List<MaintenanceTask> Within6Months { get; set; } = new();

    public List<MaintenanceTask> Within1Year { get; set; } = new();

    public decimal TotalEstimatedCost { get; set; }
}

public class MaintenanceTask
{
    public string Task { get; set; } = "";

    public decimal EstimatedCost { get; set; }

    public string Urgency { get; set; } = "";

    public string Description { get; set; } = "";
}