using SailNexus.Constants;
using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;
using Xunit;

namespace SailNexus.Tests.Unit.Configuration;

/// <summary>
/// Unit tests for <see cref="LlmConfigurationValidator"/>. These are the guardrail
/// that prevents silent token budget clamping from creeping back into the system.
/// Mirrors the Python <c>tests/test_token_budget.py</c> on the .NET side so both
/// sides of the invariant are independently validated.
/// </summary>
public class LlmConfigurationValidatorTests
{
    private const int Overhead = LlmConfigurationValidator.PromptOverheadTokens;
    private const int Margin = LlmConfigurationValidator.SafetyMarginTokens;

    /// <summary>
    /// Asserts that validation produced no exception. On failure surfaces the
    /// actual exception type + message so the operator does not have to attach
    /// a debugger to find out why a config they expected to be valid threw.
    /// </summary>
    private static void AssertValid(Exception? exception, string scenario)
    {
        Assert.True(
            exception is null,
            $"Expected '{scenario}' to validate cleanly, but got " +
            $"{exception?.GetType().Name}: {exception?.Message}");
    }

    private static LlmConfiguration MakeExisting(
        int contextWindow = 65536,
        int numPredict = 8192,
        int? maxContentTokens = null)
    {
        return new LlmConfiguration
        {
            ContextWindowSize = contextWindow,
            NumPredict = numPredict,
            MaxContentTokens = maxContentTokens,
        };
    }

    // ── Happy path ────────────────────────────────────────────────

    [Fact]
    public void Validate_WithPostFixDefaults_DoesNotThrow()
    {
        // Mirrors the LlmDefaults.cs post-Phase-0 values.
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest();

        var exception = Record.Exception(() =>
            LlmConfigurationValidator.Validate(request, existing));

        AssertValid(exception, "post-fix LlmDefaults values");
    }

    [Fact]
    public void Validate_WithValidOverride_DoesNotThrow()
    {
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest
        {
            ContextWindowSize = 65536,
            NumPredict = 8192,
            MaxContentTokens = 30000,  // well within budget
        };

        var exception = Record.Exception(() =>
            LlmConfigurationValidator.Validate(request, existing));

        AssertValid(exception, "MaxContentTokens=30000 within 65536 window");
    }

    [Fact]
    public void Validate_WithOverrideAtExactBoundary_DoesNotThrow()
    {
        // Max valid override = context - numPredict - overhead - margin
        int max = 65536 - 8192 - Overhead - Margin;
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest
        {
            ContextWindowSize = 65536,
            NumPredict = 8192,
            MaxContentTokens = max,
        };

        var exception = Record.Exception(() =>
            LlmConfigurationValidator.Validate(request, existing));

        AssertValid(
            exception,
            $"MaxContentTokens at exact upper bound ({max} = 65536 - 8192 - {Overhead} - {Margin})");
    }

    [Fact]
    public void ValidateEntity_WithCreateDefault_DoesNotThrow()
    {
        // Guardrail: LlmDefaults.CreateDefault() must produce a valid config.
        // If this test ever fails, someone edited LlmDefaults.cs and re-broke
        // the token budget — fix the defaults in code, not this test.
        var config = LlmDefaults.CreateDefault();

        var exception = Record.Exception(() =>
            LlmConfigurationValidator.ValidateEntity(config));

        AssertValid(
            exception,
            "LlmDefaults.CreateDefault() — if this fails, fix LlmDefaults.cs, not this test");
    }

    // ── Token budget overflow (the Phase 0 bug) ──────────────────

    [Fact]
    public void Validate_WithOldBrokenDefaults_ThrowsWithEquation()
    {
        // The exact trio that was silently clamped by the deleted * 0.7 multiplier.
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest
        {
            ContextWindowSize = 65536,
            NumPredict = 32768,
            MaxContentTokens = 32768,
        };

        var exception = Assert.Throws<ConfigurationValidationException>(() =>
            LlmConfigurationValidator.Validate(request, existing));

        // The error must include the full equation so the operator can see
        // exactly which knob is wrong.
        Assert.True(
            exception.Message.Contains("65536")
            && exception.Message.Contains("32768")
            && exception.Message.Contains("2000"),
            $"Overflow error must cite the full equation (context window 65536, " +
            $"NumPredict 32768, overhead 2000) so operators see which knob is wrong. " +
            $"Actual message: '{exception.Message}'");
    }

    [Fact]
    public void Validate_WithOverrideOnly_ThrowsIfOverflowing()
    {
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest
        {
            MaxContentTokens = 70000,  // larger than the entire window
        };

        var exception = Assert.Throws<ConfigurationValidationException>(() =>
            LlmConfigurationValidator.Validate(request, existing));

        Assert.Contains("MaxContentTokens", exception.Message);
        Assert.Contains("70000", exception.Message);
    }

    [Fact]
    public void Validate_WithTooSmallDerivedBudget_Throws()
    {
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest
        {
            ContextWindowSize = 8192,
            NumPredict = 6000,  // leaves < 4096 for content after overhead + margin
        };

        var exception = Assert.Throws<ConfigurationValidationException>(() =>
            LlmConfigurationValidator.Validate(request, existing));

        Assert.Contains("4096", exception.Message);
    }

    [Fact]
    public void Validate_WithNullOverride_AllowsDerivation()
    {
        // null means "derive at runtime" — this must not be flagged as invalid.
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest
        {
            MaxContentTokens = null,
        };

        var exception = Record.Exception(() =>
            LlmConfigurationValidator.Validate(request, existing));

        AssertValid(exception, "MaxContentTokens=null (derive at runtime) must be allowed");
    }

    [Fact]
    public void Validate_WithZeroOverride_Throws()
    {
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest
        {
            MaxContentTokens = 0,
        };

        var exception = Assert.Throws<ConfigurationValidationException>(() =>
            LlmConfigurationValidator.Validate(request, existing));

        Assert.Contains("positive", exception.Message);
    }

    // ── Auxiliary invariants ──────────────────────────────────────

    [Fact]
    public void Validate_WithNegativeTimeout_Throws()
    {
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest { TimeoutSeconds = -5 };

        var exception = Assert.Throws<ConfigurationValidationException>(() =>
            LlmConfigurationValidator.Validate(request, existing));

        Assert.Contains("TimeoutSeconds", exception.Message);
    }

    [Fact]
    public void Validate_WithZeroTimeout_Throws()
    {
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest { TimeoutSeconds = 0 };

        var exception = Assert.Throws<ConfigurationValidationException>(() =>
            LlmConfigurationValidator.Validate(request, existing));

        Assert.True(
            exception.Message.Contains("TimeoutSeconds", StringComparison.OrdinalIgnoreCase),
            $"Zero timeout must produce an error mentioning 'TimeoutSeconds' so the " +
            $"operator can locate the bad knob. Actual message: '{exception.Message}'");
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(2.1f)]
    public void Validate_WithOutOfRangeTemperature_Throws(float temperature)
    {
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest { Temperature = temperature };

        var exception = Assert.Throws<ConfigurationValidationException>(() =>
            LlmConfigurationValidator.Validate(request, existing));

        Assert.Contains("Temperature", exception.Message);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-0.5f)]
    [InlineData(1.1f)]
    public void Validate_WithOutOfRangeTopP_Throws(float topP)
    {
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest { TopP = topP };

        var exception = Assert.Throws<ConfigurationValidationException>(() =>
            LlmConfigurationValidator.Validate(request, existing));

        Assert.Contains("TopP", exception.Message);
    }

    [Fact]
    public void Validate_WithZeroTopK_Throws()
    {
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest { TopK = 0 };

        var exception = Assert.Throws<ConfigurationValidationException>(() =>
            LlmConfigurationValidator.Validate(request, existing));

        Assert.True(
            exception.Message.Contains("TopK", StringComparison.OrdinalIgnoreCase),
            $"Zero TopK must produce an error mentioning 'TopK'. " +
            $"Actual message: '{exception.Message}'");
    }

    [Fact]
    public void Validate_WithNegativeEmbeddingDimension_Throws()
    {
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest { EmbeddingDimension = -1 };

        var exception = Assert.Throws<ConfigurationValidationException>(() =>
            LlmConfigurationValidator.Validate(request, existing));

        Assert.True(
            exception.Message.Contains("EmbeddingDimension", StringComparison.OrdinalIgnoreCase),
            $"Negative EmbeddingDimension must produce an error mentioning the field. " +
            $"Actual message: '{exception.Message}'");
    }

    [Fact]
    public void Validate_WithBogusServerStrategy_Throws()
    {
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest
        {
            ServerSelectionStrategy = "NotARealStrategy",
        };

        var exception = Assert.Throws<ConfigurationValidationException>(() =>
            LlmConfigurationValidator.Validate(request, existing));

        Assert.Contains("ServerSelectionStrategy", exception.Message);
    }

    [Fact]
    public void Validate_WithValidServerStrategy_DoesNotThrow()
    {
        var existing = MakeExisting();
        var request = new UpdateLlmConfigurationRequest
        {
            ServerSelectionStrategy = "PriorityFailover",
        };

        var exception = Record.Exception(() =>
            LlmConfigurationValidator.Validate(request, existing));

        AssertValid(exception, "ServerSelectionStrategy='PriorityFailover' is a known strategy");
    }

    // ── Partial updates (request fills in from existing) ─────────

    [Fact]
    public void Validate_PartialUpdate_UsesExistingForMissingFields()
    {
        // existing has valid values; request only changes NumPredict to a value
        // that stays within budget → should pass.
        var existing = MakeExisting(contextWindow: 65536, numPredict: 8192);
        var request = new UpdateLlmConfigurationRequest { NumPredict = 10000 };

        var exception = Record.Exception(() =>
            LlmConfigurationValidator.Validate(request, existing));

        AssertValid(
            exception,
            "partial update bumping NumPredict to 10000 stays within the 65536 budget");
    }

    [Fact]
    public void Validate_PartialUpdate_DetectsOverflowUsingExistingOverride()
    {
        // existing has an override at 50000; request bumps NumPredict high enough
        // that the existing override would now overflow → should fail.
        var existing = MakeExisting(
            contextWindow: 65536,
            numPredict: 8192,
            maxContentTokens: 50000);
        var request = new UpdateLlmConfigurationRequest { NumPredict = 20000 };

        var exception = Assert.Throws<ConfigurationValidationException>(() =>
            LlmConfigurationValidator.Validate(request, existing));

        // The validator must combine the request (NumPredict=20000) with the
        // existing override (MaxContentTokens=50000); a stale-input bug that
        // ignored the existing override would silently let this through.
        Assert.True(
            exception.Message.Contains("50000")
            || exception.Message.Contains("MaxContentTokens", StringComparison.OrdinalIgnoreCase),
            $"Partial-update overflow must reference the existing override " +
            $"(MaxContentTokens=50000) so operators see why a small NumPredict change " +
            $"is rejected. Actual message: '{exception.Message}'");
    }
}
