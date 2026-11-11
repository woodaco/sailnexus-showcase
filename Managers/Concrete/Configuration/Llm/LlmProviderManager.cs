// ILlmProviderManager implementation extracted from the
// ConfigurationManager god-class as part of T-0688 (Wave F sub-slice 1).
// Body identical to the original ConfigurationManager.Llm.cs partial;
// only the DI surface is narrowed.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;

namespace SailNexus.Managers.Concrete.Configuration.Llm;

public sealed class LlmProviderManager : ILlmProviderManager
{
    private readonly SailboatNexusContext _context;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<LlmProviderManager> _logger;

    public LlmProviderManager(
        SailboatNexusContext context,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<LlmProviderManager> logger)
    {
        _context = context;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<List<LlmProvider>> GetAllLlmProvidersAsync(CancellationToken cancellationToken = default)
    {
        return await _context.LlmProviders
            .Include(p => p.AvailableModels)
            .OrderBy(p => p.Priority)
            .ThenBy(p => p.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<LlmProvider?> GetLlmProviderAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.LlmProviders
            .Include(p => p.AvailableModels)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task<LlmProvider?> GetDefaultLlmProviderAsync(CancellationToken cancellationToken = default)
    {
        // First try to find one marked as default
        var provider = await _context.LlmProviders
            .Include(p => p.AvailableModels)
            .Where(p => p.IsEnabled && p.IsDefault)
            .FirstOrDefaultAsync(cancellationToken);

        // If no default, get the one with lowest priority
        provider ??= await _context.LlmProviders
            .Include(p => p.AvailableModels)
            .Where(p => p.IsEnabled)
            .OrderBy(p => p.Priority)
            .FirstOrDefaultAsync(cancellationToken);

        return provider;
    }

    public async Task<LlmProvider> CreateLlmProviderAsync(CreateLlmProviderRequest request, CancellationToken cancellationToken = default)
    {
        // Parse provider type
        if (!Enum.TryParse<LlmProviderType>(request.ProviderType, true, out var providerType))
        {
            providerType = LlmProviderType.Local;
        }

        var provider = new LlmProvider
        {
            Name = request.Name,
            ProviderType = providerType,
            BaseUrl = request.BaseUrl,
            ApiKeyConfigKey = request.ApiKeyConfigKey,
            IsEnabled = request.IsEnabled ?? true,
            IsDefault = request.IsDefault ?? false,
            Priority = request.Priority ?? 10,
            DefaultModelId = request.DefaultModelId,
            OrganizationId = request.OrganizationId,
            AzureDeploymentName = request.AzureDeploymentName,
            AzureApiVersion = request.AzureApiVersion,
            RateLimitRequestsPerMinute = request.RateLimitRequestsPerMinute,
            RateLimitTokensPerMinute = request.RateLimitTokensPerMinute,
            DefaultInputCostPer1k = request.DefaultInputCostPer1k,
            DefaultOutputCostPer1k = request.DefaultOutputCostPer1k,
            MaxRetries = request.MaxRetries ?? 3,
            TimeoutSeconds = request.TimeoutSeconds ?? 120,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        // If setting as default, unset other defaults
        if (provider.IsDefault)
        {
            await _context.LlmProviders
                .Where(p => p.IsDefault)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsDefault, false), cancellationToken);
        }

        _context.LlmProviders.Add(provider);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Created LLM provider: {Name} ({Type})", provider.Name, provider.ProviderType);

        return provider;
    }

    public async Task<LlmProvider> UpdateLlmProviderAsync(int id, UpdateLlmProviderRequest request, CancellationToken cancellationToken = default)
    {
        var provider = await _context.LlmProviders.FindAsync(new object[] { id }, cancellationToken);
        if (provider == null)
        {
            throw new ArgumentException($"LLM provider with ID {id} not found");
        }

        if (request.Name != null) provider.Name = request.Name;
        if (request.BaseUrl != null) provider.BaseUrl = request.BaseUrl;
        if (request.IsEnabled.HasValue) provider.IsEnabled = request.IsEnabled.Value;
        if (request.Priority.HasValue) provider.Priority = request.Priority.Value;
        if (request.DefaultModelId != null) provider.DefaultModelId = request.DefaultModelId;
        if (request.OrganizationId != null) provider.OrganizationId = request.OrganizationId;
        if (request.AzureDeploymentName != null) provider.AzureDeploymentName = request.AzureDeploymentName;
        if (request.AzureApiVersion != null) provider.AzureApiVersion = request.AzureApiVersion;
        if (request.RateLimitRequestsPerMinute.HasValue) provider.RateLimitRequestsPerMinute = request.RateLimitRequestsPerMinute;
        if (request.RateLimitTokensPerMinute.HasValue) provider.RateLimitTokensPerMinute = request.RateLimitTokensPerMinute;
        if (request.DefaultInputCostPer1k.HasValue) provider.DefaultInputCostPer1k = request.DefaultInputCostPer1k;
        if (request.DefaultOutputCostPer1k.HasValue) provider.DefaultOutputCostPer1k = request.DefaultOutputCostPer1k;
        if (request.MaxRetries.HasValue) provider.MaxRetries = request.MaxRetries.Value;
        if (request.TimeoutSeconds.HasValue) provider.TimeoutSeconds = request.TimeoutSeconds.Value;
        if (request.Notes != null) provider.Notes = request.Notes;

        // Handle API key config key update
        if (request.ApiKeyConfigKey != null)
        {
            provider.ApiKeyConfigKey = string.IsNullOrEmpty(request.ApiKeyConfigKey) ? null : request.ApiKeyConfigKey;
        }

        // Handle IsDefault
        if (request.IsDefault.HasValue)
        {
            if (request.IsDefault.Value && !provider.IsDefault)
            {
                // Setting as default - unset other defaults first
                await _context.LlmProviders
                    .Where(p => p.IsDefault && p.Id != id)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsDefault, false), cancellationToken);
            }
            provider.IsDefault = request.IsDefault.Value;
        }

        provider.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Updated LLM provider: {Name}", provider.Name);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return provider;
    }

    public async Task DeleteLlmProviderAsync(int id, CancellationToken cancellationToken = default)
    {
        var provider = await _context.LlmProviders
            .Include(p => p.AvailableModels)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (provider == null)
        {
            throw new ArgumentException($"LLM provider with ID {id} not found");
        }

        // Check if any servers are linked to this provider
        var linkedServers = await _context.LlmServers.CountAsync(s => s.ProviderId == id, cancellationToken);
        if (linkedServers > 0)
        {
            // Unlink servers instead of preventing deletion
            await _context.LlmServers
                .Where(s => s.ProviderId == id)
                .ExecuteUpdateAsync(s => s.SetProperty(srv => srv.ProviderId, (int?)null), cancellationToken);
        }

        _context.LlmProviders.Remove(provider);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Deleted LLM provider: {Name}", provider.Name);
    }

    public async Task<bool> LlmProviderNameExistsAsync(string name, int? excludeId = null, CancellationToken cancellationToken = default)
    {
        var query = _context.LlmProviders.Where(p => p.Name == name);
        if (excludeId.HasValue)
        {
            query = query.Where(p => p.Id != excludeId.Value);
        }
        return await query.AnyAsync(cancellationToken);
    }

    public async Task<LlmProvider> SetDefaultLlmProviderAsync(int id, CancellationToken cancellationToken = default)
    {
        var provider = await _context.LlmProviders.FindAsync(new object[] { id }, cancellationToken);
        if (provider == null)
        {
            throw new ArgumentException($"LLM provider with ID {id} not found");
        }

        // Unset all other defaults
        await _context.LlmProviders
            .Where(p => p.IsDefault)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsDefault, false), cancellationToken);

        provider.IsDefault = true;
        provider.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Set LLM provider as default: {Name}", provider.Name);

        return provider;
    }

    public async Task<List<LlmProvider>> GetEnabledLlmProvidersForPythonAsync(CancellationToken cancellationToken = default)
    {
        return await _context.LlmProviders
            .Include(p => p.AvailableModels.Where(m => m.IsEnabled))
            .Where(p => p.IsEnabled)
            .OrderBy(p => p.Priority)
            .ToListAsync(cancellationToken);
    }

    public async Task<LlmProviderModel> UpsertLlmProviderModelAsync(int providerId, UpsertLlmProviderModelRequest request, CancellationToken cancellationToken = default)
    {
        var provider = await _context.LlmProviders.FindAsync(new object[] { providerId }, cancellationToken);
        if (provider == null)
        {
            throw new ArgumentException($"LLM provider with ID {providerId} not found");
        }

        var existingModel = await _context.LlmProviderModels
            .FirstOrDefaultAsync(m => m.ProviderId == providerId && m.ModelId == request.ModelId, cancellationToken);

        if (existingModel != null)
        {
            existingModel.DisplayName = request.DisplayName;
            if (request.Capabilities != null) existingModel.Capabilities = ParseCapabilities(request.Capabilities);
            if (request.ContextWindowSize.HasValue) existingModel.ContextWindowSize = request.ContextWindowSize;
            if (request.MaxOutputTokens.HasValue) existingModel.MaxOutputTokens = request.MaxOutputTokens;
            if (request.InputCostPer1k.HasValue) existingModel.InputCostPer1k = request.InputCostPer1k;
            if (request.OutputCostPer1k.HasValue) existingModel.OutputCostPer1k = request.OutputCostPer1k;
            if (request.IsEnabled.HasValue) existingModel.IsEnabled = request.IsEnabled.Value;
            if (request.IsDefaultText.HasValue) existingModel.IsDefaultText = request.IsDefaultText.Value;
            if (request.IsDefaultVision.HasValue) existingModel.IsDefaultVision = request.IsDefaultVision.Value;
            if (request.IsDefaultEmbedding.HasValue) existingModel.IsDefaultEmbedding = request.IsDefaultEmbedding.Value;
            if (request.Priority.HasValue) existingModel.Priority = request.Priority.Value;
            if (request.EmbeddingDimension.HasValue) existingModel.EmbeddingDimension = request.EmbeddingDimension;
            if (request.Notes != null) existingModel.Notes = request.Notes;
            existingModel.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);
            return existingModel;
        }
        else
        {
            var model = new LlmProviderModel
            {
                ProviderId = providerId,
                ModelId = request.ModelId,
                DisplayName = request.DisplayName,
                Capabilities = ParseCapabilities(request.Capabilities ?? "Text"),
                ContextWindowSize = request.ContextWindowSize,
                MaxOutputTokens = request.MaxOutputTokens,
                InputCostPer1k = request.InputCostPer1k,
                OutputCostPer1k = request.OutputCostPer1k,
                IsEnabled = request.IsEnabled ?? true,
                IsDefaultText = request.IsDefaultText ?? false,
                IsDefaultVision = request.IsDefaultVision ?? false,
                IsDefaultEmbedding = request.IsDefaultEmbedding ?? false,
                Priority = request.Priority ?? 10,
                EmbeddingDimension = request.EmbeddingDimension,
                Notes = request.Notes,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _context.LlmProviderModels.Add(model);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Added model {ModelId} to provider {ProviderId}", model.ModelId, providerId);

            return model;
        }
    }

    public async Task DeleteLlmProviderModelAsync(int providerId, int modelId, CancellationToken cancellationToken = default)
    {
        var model = await _context.LlmProviderModels
            .FirstOrDefaultAsync(m => m.ProviderId == providerId && m.Id == modelId, cancellationToken);

        if (model == null)
        {
            throw new ArgumentException($"Model with ID {modelId} not found for provider {providerId}");
        }

        _context.LlmProviderModels.Remove(model);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Deleted model {ModelId} from provider {ProviderId}", model.ModelId, providerId);
    }

    public async Task<List<LlmProviderModel>> GetLlmProviderModelsAsync(int providerId, CancellationToken cancellationToken = default)
    {
        return await _context.LlmProviderModels
            .Where(m => m.ProviderId == providerId)
            .OrderBy(m => m.DisplayName)
            .ToListAsync(cancellationToken);
    }

    private static LlmModelCapability ParseCapabilities(string capabilities)
    {
        var result = LlmModelCapability.None;
        foreach (var cap in capabilities.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Enum.TryParse<LlmModelCapability>(cap, true, out var parsed))
            {
                result |= parsed;
            }
        }
        return result == LlmModelCapability.None ? LlmModelCapability.Text : result;
    }
}
