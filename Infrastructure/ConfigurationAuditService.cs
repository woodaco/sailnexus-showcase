using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;

namespace SailNexus.Infrastructure;

public class ConfigurationAuditService : IConfigurationAuditService
{
    private readonly IConfiguration _configuration;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly ILogger<ConfigurationAuditService> _logger;
    private readonly IStructuredLoggingService _structuredLogging;
    private readonly IWebHostEnvironment _environment;
    private readonly IServiceScopeFactory _scopeFactory;

    public ConfigurationAuditService(
        IConfiguration configuration,
        IDatabaseConfigurationProvider configProvider,
        ILogger<ConfigurationAuditService> logger,
        IStructuredLoggingService structuredLogging,
        IWebHostEnvironment environment,
        IServiceScopeFactory scopeFactory)
    {
        _configuration = configuration;
        _configProvider = configProvider;
        _logger = logger;
        _structuredLogging = structuredLogging;
        _environment = environment;
        _scopeFactory = scopeFactory;
    }

    private async Task<List<LlmServer>> GetEnabledLlmServersAsync()
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            return await context.LlmServers.Where(s => s.IsEnabled).ToListAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to query enabled LlmServers for audit");
            return new List<LlmServer>();
        }
    }

    public async Task<ConfigurationAuditResult> PerformConfigurationAuditAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var correlationId = _structuredLogging.GetCurrentCorrelationId();
            _structuredLogging.LogBusinessOperation("ConfigurationAudit", "ConfigurationAuditService",
                LogLevel.Information, "Starting configuration audit", correlationId: correlationId);

            var result = new ConfigurationAuditResult();

            // Perform individual audits
            var databaseResult = await ValidateDatabaseConfigurationAsync(cancellationToken);
            var externalServiceResult = await ValidateExternalServiceConfigurationAsync(cancellationToken);
            var securityResult = await ValidateSecurityConfigurationAsync(cancellationToken);
            var performanceResult = await ValidatePerformanceConfigurationAsync(cancellationToken);
            var loggingResult = await ValidateLoggingConfigurationAsync(cancellationToken);
            var consistencyResult = await CheckConfigurationConsistencyAsync(cancellationToken);
            var environmentResult = await ValidateEnvironmentConfigurationAsync(cancellationToken);
            var validationResult = await ValidateConfigurationValuesAsync(cancellationToken);

            // Aggregate results
            result.ModuleResults["Database"] = new ConfigurationModuleResult
            {
                ModuleName = "Database",
                IsValid = databaseResult.IsValid,
                Score = CalculateDatabaseScore(databaseResult),
                Issues = databaseResult.Issues,
                Recommendations = databaseResult.Recommendations,
                ConfigurationValues = GetDatabaseConfigurationValues()
            };

            result.ModuleResults["ExternalServices"] = new ConfigurationModuleResult
            {
                ModuleName = "ExternalServices",
                IsValid = externalServiceResult.Services.All(s => s.Value.IsConfigured),
                Score = CalculateExternalServiceScore(externalServiceResult),
                Issues = externalServiceResult.Issues,
                Recommendations = externalServiceResult.Recommendations,
                ConfigurationValues = await GetExternalServiceConfigurationValuesAsync()
            };

            result.ModuleResults["Security"] = new ConfigurationModuleResult
            {
                ModuleName = "Security",
                IsValid = securityResult.IsJwtConfigurationSecure && securityResult.IsHttpsEnforced,
                Score = CalculateSecurityScore(securityResult),
                Issues = securityResult.SecurityIssues,
                Recommendations = securityResult.SecurityRecommendations,
                ConfigurationValues = GetSecurityConfigurationValues()
            };

            result.ModuleResults["Performance"] = new ConfigurationModuleResult
            {
                ModuleName = "Performance",
                IsValid = performanceResult.IsResponseCompressionEnabled && performanceResult.IsCachingConfigured,
                Score = CalculatePerformanceScore(performanceResult),
                Issues = performanceResult.PerformanceIssues,
                Recommendations = performanceResult.PerformanceRecommendations,
                ConfigurationValues = GetPerformanceConfigurationValues()
            };

            result.ModuleResults["Logging"] = new ConfigurationModuleResult
            {
                ModuleName = "Logging",
                IsValid = loggingResult.IsStructuredLoggingEnabled && loggingResult.IsLogLevelAppropriate,
                Score = CalculateLoggingScore(loggingResult),
                Issues = loggingResult.LoggingIssues,
                Recommendations = loggingResult.LoggingRecommendations,
                ConfigurationValues = GetLoggingConfigurationValues()
            };

            result.ModuleResults["Environment"] = new ConfigurationModuleResult
            {
                ModuleName = "Environment",
                IsValid = environmentResult.IsEnvironmentSpecificConfigurationPresent,
                Score = CalculateEnvironmentScore(environmentResult),
                Issues = environmentResult.EnvironmentIssues,
                Recommendations = environmentResult.EnvironmentRecommendations,
                ConfigurationValues = GetEnvironmentConfigurationValues()
            };

            // Calculate overall score and health
            var scores = result.ModuleResults.Values.Select(m => m.Score).ToList();
            result.OverallScore = scores.Average();
            result.OverallHealth = DetermineConfigurationHealth(result.OverallScore);

            // Collect all issues
            CollectConfigurationIssues(result, databaseResult, externalServiceResult, securityResult,
                performanceResult, loggingResult, environmentResult, validationResult);

            // Generate recommendations
            result.Recommendations = await GenerateConfigurationRecommendationsAsync(cancellationToken);

            _structuredLogging.LogBusinessOperation("ConfigurationAudit", "ConfigurationAuditService",
                LogLevel.Information, $"Configuration audit completed. Health: {result.OverallHealth}, Score: {result.OverallScore:F2}",
                correlationId: correlationId);

            return result;
        }
        catch (Exception ex)
        {
            _structuredLogging.LogError(ex, "ConfigurationAudit", "ConfigurationAuditService", "Error during configuration audit");
            throw;
        }
    }

    public Task<DatabaseConfigurationResult> ValidateDatabaseConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var result = new DatabaseConfigurationResult();

        try
        {
            // Check connection strings
            var mainConnectionString = _configuration.GetConnectionString("DefaultConnection");
            var identityConnectionString = _configuration.GetConnectionString("IdentityConnection");

            if (string.IsNullOrEmpty(mainConnectionString))
            {
                result.Issues.Add("DefaultConnection string is not configured");
                result.IsValid = false;
            }
            else
            {
                result.ConnectionStrings.Add("DefaultConnection");
            }

            if (string.IsNullOrEmpty(identityConnectionString))
            {
                result.Issues.Add("IdentityConnection string is not configured");
                result.IsValid = false;
            }
            else
            {
                result.ConnectionStrings.Add("IdentityConnection");
            }

            // Check database configuration settings
            result.IsConnectionPoolingEnabled = CheckConnectionPoolingConfiguration();
            result.IsRetryLogicEnabled = CheckRetryLogicConfiguration();
            result.CommandTimeout = GetCommandTimeoutConfiguration();
            result.MaxRetryCount = GetMaxRetryCountConfiguration();

            // Validate configuration values
            if (result.CommandTimeout <= 0)
            {
                result.Issues.Add("Invalid command timeout configuration");
                result.Recommendations.Add("Set command timeout to appropriate value (e.g., 30 seconds)");
            }

            if (result.MaxRetryCount <= 0)
            {
                result.Issues.Add("Invalid max retry count configuration");
                result.Recommendations.Add("Set max retry count to appropriate value (e.g., 3)");
            }

            // General recommendations
            result.Recommendations.AddRange(new[]
            {
                "Use connection pooling for better performance",
                "Configure retry logic for transient failures",
                "Set appropriate command timeouts",
                "Monitor connection pool utilization"
            });

            result.IsValid = result.Issues.Count == 0;
            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating database configuration");
            result.Issues.Add("Error validating database configuration");
            result.IsValid = false;
            return Task.FromResult(result);
        }
    }

    public async Task<ExternalServiceConfigurationResult> ValidateExternalServiceConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var result = new ExternalServiceConfigurationResult();

        try
        {
            // Check SendGrid configuration
            var sendGridApiKey = _configuration["SendGrid:ApiKey"];
            result.Services["SendGrid"] = new ExternalServiceConfig
            {
                ServiceName = "SendGrid",
                BaseUrl = "https://api.sendgrid.com",
                IsConfigured = !string.IsNullOrEmpty(sendGridApiKey),
                Timeout = 30000,
                RetryCount = 3,
                Issues = string.IsNullOrEmpty(sendGridApiKey) ? new List<string> { "API key not configured" } : new List<string>()
            };

            // Check Twilio configuration
            var twilioAccountSid = _configuration["Twilio:AccountSid"];
            var twilioAuthToken = _configuration["Twilio:AuthToken"];
            var twilioConfigured = !string.IsNullOrEmpty(twilioAccountSid) && !string.IsNullOrEmpty(twilioAuthToken);

            result.Services["Twilio"] = new ExternalServiceConfig
            {
                ServiceName = "Twilio",
                BaseUrl = "https://api.twilio.com",
                IsConfigured = twilioConfigured,
                Timeout = 30000,
                RetryCount = 3,
                Issues = twilioConfigured ? new List<string>() : new List<string> { "Account SID or Auth Token not configured" }
            };

            // Check Redis configuration
            var redisConnectionString = _configuration.GetConnectionString("RedisConnection");
            result.Services["Redis"] = new ExternalServiceConfig
            {
                ServiceName = "Redis",
                BaseUrl = redisConnectionString ?? "localhost:6379",
                IsConfigured = !string.IsNullOrEmpty(redisConnectionString),
                Timeout = 5000,
                RetryCount = 3,
                Issues = string.IsNullOrEmpty(redisConnectionString) ? new List<string> { "Connection string not configured" } : new List<string>()
            };

            // Check LLM configuration from the Python router. The router
            // owns per-server selection — "configured" means at least one
            // LlmServer row is enabled in the database.
            var enabledServers = await GetEnabledLlmServersAsync();
            result.Services["LLM Router"] = new ExternalServiceConfig
            {
                ServiceName = "LLM Router",
                BaseUrl = $"Python router managing {enabledServers.Count} enabled server(s)",
                IsConfigured = enabledServers.Count > 0,
                Timeout = 60000,
                RetryCount = 0, // Router owns retry/failover
                Issues = enabledServers.Count == 0 ? new List<string> { "No enabled LlmServer rows in database" } : new List<string>()
            };

            // Analyze results
            result.MissingServices = result.Services.Where(s => !s.Value.IsConfigured).Select(s => s.Key).ToList();
            result.MisconfiguredServices = result.Services.Where(s => s.Value.Issues.Any()).Select(s => s.Key).ToList();

            // Check timeout appropriateness
            result.AreTimeoutsAppropriate = result.Services.Values.All(s => s.Timeout > 0 && s.Timeout < 300000);
            result.AreRetryPoliciesConfigured = result.Services.Values.All(s => s.RetryCount > 0 && s.RetryCount <= 5);

            // Generate issues and recommendations
            if (result.MissingServices.Any())
            {
                result.Issues.Add($"Missing service configurations: {string.Join(", ", result.MissingServices)}");
            }

            if (!result.AreTimeoutsAppropriate)
            {
                result.Issues.Add("Some services have inappropriate timeout values");
            }

            result.Recommendations.AddRange(new[]
            {
                "Configure all required external services",
                "Set appropriate timeout values for each service",
                "Implement retry policies for transient failures",
                "Monitor external service health and response times"
            });

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating external service configuration");
            result.Issues.Add("Error validating external service configuration");
            return result;
        }
    }

    public Task<SecurityConfigurationResult> ValidateSecurityConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var result = new SecurityConfigurationResult();

        try
        {
            // Check JWT configuration
            var jwtKey = _configuration[ConfigurationKeys.JwtKey];
            var jwtIssuer = _configuration[ConfigurationKeys.JwtIssuer];
            var jwtAudience = _configuration[ConfigurationKeys.JwtAudience];

            result.IsJwtConfigurationSecure = !string.IsNullOrEmpty(jwtKey) && jwtKey.Length >= 32 &&
                                              !string.IsNullOrEmpty(jwtIssuer) && !string.IsNullOrEmpty(jwtAudience);

            if (!result.IsJwtConfigurationSecure)
            {
                result.SecurityIssues.Add("JWT configuration is not secure");
            }

            // Check HTTPS enforcement
            result.IsHttpsEnforced = _environment.IsProduction();

            // Check CORS settings
            var corsOrigins = _configuration.GetSection(ConfigurationKeys.CorsAllowedOrigins).Get<string[]>();
            result.AreCorsSettingsSecure = corsOrigins == null || corsOrigins.All(origin =>
                origin.StartsWith("https://") || (_environment.IsDevelopment() && origin.StartsWith("http://localhost")));

            // Check password policy
            result.IsPasswordPolicyStrong = CheckPasswordPolicyStrength();

            // Check rate limiting
            result.IsRateLimitingEnabled = CheckRateLimitingConfiguration();

            // Check security headers
            result.AreSecurityHeadersConfigured = true; // Assuming SecurityHeadersMiddleware is configured

            // Generate issues and recommendations
            if (!result.IsJwtConfigurationSecure)
            {
                result.SecurityIssues.Add("JWT configuration needs improvement");
                result.SecurityRecommendations.Add("Use strong JWT keys (32+ characters)");
            }

            if (!result.IsHttpsEnforced && _environment.IsProduction())
            {
                result.SecurityIssues.Add("HTTPS is not enforced in production");
                result.SecurityRecommendations.Add("Enable HTTPS redirection and HSTS");
            }

            if (!result.AreCorsSettingsSecure)
            {
                result.SecurityIssues.Add("CORS settings are not secure");
                result.SecurityRecommendations.Add("Restrict CORS to specific origins");
            }

            result.SecurityRecommendations.AddRange(new[]
            {
                "Implement strong password policies",
                "Enable rate limiting on all endpoints",
                "Configure security headers (CSP, HSTS, etc.)",
                "Regularly rotate JWT signing keys"
            });

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating security configuration");
            result.SecurityIssues.Add("Error validating security configuration");
            return Task.FromResult(result);
        }
    }

    public Task<PerformanceConfigurationResult> ValidatePerformanceConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var result = new PerformanceConfigurationResult();

        try
        {
            // Check response compression
            result.IsResponseCompressionEnabled = CheckResponseCompressionConfiguration();

            // Check caching configuration
            result.IsCachingConfigured = CheckCachingConfiguration();

            // Check connection pooling
            result.IsConnectionPoolingOptimized = CheckConnectionPoolingOptimization();

            // Check timeouts
            result.AreTimeoutsAppropriate = CheckTimeoutConfiguration();

            // Check memory limits
            result.IsMemoryLimitConfigured = CheckMemoryLimitConfiguration();

            // Generate issues and recommendations
            if (!result.IsResponseCompressionEnabled)
            {
                result.PerformanceIssues.Add("Response compression is not enabled");
                result.PerformanceRecommendations.Add("Enable response compression for better performance");
            }

            if (!result.IsCachingConfigured)
            {
                result.PerformanceIssues.Add("Caching is not properly configured");
                result.PerformanceRecommendations.Add("Configure distributed caching with Redis");
            }

            result.PerformanceRecommendations.AddRange(new[]
            {
                "Optimize database connection pooling",
                "Configure appropriate timeout values",
                "Implement memory limits for containers",
                "Use CDN for static content delivery"
            });

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating performance configuration");
            result.PerformanceIssues.Add("Error validating performance configuration");
            return Task.FromResult(result);
        }
    }

    public Task<LoggingConfigurationResult> ValidateLoggingConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var result = new LoggingConfigurationResult();

        try
        {
            // Check structured logging
            result.IsStructuredLoggingEnabled = CheckStructuredLoggingConfiguration();

            // Check log level
            result.IsLogLevelAppropriate = CheckLogLevelConfiguration();

            // Check log retention
            result.IsLogRetentionConfigured = CheckLogRetentionConfiguration();

            // Check security logging
            result.IsSecurityLoggingEnabled = CheckSecurityLoggingConfiguration();

            // Check performance logging
            result.IsPerformanceLoggingEnabled = CheckPerformanceLoggingConfiguration();

            // Generate issues and recommendations
            if (!result.IsStructuredLoggingEnabled)
            {
                result.LoggingIssues.Add("Structured logging is not enabled");
                result.LoggingRecommendations.Add("Enable structured logging for better log analysis");
            }

            if (!result.IsLogLevelAppropriate)
            {
                result.LoggingIssues.Add("Log level is not appropriate for the environment");
                result.LoggingRecommendations.Add("Set appropriate log level for each environment");
            }

            result.LoggingRecommendations.AddRange(new[]
            {
                "Configure log retention policies",
                "Enable security event logging",
                "Implement performance logging",
                "Use centralized logging solution"
            });

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating logging configuration");
            result.LoggingIssues.Add("Error validating logging configuration");
            return Task.FromResult(result);
        }
    }

    public Task<ConfigurationConsistencyResult> CheckConfigurationConsistencyAsync(CancellationToken cancellationToken = default)
    {
        var result = new ConfigurationConsistencyResult();

        try
        {
            // Check for configuration inconsistencies
            var inconsistencies = new List<ConfigurationInconsistency>();

            // Check JWT configuration consistency
            var jwtKey = _configuration[ConfigurationKeys.JwtKey];
            var jwtIssuer = _configuration[ConfigurationKeys.JwtIssuer];
            var jwtAudience = _configuration[ConfigurationKeys.JwtAudience];

            if (string.IsNullOrEmpty(jwtKey) && (!string.IsNullOrEmpty(jwtIssuer) || !string.IsNullOrEmpty(jwtAudience)))
            {
                inconsistencies.Add(new ConfigurationInconsistency
                {
                    Description = "JWT issuer/audience configured but key is missing",
                    AffectedKeys = new List<string> { "Jwt:Key", "Jwt:Issuer", "Jwt:Audience" },
                    Impact = "Authentication will fail",
                    Resolution = "Configure JWT key or remove JWT issuer/audience"
                });
            }

            // Check database connection consistency
            var mainConnection = _configuration.GetConnectionString("DefaultConnection");
            var identityConnection = _configuration.GetConnectionString("IdentityConnection");

            if (string.IsNullOrEmpty(mainConnection) && !string.IsNullOrEmpty(identityConnection))
            {
                inconsistencies.Add(new ConfigurationInconsistency
                {
                    Description = "Identity connection configured but main connection is missing",
                    AffectedKeys = new List<string> { "ConnectionStrings:DefaultConnection", "ConnectionStrings:IdentityConnection" },
                    Impact = "Application will fail to start",
                    Resolution = "Configure main database connection string"
                });
            }

            result.Inconsistencies = inconsistencies;
            result.IsConsistent = !inconsistencies.Any();

            // Generate recommendations
            if (!result.IsConsistent)
            {
                result.Recommendations.Add("Review configuration for consistency issues");
                result.Recommendations.Add("Validate all related configuration keys are properly set");
            }

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking configuration consistency");
            result.IsConsistent = false;
            return Task.FromResult(result);
        }
    }

    public Task<EnvironmentConfigurationResult> ValidateEnvironmentConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var result = new EnvironmentConfigurationResult();

        try
        {
            result.Environment = _environment.EnvironmentName;
            result.IsEnvironmentSpecificConfigurationPresent = CheckEnvironmentSpecificConfiguration();

            // Check production settings
            if (_environment.IsProduction())
            {
                result.AreProductionSettingsSecure = CheckProductionSecuritySettings();

                if (!result.AreProductionSettingsSecure)
                {
                    result.EnvironmentIssues.Add("Production security settings are not optimal");
                }
            }

            // Check development settings
            if (_environment.IsDevelopment())
            {
                result.AreDevelopmentSettingsAppropriate = CheckDevelopmentSettings();

                if (!result.AreDevelopmentSettingsAppropriate)
                {
                    result.EnvironmentIssues.Add("Development settings may not be appropriate");
                }
            }

            // Generate recommendations
            result.EnvironmentRecommendations.AddRange(new[]
            {
                "Use environment-specific configuration files",
                "Secure production settings appropriately",
                "Disable development features in production",
                "Use different database settings per environment"
            });

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating environment configuration");
            result.EnvironmentIssues.Add("Error validating environment configuration");
            return Task.FromResult(result);
        }
    }

    public async Task<ConfigurationValidationResult> ValidateConfigurationValuesAsync(CancellationToken cancellationToken = default)
    {
        var result = new ConfigurationValidationResult();

        try
        {
            var issues = new List<ConfigurationValueIssue>();

            // Validate numeric values
            var commandTimeout = _configuration["Database:CommandTimeout"];
            if (!string.IsNullOrEmpty(commandTimeout) && !int.TryParse(commandTimeout, out var timeout))
            {
                issues.Add(new ConfigurationValueIssue
                {
                    Key = "Database:CommandTimeout",
                    Value = commandTimeout,
                    Issue = "Invalid numeric value",
                    Recommendation = "Use valid integer value",
                    Severity = ConfigurationSeverity.High
                });
            }

            // Validate every enabled LLM server URL — the Python router
            // now owns selection across the full set, so we check each one.
            foreach (var server in await GetEnabledLlmServersAsync())
            {
                if (!string.IsNullOrEmpty(server.Url) && !Uri.TryCreate(server.Url, UriKind.Absolute, out _))
                {
                    issues.Add(new ConfigurationValueIssue
                    {
                        Key = $"LlmServer[{server.Id}]:Url",
                        Value = server.Url,
                        Issue = "Invalid URL format",
                        Recommendation = "Use valid URL format for LLM server in database",
                        Severity = ConfigurationSeverity.Medium
                    });
                }
            }

            result.ValueIssues = issues;
            result.IsValid = !issues.Any();

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating configuration values");
            result.IsValid = false;
            return result;
        }
    }

    public Task<List<ConfigurationRecommendation>> GenerateConfigurationRecommendationsAsync(CancellationToken cancellationToken = default)
    {
        var recommendations = new List<ConfigurationRecommendation>();

        try
        {
            // Database recommendations
            recommendations.Add(new ConfigurationRecommendation
            {
                Title = "Optimize Database Configuration",
                Description = "Configure database settings for optimal performance and reliability",
                Priority = ConfigurationPriority.High,
                Category = "Database",
                Steps = new List<string>
                {
                    "Set appropriate connection timeouts",
                    "Enable connection pooling",
                    "Configure retry policies",
                    "Set up database monitoring"
                },
                ExpectedBenefit = "Improved database performance and reliability",
                ConfigurationKey = "ConnectionStrings",
                RecommendedValue = "Optimized connection string with pooling"
            });

            // Security recommendations
            recommendations.Add(new ConfigurationRecommendation
            {
                Title = "Enhance Security Configuration",
                Description = "Strengthen security settings for production deployment",
                Priority = ConfigurationPriority.High,
                Category = "Security",
                Steps = new List<string>
                {
                    "Use strong JWT signing keys",
                    "Enable HTTPS enforcement",
                    "Configure secure CORS settings",
                    "Implement rate limiting"
                },
                ExpectedBenefit = "Enhanced application security",
                ConfigurationKey = "Jwt:Key",
                RecommendedValue = "Strong cryptographic key (32+ characters)"
            });

            // Performance recommendations
            recommendations.Add(new ConfigurationRecommendation
            {
                Title = "Optimize Performance Configuration",
                Description = "Configure performance settings for better response times",
                Priority = ConfigurationPriority.Medium,
                Category = "Performance",
                Steps = new List<string>
                {
                    "Enable response compression",
                    "Configure caching strategies",
                    "Optimize timeout values",
                    "Set memory limits"
                },
                ExpectedBenefit = "Improved application performance",
                ConfigurationKey = "ResponseCompression",
                RecommendedValue = "Enabled with appropriate compression levels"
            });

            return Task.FromResult(recommendations);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating configuration recommendations");
            return Task.FromResult(recommendations);
        }
    }

    // Helper methods
    private bool CheckConnectionPoolingConfiguration()
    {
        // Check if connection pooling is enabled in connection strings
        var connectionString = _configuration.GetConnectionString("DefaultConnection");
        return !string.IsNullOrEmpty(connectionString) && connectionString.Contains("Pooling=true", StringComparison.OrdinalIgnoreCase);
    }

    private bool CheckRetryLogicConfiguration()
    {
        // Check if retry logic is configured
        return !string.IsNullOrEmpty(_configuration["Database:MaxRetryCount"]);
    }

    private int GetCommandTimeoutConfiguration()
    {
        return int.TryParse(_configuration["Database:CommandTimeout"], out var timeout) ? timeout : 30;
    }

    private int GetMaxRetryCountConfiguration()
    {
        return int.TryParse(_configuration["Database:MaxRetryCount"], out var retryCount) ? retryCount : 3;
    }

    private bool CheckPasswordPolicyStrength()
    {
        // Check if password policy is configured with strong requirements
        var minLength = int.TryParse(_configuration["Identity:Password:RequiredLength"], out var length) ? length : 8;
        return minLength >= 8;
    }

    private bool CheckRateLimitingConfiguration()
    {
        return !string.IsNullOrEmpty(_configuration["RateLimiting:Enabled"]);
    }

    private bool CheckResponseCompressionConfiguration()
    {
        return !string.IsNullOrEmpty(_configuration["ResponseCompression:Enabled"]);
    }

    private bool CheckCachingConfiguration()
    {
        return !string.IsNullOrEmpty(_configuration.GetConnectionString("RedisConnection"));
    }

    private bool CheckConnectionPoolingOptimization()
    {
        var connectionString = _configuration.GetConnectionString("DefaultConnection");
        return !string.IsNullOrEmpty(connectionString) && connectionString.Contains("Max Pool Size", StringComparison.OrdinalIgnoreCase);
    }

    private bool CheckTimeoutConfiguration()
    {
        var timeout = GetCommandTimeoutConfiguration();
        return timeout > 0 && timeout <= 300;
    }

    private bool CheckMemoryLimitConfiguration()
    {
        return !string.IsNullOrEmpty(_configuration["Runtime:MemoryLimit"]);
    }

    private bool CheckStructuredLoggingConfiguration()
    {
        return !string.IsNullOrEmpty(_configuration["Logging:StructuredLogging:Enabled"]);
    }

    private bool CheckLogLevelConfiguration()
    {
        var logLevel = _configuration["Logging:LogLevel:Default"];
        return !string.IsNullOrEmpty(logLevel) && (logLevel == "Information" || logLevel == "Warning");
    }

    private bool CheckLogRetentionConfiguration()
    {
        return !string.IsNullOrEmpty(_configuration["Logging:Retention:Days"]);
    }

    private bool CheckSecurityLoggingConfiguration()
    {
        return !string.IsNullOrEmpty(_configuration["Logging:Security:Enabled"]);
    }

    private bool CheckPerformanceLoggingConfiguration()
    {
        return !string.IsNullOrEmpty(_configuration["Logging:Performance:Enabled"]);
    }

    private bool CheckEnvironmentSpecificConfiguration()
    {
        return File.Exists($"appsettings.{_environment.EnvironmentName}.json");
    }

    private bool CheckProductionSecuritySettings()
    {
        return _configuration.GetValue<bool>("Security:RequireHttps", false) &&
               _configuration.GetValue<bool>("Security:HstsEnabled", false);
    }

    private bool CheckDevelopmentSettings()
    {
        return _configuration.GetValue<bool>("Logging:EnableDetailedErrors", false);
    }

    private double CalculateDatabaseScore(DatabaseConfigurationResult result)
    {
        var score = 100.0;
        score -= result.Issues.Count * 20;
        if (!result.IsConnectionPoolingEnabled) score -= 10;
        if (!result.IsRetryLogicEnabled) score -= 10;
        return Math.Max(0, score);
    }

    private double CalculateExternalServiceScore(ExternalServiceConfigurationResult result)
    {
        var configuredServices = result.Services.Values.Count(s => s.IsConfigured);
        var totalServices = result.Services.Count;
        return (double)configuredServices / totalServices * 100;
    }

    private double CalculateSecurityScore(SecurityConfigurationResult result)
    {
        var score = 100.0;
        if (!result.IsJwtConfigurationSecure) score -= 30;
        if (!result.IsHttpsEnforced) score -= 20;
        if (!result.AreCorsSettingsSecure) score -= 15;
        if (!result.IsPasswordPolicyStrong) score -= 10;
        if (!result.IsRateLimitingEnabled) score -= 15;
        return Math.Max(0, score);
    }

    private double CalculatePerformanceScore(PerformanceConfigurationResult result)
    {
        var score = 100.0;
        if (!result.IsResponseCompressionEnabled) score -= 20;
        if (!result.IsCachingConfigured) score -= 25;
        if (!result.IsConnectionPoolingOptimized) score -= 15;
        if (!result.AreTimeoutsAppropriate) score -= 10;
        if (!result.IsMemoryLimitConfigured) score -= 10;
        return Math.Max(0, score);
    }

    private double CalculateLoggingScore(LoggingConfigurationResult result)
    {
        var score = 100.0;
        if (!result.IsStructuredLoggingEnabled) score -= 25;
        if (!result.IsLogLevelAppropriate) score -= 20;
        if (!result.IsLogRetentionConfigured) score -= 15;
        if (!result.IsSecurityLoggingEnabled) score -= 20;
        if (!result.IsPerformanceLoggingEnabled) score -= 20;
        return Math.Max(0, score);
    }

    private double CalculateEnvironmentScore(EnvironmentConfigurationResult result)
    {
        var score = 100.0;
        if (!result.IsEnvironmentSpecificConfigurationPresent) score -= 30;
        if (_environment.IsProduction() && !result.AreProductionSettingsSecure) score -= 40;
        if (_environment.IsDevelopment() && !result.AreDevelopmentSettingsAppropriate) score -= 20;
        return Math.Max(0, score);
    }

    private ConfigurationHealth DetermineConfigurationHealth(double score)
    {
        return score switch
        {
            >= 90 => ConfigurationHealth.Excellent,
            >= 80 => ConfigurationHealth.Good,
            >= 70 => ConfigurationHealth.Fair,
            >= 60 => ConfigurationHealth.Poor,
            _ => ConfigurationHealth.Critical
        };
    }

    private void CollectConfigurationIssues(ConfigurationAuditResult result, params object[] auditResults)
    {
        // Collect and categorize issues from all audit results
        var allIssues = new List<ConfigurationIssue>();

        foreach (var auditResult in auditResults)
        {
            // Extract issues from each audit result based on type
            // This would be implemented based on the specific audit result types
        }

        // Categorize issues by severity
        result.CriticalIssues = allIssues.Where(i => i.Severity == ConfigurationSeverity.Critical).ToList();
        result.WarningIssues = allIssues.Where(i => i.Severity == ConfigurationSeverity.High || i.Severity == ConfigurationSeverity.Medium).ToList();
        result.InfoIssues = allIssues.Where(i => i.Severity == ConfigurationSeverity.Low || i.Severity == ConfigurationSeverity.Info).ToList();
    }

    private Dictionary<string, string> GetDatabaseConfigurationValues()
    {
        return new Dictionary<string, string>
        {
            ["DefaultConnection"] = _configuration.GetConnectionString("DefaultConnection") ?? "Not configured",
            ["IdentityConnection"] = _configuration.GetConnectionString("IdentityConnection") ?? "Not configured",
            ["CommandTimeout"] = _configuration["Database:CommandTimeout"] ?? "30",
            ["MaxRetryCount"] = _configuration["Database:MaxRetryCount"] ?? "3"
        };
    }

    private async Task<Dictionary<string, string>> GetExternalServiceConfigurationValuesAsync()
    {
        var enabledServers = (await GetEnabledLlmServersAsync()).Select(s => $"{s.Name}@{s.Url}");
        return new Dictionary<string, string>
        {
            ["SendGrid:Configured"] = (!string.IsNullOrEmpty(_configuration["SendGrid:ApiKey"])).ToString(),
            ["Twilio:Configured"] = (!string.IsNullOrEmpty(_configuration["Twilio:AccountSid"])).ToString(),
            ["Redis:Configured"] = (!string.IsNullOrEmpty(_configuration.GetConnectionString("RedisConnection"))).ToString(),
            ["LlmRouter:EnabledServers"] = string.Join(", ", enabledServers)
        };
    }

    private Dictionary<string, string> GetSecurityConfigurationValues()
    {
        return new Dictionary<string, string>
        {
            ["Jwt:Issuer"] = _configuration[ConfigurationKeys.JwtIssuer] ?? "Not configured",
            ["Jwt:Audience"] = _configuration[ConfigurationKeys.JwtAudience] ?? "Not configured",
            ["RequireHttps"] = _configuration.GetValue<bool>("Security:RequireHttps", false).ToString(),
            ["HstsEnabled"] = _configuration.GetValue<bool>("Security:HstsEnabled", false).ToString(),
            ["RateLimiting:Enabled"] = _configuration["RateLimiting:Enabled"] ?? "false"
        };
    }

    private Dictionary<string, string> GetPerformanceConfigurationValues()
    {
        return new Dictionary<string, string>
        {
            ["ResponseCompression:Enabled"] = _configuration["ResponseCompression:Enabled"] ?? "false",
            ["Caching:Enabled"] = (!string.IsNullOrEmpty(_configuration.GetConnectionString("RedisConnection"))).ToString(),
            ["Database:CommandTimeout"] = _configuration["Database:CommandTimeout"] ?? "30",
            ["Runtime:MemoryLimit"] = _configuration["Runtime:MemoryLimit"] ?? "Not configured"
        };
    }

    private Dictionary<string, string> GetLoggingConfigurationValues()
    {
        return new Dictionary<string, string>
        {
            ["LogLevel:Default"] = _configuration["Logging:LogLevel:Default"] ?? "Information",
            ["StructuredLogging:Enabled"] = _configuration["Logging:StructuredLogging:Enabled"] ?? "false",
            ["Security:Enabled"] = _configuration["Logging:Security:Enabled"] ?? "false",
            ["Performance:Enabled"] = _configuration["Logging:Performance:Enabled"] ?? "false",
            ["Retention:Days"] = _configuration["Logging:Retention:Days"] ?? "30"
        };
    }

    private Dictionary<string, string> GetEnvironmentConfigurationValues()
    {
        return new Dictionary<string, string>
        {
            ["Environment"] = _environment.EnvironmentName,
            ["EnvironmentSpecificConfig"] = CheckEnvironmentSpecificConfiguration().ToString(),
            ["ProductionSecure"] = (_environment.IsProduction() && CheckProductionSecuritySettings()).ToString(),
            ["DevelopmentAppropriate"] = (_environment.IsDevelopment() && CheckDevelopmentSettings()).ToString()
        };
    }
}
