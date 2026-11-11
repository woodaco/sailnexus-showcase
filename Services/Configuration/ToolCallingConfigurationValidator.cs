using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Configuration;

/// <summary>
/// Validates tool calling configuration invariants before persisting to DB.
/// Runs inside <see cref="ConfigurationManager.UpdateToolCallingConfigurationAsync"/>
/// and <see cref="ConfigurationManager.ResetToolCallingConfigurationAsync"/>.
///
/// The Python scraper's <c>ToolCallingLoop</c> reads these values on every
/// iteration, so bad config translates directly to silent truncation or runaway
/// iteration counts. This validator catches the worst offenders at write time.
///
/// Any violation throws <see cref="ConfigurationValidationException"/> which the
/// controller catches and returns as HTTP 400 with the full message.
/// </summary>
public static class ToolCallingConfigurationValidator
{
    public const int MinMaxIterations = 1;
    public const int MaxMaxIterations = 20;
    public const int MinMaxToolResultLength = 100;
    public const int MaxMaxToolResultLength = 50000;
    public const int MinVisionMaxTokens = 64;
    public const int MaxVisionMaxTokens = 8192;

    /// <summary>
    /// Validate a proposed update against the current entity state.
    /// Fields not set on the request default to the existing entity's values,
    /// so the invariants are checked against the post-merge shape of the row.
    /// </summary>
    public static void Validate(UpdateToolCallingConfigurationRequest request, ToolCallingConfiguration existing)
    {
        int maxIterations = request.MaxIterations ?? existing.MaxIterations;
        int maxCallsPerIter = request.MaxToolCallsPerIteration ?? existing.MaxToolCallsPerIteration;
        int maxResultLen = request.MaxToolResultLength ?? existing.MaxToolResultLength;
        int visionMaxTokens = request.VisionMaxTokens ?? existing.VisionMaxTokens;

        ValidateCore(maxIterations, maxCallsPerIter, maxResultLen, visionMaxTokens);
    }

    /// <summary>
    /// Validate a fully-built entity after reset. Used to guarantee seeded
    /// defaults are coherent before saving — if this throws, the defaults in
    /// <see cref="ConfigurationManager.CreateDefaultToolCallingConfiguration"/>
    /// are broken and must be fixed in code.
    /// </summary>
    public static void ValidateEntity(ToolCallingConfiguration config)
    {
        ValidateCore(
            config.MaxIterations,
            config.MaxToolCallsPerIteration,
            config.MaxToolResultLength,
            config.VisionMaxTokens);
    }

    private static void ValidateCore(
        int maxIterations,
        int maxToolCallsPerIteration,
        int maxToolResultLength,
        int visionMaxTokens)
    {
        if (maxIterations is < MinMaxIterations or > MaxMaxIterations)
        {
            throw new ConfigurationValidationException(
                $"MaxIterations must be in [{MinMaxIterations}, {MaxMaxIterations}], "
                + $"got {maxIterations}. Values above {MaxMaxIterations} cause unbounded "
                + "tool-calling loops that can't be killed without restarting the service.");
        }

        if (maxToolCallsPerIteration < 1)
        {
            throw new ConfigurationValidationException(
                $"MaxToolCallsPerIteration must be positive, got {maxToolCallsPerIteration}.");
        }

        if (maxToolCallsPerIteration > maxIterations)
        {
            throw new ConfigurationValidationException(
                $"MaxToolCallsPerIteration({maxToolCallsPerIteration}) cannot exceed "
                + $"MaxIterations({maxIterations}). Each iteration invokes at most "
                + "MaxToolCallsPerIteration tools; exceeding the iteration cap means "
                + "the model would emit calls that can never run.");
        }

        if (maxToolResultLength is < MinMaxToolResultLength or > MaxMaxToolResultLength)
        {
            throw new ConfigurationValidationException(
                $"MaxToolResultLength must be in [{MinMaxToolResultLength}, {MaxMaxToolResultLength}] "
                + $"characters, got {maxToolResultLength}. Too low causes silent data loss; "
                + "too high lets a single tool response blow the context window.");
        }

        if (visionMaxTokens is < MinVisionMaxTokens or > MaxVisionMaxTokens)
        {
            throw new ConfigurationValidationException(
                $"VisionMaxTokens must be in [{MinVisionMaxTokens}, {MaxVisionMaxTokens}], "
                + $"got {visionMaxTokens}. Too low truncates image descriptions; "
                + "too high wastes GPU time on every call.");
        }
    }
}
