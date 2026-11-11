using SailNexus.DTOs.Common;

namespace SailNexus.DTOs.Scrapers;

public class TemplateValidationResultDto
{
    public bool IsValid { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public List<ParameterValidationDto> ParameterValidations { get; set; } = new();
    public string? GeneratedConfiguration { get; set; }
    public Dictionary<string, object> ResolvedParameters { get; set; } = new();
}