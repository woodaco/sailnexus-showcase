namespace SailNexus.DTOs.Common;

public class ParameterValidationDto
{
    public string ParameterName { get; set; } = string.Empty;
    public bool IsValid { get; set; }
    public string? Error { get; set; }
    public string? Warning { get; set; }
    public object? ResolvedValue { get; set; }
}