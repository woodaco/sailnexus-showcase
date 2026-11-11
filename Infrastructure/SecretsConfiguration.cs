namespace SailNexus.Infrastructure;

public static class SecretsConfiguration
{
    private const string EnvFilePathEnvVar = "SAILNEXUS_ENV_FILE";
    private const string DisableUserSecretsEnvVar = "SAILNEXUS_DISABLE_USER_SECRETS";

    public static void ConfigureSecrets(WebApplicationBuilder builder)
    {
        // Canonical secrets source: .env (gitignored). This keeps local dev, Docker, and deployments aligned.
        //
        // Effective precedence (highest -> lowest):
        // 1) Process environment variables (CI/K8s/runtime injection)
        // 2) Derived/bridged keys (computed only when missing)
        // 3) .env file (canonical for this repo)
        // 4) User-secrets (dev fallback; can be disabled)
        // 5) Committed defaults (appsettings.json)

        // In development, keep user-secrets as a migration fallback (so existing dev setups keep working),
        // but let .env override them. Disable with SAILNEXUS_DISABLE_USER_SECRETS=true.
        if (builder.Environment.IsDevelopment() &&
            !string.Equals(Environment.GetEnvironmentVariable(DisableUserSecretsEnvVar), "true", StringComparison.OrdinalIgnoreCase))
        {
            builder.Configuration.AddUserSecrets<Program>();
        }

        // Load .env (raw key/value pairs)
        TryAddDotEnv(builder);

        // Load process environment variables last so they always win.
        builder.Configuration.AddEnvironmentVariables();

        // Compute derived configuration keys from env-style keys only if the target keys are missing.
        ApplyDerivedConfiguration(builder);

    }

    private static bool TryAddDotEnv(WebApplicationBuilder builder)
    {
        var envFilePath = GetEnvFilePath(builder);
        if (string.IsNullOrWhiteSpace(envFilePath))
            return false;

        if (!File.Exists(envFilePath))
            return false;

        var raw = ParseDotEnvFile(envFilePath);
        if (raw.Count == 0)
            return false;

        builder.Configuration.AddInMemoryCollection(raw!);
        return true;
    }

    private static string? GetEnvFilePath(WebApplicationBuilder builder)
    {
        // 1) Explicit override
        var explicitPath = Environment.GetEnvironmentVariable(EnvFilePathEnvVar);
        if (!string.IsNullOrWhiteSpace(explicitPath))
            return explicitPath;

        // 2) Repo-local .env (dev convenience)
        var repoDotEnv = Path.Combine(builder.Environment.ContentRootPath, ".env");
        if (File.Exists(repoDotEnv))
            return repoDotEnv;

        // 3) User profile fallback (optional)
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(userProfile))
        {
            var userEnv = Path.Combine(userProfile, ".sailnexus", "sailnexus.env");
            if (File.Exists(userEnv))
                return userEnv;
        }

        return null;
    }

    private static Dictionary<string, string> ParseDotEnvFile(string filePath)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in File.ReadAllLines(filePath))
        {
            var trimmed = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
                continue;
            if (trimmed.StartsWith("#"))
                continue;

            // Support: export KEY=VALUE
            if (trimmed.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring("export ".Length).TrimStart();

            var equalsIndex = trimmed.IndexOf('=');
            if (equalsIndex <= 0)
                continue;

            var key = trimmed.Substring(0, equalsIndex).Trim();
            var value = trimmed.Substring(equalsIndex + 1).Trim();

            // Strip surrounding quotes
            if (value.Length >= 2 &&
                ((value.StartsWith("\"") && value.EndsWith("\"")) || (value.StartsWith("'") && value.EndsWith("'"))))
            {
                value = value.Substring(1, value.Length - 2);
            }

            if (string.IsNullOrWhiteSpace(key))
                continue;

            result[key] = value;
        }

        return result;
    }

    private static void ApplyDerivedConfiguration(WebApplicationBuilder builder)
    {
        // Compute a final, last provider that only fills missing values.
        var derived = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        bool Missing(string key) => string.IsNullOrWhiteSpace(builder.Configuration[key]);

        string? First(params string[] keys)
        {
            foreach (var k in keys)
            {
                var v = builder.Configuration[k];
                if (!string.IsNullOrWhiteSpace(v))
                    return v;
            }
            return null;
        }

        // JWT
        if (Missing("Jwt:Key"))
        {
            var v = First("JWT_SECRET_KEY");
            if (!string.IsNullOrWhiteSpace(v))
                derived["Jwt:Key"] = v;
        }

        // Redis connection string (prefer full string if present, else build from password)
        // NOTE:
        // Redis in this repo's Docker Compose requires auth (REDIS_PASSWORD is required), but
        // `appsettings.json` includes a non-auth default ("localhost:6379"). That means the key
        // is technically "present" even when it's unusable against an auth-enabled Redis.
        //
        // So: if we have REDIS_PASSWORD (or a full REDIS_CONNECTION_STRING) and the effective
        // ConnectionStrings:RedisConnection does NOT already include a password, we bridge it.
        {
            var current = builder.Configuration.GetConnectionString("RedisConnection");
            var hasPassword =
                !string.IsNullOrWhiteSpace(current) &&
                current.Contains("password=", StringComparison.OrdinalIgnoreCase);

            if (!hasPassword)
            {
                var v = First("REDIS_CONNECTION_STRING");
                if (!string.IsNullOrWhiteSpace(v))
                {
                    derived["ConnectionStrings:RedisConnection"] = v;
                }
                else
                {
                    var pw = First("REDIS_PASSWORD");
                    if (!string.IsNullOrWhiteSpace(pw))
                    {
                        // Preserve the current host/port/options if present; otherwise default to localhost:6379.
                        // Append password as a StackExchange.Redis option.
                        var baseConn = string.IsNullOrWhiteSpace(current) ? "localhost:6379" : current.Trim();

                        // If someone put a redis:// URI here, normalize it to StackExchange.Redis format.
                        if (baseConn.StartsWith("redis://", StringComparison.OrdinalIgnoreCase) ||
                            baseConn.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase))
                        {
                            try
                            {
                                var uri = new Uri(baseConn);
                                var port = uri.Port <= 0 ? 6379 : uri.Port;
                                baseConn = $"{uri.Host}:{port}";

                                if (uri.Scheme.Equals("rediss", StringComparison.OrdinalIgnoreCase))
                                    baseConn += ",ssl=true";
                            }
                            catch
                            {
                                // If parsing fails, fall back to localhost.
                                baseConn = "localhost:6379";
                            }
                        }

                        derived["ConnectionStrings:RedisConnection"] = $"{baseConn},password={pw}";
                    }
                }
            }
        }

        // Python scraper API key - ALWAYS derive from PYTHON_SCRAPER_API_KEY when set.
        // This ensures the .env canonical value overrides stale user-secrets entries
        // (e.g. "test-api-key-for-integration-tests" left over from test runs).
        {
            var v = First("PYTHON_SCRAPER_API_KEY");
            if (!string.IsNullOrWhiteSpace(v))
                derived["PythonScraperService:ApiKey"] = v;
        }

        // Python request signing secret - ALWAYS derive when set (same rationale as API key)
        {
            var v = First("PYTHON_SCRAPER_SIGNING_SECRET", "REQUEST_SIGNING_SECRET");
            if (!string.IsNullOrWhiteSpace(v))
                derived["PythonScraperService:SigningSecret"] = v;
        }

        // Default admin (support both names used by your scripts)
        if (Missing("DefaultAdmin:Email"))
        {
            var v = First("DEFAULT_ADMIN_EMAIL", "ADMIN_EMAIL");
            if (!string.IsNullOrWhiteSpace(v))
                derived["DefaultAdmin:Email"] = v;
        }

        if (Missing("DefaultAdmin:Password"))
        {
            var v = First("DEFAULT_ADMIN_PASSWORD", "ADMIN_PASSWORD");
            if (!string.IsNullOrWhiteSpace(v))
                derived["DefaultAdmin:Password"] = v;
        }

        // SendGrid
        if (Missing("SendGrid:ApiKey"))
        {
            var v = First("SENDGRID_API_KEY");
            if (!string.IsNullOrWhiteSpace(v))
                derived["SendGrid:ApiKey"] = v;
        }

        // Twilio
        if (Missing("Twilio:AccountSid"))
        {
            var v = First("TWILIO_ACCOUNT_SID");
            if (!string.IsNullOrWhiteSpace(v))
                derived["Twilio:AccountSid"] = v;
        }

        if (Missing("Twilio:AuthToken"))
        {
            var v = First("TWILIO_AUTH_TOKEN");
            if (!string.IsNullOrWhiteSpace(v))
                derived["Twilio:AuthToken"] = v;
        }

        // Travel APIs
        if (Missing("TravelAPIs:AmadeusApiKey"))
        {
            var v = First("AMADEUS_API_KEY", "TravelAPIs:AmadeusApiKey");
            if (!string.IsNullOrWhiteSpace(v))
                derived["TravelAPIs:AmadeusApiKey"] = v;
        }
        if (Missing("TravelAPIs:BookingApiKey"))
        {
            var v = First("BOOKING_API_KEY", "TravelAPIs:BookingApiKey");
            if (!string.IsNullOrWhiteSpace(v))
                derived["TravelAPIs:BookingApiKey"] = v;
        }
        if (Missing("TravelAPIs:ExchangeRateApiKey"))
        {
            var v = First("EXCHANGE_RATE_API_KEY", "TravelAPIs:ExchangeRateApiKey");
            if (!string.IsNullOrWhiteSpace(v))
                derived["TravelAPIs:ExchangeRateApiKey"] = v;
        }
        if (Missing("TravelAPIs:GoogleMapsApiKey"))
        {
            var v = First("GOOGLE_MAPS_API_KEY", "TravelAPIs:GoogleMapsApiKey");
            if (!string.IsNullOrWhiteSpace(v))
                derived["TravelAPIs:GoogleMapsApiKey"] = v;
        }

        // Azure
        if (Missing("ImageStorage:AzureConnectionString"))
        {
            var v = First("AZURE_STORAGE_CONNECTION_STRING");
            if (!string.IsNullOrWhiteSpace(v))
                derived["ImageStorage:AzureConnectionString"] = v;
        }
        if (Missing("ImageStorage:AzureContainer"))
        {
            var v = First("AZURE_STORAGE_CONTAINER");
            if (!string.IsNullOrWhiteSpace(v))
                derived["ImageStorage:AzureContainer"] = v;
        }

        // Stripe (Payments)
        // Support both test and live keys via environment variables
        if (Missing("Stripe:SecretKey") && Missing("Stripe:TestSecretKey") && Missing("Stripe:LiveSecretKey"))
        {
            var v = First("STRIPE_SECRET_KEY");
            if (!string.IsNullOrWhiteSpace(v))
            {
                // Route to the appropriate key based on prefix
                if (v.StartsWith("sk_test_", StringComparison.OrdinalIgnoreCase))
                    derived["Stripe:TestSecretKey"] = v;
                else if (v.StartsWith("sk_live_", StringComparison.OrdinalIgnoreCase))
                    derived["Stripe:LiveSecretKey"] = v;
                else
                    derived["Stripe:SecretKey"] = v; // Fallback generic
            }
        }
        if (Missing("Stripe:PublishableKey"))
        {
            var v = First("STRIPE_PUBLISHABLE_KEY");
            if (!string.IsNullOrWhiteSpace(v))
                derived["Stripe:PublishableKey"] = v;
        }
        if (Missing("Stripe:WebhookSecret"))
        {
            var v = First("STRIPE_WEBHOOK_SECRET");
            if (!string.IsNullOrWhiteSpace(v))
                derived["Stripe:WebhookSecret"] = v;
        }

        // LLM Provider API Keys
        if (Missing("LlmProviders:OpenAI:ApiKey"))
        {
            var v = First("OPENAI_API_KEY");
            if (!string.IsNullOrWhiteSpace(v))
                derived["LlmProviders:OpenAI:ApiKey"] = v;
        }
        if (Missing("LlmProviders:Anthropic:ApiKey"))
        {
            var v = First("ANTHROPIC_API_KEY");
            if (!string.IsNullOrWhiteSpace(v))
                derived["LlmProviders:Anthropic:ApiKey"] = v;
        }
        if (Missing("LlmProviders:AzureOpenAI:ApiKey"))
        {
            var v = First("AZURE_OPENAI_API_KEY");
            if (!string.IsNullOrWhiteSpace(v))
                derived["LlmProviders:AzureOpenAI:ApiKey"] = v;
        }

        // Proxy Providers - credentials are loaded via CredentialsConfigKey pattern
        // The pattern is ProxyProviders:{ProviderType}:Username/Password
        // Note: .env files use __ instead of : for nested keys (e.g., ProxyProviders__IPRoyal__Username)

        // IPRoyal (legacy env var format support)
        if (Missing("ProxyProviders:IPRoyal:Username"))
        {
            var v = First("IPROYAL_USERNAME");
            if (!string.IsNullOrWhiteSpace(v))
                derived["ProxyProviders:IPRoyal:Username"] = v;
        }
        if (Missing("ProxyProviders:IPRoyal:Password"))
        {
            var v = First("IPROYAL_PASSWORD");
            if (!string.IsNullOrWhiteSpace(v))
                derived["ProxyProviders:IPRoyal:Password"] = v;
        }
        if (Missing("ProxyProviders:IPRoyal:Host"))
        {
            var v = First("IPROYAL_HOST");
            if (!string.IsNullOrWhiteSpace(v))
                derived["ProxyProviders:IPRoyal:Host"] = v;
        }
        if (Missing("ProxyProviders:IPRoyal:Port"))
        {
            var v = First("IPROYAL_PORT");
            if (!string.IsNullOrWhiteSpace(v))
                derived["ProxyProviders:IPRoyal:Port"] = v;
        }
        if (Missing("ProxyProviders:IPRoyal:Country"))
        {
            var v = First("IPROYAL_COUNTRY");
            if (!string.IsNullOrWhiteSpace(v))
                derived["ProxyProviders:IPRoyal:Country"] = v;
        }

        // Image Storage - AWS S3
        if (Missing("ImageStorage:AWS:AccessKeyId"))
        {
            var v = First("AWS_ACCESS_KEY_ID");
            if (!string.IsNullOrWhiteSpace(v))
                derived["ImageStorage:AWS:AccessKeyId"] = v;
        }
        if (Missing("ImageStorage:AWS:SecretAccessKey"))
        {
            var v = First("AWS_SECRET_ACCESS_KEY");
            if (!string.IsNullOrWhiteSpace(v))
                derived["ImageStorage:AWS:SecretAccessKey"] = v;
        }

        // Image Storage - Google Cloud Storage
        if (Missing("ImageStorage:GCS:ServiceAccountJson"))
        {
            var v = First("GCS_SERVICE_ACCOUNT_JSON");
            if (!string.IsNullOrWhiteSpace(v))
                derived["ImageStorage:GCS:ServiceAccountJson"] = v;
        }

        if (derived.Count > 0)
            builder.Configuration.AddInMemoryCollection(derived);
    }

    public static void ValidateRequiredSecrets(IConfiguration configuration, ILogger logger)
    {
        var requiredSecrets = new Dictionary<string, string>
        {
            ["ConnectionStrings:DefaultConnection"] = "Database connection string",
            ["ConnectionStrings:IdentityConnection"] = "Identity database connection string",
            ["Jwt:Key"] = "JWT signing key"
        };

        var missingSecrets = new List<string>();

        foreach (var secret in requiredSecrets)
        {
            var value = configuration[secret.Key];
            if (string.IsNullOrEmpty(value))
            {
                missingSecrets.Add($"{secret.Value} ({secret.Key})");
            }
        }

        if (missingSecrets.Any())
        {
            var errorMessage = $"Missing required configuration secrets: {string.Join(", ", missingSecrets)}";
            logger.LogError(errorMessage);
            throw new InvalidOperationException(errorMessage);
        }

        // Validate JWT key strength
        var jwtKey = configuration["Jwt:Key"];
        if (!string.IsNullOrEmpty(jwtKey) && jwtKey.Length < 32)
        {
            logger.LogError("JWT key must be at least 32 characters long for security");
            throw new InvalidOperationException("JWT key must be at least 32 characters long for security");
        }

        logger.LogInformation("All required secrets are configured");
    }

    public static void LogSecretsStatus(IConfiguration configuration, ILogger logger)
    {
        var secretsStatus = new Dictionary<string, bool>
        {
            ["Database Connection"] = !string.IsNullOrEmpty(configuration.GetConnectionString("DefaultConnection")),
            ["Identity Database"] = !string.IsNullOrEmpty(configuration.GetConnectionString("IdentityConnection")),
            ["Redis Connection"] = !string.IsNullOrEmpty(configuration.GetConnectionString("RedisConnection")),
            ["SendGrid API Key"] = !string.IsNullOrEmpty(configuration["SendGrid:ApiKey"]),
            ["Twilio Account SID"] = !string.IsNullOrEmpty(configuration["Twilio:AccountSid"]),
            ["Twilio Auth Token"] = !string.IsNullOrEmpty(configuration["Twilio:AuthToken"]),
            ["PythonScraperService API Key"] = !string.IsNullOrEmpty(configuration["PythonScraperService:ApiKey"]),
            ["PythonScraperService Signing Secret"] = !string.IsNullOrEmpty(configuration["PythonScraperService:SigningSecret"]),
            ["JWT Secret Key"] = !string.IsNullOrEmpty(configuration["Jwt:Key"]),
            ["App Base URL"] = !string.IsNullOrEmpty(configuration["App:BaseUrl"]),
            ["Default Admin Email"] = !string.IsNullOrEmpty(configuration["DefaultAdmin:Email"]),
            ["Default Admin Password"] = !string.IsNullOrEmpty(configuration["DefaultAdmin:Password"]),
            ["Amadeus API Key"] = !string.IsNullOrEmpty(configuration["TravelAPIs:AmadeusApiKey"]),
            ["Booking API Key"] = !string.IsNullOrEmpty(configuration["TravelAPIs:BookingApiKey"]),
            ["Exchange Rate API Key"] = !string.IsNullOrEmpty(configuration["TravelAPIs:ExchangeRateApiKey"]),
            ["Google Maps API Key"] = !string.IsNullOrEmpty(configuration["TravelAPIs:GoogleMapsApiKey"]),
            // Only check Azure Storage if we're actually using Azure storage
            ["Azure Storage Connection"] = configuration["ImageStorage:Type"] != "Azure" || !string.IsNullOrEmpty(configuration["ImageStorage:AzureConnectionString"]),
            ["Azure Storage Container"] = configuration["ImageStorage:Type"] != "Azure" || !string.IsNullOrEmpty(configuration["ImageStorage:AzureContainer"]),
            // Stripe (check for any of the secret key variants)
            ["Stripe Secret Key"] = !string.IsNullOrEmpty(configuration["Stripe:SecretKey"]) ||
                                    !string.IsNullOrEmpty(configuration["Stripe:TestSecretKey"]) ||
                                    !string.IsNullOrEmpty(configuration["Stripe:LiveSecretKey"]),
            ["Stripe Webhook Secret"] = !string.IsNullOrEmpty(configuration["Stripe:WebhookSecret"]),
            // Proxy Providers (credentials via CredentialsConfigKey pattern)
            ["IPRoyal Credentials"] = !string.IsNullOrEmpty(configuration["ProxyProviders:IPRoyal:Username"]) ||
                                      !string.IsNullOrEmpty(configuration["IPROYAL_USERNAME"]),
            ["BrightData Credentials"] = !string.IsNullOrEmpty(configuration["ProxyProviders:BrightData:Username"]),
            ["Oxylabs Credentials"] = !string.IsNullOrEmpty(configuration["ProxyProviders:Oxylabs:Username"]),
            ["SmartProxy Credentials"] = !string.IsNullOrEmpty(configuration["ProxyProviders:SmartProxy:Username"]),
            // LLM Provider API Keys (via ApiKeyConfigKey pattern)
            ["OpenAI API Key"] = !string.IsNullOrEmpty(configuration["LlmProviders:OpenAI:ApiKey"]),
            ["Anthropic API Key"] = !string.IsNullOrEmpty(configuration["LlmProviders:Anthropic:ApiKey"]),
            ["Azure OpenAI API Key"] = !string.IsNullOrEmpty(configuration["LlmProviders:AzureOpenAI:ApiKey"]),
            // Image Storage (credentials via config key pattern)
            ["AWS S3 Credentials"] = !string.IsNullOrEmpty(configuration["ImageStorage:AWS:AccessKeyId"]),
            ["GCS Service Account"] = !string.IsNullOrEmpty(configuration["ImageStorage:GCS:ServiceAccountJson"])
        };

        logger.LogInformation("Secrets Configuration Status:");
        foreach (var status in secretsStatus)
        {
            var statusText = status.Value ? "✓ Configured" : "✗ Missing";
            logger.LogInformation("  {SecretName}: {Status}", status.Key, statusText);
        }
    }
}
