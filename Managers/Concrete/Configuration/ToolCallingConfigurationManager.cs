using SailNexus.Constants;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;
using System.Text.Json;

namespace SailNexus.Managers.Concrete.Configuration;

/// <summary>
/// Owns the ToolCallingConfiguration row — behavior-preserving lift of
/// <c>ConfigurationManager.Tooling.cs</c>'s ToolCallingConfiguration
/// surface from the partial-class god as part of T-0688
/// (Wave F sub-slice 2 — Config family).
/// </summary>
public sealed class ToolCallingConfigurationManager : IToolCallingConfigurationManager
{
    // Default tool calling model patterns — used to seed
    // ToolCallingConfiguration.ToolCallingModelPatterns on first read.
    private static readonly string[] DefaultToolCallingPatterns = new[]
    {
        "llama3", "mistral", "mixtral", "qwen2", "qwen3",
        "command-r", "firefunction", "granite", "hermes"
    };

    private readonly SailboatNexusContext _context;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<ToolCallingConfigurationManager> _logger;

    public ToolCallingConfigurationManager(
        SailboatNexusContext context,
        IDatabaseConfigurationProvider configProvider,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<ToolCallingConfigurationManager> logger)
    {
        _context = context;
        _configProvider = configProvider;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<ToolCallingConfiguration> GetToolCallingConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.ToolCallingConfigurations
            .OrderBy(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = CreateDefaultToolCallingConfiguration();
            _context.ToolCallingConfigurations.Add(config);
            await _context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Created default tool calling configuration");
        }

        return config;
    }

    public async Task<ToolCallingConfiguration> UpdateToolCallingConfigurationAsync(UpdateToolCallingConfigurationRequest request, string? userName, CancellationToken cancellationToken = default)
    {
        var config = await _context.ToolCallingConfigurations
            .OrderBy(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = CreateDefaultToolCallingConfiguration();
            _context.ToolCallingConfigurations.Add(config);
        }

        // Validate the proposed change before mutating the entity. Throws
        // ConfigurationValidationException on any invariant violation — caught
        // by the controller and returned as HTTP 400.
        ToolCallingConfigurationValidator.Validate(request, config);

        // Update only provided fields - Global Settings
        if (request.IsEnabled.HasValue)
            config.IsEnabled = request.IsEnabled.Value;
        if (request.MaxIterations.HasValue)
            config.MaxIterations = Math.Clamp(request.MaxIterations.Value, 1, 20);
        if (request.MaxToolCallsPerIteration.HasValue)
            config.MaxToolCallsPerIteration = Math.Clamp(request.MaxToolCallsPerIteration.Value, 1, 20);
        if (request.MaxToolResultLength.HasValue)
            config.MaxToolResultLength = Math.Clamp(request.MaxToolResultLength.Value, 100, 50000);
        if (request.VisionMaxTokens.HasValue)
            config.VisionMaxTokens = Math.Clamp(request.VisionMaxTokens.Value, 64, 8192);
        if (request.ToolTimeoutSeconds.HasValue)
            config.ToolTimeoutSeconds = Math.Clamp(request.ToolTimeoutSeconds.Value, 5, 300);
        if (request.RateLimitDelayMs.HasValue)
            config.RateLimitDelayMs = Math.Clamp(request.RateLimitDelayMs.Value, 100, 10000);
        if (request.MaxResultsPerTool.HasValue)
            config.MaxResultsPerTool = Math.Clamp(request.MaxResultsPerTool.Value, 1, 20);

        // Individual Tool Enable/Disable
        if (request.WebSearchEnabled.HasValue)
            config.WebSearchEnabled = request.WebSearchEnabled.Value;
        if (request.ForumsSearchEnabled.HasValue)
            config.ForumsSearchEnabled = request.ForumsSearchEnabled.Value;
        if (request.ReviewsSearchEnabled.HasValue)
            config.ReviewsSearchEnabled = request.ReviewsSearchEnabled.Value;
        if (request.ManufacturerSearchEnabled.HasValue)
            config.ManufacturerSearchEnabled = request.ManufacturerSearchEnabled.Value;
        if (request.HistorySearchEnabled.HasValue)
            config.HistorySearchEnabled = request.HistorySearchEnabled.Value;
        if (request.MarketDataSearchEnabled.HasValue)
            config.MarketDataSearchEnabled = request.MarketDataSearchEnabled.Value;

        // Configurable Sources
        if (request.ForumDomains != null)
            config.ForumDomains = SanitizeDomainList(request.ForumDomains);
        if (request.ForumSourcesJson != null)
            config.ForumSourcesJson = ValidateAndSanitizeJson(request.ForumSourcesJson);
        if (request.PublicationDomains != null)
            config.PublicationDomains = SanitizeDomainList(request.PublicationDomains);
        if (request.PublicationSourcesJson != null)
            config.PublicationSourcesJson = ValidateAndSanitizeJson(request.PublicationSourcesJson);
        if (request.MarketDomains != null)
            config.MarketDomains = SanitizeDomainList(request.MarketDomains);

        // Search Engine
        if (request.SearxngBaseUrl != null)
            config.SearxngBaseUrl = request.SearxngBaseUrl.Trim();

        // Search Behavior
        if (request.UserAgent != null)
            config.UserAgent = request.UserAgent.Trim();
        if (request.FetchPageContent.HasValue)
            config.FetchPageContent = request.FetchPageContent.Value;
        if (request.MaxPageContentLength.HasValue)
            config.MaxPageContentLength = Math.Clamp(request.MaxPageContentLength.Value, 1000, 50000);

        // Model Settings
        if (request.ToolCallingModelPatterns != null)
            config.ToolCallingModelPatterns = SanitizeModelPatternList(request.ToolCallingModelPatterns);
        if (request.RequireCompatibleModel.HasValue)
            config.RequireCompatibleModel = request.RequireCompatibleModel.Value;

        // Logging
        if (request.DetailedLoggingEnabled.HasValue)
            config.DetailedLoggingEnabled = request.DetailedLoggingEnabled.Value;
        if (request.LogToolArguments.HasValue)
            config.LogToolArguments = request.LogToolArguments.Value;
        if (request.LogToolResults.HasValue)
            config.LogToolResults = request.LogToolResults.Value;

        config.UpdatedAt = DateTime.UtcNow;
        config.UpdatedBy = userName;

        await _context.SaveChangesAsync(cancellationToken);

        _configProvider.InvalidateCache();

        _logger.LogInformation("Tool calling configuration updated by {User}", userName);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    public async Task<ToolCallingConfiguration> ResetToolCallingConfigurationAsync(string? userName, CancellationToken cancellationToken = default)
    {
        var config = await _context.ToolCallingConfigurations
            .OrderBy(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (config != null)
        {
            _context.ToolCallingConfigurations.Remove(config);
        }

        config = CreateDefaultToolCallingConfiguration();
        config.UpdatedBy = userName;

        // Guardrail: if CreateDefaultToolCallingConfiguration ever produces an
        // invalid config (e.g. bad limits combo) this throws loudly at reset
        // time instead of corrupting the DB row.
        ToolCallingConfigurationValidator.ValidateEntity(config);

        _context.ToolCallingConfigurations.Add(config);
        await _context.SaveChangesAsync(cancellationToken);

        _configProvider.InvalidateCache();

        _logger.LogInformation("Tool calling configuration reset to defaults by {User}", userName);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    private static ToolCallingConfiguration CreateDefaultToolCallingConfiguration()
    {
        return new ToolCallingConfiguration
        {
            IsEnabled = true,
            MaxIterations = 5,
            MaxToolCallsPerIteration = 5,
            MaxToolResultLength = 8000,
            VisionMaxTokens = 1024,
            ToolTimeoutSeconds = 30,
            RateLimitDelayMs = 1000,
            MaxResultsPerTool = 5,
            WebSearchEnabled = true,
            ForumsSearchEnabled = true,
            ReviewsSearchEnabled = true,
            ManufacturerSearchEnabled = true,
            HistorySearchEnabled = true,
            MarketDataSearchEnabled = true,
            ForumDomains = "cruisersforum.com,sailnet.com,sailinganarchy.com,goodoldboat.com",
            PublicationDomains = "practical-sailor.com,sailmagazine.com,cruisingworld.com,yachtingworld.com,goodoldboat.com,sailingtoday.co.uk",
            MarketDomains = "yachtworld.com,boats.com,sailboatlistings.com,boattrader.com",
            SearxngBaseUrl = SearxngDefaults.ResolveBaseUrl(),
            UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36",
            FetchPageContent = false,
            MaxPageContentLength = 5000,
            ToolCallingModelPatterns = string.Join(",", DefaultToolCallingPatterns),
            RequireCompatibleModel = true,
            DetailedLoggingEnabled = true,
            LogToolArguments = true,
            LogToolResults = false,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    private static string SanitizeDomainList(string domains)
    {
        if (string.IsNullOrEmpty(domains))
            return "";

        var items = domains
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Select(d => d.ToLowerInvariant().Trim())
            .Distinct();

        return string.Join(",", items);
    }

    private static string SanitizeModelPatternList(string patterns)
    {
        if (string.IsNullOrEmpty(patterns))
            return "";

        var items = patterns
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.ToLowerInvariant().Trim())
            .Distinct();

        return string.Join(",", items);
    }

    private static string? ValidateAndSanitizeJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            return json.Trim();
        }
        catch
        {
            return null;
        }
    }
}
