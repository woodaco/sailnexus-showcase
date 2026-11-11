# Integration Patterns & API Contracts

Integration patterns, API contracts, and communication protocols between the ASP.NET Core backend, Python scraper service, Svelte frontend, and external services.

## Architecture Integration Flow

```mermaid
graph TB
    UI[Svelte Frontend] -->|HTTP API| ASP[ASP.NET Core Backend]
    UI <-->|SignalR| ASP
    ASP -->|HTTP commands| PY[Python Scraper Service]
    PY -->|HTTP lifecycle| ASP
    ASP <-->|Redis Streams| RD[(Redis)]
    PY  <-->|Redis Streams| RD
    PY -->|HTTP| FS[FlareSolverr]
    PY -->|HTTP| LLM[LLM router → managed + external]
    ASP -->|EF Core| DB[(SQL Server dual context)]
    ASP -->|Hangfire| DB
```

**Communication rules** (always read these together):

- HTTP is for **commands only** — `.NET → Python` start/stop/test
  (signed with HMAC), plus `Python → .NET` boot/shutdown/registration
  via `/api/scrapers/lifecycle/*`.
- Everything else — status, progress, listings, semantic payloads,
  errors, heartbeats, enrichment requests + results, learning-rule
  events, worker-state events, LLM activity — flows over **Redis
  Streams**. See [FEATURE_MAP.md](./FEATURE_MAP.md#redis-streams-canonical-inventory)
  for the full stream inventory.
- SignalR broadcasts originate inside the stream consumer, not from
  inbound HTTP handlers.

## Frontend ↔ Backend Integration

### Authentication Flow
```typescript
// Frontend: Login process
async function login(email: string, password: string) {
  const response = await apiService.post('/auth/login', { email, password });
  
  if (response.success) {
    authStore.setUser(response.data.user);
    authStore.setToken(response.data.token);
    
    // Initialize SignalR with new token
    await signalrService.reconnect();
  }
  
  return response;
}
```

```csharp
// Backend: Authentication endpoint
[HttpPost("login")]
public async Task<IActionResult> Login([FromBody] LoginRequest request)
{
    var user = await _userManager.FindByEmailAsync(request.Email);
    
    if (await _userManager.CheckPasswordAsync(user, request.Password))
    {
        var token = _jwtService.GenerateToken(user);
        var refreshToken = _jwtService.GenerateRefreshToken();
        
        return Ok(new LoginResponse
        {
            Token = token,
            RefreshToken = refreshToken,
            User = _mapper.Map<UserDto>(user)
        });
    }
    
    return Unauthorized(new { message = "Invalid credentials" });
}
```

### Real-time Communication (SignalR)
```typescript
// Frontend: SignalR setup
class SignalRService {
  private connection: HubConnection;
  
  async initialize() {
    this.connection = new HubConnectionBuilder()
      .withUrl('/scraperHub', {
        accessTokenFactory: () => authStore.token
      })
      .withAutomaticReconnect()
      .build();
    
    // Event handlers
    this.connection.on('ScrapingStarted', this.handleScrapingStarted);
    this.connection.on('ScrapingProgress', this.handleScrapingProgress);
    this.connection.on('ScrapingCompleted', this.handleScrapingCompleted);
    
    await this.connection.start();
  }
  
  private handleScrapingStarted = (data: ScrapingEvent) => {
    scraperStore.updateScraperStatus(data.scraperId, 'Running');
    notificationStore.addNotification({
      type: 'info',
      message: `Scraper "${data.scraperName}" started`
    });
  };
}
```

```csharp
// Backend: SignalR Hub
[Authorize]
public class ScraperHub : Hub
{
    public async Task JoinScraperGroup(int scraperId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"scraper-{scraperId}");
    }
    
    public async Task LeaveScraperGroup(int scraperId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"scraper-{scraperId}");
    }
}

// Broadcasting updates
public async Task NotifyScrapingStarted(int scraperId, string scraperName)
{
    await _hubContext.Clients.All.SendAsync("ScrapingStarted", new
    {
        scraperId,
        scraperName,
        timestamp = DateTime.UtcNow
    });
}
```

## Backend ↔ Python Service Integration

### Master-Worker Communication Pattern

#### ASP.NET → Python: Start Scraper
```csharp
// Backend: Starting a Python worker
public async Task<bool> StartPythonWorkerAsync(int scraperId, List<string> targetUrls)
{
    var scraper = await _scraperRepo.GetByIdAsync(scraperId);
    
    // Create run record
    var run = new ScraperRun
    {
        ScraperConfigurationId = scraperId,
        Status = ScraperRunStatus.Running,
        StartTime = DateTime.UtcNow,
        TargetUrls = string.Join(",", targetUrls)
    };
    
    await _runRepo.CreateAsync(run);
    
    // Call Python service
    var request = new
    {
        run_id = run.Id,
        scraper_id = scraperId,
        config = new
        {
            scraper_type = scraper.ScraperType,
            base_url = scraper.BaseUrl,
            search_url_template = scraper.SearchUrlTemplate,
            extraction_schema = scraper.ExtractionSchema,
            anti_detection_level = scraper.AntiDetectionLevel,
            use_flaresolverr = scraper.RequiresFlaresolverr,
            delay_between_requests = scraper.DelayBetweenRequests
        },
        target_urls = targetUrls,
        // No callback_url — Python publishes results onto Redis streams
        // consumed by ScraperStreamConsumerService. See the streams
        // section below.
    };
    
    var response = await _httpClient.PostAsJsonAsync("/api/v1/scrape/start", request);
    
    if (response.IsSuccessStatusCode)
    {
        var result = await response.Content.ReadFromJsonAsync<StartScrapingResponse>();
        return result.Success;
    }
    
    // Update run status on failure
    run.Status = ScraperRunStatus.Failed;
    run.ErrorMessage = "Failed to start Python worker";
    await _runRepo.UpdateAsync(run);
    
    return false;
}
```

```python
# Python: Start scraping endpoint
@router.post("/scrape/start", response_model=StartScrapingResponse)
async def start_scraping(request: StartScrapingRequest):
    try:
        # Validate configuration
        if not request.config.base_url:
            return StartScrapingResponse(
                success=False,
                message="Base URL is required",
                run_id=request.run_id
            )
        
        # Create worker task
        success = await worker_manager.start_scraping_task(
            run_id=request.run_id,
            scraper_id=request.scraper_id,
            config=request.config,
            target_urls=request.target_urls,
        )

        if success:
            # Report "running" on the scraper:status stream — no HTTP callback
            await get_callback_publisher().report_status(
                run_id=request.run_id,
                scraper_configuration_id=request.scraper_id,
                status="running",
            )
            
            return StartScrapingResponse(
                success=True,
                message="Scraping started successfully",
                run_id=request.run_id
            )
        else:
            return StartScrapingResponse(
                success=False,
                message="Failed to start scraping task",
                run_id=request.run_id
            )
            
    except Exception as e:
        logger.error(f"Error starting scraping task: {e}")
        return StartScrapingResponse(
            success=False,
            message=f"Internal error: {str(e)}",
            run_id=request.run_id
        )
```

#### Python → ASP.NET: Redis Streams (canonical callback path)

There is **no HTTP callback API**. Python publishes typed envelopes
onto per-domain Redis streams; `.NET`'s `ScraperStreamConsumerService`
reads via `XREADGROUP`, dispatches to a typed manager call, and ACKs.
SignalR broadcasts originate inside the consumer via
`ISemanticBroadcaster` — never from inbound HTTP.

```python
# Python: publish a typed event (no HTTP)
from scraper_service.integrations.callback_publisher import get_callback_publisher

publisher = get_callback_publisher()
await publisher.report_listings_found(
    run_id=run_id,
    scraper_configuration_id=scraper_id,
    listings=extracted_listings,
)
await publisher.report_progress(run_id=run_id, progress_pct=42.0, stage="extracting")
await publisher.report_status(run_id=run_id, status="completed")
```

```csharp
// Backend: ScraperStreamConsumerService dispatch → typed manager call
case StreamListings when kind == "boat":
    var env = ParseEnvelope<ListingsPayload>(fields);
    await manager.ProcessListingsAsync(BuildListingsUpdate(env));
    await broadcaster.BroadcastListingsAsync(env);   // SignalR fan-out
    break;
```

**Stream inventory** (full table:
[FEATURE_MAP.md](./FEATURE_MAP.md#redis-streams-canonical-inventory)):

- `scraper:status` — run lifecycle
- `scraper:progress` — progress %, stage
- `scraper:listings` — extracted listings
- `scraper:semantic` — per-listing semantic payloads
- `scraper:errors` — error events
- `scraper:heartbeat` — liveness pings
- `scraper:enrichment` — enrichment progress markers
- `scraper:fixture` — test fixture events
- `scraper:worker` — worker registration/state
- `scraper:learning_rules` — adaptive-learning rule events
  (see [ADAPTIVE_LEARNING.md](./ADAPTIVE_LEARNING.md))
- `enrichment:requests` (`.NET → Python`) — see
  [BOAT_ENRICHMENT.md](./BOAT_ENRICHMENT.md)
- `enrichment:results` (`Python → .NET`)
- `enrichment:results:dlq` — dead-letter for poison messages
- `llm:activity` — LLM request/response activity

**Schemas:** `scraper_service/streams/schemas.py` (Python) +
`DTOs/Scrapers/Streams/*.cs` (.NET). Both sides MUST agree.

**Idempotency:** `IScraperIdempotencyService` keys on
`(stream, messageId)`. Pending messages idle >60s are claimed via
`XAUTOCLAIM`.

**Cancellation:** Redis key
`scraper:run:{runId}:cancel_requested` (24h TTL). `.NET` sets it via
`IScraperCancellationSignal`; Python polls via
`CancellationSignal.is_cancel_requested()`. Terminal status clears
the key.

**HTTP lifecycle surface:** Python only calls `.NET` at
`/api/scrapers/lifecycle/*` for boot, shutdown, and registration —
not for status, results, or progress.

## API Contract Definitions

### Core API Models
```typescript
// Shared TypeScript definitions
export interface ScraperConfiguration {
  id: number;
  name: string;
  scraperType: string;
  baseUrl: string;
  searchUrlTemplate: string;
  listingUrlPattern: string;
  extractionSchema: string;
  status: ScraperStatus;
  lastRunTime?: Date;
  isActive: boolean;
  configuration: Record<string, any>;
}

export interface ScraperRun {
  id: number;
  scraperConfigurationId: number;
  status: ScraperRunStatus;
  startTime: Date;
  endTime?: Date;
  itemsFound: number;
  itemsProcessed: number;
  httpRequests: number;
  httpErrors: number;
  bytesDownloaded: number;
  errorMessage?: string;
  logOutput?: string;
}

export interface SailboatListing {
  id: number;
  title: string;
  price: number;
  currency: string;
  year?: number;
  make?: string;
  model?: string;
  length: number;
  beam?: number;
  draft?: number;
  location: string;
  latitude?: number;
  longitude?: number;
  description: string;
  images: string[];
  sourceUrl: string;
  scrapedAt: Date;
  confidence: number;
}
```

```csharp
// C# API models
public class StartScrapingRequest
{
    public int ScraperId { get; set; }
    public List<string> TargetUrls { get; set; } = new();
    public Dictionary<string, object> Parameters { get; set; } = new();
}

public class PythonScraperStatusUpdate
{
    public int RunId { get; set; }
    public int ScraperId { get; set; }
    public string Status { get; set; } = "";
    public Dictionary<string, object>? Details { get; set; }
    public Dictionary<string, object>? Results { get; set; }
    public string? Error { get; set; }
    public string? StackTrace { get; set; }
}

public class PythonScraperProgressUpdate
{
    public int RunId { get; set; }
    public Dictionary<string, object> Progress { get; set; } = new();
}
```

```python
# Python API models
from pydantic import BaseModel
from typing import Dict, List, Optional, Any

class ScraperConfig(BaseModel):
    scraper_type: str
    base_url: str
    search_url_template: str
    extraction_schema: str
    anti_detection_level: int = 1
    use_flaresolverr: bool = False
    use_proxy: bool = False
    delay_between_requests: float = 1.0

class StartScrapingRequest(BaseModel):
    run_id: int
    scraper_id: int
    config: ScraperConfig
    target_urls: List[str]
    # No callback_url field — results flow back over Redis streams.

class StartScrapingResponse(BaseModel):
    success: bool
    message: str
    run_id: int
    worker_id: Optional[str] = None

class HealthStatus(BaseModel):
    service: str = "online"
    database: str = "managed_by_aspnet"
    flaresolverr: str = "unknown"
    local_llm: str = "unknown"
    active_runs: int = 0
    system_resources: Dict[str, float] = {}
```

## External Service Integrations

### FlareSolverr Integration
```python
# Python: FlareSolverr client
class FlareSolverrClient:
    def __init__(self, base_url: str = "http://localhost:8192"):
        self.base_url = base_url.rstrip('/')
    
    async def solve_challenge(self, url: str, session_id: Optional[str] = None) -> Dict[str, Any]:
        """Solve Cloudflare challenge and return page content"""
        if not session_id:
            session_id = await self.create_session()
        
        payload = {
            "cmd": "request.get",
            "url": url,
            "session": session_id,
            "maxTimeout": 60000
        }
        
        async with httpx.AsyncClient(timeout=90) as client:
            response = await client.post(f"{self.base_url}/v1", json=payload)
            
            if response.status_code == 200:
                result = response.json()
                if result.get("status") == "ok":
                    solution = result.get("solution", {})
                    return {
                        "success": True,
                        "html": solution.get("response"),
                        "cookies": solution.get("cookies", []),
                        "user_agent": solution.get("userAgent"),
                        "session_id": session_id
                    }
            
            return {
                "success": False,
                "error": f"FlareSolverr request failed: {response.status_code}"
            }
```

### Local LLM Integration
```python
# Python: Local LLM client for data extraction
class LlmClient:
    def __init__(self, base_url: str = "http://localhost:1234"):
        self.base_url = base_url.rstrip('/')
    
    async def extract_data(self, html: str, extraction_template: str) -> Dict[str, Any]:
        """Extract structured data from HTML using LLM"""
        prompt = self._build_extraction_prompt(html, extraction_template)
        
        payload = {
            "model": "llama3.2",
            "prompt": prompt,
            "stream": False,
            "options": {
                "temperature": 0.1,
                "top_p": 0.9,
                "stop": ["</json>"]
            }
        }
        
        async with httpx.AsyncClient(timeout=120) as client:
            response = await client.post(f"{self.base_url}/v1/chat/completions", json=payload)
            
            if response.status_code == 200:
                result = response.json()
                try:
                    # Parse JSON from LLM response
                    json_start = result['response'].find('{')
                    json_end = result['response'].rfind('}') + 1
                    
                    if json_start >= 0 and json_end > json_start:
                        json_str = result['response'][json_start:json_end]
                        extracted_data = json.loads(json_str)
                        
                        return {
                            "success": True,
                            "data": extracted_data,
                            "model_used": "llama3.2",
                            "confidence": self._calculate_confidence(extracted_data)
                        }
                except json.JSONDecodeError as e:
                    return {
                        "success": False,
                        "error": f"JSON parsing failed: {str(e)}",
                        "raw_response": result['response']
                    }
            
            return {
                "success": False,
                "error": f"LLM request failed: {response.status_code}"
            }
    
    def _build_extraction_prompt(self, html: str, template: str) -> str:
        return f"""
        Extract boat listing information from the HTML content below.
        
        Extraction Template:
        {template}
        
        HTML Content (truncated to 8000 chars):
        {html[:8000]}
        
        Return ONLY a valid JSON object with the extracted data. No additional text.
        
        Example format:
        {{
            "title": "2015 Catalina 275 Sport",
            "price": 89500,
            "year": 2015,
            "make": "Catalina",
            "model": "275 Sport",
            "length": 27.5,
            "location": "San Diego, CA"
        }}
        """
```

## Error Handling Patterns

### Resilient HTTP Communication
```csharp
// Backend: Resilient HTTP client with Polly
public class ResilientHttpClient
{
    private readonly HttpClient _httpClient;
    private readonly IAsyncPolicy<HttpResponseMessage> _retryPolicy;
    
    public ResilientHttpClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _retryPolicy = Policy
            .HandleResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode)
            .Or<HttpRequestException>()
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                onRetry: (outcome, timespan, retryCount, context) =>
                {
                    _logger.LogWarning("Retry {RetryCount} after {Delay}ms for {Url}",
                        retryCount, timespan.TotalMilliseconds, context["url"]);
                });
    }
    
    public async Task<ApiResponse<T>> PostAsync<T>(string endpoint, object data)
    {
        try
        {
            var context = new Context { ["url"] = endpoint };
            var response = await _retryPolicy.ExecuteAsync(async () =>
            {
                var json = JsonSerializer.Serialize(data);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                return await _httpClient.PostAsync(endpoint, content);
            }, context);
            
            if (response.IsSuccessStatusCode)
            {
                var jsonResponse = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<T>(jsonResponse);
                return new ApiResponse<T> { Success = true, Data = result };
            }
            
            return new ApiResponse<T> 
            { 
                Success = false, 
                Error = $"HTTP {response.StatusCode}: {response.ReasonPhrase}" 
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "HTTP request failed for {Endpoint}", endpoint);
            return new ApiResponse<T> { Success = false, Error = ex.Message };
        }
    }
}
```

### Circuit Breaker Pattern
```python
# Python: Circuit breaker for external services
import asyncio
from enum import Enum
from datetime import datetime, timedelta

class CircuitState(Enum):
    CLOSED = "closed"
    OPEN = "open"
    HALF_OPEN = "half_open"

class CircuitBreaker:
    def __init__(self, failure_threshold: int = 5, timeout: int = 60):
        self.failure_threshold = failure_threshold
        self.timeout = timeout
        self.failure_count = 0
        self.state = CircuitState.CLOSED
        self.last_failure_time = None
    
    async def call(self, func, *args, **kwargs):
        """Execute function with circuit breaker protection"""
        if self.state == CircuitState.OPEN:
            if self._should_attempt_reset():
                self.state = CircuitState.HALF_OPEN
            else:
                raise Exception("Circuit breaker is OPEN")
        
        try:
            result = await func(*args, **kwargs)
            self._on_success()
            return result
        except Exception as e:
            self._on_failure()
            raise e
    
    def _should_attempt_reset(self) -> bool:
        return (
            self.last_failure_time and
            datetime.now() - self.last_failure_time > timedelta(seconds=self.timeout)
        )
    
    def _on_success(self):
        self.failure_count = 0
        self.state = CircuitState.CLOSED
    
    def _on_failure(self):
        self.failure_count += 1
        self.last_failure_time = datetime.now()
        
        if self.failure_count >= self.failure_threshold:
            self.state = CircuitState.OPEN

# Usage with FlareSolverr
flaresolverr_circuit = CircuitBreaker(failure_threshold=3, timeout=30)

async def solve_with_circuit_breaker(url: str):
    return await flaresolverr_circuit.call(
        flaresolverr_client.solve_challenge,
        url
    )
```

## Security Patterns

### API Key Authentication
```csharp
// Backend: API key validation middleware
public class ApiKeyAuthenticationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IConfiguration _configuration;
    
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/api/scrapers/lifecycle"))
        {
            var apiKey = context.Request.Headers["X-API-Key"].FirstOrDefault();
            var expectedApiKey = _configuration["PythonService:ApiKey"];
            
            if (string.IsNullOrEmpty(apiKey) || apiKey != expectedApiKey)
            {
                context.Response.StatusCode = 401;
                await context.Response.WriteAsync("Invalid or missing API key");
                return;
            }
        }
        
        await _next(context);
    }
}
```

### Request Validation
```csharp
// Backend: Request validation with FluentValidation
public class StartScrapingRequestValidator : AbstractValidator<StartScrapingRequest>
{
    public StartScrapingRequestValidator()
    {
        RuleFor(x => x.ScraperId)
            .GreaterThan(0)
            .WithMessage("ScraperId must be greater than 0");
        
        RuleFor(x => x.TargetUrls)
            .NotEmpty()
            .WithMessage("At least one target URL is required");
        
        RuleForEach(x => x.TargetUrls)
            .Must(BeAValidUrl)
            .WithMessage("All target URLs must be valid");
    }
    
    private bool BeAValidUrl(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var result) &&
               (result.Scheme == Uri.UriSchemeHttp || result.Scheme == Uri.UriSchemeHttps);
    }
}
```

