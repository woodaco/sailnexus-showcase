using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Services.Configuration;

public sealed class LlmModelAutoConfigurator : ILlmModelAutoConfigurator
{
    private readonly SailboatNexusContext _context;
    private readonly ILlmModelDiscoveryService _discovery;
    private readonly ILlmEmbeddingDimensionDetector _dimensionDetector;
    private readonly ILlmServerModelConfigSync _sync;
    private readonly ILogger<LlmModelAutoConfigurator> _logger;

    public LlmModelAutoConfigurator(
        SailboatNexusContext context,
        ILlmModelDiscoveryService discovery,
        ILlmEmbeddingDimensionDetector dimensionDetector,
        ILlmServerModelConfigSync sync,
        ILogger<LlmModelAutoConfigurator> logger)
    {
        _context = context;
        _discovery = discovery;
        _dimensionDetector = dimensionDetector;
        _sync = sync;
        _logger = logger;
    }

    public async Task<AutoConfigResult> AutoConfigureAsync(bool forceUpdate = false, CancellationToken ct = default)
    {
        var result = new AutoConfigResult();

        try
        {
            var llmConfig = await _context.LlmConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(ct);
            if (llmConfig == null)
            {
                result.Success = false;
                result.Message = "No LlmConfiguration found in database. Run seeding first.";
                return result;
            }

            var configuredTextModel = llmConfig.ModelName;
            var configuredVisionModel = llmConfig.VisionModelName;
            var configuredEmbeddingModel = llmConfig.EmbeddingModelName;

            _logger.LogInformation(
                "Current configuration: Text={TextModel}, Vision={VisionModel}, Embedding={EmbeddingModel}",
                configuredTextModel, configuredVisionModel, configuredEmbeddingModel);

            var discoveredModels = await _discovery.DiscoverModelsAsync(ct);
            result.DiscoveredModels = discoveredModels.Select(m => m.Name).Distinct().ToList();

            if (discoveredModels.Count == 0)
            {
                result.Success = true;
                result.Message = "No LLM servers available or no models installed yet. Python service will download configured models on first use.";
                result.Warnings.Add("No models found on LLM servers - models will be downloaded when needed");
                result.SelectedTextModel = configuredTextModel;
                result.SelectedVisionModel = configuredVisionModel;
                result.SelectedEmbeddingModel = configuredEmbeddingModel;
                result.EmbeddingDimension = llmConfig.EmbeddingDimension;
                return result;
            }

            _logger.LogInformation("Discovered {Count} models across all servers", discoveredModels.Count);

            var hasTextModel = !string.IsNullOrEmpty(configuredTextModel) &&
                               discoveredModels.Any(m => LlmModelClassifier.ModelMatches(m.Name, configuredTextModel));
            var hasVisionModel = !string.IsNullOrEmpty(configuredVisionModel) &&
                                 discoveredModels.Any(m => LlmModelClassifier.ModelMatches(m.Name, configuredVisionModel));
            var hasEmbeddingModel = !string.IsNullOrEmpty(configuredEmbeddingModel) &&
                                    discoveredModels.Any(m => LlmModelClassifier.ModelMatches(m.Name, configuredEmbeddingModel));

            if (!hasTextModel && !string.IsNullOrEmpty(configuredTextModel))
            {
                result.Warnings.Add($"Configured text model '{configuredTextModel}' not installed - Python service will download on first use");
                _logger.LogInformation("Configured text model '{Model}' not installed yet", configuredTextModel);
            }

            if (!hasVisionModel && !string.IsNullOrEmpty(configuredVisionModel))
            {
                result.Warnings.Add($"Configured vision model '{configuredVisionModel}' not installed - Python service will download on first use");
                _logger.LogInformation("Configured vision model '{Model}' not installed yet", configuredVisionModel);
            }

            if (!hasEmbeddingModel && !string.IsNullOrEmpty(configuredEmbeddingModel))
            {
                result.Warnings.Add($"Configured embedding model '{configuredEmbeddingModel}' not installed - Python service will download on first use");
                _logger.LogInformation("Configured embedding model '{Model}' not installed yet", configuredEmbeddingModel);
            }

            result.SelectedTextModel = configuredTextModel;
            result.SelectedVisionModel = configuredVisionModel;
            result.SelectedEmbeddingModel = configuredEmbeddingModel;

            bool configChanged = false;

            if (hasEmbeddingModel && (forceUpdate || llmConfig.EmbeddingDimension == 0))
            {
                var serverWithEmbedding = discoveredModels
                    .FirstOrDefault(m => LlmModelClassifier.ModelMatches(m.Name, configuredEmbeddingModel));

                if (serverWithEmbedding != null)
                {
                    var dimension = await _dimensionDetector.DetectEmbeddingDimensionAsync(
                        serverWithEmbedding.ServerUrl,
                        configuredEmbeddingModel,
                        ct);

                    if (dimension.HasValue && dimension.Value != llmConfig.EmbeddingDimension)
                    {
                        _logger.LogInformation(
                            "Updating embedding dimension from {Old} to {New} for model {Model}",
                            llmConfig.EmbeddingDimension, dimension.Value, configuredEmbeddingModel);

                        llmConfig.EmbeddingDimension = dimension.Value;
                        configChanged = true;
                    }

                    result.EmbeddingDimension = dimension ?? llmConfig.EmbeddingDimension;
                }
            }
            else
            {
                result.EmbeddingDimension = llmConfig.EmbeddingDimension;
            }

            if (configChanged)
            {
                llmConfig.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync(ct);
                _logger.LogInformation("Updated LlmConfiguration");
            }

            result.ModelsConfigured = (await _sync.SyncAsync(discoveredModels, ct)).TotalChanged;

            result.Success = true;
            result.Message = $"Auto-configuration complete. Found {result.DiscoveredModels.Count} installed models.";

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during auto-configuration");
            result.Success = false;
            result.Message = $"Auto-configuration failed: {ex.Message}";
            return result;
        }
    }
}
