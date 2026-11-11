using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data;

public static partial class ConfigurationSeeder
{

    public static async Task SeedProxyProviderConfigurationAsync(
        SailboatNexusContext context,
        IConfiguration? configuration,
        ILogger? logger = null)
    {
        if (await context.ProxyProviderConfigurations.AnyAsync())
        {
            logger?.LogInformation("Proxy provider configuration already exists, skipping seed");
            return;
        }

        // Read non-sensitive settings from configuration
        var host = configuration?["ProxyProviders:IPRoyal:Host"]
            ?? configuration?["IPROYAL_HOST"]
            ?? Environment.GetEnvironmentVariable("IPROYAL_HOST")
            ?? "geo.iproyal.com";
        // Strict parse: if IPROYAL_PORT is set but unparseable (e.g. "abc",
        // "12321 ", "12321\n"), log a warning and fall back to the documented
        // default 12321 instead of silently swallowing the bad value.
        const int defaultIPRoyalPort = 12321;
        var portStr = configuration?["ProxyProviders:IPRoyal:Port"]
            ?? configuration?["IPROYAL_PORT"]
            ?? Environment.GetEnvironmentVariable("IPROYAL_PORT");
        int port;
        if (string.IsNullOrWhiteSpace(portStr))
        {
            port = defaultIPRoyalPort;
        }
        else if (int.TryParse(portStr.Trim(),
                     System.Globalization.NumberStyles.Integer,
                     System.Globalization.CultureInfo.InvariantCulture,
                     out var parsedPort) &&
                 parsedPort is > 0 and <= 65535)
        {
            port = parsedPort;
        }
        else
        {
            logger?.LogWarning(
                "IPRoyal proxy port \"{PortStr}\" is not a valid TCP port (1..65535); falling back to default {DefaultPort}",
                portStr, defaultIPRoyalPort);
            port = defaultIPRoyalPort;
        }
        var country = configuration?["ProxyProviders:IPRoyal:Country"]
            ?? configuration?["IPROYAL_COUNTRY"]
            ?? Environment.GetEnvironmentVariable("IPROYAL_COUNTRY")
            ?? "us";

        logger?.LogInformation("Seeding IPRoyal proxy provider configuration (credentials from .env)...");

        var proxyProvider = new ProxyProviderConfiguration
        {
            ProviderType = "IPRoyal",
            Name = "IPRoyal Residential",
            IsEnabled = true,
            // Credentials are read at runtime from .env via IConfiguration
            CredentialsConfigKey = "ProxyProviders:IPRoyal",
            ProxyHost = host,
            ProxyPort = port,
            Protocol = "http",
            Country = country,
            SessionType = "rotating",
            SessionDurationMinutes = 10,
            UseResidential = true,
            UseDatacenter = false,
            UseMobile = false,
            MaxConcurrentConnections = 10,
            ConnectionTimeoutSeconds = 30,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await context.ProxyProviderConfigurations.AddAsync(proxyProvider);
        await context.SaveChangesAsync();

        logger?.LogInformation("Seeded IPRoyal proxy provider configuration: Host={Host}:{Port}, Country={Country}",
            host, port, country);
    }

    /// <summary>
    /// Seeds all initial configuration values required for the Python service.
    /// Call this during application startup.
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="configuration">Application configuration for environment-aware URL resolution</param>
    /// <param name="logger">Optional logger</param>
}
