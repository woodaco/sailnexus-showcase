using FluentValidation;
using SailNexus.DTOs.Python;

namespace SailNexus.Validators.Python;

/// <summary>
/// FluentValidation rules for <see cref="SemanticAnalysisWriteRequest"/> — the strict
/// Python -> .NET writeback contract for SemanticAnalysisResults rows.
/// </summary>
public class SemanticAnalysisWriteRequestValidator : AbstractValidator<SemanticAnalysisWriteRequest>
{
    public SemanticAnalysisWriteRequestValidator()
    {
        RuleFor(x => x.SchemaVersion)
            .NotEmpty()
            .Must(v => v == "v1")
            .WithMessage("SchemaVersion must be 'v1'.");

        RuleFor(x => x.SegmentKey)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Category)
            .MaximumLength(100);

        RuleFor(x => x.InsightsSummary)
            .NotEmpty()
            .MaximumLength(4000);

        RuleFor(x => x.ConfidenceScore)
            .InclusiveBetween(0m, 1m);

        RuleFor(x => x.AnalyzedAt)
            .Must(ts => ts <= DateTime.UtcNow.AddMinutes(5))
            .WithMessage("AnalyzedAt cannot be more than 5 minutes in the future.");

        RuleFor(x => x.ComponentsUsed)
            .Must(l => l != null && l.Count > 0 && l.All(s => !string.IsNullOrEmpty(s) && s.Length <= 100))
            .WithMessage("ComponentsUsed must be non-empty and each entry must be 1..100 chars.");

        RuleFor(x => x.Tags)
            .Must(l => l == null || l.Count <= 50)
            .WithMessage("Tags collection may contain at most 50 items.");

        RuleForEach(x => x.Tags)
            .MaximumLength(100);
    }
}
