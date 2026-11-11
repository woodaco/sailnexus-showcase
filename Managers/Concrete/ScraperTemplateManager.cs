using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Scrapers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SailNexus.Managers.Concrete;

public class ScraperTemplateManager : IScraperTemplateManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<ScraperTemplateManager> _logger;

    public ScraperTemplateManager(
        SailboatNexusContext context,
        ILogger<ScraperTemplateManager> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<ScraperTemplateDto> GetTemplateAsync(int id, CancellationToken cancellationToken = default)
    {
        var template = await _context.ScraperTemplates
            .Include(t => t.Parameters)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (template == null)
            throw new ArgumentException($"Template with ID {id} not found");

        return MapToDto(template);
    }

    public async Task<TemplateSearchResultDto> SearchTemplatesAsync(TemplateSearchRequest request, CancellationToken cancellationToken = default)
    {
        var query = _context.ScraperTemplates
            .Include(t => t.Parameters)
            .Where(t => t.IsActive)
            .AsQueryable();

        if (!string.IsNullOrEmpty(request.Query))
        {
            query = query.Where(t => t.Name.Contains(request.Query) ||
                                     t.Description.Contains(request.Query) ||
                                     t.Tags.Contains(request.Query));
        }


        if (request.DifficultyLevel.HasValue)
        {
            query = query.Where(t => t.DifficultyLevel == request.DifficultyLevel.Value);
        }

        if (request.IsBuiltIn.HasValue)
        {
            query = query.Where(t => t.IsBuiltIn == request.IsBuiltIn.Value);
        }

        if (request.Tags.Count > 0)
        {
            foreach (var tag in request.Tags)
            {
                query = query.Where(t => t.Tags.Contains(tag));
            }
        }

        var totalCount = await query.CountAsync(cancellationToken);

        query = request.SortBy.ToLower() switch
        {
            "name" => request.SortOrder.ToLower() == "desc" ? query.OrderByDescending(t => t.Name) : query.OrderBy(t => t.Name),
            "createdat" => request.SortOrder.ToLower() == "desc" ? query.OrderByDescending(t => t.CreatedAt) : query.OrderBy(t => t.CreatedAt),
            "difficulty" => request.SortOrder.ToLower() == "desc" ? query.OrderByDescending(t => t.DifficultyLevel) : query.OrderBy(t => t.DifficultyLevel),
            _ => query.OrderBy(t => t.Name)
        };

        var templates = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var difficultyLevelCounts = await _context.ScraperTemplates
            .Where(t => t.IsActive)
            .GroupBy(t => t.DifficultyLevel)
            .ToDictionaryAsync(g => g.Key.ToString(), g => g.Count(), cancellationToken);

        var availableTags = await _context.ScraperTemplates
            .Where(t => t.IsActive && !string.IsNullOrEmpty(t.Tags))
            .Select(t => t.Tags)
            .ToListAsync(cancellationToken);

        var uniqueTags = availableTags
            .SelectMany(tags => tags.Split(','))
            .Select(tag => tag.Trim())
            .Distinct()
            .OrderBy(tag => tag)
            .ToList();

        return new TemplateSearchResultDto
        {
            Templates = templates.Select(MapToDto).ToList(),
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalPages = (int)Math.Ceiling((double)totalCount / request.PageSize),
            DifficultyLevelCounts = difficultyLevelCounts,
            AvailableTags = uniqueTags
        };
    }

    public async Task<ScraperTemplateDto> CreateTemplateAsync(CreateScraperTemplateRequest request, string userId, CancellationToken cancellationToken = default)
    {
        var template = new ScraperTemplate
        {
            Name = request.Name,
            Description = request.Description,
            ConfigurationJson = request.ConfigurationJson,
            IconUrl = request.IconUrl,
            Tags = request.Tags,
            DifficultyLevel = request.DifficultyLevel,
            IsBuiltIn = false,
            IsActive = request.IsActive,
            CreatedBy = userId,
            UpdatedBy = userId,
            PreviewUrl = request.PreviewUrl,
            DocumentationUrl = request.DocumentationUrl,
            Version = request.Version,
            SupportedFeaturesList = request.SupportedFeatures,
            Parameters = request.Parameters.Select(p => new ScraperTemplateParameter
            {
                Name = p.Name,
                DisplayName = p.DisplayName,
                Description = p.Description,
                Type = p.Type,
                IsRequired = p.IsRequired,
                DefaultValue = p.DefaultValue,
                ValidationRegex = p.ValidationRegex,
                ValidationMessage = p.ValidationMessage,
                MinValue = p.MinValue,
                MaxValue = p.MaxValue,
                AllowedValuesList = p.AllowedValues,
                HelpText = p.HelpText,
                DisplayOrder = p.DisplayOrder,
                Group = p.Group,
                IsAdvanced = p.IsAdvanced,
                PlaceholderText = p.PlaceholderText
            }).ToList()
        };

        _context.ScraperTemplates.Add(template);
        await _context.SaveChangesAsync(cancellationToken);

        return MapToDto(template);
    }

    public async Task<ScraperTemplateDto> UpdateTemplateAsync(int id, UpdateScraperTemplateRequest request, string userId, CancellationToken cancellationToken = default)
    {
        var template = await _context.ScraperTemplates
            .Include(t => t.Parameters)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (template == null)
            throw new ArgumentException($"Template with ID {id} not found");

        if (template.IsBuiltIn)
            throw new InvalidOperationException("Cannot modify built-in templates");

        if (!string.IsNullOrEmpty(request.Name))
            template.Name = request.Name;
        if (!string.IsNullOrEmpty(request.Description))
            template.Description = request.Description;
        if (!string.IsNullOrEmpty(request.ConfigurationJson))
            template.ConfigurationJson = request.ConfigurationJson;
        if (request.IconUrl != null)
            template.IconUrl = request.IconUrl;
        if (request.Tags != null)
            template.Tags = request.Tags;
        if (request.DifficultyLevel.HasValue)
            template.DifficultyLevel = request.DifficultyLevel.Value;
        if (request.IsActive.HasValue)
            template.IsActive = request.IsActive.Value;
        if (request.PreviewUrl != null)
            template.PreviewUrl = request.PreviewUrl;
        if (request.DocumentationUrl != null)
            template.DocumentationUrl = request.DocumentationUrl;
        if (request.Version != null)
            template.Version = request.Version;
        if (request.SupportedFeatures != null)
            template.SupportedFeaturesList = request.SupportedFeatures;

        template.UpdatedBy = userId;
        template.UpdatedAt = DateTime.UtcNow;

        if (request.Parameters != null)
        {
            _context.ScraperTemplateParameters.RemoveRange(template.Parameters);
            template.Parameters = request.Parameters.Select(p => new ScraperTemplateParameter
            {
                ScraperTemplateId = template.Id,
                Name = p.Name,
                DisplayName = p.DisplayName,
                Description = p.Description,
                Type = p.Type,
                IsRequired = p.IsRequired,
                DefaultValue = p.DefaultValue,
                ValidationRegex = p.ValidationRegex,
                ValidationMessage = p.ValidationMessage,
                MinValue = p.MinValue,
                MaxValue = p.MaxValue,
                AllowedValuesList = p.AllowedValues,
                HelpText = p.HelpText,
                DisplayOrder = p.DisplayOrder,
                Group = p.Group,
                IsAdvanced = p.IsAdvanced,
                PlaceholderText = p.PlaceholderText
            }).ToList();
        }

        await _context.SaveChangesAsync(cancellationToken);

        return MapToDto(template);
    }

    public async Task<bool> DeleteTemplateAsync(int id, CancellationToken cancellationToken = default)
    {
        var template = await _context.ScraperTemplates.FindAsync(id, cancellationToken);
        if (template == null)
            return false;

        if (template.IsBuiltIn)
            throw new InvalidOperationException("Cannot delete built-in templates");

        _context.ScraperTemplates.Remove(template);
        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<ScraperConfiguration> CreateScraperFromTemplateAsync(CreateScraperFromTemplateRequest request, string userId, CancellationToken cancellationToken = default)
    {
        var template = await _context.ScraperTemplates
            .Include(t => t.Parameters)
            .FirstOrDefaultAsync(t => t.Id == request.TemplateId, cancellationToken);

        if (template == null)
            throw new ArgumentException($"Template with ID {request.TemplateId} not found");

        var validationResult = await ValidateTemplateAsync(request.TemplateId, request.ParameterValues);
        if (!validationResult.IsValid)
            throw new ArgumentException($"Template validation failed: {string.Join(", ", validationResult.Errors)}");

        var generatedConfig = await GenerateConfigurationFromTemplateAsync(request.TemplateId, request.ParameterValues);

        var scraperConfig = new ScraperConfiguration
        {
            Name = request.Name,
            Description = request.Description,
            TargetUrl = request.TargetUrl,
            // Note: generatedConfig would need to be parsed into strongly-typed properties
            // For now, leave configuration properties as defaults
            ScheduleCron = request.ScheduleCron,
            IntervalMinutes = (int)request.IntervalMinutes!,
            IsActive = request.IsActive,
            CreatedBy = userId,
            UpdatedBy = userId,
            TimeZone = request.TimeZone
        };

        _context.ScraperConfigurations.Add(scraperConfig);
        await _context.SaveChangesAsync(cancellationToken);

        return scraperConfig;
    }

    public async Task<TemplateValidationResultDto> ValidateTemplateAsync(int templateId, Dictionary<string, object> parameterValues, CancellationToken cancellationToken = default)
    {
        var template = await _context.ScraperTemplates
            .Include(t => t.Parameters)
            .FirstOrDefaultAsync(t => t.Id == templateId, cancellationToken);

        if (template == null)
            throw new ArgumentException($"Template with ID {templateId} not found");

        var result = new TemplateValidationResultDto
        {
            IsValid = true,
            Errors = new List<string>(),
            Warnings = new List<string>(),
            ParameterValidations = new List<ParameterValidationDto>(),
            ResolvedParameters = new Dictionary<string, object>()
        };

        foreach (var parameter in template.Parameters)
        {
            var paramValidation = new ParameterValidationDto
            {
                ParameterName = parameter.Name,
                IsValid = true
            };

            if (parameter.IsRequired && !parameterValues.ContainsKey(parameter.Name))
            {
                paramValidation.IsValid = false;
                paramValidation.Error = $"Required parameter '{parameter.Name}' is missing";
                result.IsValid = false;
            }
            else
            {
                var value = parameterValues.GetValueOrDefault(parameter.Name) ?? parameter.DefaultValue;

                if (value != null)
                {
                    var validationResult = ValidateParameterValue(parameter, value);
                    paramValidation.IsValid = validationResult.IsValid;
                    paramValidation.Error = validationResult.Error;
                    paramValidation.Warning = validationResult.Warning;
                    paramValidation.ResolvedValue = validationResult.ResolvedValue;

                    if (!validationResult.IsValid)
                        result.IsValid = false;

                    if (validationResult.ResolvedValue != null)
                        result.ResolvedParameters[parameter.Name] = validationResult.ResolvedValue;
                }
            }

            result.ParameterValidations.Add(paramValidation);
        }

        if (result.IsValid)
        {
            try
            {
                result.GeneratedConfiguration = await GenerateConfigurationFromTemplateAsync(templateId, parameterValues);
            }
            catch (Exception ex)
            {
                result.IsValid = false;
                result.Errors.Add($"Failed to generate configuration: {ex.Message}");
            }
        }

        return result;
    }

    public async Task<TemplateUsageStatsDto> GetTemplateUsageStatsAsync(int templateId, CancellationToken cancellationToken = default)
    {
        var template = await _context.ScraperTemplates
            .Include(t => t.CreatedScrapers)
            .FirstOrDefaultAsync(t => t.Id == templateId, cancellationToken);

        if (template == null)
            throw new ArgumentException($"Template with ID {templateId} not found");

        var usageCount = template.CreatedScrapers.Count;
        var activeScrapersCount = template.CreatedScrapers.Count(s => s.IsActive);
        var lastUsed = template.CreatedScrapers.MaxBy(s => s.CreatedAt)?.CreatedAt;

        var scraperIds = template.CreatedScrapers.Select(s => s.Id).ToList();
        var runs = await _context.ScraperRuns
            .Where(r => scraperIds.Contains(r.ScraperConfigurationId))
            .ToListAsync(cancellationToken);

        var successRate = runs.Count > 0 ? (double)runs.Count(r => r.Status == ScraperRunStatus.Completed) / runs.Count : 0;

        var usageByMonth = template.CreatedScrapers
            .GroupBy(s => s.CreatedAt.ToString("yyyy-MM"))
            .ToDictionary(g => g.Key, g => g.Count());

        return new TemplateUsageStatsDto
        {
            UsageCount = usageCount,
            LastUsed = lastUsed,
            ActiveScrapersCount = activeScrapersCount,
            AverageSuccessRate = successRate,
            UsageByMonth = usageByMonth
        };
    }

    public async Task<List<ScraperTemplateDto>> GetBuiltInTemplatesAsync(CancellationToken cancellationToken = default)
    {
        var templates = await _context.ScraperTemplates
            .Include(t => t.Parameters)
            .Where(t => t.IsBuiltIn && t.IsActive)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);

        return templates.Select(MapToDto).ToList();
    }

    public async Task<TemplateComparisonDto> CompareTemplatesAsync(List<int> templateIds, CancellationToken cancellationToken = default)
    {
        var templates = await _context.ScraperTemplates
            .Include(t => t.Parameters)
            .Where(t => templateIds.Contains(t.Id))
            .ToListAsync(cancellationToken);

        var result = new TemplateComparisonDto
        {
            Templates = templates.Select(MapToDto).ToList()
        };

        var allFeatures = templates.SelectMany(t => t.SupportedFeaturesList).Distinct().ToList();
        var commonFeatures = allFeatures.Where(f => templates.All(t => t.SupportedFeaturesList.Contains(f))).ToList();
        var uniqueFeatures = allFeatures.Except(commonFeatures).ToList();

        result.CommonFeatures = commonFeatures;
        result.UniqueFeatures = uniqueFeatures;

        result.FeatureComparison = templates.ToDictionary(
            t => t.Name,
            t => t.SupportedFeaturesList.ToList()
        );

        var allParameters = templates.SelectMany(t => t.Parameters).ToList();
        result.ParameterComparison = allParameters
            .GroupBy(p => p.Name)
            .ToDictionary(g => g.Key, g => MapParameterToDto(g.First()));

        return result;
    }

    public async Task<string> GenerateConfigurationFromTemplateAsync(int templateId, Dictionary<string, object> parameterValues, CancellationToken cancellationToken = default)
    {
        var template = await _context.ScraperTemplates
            .Include(t => t.Parameters)
            .FirstOrDefaultAsync(t => t.Id == templateId, cancellationToken);

        if (template == null)
            throw new ArgumentException($"Template with ID {templateId} not found");

        var configJson = template.ConfigurationJson;

        foreach (var parameter in template.Parameters)
        {
            var value = parameterValues.GetValueOrDefault(parameter.Name) ?? parameter.DefaultValue;
            if (value != null)
            {
                var placeholder = $"{{{parameter.Name}}}";
                configJson = configJson.Replace(placeholder, value.ToString());
            }
        }

        try
        {
            JsonDocument.Parse(configJson);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Generated configuration is not valid JSON: {ex.Message}");
        }

        return configJson;
    }

    public async Task SeedBuiltInTemplatesAsync(CancellationToken cancellationToken = default)
    {
        var existingBuiltInCount = await _context.ScraperTemplates.CountAsync(t => t.IsBuiltIn, cancellationToken);
        if (existingBuiltInCount > 0)
            return;

        var templates = new List<ScraperTemplate>
        {
            new ScraperTemplate
            {
                Name = "YachtWorld Basic",
                Description = "Basic YachtWorld scraper template for sailboat listings",

                DifficultyLevel = TemplateDifficultyLevel.Beginner,
                IsBuiltIn = true,
                IsActive = true,
                Version = "1.0",
                Tags = "yachtworld,basic,sailboat",
                ConfigurationJson = @"{
                        ""maxPages"": {maxPages},
                        ""delayBetweenRequests"": {delayBetweenRequests},
                        ""userAgent"": ""SailNexus/1.0"",
                        ""selectors"": {
                            ""listingContainer"": "".search-result"",
                            ""titleSelector"": "".boat-title a"",
                            ""priceSelector"": "".boat-price .price-display"",
                            ""locationSelector"": "".boat-location""
                        },
                        ""filters"": {
                            ""minPrice"": {minPrice},
                            ""maxPrice"": {maxPrice},
                            ""minLength"": {minLength},
                            ""maxLength"": {maxLength}
                        }
                    }",
                SupportedFeatures = "pagination,filtering,price-extraction,location-extraction",
                Parameters = new List<ScraperTemplateParameter>
                {
                    new ScraperTemplateParameter { Name = "maxPages", DisplayName = "Max Pages", Description = "Maximum number of pages to scrape", Type = ParameterType.Integer, IsRequired = true, DefaultValue = "10", MinValue = 1, MaxValue = 100, DisplayOrder = 1 },
                    new ScraperTemplateParameter { Name = "delayBetweenRequests", DisplayName = "Delay Between Requests (ms)", Description = "Delay between HTTP requests in milliseconds", Type = ParameterType.Integer, IsRequired = true, DefaultValue = "2000", MinValue = 1000, MaxValue = 10000, DisplayOrder = 2 },
                    new ScraperTemplateParameter { Name = "minPrice", DisplayName = "Minimum Price", Description = "Minimum price filter", Type = ParameterType.Integer, IsRequired = false, DefaultValue = "5000", MinValue = 0, DisplayOrder = 3 },
                    new ScraperTemplateParameter { Name = "maxPrice", DisplayName = "Maximum Price", Description = "Maximum price filter", Type = ParameterType.Integer, IsRequired = false, DefaultValue = "1000000", MinValue = 1000, DisplayOrder = 4 },
                    new ScraperTemplateParameter { Name = "minLength", DisplayName = "Minimum Length (ft)", Description = "Minimum boat length in feet", Type = ParameterType.Integer, IsRequired = false, DefaultValue = "20", MinValue = 10, DisplayOrder = 5 },
                    new ScraperTemplateParameter { Name = "maxLength", DisplayName = "Maximum Length (ft)", Description = "Maximum boat length in feet", Type = ParameterType.Integer, IsRequired = false, DefaultValue = "100", MinValue = 20, DisplayOrder = 6 }
                }
            },
            new ScraperTemplate
            {
                Name = "Boat Trader Standard",
                Description = "Standard Boat Trader scraper template with advanced filtering",

                DifficultyLevel = TemplateDifficultyLevel.Intermediate,
                IsBuiltIn = true,
                IsActive = true,
                Version = "1.0",
                Tags = "boattrader,standard,advanced-filtering",
                ConfigurationJson = @"{
                        ""maxPages"": {maxPages},
                        ""delayBetweenRequests"": {delayBetweenRequests},
                        ""userAgent"": ""SailNexus/1.0"",
                        ""selectors"": {
                            ""listingContainer"": "".boat-item"",
                            ""titleSelector"": "".boat-name"",
                            ""priceSelector"": "".price-display"",
                            ""locationSelector"": "".location-info"",
                            ""yearSelector"": "".boat-year"",
                            ""makeSelector"": "".boat-make""
                        },
                        ""filters"": {
                            ""minPrice"": {minPrice},
                            ""maxPrice"": {maxPrice},
                            ""minLength"": {minLength},
                            ""maxLength"": {maxLength},
                            ""minYear"": {minYear},
                            ""maxYear"": {maxYear},
                            ""boatType"": ""{boatType}""
                        }
                    }",
                SupportedFeatures = "pagination,advanced-filtering,price-extraction,location-extraction,year-filtering,make-filtering",
                Parameters = new List<ScraperTemplateParameter>
                {
                    new ScraperTemplateParameter { Name = "maxPages", DisplayName = "Max Pages", Description = "Maximum number of pages to scrape", Type = ParameterType.Integer, IsRequired = true, DefaultValue = "15", MinValue = 1, MaxValue = 100, DisplayOrder = 1 },
                    new ScraperTemplateParameter { Name = "delayBetweenRequests", DisplayName = "Delay Between Requests (ms)", Description = "Delay between HTTP requests in milliseconds", Type = ParameterType.Integer, IsRequired = true, DefaultValue = "1500", MinValue = 1000, MaxValue = 10000, DisplayOrder = 2 },
                    new ScraperTemplateParameter { Name = "minPrice", DisplayName = "Minimum Price", Description = "Minimum price filter", Type = ParameterType.Integer, IsRequired = false, DefaultValue = "10000", MinValue = 0, DisplayOrder = 3 },
                    new ScraperTemplateParameter { Name = "maxPrice", DisplayName = "Maximum Price", Description = "Maximum price filter", Type = ParameterType.Integer, IsRequired = false, DefaultValue = "2000000", MinValue = 1000, DisplayOrder = 4 },
                    new ScraperTemplateParameter { Name = "minLength", DisplayName = "Minimum Length (ft)", Description = "Minimum boat length in feet", Type = ParameterType.Integer, IsRequired = false, DefaultValue = "25", MinValue = 10, DisplayOrder = 5 },
                    new ScraperTemplateParameter { Name = "maxLength", DisplayName = "Maximum Length (ft)", Description = "Maximum boat length in feet", Type = ParameterType.Integer, IsRequired = false, DefaultValue = "120", MinValue = 20, DisplayOrder = 6 },
                    new ScraperTemplateParameter { Name = "minYear", DisplayName = "Minimum Year", Description = "Minimum boat year", Type = ParameterType.Integer, IsRequired = false, DefaultValue = "1980", MinValue = 1900, DisplayOrder = 7 },
                    new ScraperTemplateParameter { Name = "maxYear", DisplayName = "Maximum Year", Description = "Maximum boat year", Type = ParameterType.Integer, IsRequired = false, DefaultValue = DateTime.Now.Year.ToString(), MinValue = 1900, DisplayOrder = 8 },
                    new ScraperTemplateParameter { Name = "boatType", DisplayName = "Boat Type", Description = "Type of boat to search for", Type = ParameterType.String, IsRequired = false, DefaultValue = "Sailboat", AllowedValues = "Sailboat,Motor Yacht,Catamaran,Trawler", DisplayOrder = 9 }
                }
            }
        };

        _context.ScraperTemplates.AddRange(templates);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Seeded {Count} built-in scraper templates", templates.Count);
    }

    private ScraperTemplateDto MapToDto(ScraperTemplate template)
    {
        return new ScraperTemplateDto
        {
            Id = template.Id,
            Name = template.Name,
            Description = template.Description,

            ConfigurationJson = template.ConfigurationJson,
            IconUrl = template.IconUrl,
            Tags = template.Tags,
            DifficultyLevel = template.DifficultyLevel,
            IsBuiltIn = template.IsBuiltIn,
            IsActive = template.IsActive,
            CreatedAt = template.CreatedAt,
            UpdatedAt = template.UpdatedAt,
            CreatedBy = template.CreatedBy,
            UpdatedBy = template.UpdatedBy,
            Parameters = template.Parameters.Select(MapParameterToDto).ToList(),
            PreviewUrl = template.PreviewUrl,
            DocumentationUrl = template.DocumentationUrl,
            Version = template.Version,
            SupportedFeatures = template.SupportedFeaturesList
        };
    }

    private TemplateParameterDto MapParameterToDto(ScraperTemplateParameter parameter)
    {
        return new TemplateParameterDto
        {
            Id = parameter.Id,
            Name = parameter.Name,
            DisplayName = parameter.DisplayName,
            Description = parameter.Description,
            Type = parameter.Type,
            IsRequired = parameter.IsRequired,
            DefaultValue = parameter.DefaultValue,
            ValidationRegex = parameter.ValidationRegex,
            ValidationMessage = parameter.ValidationMessage,
            MinValue = parameter.MinValue,
            MaxValue = parameter.MaxValue,
            AllowedValues = parameter.AllowedValuesList,
            HelpText = parameter.HelpText,
            DisplayOrder = parameter.DisplayOrder,
            Group = parameter.Group,
            IsAdvanced = parameter.IsAdvanced,
            PlaceholderText = parameter.PlaceholderText
        };
    }

    private (bool IsValid, string? Error, string? Warning, object? ResolvedValue) ValidateParameterValue(ScraperTemplateParameter parameter, object value)
    {
        try
        {
            var stringValue = value.ToString();
            object? resolvedValue = null;

            // Type validation and conversion
            switch (parameter.Type)
            {
                case ParameterType.Integer:
                    if (int.TryParse(stringValue, out int intValue))
                    {
                        resolvedValue = intValue;
                        if (parameter.MinValue.HasValue && intValue < parameter.MinValue.Value)
                            return (false, $"Value {intValue} is less than minimum {parameter.MinValue.Value}", null, null);
                        if (parameter.MaxValue.HasValue && intValue > parameter.MaxValue.Value)
                            return (false, $"Value {intValue} is greater than maximum {parameter.MaxValue.Value}", null, null);
                    }
                    else
                    {
                        return (false, $"Invalid integer value: {stringValue}", null, null);
                    }
                    break;

                case ParameterType.Decimal:
                    if (decimal.TryParse(stringValue, out decimal decimalValue))
                    {
                        resolvedValue = decimalValue;
                    }
                    else
                    {
                        return (false, $"Invalid decimal value: {stringValue}", null, null);
                    }
                    break;

                case ParameterType.Boolean:
                    if (bool.TryParse(stringValue, out bool boolValue))
                    {
                        resolvedValue = boolValue;
                    }
                    else
                    {
                        return (false, $"Invalid boolean value: {stringValue}", null, null);
                    }
                    break;

                case ParameterType.Url:
                    if (Uri.TryCreate(stringValue, UriKind.Absolute, out Uri? uri))
                    {
                        resolvedValue = uri.ToString();
                    }
                    else
                    {
                        return (false, $"Invalid URL: {stringValue}", null, null);
                    }
                    break;

                case ParameterType.CronExpression:
                    try
                    {
                        NCrontab.CrontabSchedule.Parse(stringValue);
                        resolvedValue = stringValue;
                    }
                    catch (Exception ex)
                    {
                        return (false, $"Invalid cron expression: {ex.Message}", null, null);
                    }
                    break;

                case ParameterType.Regex:
                    try
                    {
                        new Regex(stringValue);
                        resolvedValue = stringValue;
                    }
                    catch (Exception ex)
                    {
                        return (false, $"Invalid regex pattern: {ex.Message}", null, null);
                    }
                    break;

                default:
                    resolvedValue = stringValue;
                    break;
            }

            if (parameter.AllowedValuesList.Any() && !parameter.AllowedValuesList.Contains(stringValue))
            {
                return (false, $"Value '{stringValue}' is not in allowed values: {string.Join(", ", parameter.AllowedValuesList)}", null, null);
            }

            if (!string.IsNullOrEmpty(parameter.ValidationRegex))
            {
                if (!Regex.IsMatch(stringValue, parameter.ValidationRegex))
                {
                    return (false, parameter.ValidationMessage ?? $"Value does not match required pattern: {parameter.ValidationRegex}", null, null);
                }
            }

            return (true, null, null, resolvedValue);
        }
        catch (Exception ex)
        {
            return (false, $"Validation error: {ex.Message}", null, null);
        }
    }
}
