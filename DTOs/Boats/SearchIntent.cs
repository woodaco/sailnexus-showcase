using SailNexus.DTOs.Common;

namespace SailNexus.DTOs.Boats;

public class SearchIntent
{
    public string PrimaryGoal { get; set; } = "";

    public List<PriorityItem> Priorities { get; set; } = new();

    public List<string> DealBreakers { get; set; } = new();

    public List<string> FlexibleCriteria { get; set; } = new();

    public string Urgency { get; set; } = "";

    public string BudgetFlexibility { get; set; } = "";

    public SearchTimeline Timeline { get; set; } = new();

    public List<string> Motivations { get; set; } = new();

    public List<SearchConstraint> Constraints { get; set; } = new();
}