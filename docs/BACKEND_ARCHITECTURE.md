# ASP.NET Core Backend Architecture

The ASP.NET Core backend is the master service: it owns data persistence, business logic, user management, and orchestration of Python scraper workers.

> **For "where does X live?" questions, start with
> [FEATURE_MAP.md](./FEATURE_MAP.md)** — it lists every controller,
> hub, hosted service, manager interface, and Hangfire job. This doc
> covers patterns and structure, not the full inventory.

## Core Architecture Patterns

### Master-Worker Pattern
- **Master**: ASP.NET Core service manages state, persistence, and coordination
- **Worker**: Python microservice handles scraping and data extraction
- **Communication**: Commands dispatched via HTTP (master → worker);
  callbacks flow back via Redis Streams (worker → master). Scraper
  callbacks flow via Redis Streams — see [PYTHON_SCRAPER_ARCHITECTURE.md](./PYTHON_SCRAPER_ARCHITECTURE.md)
  and [CLAUDE.md](../CLAUDE.md) for details.

### Dual Database Context
```csharp
// Primary business data
SailboatNexusContext
├── SailboatListings
├── ScraperConfigurations
├── ScraperRuns
├── PriceAlerts
└── MarketAnalytics

// Identity and user management
IdentityContext
├── Users (ApplicationUser)
├── Roles
├── UserClaims
└── RefreshTokens
```

### Entity Framework Migrations Setup

The project uses separate migration folders for each database context, configured in the `.csproj` file:

```xml
<Compile Include="Migrations/SailboatNexus/*.cs" />
<Compile Include="Migrations/Identity/*.cs" />
```

#### Creating migrations

**Critical**: always use `--output-dir` so files land in the
context-specific subfolder the `.csproj` requires.

Run these from `./scripts/dev.sh shell` (inside the backend container)
or on the host pointed at the same connection string — never inside a
PowerShell or LocalDB workflow.

```bash
# Main application database
dotnet ef migrations add MigrationName --context SailboatNexusContext --output-dir Migrations/SailboatNexus

# Identity database
dotnet ef migrations add MigrationName --context IdentityContext --output-dir Migrations/Identity

# Apply
dotnet ef database update --context SailboatNexusContext
dotnet ef database update --context IdentityContext

# Verify discovery (don't trust "Done" messages)
dotnet ef migrations list --context SailboatNexusContext
dotnet ef migrations list --context IdentityContext
```

To verify table state, query the running SQL Server in compose
(connection string from `.env` / user-secrets) — not LocalDB.

#### Common Migration Issues

**Problem**: `dotnet ef migrations list` returns "No migrations were found" despite migration files existing.

**Cause**: Migrations created in wrong folder (default `Migrations/` instead of context-specific subfolders).

**Solution**: 
1. Create proper folder structure: `Migrations/SailboatNexus/` and `Migrations/Identity/`
2. Always use `--output-dir` parameter when creating migrations
3. Verify with `dotnet ef migrations list` immediately after creation

**Warning**: Don't trust "Done" messages from `dotnet ef database update`. Always verify table creation with database queries.

## Key Components

### 1. Controllers Layer

#### API Controllers
- **`BoatsController`**: Boat listings, search, and filtering
- **`ScraperController`**: Scraper management and execution
- **`ScraperLifecycleController`**: Python worker lifecycle (register /
  deregister / boot) at `/api/scrapers/lifecycle/*`
- **`DashboardController`**: Analytics and metrics
- **`AuthController`**: Authentication and user management

> Scraper result callbacks are consumed from Redis Streams by
> `ScraperStreamConsumerService` — there is no inbound callback
> controller.

#### Administrative Controllers
- **`AdminAnalyticsController`**: System performance metrics
- **`AdminAuditController`**: Audit trail and compliance
- **`AlertsController`**: System alerts and notifications

### 2. Services Layer

#### Core Business Services
```csharp
// Scraper orchestration
IScraperManager
├── PythonScraperManager: Python worker lifecycle
├── ScraperConfigurationService: Template management
└── ScraperHealthService: Health monitoring

// Data processing
ILLMExtractionService: AI-powered data extraction
IDataQualityService: Validation and cleanup
IRecommendationService: Personalized suggestions
IGeoSpatialService: Location-based features
```

#### Infrastructure Services
```csharp
// Background processing
ImageProcessingBackgroundService
NotificationDigestBackgroundService
ScraperHealthMonitorService

// External integrations
IPythonLlmClient: Python LLM communication
ITravelCostCalculatorService: Cost analysis
IImageProcessingService: Image handling
```

### 3. Data Layer

#### Entity Models
```csharp
// Core entities
SailboatListing: Primary boat data
ScraperConfiguration: Scraper templates
ScraperRun: Execution tracking
ScraperTemplate: Reusable configurations

// User features
PriceAlert: User notifications
SavedSearch: Persistent queries
UserPreferences: Personalization
```

#### Repository Pattern
```csharp
IScraperRepository
├── GetByIdAsync()
├── GetActiveScrapersAsync()
├── UpdateAsync()
└── BulkOperationsAsync()

IScraperRunRepository
├── CreateAsync()
├── UpdateStatusAsync()
├── GetRunHistoryAsync()
└── GetActiveRunsAsync()
```

### 4. Real-time Communication

#### SignalR Hubs
```csharp
ScraperHub: Scraper status updates
├── ScrapingStarted
├── ScrapingProgress
├── ScrapingCompleted
└── ScrapingError

NotificationHub: User notifications
PriceUpdateHub: Real-time price changes
```

## Integration Patterns

### Python Service Integration

#### HTTP Command Dispatch (master → worker)
```csharp
// IPythonScraperHttpClient: signed, Polly-retried command calls
await _python.StartScrapeAsync(new ScrapingRequest
{
    Url = request.Url,
    RunId = runId,
    ScraperConfigurationId = scraperId,
    Config = request.Config,
});
```

#### Redis Stream Callback Consumption (worker → master)
```csharp
// ScraperStreamConsumerService reads from Redis Streams, dispatches
// to typed manager calls, and broadcasts via ISemanticBroadcaster.
case StreamListings when kind == "boat":
    var env = ParseEnvelope<ListingsPayload>(fields);
    await manager.ProcessListingsAsync(BuildListingsUpdate(env));
    break;
```

See [PYTHON_SCRAPER_ARCHITECTURE.md](./PYTHON_SCRAPER_ARCHITECTURE.md)
for the full stream catalog and end-to-end flow.

### LLM Integration

#### LLM Client Wrapper
```csharp
public class PythonLlmClient : IPythonLlmClient
{
    public async Task<LlmExtractionResult> ExtractDataAsync(string html, string template)
    {
        var request = new
        {
            html = html,
            extractionTemplate = template
        };
        
        var response = await _httpClient.PostAsync("/api/v1/llm/extract-data", content);
        return await response.Content.ReadFromJsonAsync<LlmExtractionResult>();
    }
}
```

## Configuration Management

### Scraper Templates
```csharp
public class ScraperTemplate
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public string ScraperType { get; set; }
    public string BaseUrl { get; set; }
    public string SearchUrlTemplate { get; set; }
    public string ListingUrlPattern { get; set; }
    public string ExtractionSchema { get; set; }
    public Dictionary<string, object> Configuration { get; set; }
    public bool RequiresFlaresolverr { get; set; }
    public int AntiDetectionLevel { get; set; }
}
```

### Dynamic Configuration
```csharp
// Template-based scraper creation
public async Task<ScraperConfiguration> CreateFromTemplateAsync(
    int templateId, 
    Dictionary<string, object> parameters)
{
    var template = await _templateRepo.GetByIdAsync(templateId);
    
    var config = new ScraperConfiguration
    {
        Name = InterpolateTemplate(template.Name, parameters),
        BaseUrl = InterpolateTemplate(template.BaseUrl, parameters),
        SearchUrlTemplate = InterpolateTemplate(template.SearchUrlTemplate, parameters),
        ExtractionSchema = InterpolateTemplate(template.ExtractionSchema, parameters),
        ScraperType = template.ScraperType,
        Configuration = MergeConfiguration(template.Configuration, parameters)
    };
    
    return await _configRepo.CreateAsync(config);
}
```

## Background Processing

### Hangfire Integration
```csharp
// Startup.cs
services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_170)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(connectionString));

// Scheduled jobs
[RecurringJob("scraper-health-check")]
public async Task CheckScraperHealth()
{
    var activeScrapers = await _scraperRepo.GetActiveScrapersAsync();
    
    foreach (var scraper in activeScrapers)
    {
        var health = await _pythonClient.GetHealthAsync(scraper.Id);
        
        if (!health.IsHealthy)
        {
            await _alertService.CreateAlertAsync(new ScraperAlert
            {
                ScraperId = scraper.Id,
                AlertType = ScraperAlertType.HealthCheck,
                Message = $"Scraper {scraper.Name} failed health check",
                Severity = AlertSeverity.Warning
            });
        }
    }
}
```

## Security Architecture

### Authentication Flow
```csharp
// JWT token generation
public async Task<LoginResponse> LoginAsync(LoginRequest request)
{
    var user = await _userManager.FindByEmailAsync(request.Email);
    
    if (await _userManager.CheckPasswordAsync(user, request.Password))
    {
        var token = GenerateJwtToken(user);
        var refreshToken = GenerateRefreshToken();
        
        user.RefreshToken = refreshToken;
        user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(7);
        
        await _userManager.UpdateAsync(user);
        
        return new LoginResponse
        {
            Token = token,
            RefreshToken = refreshToken,
            User = _mapper.Map<UserDto>(user)
        };
    }
    
    throw new UnauthorizedAccessException("Invalid credentials");
}
```

### API Security
```csharp
// Python service authentication
private bool IsValidApiKey()
{
    var apiKey = Request.Headers["X-API-Key"].FirstOrDefault();
    var expectedApiKey = _configuration["PythonService:ApiKey"];
    
    return apiKey == expectedApiKey;
}

// Rate limiting
[EnableRateLimiting("ApiRateLimit")]
public class ScraperController : ControllerBase
{
    // Rate limited endpoints
}
```

## Error Handling

### Global Exception Middleware
```csharp
public class GlobalExceptionMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (ValidationException ex)
        {
            await HandleValidationExceptionAsync(context, ex);
        }
        catch (BusinessLogicException ex)
        {
            await HandleBusinessExceptionAsync(context, ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception occurred");
            await HandleGenericExceptionAsync(context, ex);
        }
    }
}
```

### Structured Logging
```csharp
// Serilog configuration
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/sail-nexus-.txt", rollingInterval: RollingInterval.Day)
    .WriteTo.SignalR() // Real-time log viewer
    .CreateLogger();

// Correlation ID tracking
public class CorrelationIdMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var correlationId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault()
                          ?? Guid.NewGuid().ToString();
        
        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            context.Response.Headers.Add("X-Correlation-ID", correlationId);
            await next(context);
        }
    }
}
```

## Performance Optimizations

### Database Optimization
```csharp
// Entity Framework configuration
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    // Indexes for performance
    modelBuilder.Entity<SailboatListing>()
        .HasIndex(l => new { l.Price, l.Length, l.Year })
        .HasDatabaseName("IX_SailboatListing_SearchOptimized");
    
    // Query filters
    modelBuilder.Entity<SailboatListing>()
        .HasQueryFilter(l => !l.IsDeleted);
    
    // Value converters
    modelBuilder.Entity<ScraperConfiguration>()
        .Property(e => e.Configuration)
        .HasConversion(
            v => JsonSerializer.Serialize(v),
            v => JsonSerializer.Deserialize<Dictionary<string, object>>(v));
}
```

### Caching Strategy
```csharp
public class MemoryCacheService : ICacheService
{
    private readonly IMemoryCache _cache;
    
    public async Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> getItem, TimeSpan? expiry = null)
    {
        if (_cache.TryGetValue(key, out T cachedItem))
        {
            return cachedItem;
        }
        
        var item = await getItem();
        
        _cache.Set(key, item, expiry ?? TimeSpan.FromMinutes(15));
        
        return item;
    }
}
```

## Testing Strategy

### Unit Testing
```csharp
[Fact]
public async Task CreateScraperFromTemplate_ShouldInterpolateParameters()
{
    // Arrange
    var template = new ScraperTemplate
    {
        Name = "Test {SiteName} Scraper",
        BaseUrl = "https://{Domain}",
        SearchUrlTemplate = "https://{Domain}/search?q={Query}"
    };
    
    var parameters = new Dictionary<string, object>
    {
        ["SiteName"] = "YachtWorld",
        ["Domain"] = "yachtworld.com",
        ["Query"] = "sailboat"
    };
    
    // Act
    var result = await _service.CreateFromTemplateAsync(template.Id, parameters);
    
    // Assert
    Assert.Equal("Test YachtWorld Scraper", result.Name);
    Assert.Equal("https://yachtworld.com", result.BaseUrl);
}
```

### Integration Testing
```csharp
public class ScraperControllerIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task StartScraper_ShouldReturnSuccess_WhenValidConfiguration()
    {
        // Arrange
        var client = _factory.CreateClient();
        var request = new RunScraperRequest { ScraperId = 1 };
        
        // Act
        var response = await client.PostAsJsonAsync("/api/scrapers/1/start", request);
        
        // Assert
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ApiResponse>();
        Assert.True(result.Success);
    }
}
```

