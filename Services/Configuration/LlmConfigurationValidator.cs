using SailNexus.Constants;
using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Configuration;

/// <summary>
/// Validates LLM configuration invariants at the .NET layer before persisting to DB.
/// Runs inside <see cref="ConfigurationManager.UpdateLlmConfigurationAsync"/> and
/// <see cref="ConfigurationManager.ResetLlmConfigurationAsync"/>. Mirrors the Python-side
/// <c>TokenBudget.derive()</c> invariants so bad configs are rejected at write time
/// instead of causing silent clamping at request time.
///
/// The core invariant this enforces is:
///     MaxContentTokens + NumPredict + PromptOverhead + SafetyMargin &lt;= ContextWindowSize
/// where the prompt overhead is the measured cost of the prompt template + schema (currently
/// 2000 tokens — will become a measured value once Phase 2 lands the PromptTemplate entity).
///
/// Any violation throws <see cref="ConfigurationValidationException"/>, which the controller
/// catches and returns as HTTP 400 with the full equation in the error body so operators
/// see exactly which knob is wrong.
/// </summary>
public static class LlmConfigurationValidator
{
    /// <summary>
    /// Token allowance reserved for the prompt template, schema block, and JSON formatting.
    /// Must stay in sync with Python's <c>TokenBudget.derive(prompt_overhead=...)</c> call
    /// inside <c>scraper_service/extraction/llm_processor.py</c>.
    /// This will become a DB-stored measured value once the PromptTemplate entity lands in Phase 2.
    /// </summary>
    public const int PromptOverheadTokens = 2000;

    /// <summary>
    /// Safety margin added on top of the derived budget. Covers tokenizer drift between
    /// tiktoken (used by Python for counting) and the native llama/ollama tokenizers
    /// (used by the actual models). Matches <c>TokenBudget.DEFAULT_SAFETY_MARGIN</c>.
    /// </summary>
    public const int SafetyMarginTokens = 256;

    /// <summary>
    /// Minimum content budget below which the configuration is unusable. Matches
    /// <c>TokenBudget.MIN_USEFUL_CONTENT_TOKENS</c>.
    /// </summary>
    public const int MinUsefulContentTokens = 4096;

    /// <summary>
    /// Validate a proposed update against the current entity state.
    /// </summary>
    /// <param name="request">The update payload. Nullable fields default to the current entity values.</param>
    /// <param name="existing">The current persisted entity. Used to fill in fields the request didn't touch.</param>
    /// <exception cref="ConfigurationValidationException">
    /// Thrown when any invariant is violated. The message contains the full equation and the
    /// offending values so the operator can see exactly what needs to change.
    /// </exception>
    public static void Validate(UpdateLlmConfigurationRequest request, LlmConfiguration existing)
    {
        int contextWindow = request.ContextWindowSize ?? existing.ContextWindowSize;
        int numPredict = request.NumPredict ?? existing.NumPredict;
        // Nullable override — null means "derive at runtime in Python".
        // When null we only validate the derived floor; when set we validate the override.
        int? maxContent = request.MaxContentTokens ?? existing.MaxContentTokens;

        ValidateCore(contextWindow, numPredict, maxContent);
        ValidateAuxFields(request);
    }

    /// <summary>
    /// Validate a fully-built entity after it's been populated from defaults or after a reset.
    /// Used by <c>ResetLlmConfigurationAsync</c> to guarantee the seeded defaults are coherent
    /// before saving — if this ever throws, the defaults in <see cref="LlmDefaults"/> are broken
    /// and must be fixed in code.
    /// </summary>
    public static void ValidateEntity(LlmConfiguration config)
    {
        ValidateCore(config.ContextWindowSize, config.NumPredict, config.MaxContentTokens);
    }

    private static void ValidateCore(int contextWindow, int numPredict, int? maxContentOverride)
    {
        if (contextWindow <= 0)
        {
            throw new ConfigurationValidationException(
                $"ContextWindowSize must be positive, got {contextWindow}.");
        }

        if (numPredict <= 0)
        {
            throw new ConfigurationValidationException(
                $"NumPredict must be positive, got {numPredict}.");
        }

        // The derivable ceiling for content, assuming no override:
        //   available = context - num_predict - overhead - margin
        int available = contextWindow - numPredict - PromptOverheadTokens - SafetyMarginTokens;

        if (available < MinUsefulContentTokens)
        {
            throw new ConfigurationValidationException(
                "Token budget is too small to be useful: "
                + $"ContextWindowSize({contextWindow}) "
                + $"- NumPredict({numPredict}) "
                + $"- PromptOverhead({PromptOverheadTokens}) "
                + $"- SafetyMargin({SafetyMarginTokens}) "
                + $"= {available} tokens available for content, "
                + $"but a minimum of {MinUsefulContentTokens} is required. "
                + $"Reduce NumPredict (currently {numPredict}) "
                + $"or increase ContextWindowSize (currently {contextWindow}).");
        }

        // If an override is set, it must fit in the derivable ceiling.
        if (maxContentOverride.HasValue)
        {
            int overrideValue = maxContentOverride.Value;
            if (overrideValue <= 0)
            {
                throw new ConfigurationValidationException(
                    $"MaxContentTokens override must be positive, got {overrideValue}. "
                    + "Use null to let the Python TokenBudget module derive the value.");
            }

            int total = overrideValue + numPredict + PromptOverheadTokens + SafetyMarginTokens;
            if (total > contextWindow)
            {
                throw new ConfigurationValidationException(
                    "MaxContentTokens override exceeds the context window: "
                    + $"MaxContentTokens({overrideValue}) "
                    + $"+ NumPredict({numPredict}) "
                    + $"+ PromptOverhead({PromptOverheadTokens}) "
                    + $"+ SafetyMargin({SafetyMarginTokens}) "
                    + $"= {total} > ContextWindowSize({contextWindow}). "
                    + $"Reduce MaxContentTokens to at most {available}, "
                    + "or set it to null to let the Python service derive the value.");
            }
        }
    }

    private static void ValidateAuxFields(UpdateLlmConfigurationRequest request)
    {
        if (request.TimeoutSeconds is <= 0)
        {
            throw new ConfigurationValidationException(
                $"TimeoutSeconds must be positive, got {request.TimeoutSeconds}.");
        }

        if (request.Temperature is < 0f or > 2f)
        {
            throw new ConfigurationValidationException(
                $"Temperature must be in [0.0, 2.0], got {request.Temperature}.");
        }

        if (request.TopP is <= 0f or > 1f)
        {
            throw new ConfigurationValidationException(
                $"TopP must be in (0.0, 1.0], got {request.TopP}.");
        }

        if (request.TopK is <= 0)
        {
            throw new ConfigurationValidationException(
                $"TopK must be positive, got {request.TopK}.");
        }

        if (request.EmbeddingDimension is <= 0)
        {
            throw new ConfigurationValidationException(
                $"EmbeddingDimension must be positive, got {request.EmbeddingDimension}.");
        }

        if (request.EmbeddingTimeoutSeconds is <= 0)
        {
            throw new ConfigurationValidationException(
                $"EmbeddingTimeoutSeconds must be positive, got {request.EmbeddingTimeoutSeconds}.");
        }

        if (request.MaxTokens is <= 0)
        {
            throw new ConfigurationValidationException(
                $"MaxTokens must be positive, got {request.MaxTokens}.");
        }

        if (!string.IsNullOrEmpty(request.ServerSelectionStrategy)
            && !Enum.TryParse<LlmServerSelectionStrategy>(request.ServerSelectionStrategy, true, out _))
        {
            throw new ConfigurationValidationException(
                $"ServerSelectionStrategy '{request.ServerSelectionStrategy}' is not a valid value. "
                + $"Valid values: {string.Join(", ", Enum.GetNames<LlmServerSelectionStrategy>())}.");
        }

        if (request.SimilarityFallbackMultiplier is <= 0.0 or > 1.0)
        {
            throw new ConfigurationValidationException(
                $"SimilarityFallbackMultiplier must be in (0.0, 1.0], got {request.SimilarityFallbackMultiplier}. "
                + "Used as the relaxed-retry threshold multiplier for vector similarity queries.");
        }
    }
}

/// <summary>
/// Thrown by <see cref="LlmConfigurationValidator"/> when a configuration update
/// violates an invariant. The controller catches this and returns HTTP 400 with
/// the exception message in the response body — the message is designed to be
/// shown directly to the operator.
/// </summary>
public class ConfigurationValidationException : Exception
{
    public ConfigurationValidationException(string message) : base(message) { }
}
