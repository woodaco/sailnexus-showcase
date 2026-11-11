namespace SailNexus.DTOs.Scrapers;

public class LearnedRulesResponse
{
    public string Domain { get; set; } = "";
    public int RulesCount { get; set; }
    public List<AvoidSelectorRule> AvoidSelectors { get; set; } = new();
    public List<LearnedValidationRule> ValidationRules { get; set; } = new();
    public List<ParsingRule> ParsingRules { get; set; } = new();
    public List<FallbackRule> FallbackRules { get; set; } = new();
    public DateTime? LastUpdated { get; set; }
}

public class AvoidSelectorRule
{
    public string FieldName { get; set; } = "";
    public string Selector { get; set; } = "";
    public string Reason { get; set; } = "";
    public double Confidence { get; set; }
}

public class LearnedValidationRule
{
    public string FieldName { get; set; } = "";
    public string? ConfigJson { get; set; }
    public string Reason { get; set; } = "";
}

public class ParsingRule
{
    public string FieldName { get; set; } = "";
    public string RuleType { get; set; } = "";
    public string? ConfigJson { get; set; }
    public string Reason { get; set; } = "";
}

public class FallbackRule
{
    public string FieldName { get; set; } = "";
    public string? ConfigJson { get; set; }
    public string Reason { get; set; } = "";
}
