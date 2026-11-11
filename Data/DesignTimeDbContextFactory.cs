using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using SailNexus.Data.Encryption;

namespace SailNexus.Data;

/// <summary>
/// Factory for creating SailboatNexusContext at design time for EF Core migrations.
/// Reads user secrets and environment variables in addition to
/// <c>appsettings.json</c> so that developers whose local SQL Server isn't
/// LocalDB (e.g. Linux dockerized SQL Server) can still run
/// <c>dotnet ef migrations</c> without editing committed config files.
/// Precedence (highest to lowest): ENV &gt; user secrets &gt; appsettings.json.
/// </summary>
public class SailboatNexusContextFactory : IDesignTimeDbContextFactory<SailboatNexusContext>
{
    public SailboatNexusContext CreateDbContext(string[] args)
    {
        var configuration = BuildConfiguration();
        var optionsBuilder = new DbContextOptionsBuilder<SailboatNexusContext>();
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        optionsBuilder.UseSqlServer(connectionString);

        // Design-time has no IDataProtectionProvider. Converters affect
        // values, not schema — migrations only care about schema — so a
        // pass-through is correct here.
        FieldEncryption.InitializeForTests();

        return new SailboatNexusContext(optionsBuilder.Options);
    }

    internal static IConfigurationRoot BuildConfiguration()
    {
        return new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddUserSecrets<SailboatNexusContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build();
    }
}

/// <summary>
/// Factory for creating IdentityContext at design time for EF Core migrations.
/// </summary>
public class IdentityContextFactory : IDesignTimeDbContextFactory<IdentityContext>
{
    public IdentityContext CreateDbContext(string[] args)
    {
        var configuration = SailboatNexusContextFactory.BuildConfiguration();
        var optionsBuilder = new DbContextOptionsBuilder<IdentityContext>();
        var connectionString = configuration.GetConnectionString("IdentityConnection");

        optionsBuilder.UseSqlServer(connectionString);

        return new IdentityContext(optionsBuilder.Options);
    }
}
