using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scrapers;
using SailNexus.Tests.Integration.Fixtures;
using Xunit;

namespace SailNexus.Tests.Integration.ExtractionPipeline;

/// <summary>
/// Integration tests for the extraction pipeline end-to-end flow.
/// Tests pipeline captures, pipeline run status tracking, stats, filtering,
/// and the learning callback endpoint using the full HTTP pipeline via TestWebApplicationFactory.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public class ExtractionPipelineIntegrationTests : IClassFixture<TestWebApplicationFactory>, IAsyncLifetime
{
    private readonly TestWebApplicationFactory _factory;
    private readonly HttpClient _adminClient;
    private readonly JsonSerializerOptions _jsonOptions;

    // Test configuration values matching TestWebApplicationFactory.GetTestConfiguration()
    private const string TestApiKey = "test-api-key-for-integration-tests";
    private const string TestSigningSecret = "test-signing-secret-for-integration-tests-that-is-long-enough";

    public ExtractionPipelineIntegrationTests(TestWebApplicationFactory factory)
    {
        _factory = factory;
        _adminClient = _factory.CreateAdminClient();
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };
    }

    public async Task InitializeAsync()
    {
        await _factory.SeedTestDataAsync();
    }

    public Task DisposeAsync()
    {
        _adminClient.Dispose();
        return Task.CompletedTask;
    }

    #region Pipeline Capture Creation (Python Service Callback)

    /// <summary>
    /// The Python service calls POST /api/extraction-captures with API key + HMAC signature
    /// to create a pipeline capture. Validates the full creation flow.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task CreatePipelineCapture_WithValidApiKeyAndSignature_ReturnsCreated()
    {
        var request = new CreateExtractionPipelineCaptureRequest
        {
            ScraperRunId = null,
            ScraperConfigurationId = null,
            SourceUrl = "https://yachtworld.com/boats/test-123",
            ExtractionSuccess = true,
            FinalStage = "extraction_complete",
            TotalDurationMs = 5000,
            QualityScore = 0.85,
            QualityLevel = "GOOD",
            ExtractedData = new Dictionary<string, object>
            {
                ["make"] = "Beneteau",
                ["model"] = "Oceanis 45",
                ["year"] = 2020,
                ["price"] = 250000
            },
            Steps = new List<CreateExtractionPipelineStepRequest>
            {
                new()
                {
                    StepNumber = 1,
                    StageName = "content_fetch",
                    Timestamp = DateTime.UtcNow.AddSeconds(-5),
                    DurationMs = 2000,
                    Success = true,
                    FieldCount = 0,
                    ErrorCount = 0,
                    WarningCount = 0
                },
                new()
                {
                    StepNumber = 2,
                    StageName = "llm_extraction",
                    Timestamp = DateTime.UtcNow.AddSeconds(-3),
                    DurationMs = 3000,
                    Success = true,
                    LlmModel = "test-model",
                    TokenCount = 500,
                    FieldCount = 4,
                    ErrorCount = 0,
                    WarningCount = 0,
                    CompletenessScore = 0.9,
                    SemanticRelevanceScore = 0.85
                }
            }
        };

        using var client = _factory.CreateClient();
        var httpRequest = await CreateSignedRequest(HttpMethod.Post, "/api/extraction-captures", request);
        var response = await client.SendAsync(httpRequest);

        Assert.True(response.StatusCode == HttpStatusCode.Created,
            $"Signed Python callback should create capture; got {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        Assert.True(body.GetProperty("id").GetInt32() > 0,
            "Created capture must return a positive DB-assigned id; got non-positive value");
        var sourceUrl = body.GetProperty("sourceUrl").GetString();
        Assert.True(sourceUrl == "https://yachtworld.com/boats/test-123",
            $"Created capture must round-trip the sourceUrl posted by the Python callback; expected 'https://yachtworld.com/boats/test-123', got '{sourceUrl}'");
        Assert.True(body.GetProperty("extractionSuccess").GetBoolean(),
            "Capture posted with ExtractionSuccess=true must round-trip extractionSuccess=true");
    }

    /// <summary>
    /// Validates that the API key authentication rejects requests without a valid API key.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task CreatePipelineCapture_WithoutApiKey_ReturnsUnauthorized()
    {
        var request = new CreateExtractionPipelineCaptureRequest
        {
            SourceUrl = "https://yachtworld.com/boats/no-key",
            ExtractionSuccess = true,
            FinalStage = "extraction_complete",
            TotalDurationMs = 1000,
            QualityScore = 0.5,
            QualityLevel = "FAIR"
        };

        using var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/extraction-captures", request);

        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized,
            $"POST /api/extraction-captures without X-API-Key must reject with 401 Unauthorized (SSRF/abuse barrier); got {response.StatusCode}");
    }

    /// <summary>
    /// Creating a capture with a failed extraction should persist the failure details.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task CreatePipelineCapture_FailedExtraction_PersistsFailureDetails()
    {
        var request = new CreateExtractionPipelineCaptureRequest
        {
            SourceUrl = "https://yachtworld.com/boats/failed-extraction",
            ExtractionSuccess = false,
            FinalStage = "llm_extraction",
            TotalDurationMs = 8000,
            OverallError = "LLM timeout after 8 seconds",
            QualityScore = 0.0,
            QualityLevel = "FAILED",
            Steps = new List<CreateExtractionPipelineStepRequest>
            {
                new()
                {
                    StepNumber = 1,
                    StageName = "content_fetch",
                    Timestamp = DateTime.UtcNow.AddSeconds(-8),
                    DurationMs = 2000,
                    Success = true,
                    FieldCount = 0,
                    ErrorCount = 0,
                    WarningCount = 0
                },
                new()
                {
                    StepNumber = 2,
                    StageName = "llm_extraction",
                    Timestamp = DateTime.UtcNow.AddSeconds(-6),
                    DurationMs = 6000,
                    Success = false,
                    Error = "LLM timeout after 8 seconds",
                    FieldCount = 0,
                    ErrorCount = 1,
                    WarningCount = 0
                }
            }
        };

        using var client = _factory.CreateClient();
        var httpRequest = await CreateSignedRequest(HttpMethod.Post, "/api/extraction-captures", request);
        var response = await client.SendAsync(httpRequest);

        Assert.True(response.StatusCode == HttpStatusCode.Created,
            $"Failed-extraction captures must still persist (201 Created) for diagnostics; got {response.StatusCode}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        Assert.False(body.GetProperty("extractionSuccess").GetBoolean(),
            "Failed extraction must round-trip extractionSuccess=false");
        var qualityLevel = body.GetProperty("qualityLevel").GetString();
        Assert.True(qualityLevel == "FAILED",
            $"A capture posted with extractionSuccess=false must derive qualityLevel='FAILED' on the server; got '{qualityLevel}'");
    }

    #endregion

    #region Pipeline Capture Retrieval (Admin Endpoints)

    /// <summary>
    /// Admin can list captures with pagination.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetCaptures_AsAdmin_ReturnsPagedResults()
    {
        // Seed a capture first
        await CreateTestCapture("https://yachtworld.com/boats/list-test");

        var response = await _adminClient.GetAsync("/api/extraction-captures?page=1&pageSize=10");

        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Admin GET captures (page=1,size=10) must return 200 OK; got {response.StatusCode}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        Assert.True(body.GetProperty("data").GetProperty("totalCount").GetInt32() >= 0,
            "totalCount must be a non-negative integer for paged responses");
        var pageNum = body.GetProperty("data").GetProperty("page").GetInt32();
        Assert.True(pageNum == 1,
            $"Paged response must echo back the requested page number (page=1) so the client can verify the server honored its query; got page={pageNum}");
    }

    /// <summary>
    /// Admin can retrieve a specific capture by ID.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetCapture_ExistingId_ReturnsCaptureWithSteps()
    {
        var captureId = await CreateTestCapture("https://yachtworld.com/boats/get-test");

        var response = await _adminClient.GetAsync($"/api/extraction-captures/{captureId}");

        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Admin GET capture by id must return 200 OK for existing capture {captureId}; got {response.StatusCode}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        var returnedId = body.GetProperty("id").GetInt32();
        Assert.True(returnedId == captureId,
            $"GET capture by id must return the same id back (no row substitution); requested {captureId}, got {returnedId}");
        var returnedUrl = body.GetProperty("sourceUrl").GetString();
        Assert.True(returnedUrl == "https://yachtworld.com/boats/get-test",
            $"GET capture by id must return the sourceUrl that the helper seeded ('https://yachtworld.com/boats/get-test'); got '{returnedUrl}'");
        Assert.True(body.GetProperty("steps").GetArrayLength() > 0,
            "Capture detail must include the steps array; helper seeds 2 steps so length must be > 0");
    }

    /// <summary>
    /// Requesting a non-existent capture returns 404.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetCapture_NonExistentId_ReturnsNotFound()
    {
        var response = await _adminClient.GetAsync("/api/extraction-captures/999999");

        Assert.True(response.StatusCode == HttpStatusCode.NotFound,
            $"GET /api/extraction-captures/999999 must return 404 (not 200/500/empty body); got {response.StatusCode}");
    }

    /// <summary>
    /// Unauthenticated requests to admin endpoints are rejected.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetCaptures_Unauthenticated_ReturnsUnauthorized()
    {
        using var unauthenticatedClient = _factory.CreateClient();

        var response = await unauthenticatedClient.GetAsync("/api/extraction-captures");

        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized,
            $"Anonymous GET on admin captures list must be 401 Unauthorized (not 403/200); got {response.StatusCode}");
    }

    /// <summary>
    /// Non-admin users cannot access extraction captures.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetCaptures_AsRegularUser_ReturnsForbidden()
    {
        using var userClient = _factory.CreateAuthenticatedClient("regular-user", "user@test.com", new[] { "User" });

        var response = await userClient.GetAsync("/api/extraction-captures");

        Assert.True(response.StatusCode == HttpStatusCode.Forbidden,
            $"Authenticated non-admin must get 403 Forbidden (not 401/200) on /api/extraction-captures; got {response.StatusCode}");
    }

    #endregion

    #region Extraction Statistics

    /// <summary>
    /// Stats endpoint returns aggregate metrics for extraction captures.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetStats_AsAdmin_ReturnsAggregateStatistics()
    {
        // Seed captures with varying success/failure
        await CreateTestCapture("https://yachtworld.com/boats/stats-success-1", success: true);
        await CreateTestCapture("https://yachtworld.com/boats/stats-success-2", success: true);
        await CreateTestCapture("https://yachtworld.com/boats/stats-failure-1", success: false);

        var response = await _adminClient.GetAsync("/api/extraction-captures/stats");

        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Admin GET stats must return 200 OK; got {response.StatusCode}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        Assert.True(body.GetProperty("totalCaptures").GetInt32() >= 3,
            "Seeded 3 captures (2 success, 1 failure) — stats totalCaptures must be >= 3");
        Assert.True(body.GetProperty("successfulCaptures").GetInt32() >= 2,
            "Seeded 2 successful captures — stats successfulCaptures must be >= 2");
        Assert.True(body.GetProperty("failedCaptures").GetInt32() >= 1,
            "Seeded 1 failed capture — stats failedCaptures must be >= 1");
    }

    /// <summary>
    /// Stats can be filtered by date range.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetStats_WithFromDate_FiltersResults()
    {
        var futureDate = DateTime.UtcNow.AddDays(1).ToString("o");
        var response = await _adminClient.GetAsync($"/api/extraction-captures/stats?fromDate={futureDate}");

        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Stats with future fromDate must still return 200 (with zeroed counts); got {response.StatusCode}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        var totalCaptures = body.GetProperty("totalCaptures").GetInt32();
        Assert.True(totalCaptures == 0,
            $"Stats requested with a future fromDate must report totalCaptures=0 (no captures fall in the impossible window); got {totalCaptures}");
    }

    #endregion

    #region Pipeline Run Status (Fixture Pipeline Sync)

    /// <summary>
    /// Python service sends pipeline run status updates via POST with API key + HMAC.
    /// First call creates a new run record.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task UpdatePipelineRunStatus_NewRun_CreatesRecord()
    {
        var runId = $"test-run-{Guid.NewGuid():N}";
        var request = new PipelineRunStatusRequest
        {
            PythonRunId = runId,
            Status = "capturing",
            StartedAt = DateTime.UtcNow,
            FixturesCaptured = 5,
            ListingsExtracted = 0,
            ModelsExtracted = 0,
            CurrentFixture = "yachtworld-sailboat-1.html",
            TriggeredBy = "test"
        };

        using var client = _factory.CreateClient();
        var httpRequest = await CreateSignedRequest(
            HttpMethod.Post, "/api/extraction-captures/pipeline-run-status", request);
        var response = await client.SendAsync(httpRequest);

        Assert.True(response.IsSuccessStatusCode,
            $"First pipeline-run-status call must succeed (creates new FixturePipelineRun row); got {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        Assert.True(body.GetProperty("success").GetBoolean(),
            "Response body must report success=true after upserting pipeline run");
        Assert.True(body.GetProperty("data").GetProperty("id").GetInt32() > 0,
            "Newly-created pipeline run must surface a positive DB id");
    }

    /// <summary>
    /// Sending a second status update with the same PythonRunId updates the existing record (upsert).
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task UpdatePipelineRunStatus_ExistingRun_UpdatesRecord()
    {
        var runId = $"test-run-{Guid.NewGuid():N}";

        // Create initial
        using var client = _factory.CreateClient();
        var createRequest = new PipelineRunStatusRequest
        {
            PythonRunId = runId,
            Status = "capturing",
            StartedAt = DateTime.UtcNow,
            FixturesCaptured = 0,
            TriggeredBy = "test"
        };
        var createHttp = await CreateSignedRequest(
            HttpMethod.Post, "/api/extraction-captures/pipeline-run-status", createRequest);
        var createResponse = await client.SendAsync(createHttp);
        Assert.True(createResponse.IsSuccessStatusCode,
            $"Initial pipeline-run-status create must succeed before we can test the upsert path; got {createResponse.StatusCode}");

        // Update the same run
        var updateRequest = new PipelineRunStatusRequest
        {
            PythonRunId = runId,
            Status = "completed",
            FixturesCaptured = 10,
            ListingsExtracted = 25,
            ModelsExtracted = 8,
            CompletedAt = DateTime.UtcNow,
            DurationMs = 120000
        };
        var updateHttp = await CreateSignedRequest(
            HttpMethod.Post, "/api/extraction-captures/pipeline-run-status", updateRequest);
        var updateResponse = await client.SendAsync(updateHttp);
        Assert.True(updateResponse.IsSuccessStatusCode,
            $"Second pipeline-run-status with the same PythonRunId must upsert (not 409/500); got {updateResponse.StatusCode}: {await updateResponse.Content.ReadAsStringAsync()}");

        // Verify update by reading directly from DB
        using var scope = _factory.TestServices.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var run = await context.FixturePipelineRuns
            .FirstOrDefaultAsync(r => r.PythonRunId == runId);

        Assert.True(run is not null,
            $"FixturePipelineRuns row for PythonRunId={runId} must exist after the second pipeline-run-status upsert (insert-on-first, update-on-second contract)");
        Assert.True(run!.Status == "completed",
            $"Second upsert (status='completed') must overwrite the initial 'running' status — update path must not silently fall back to insert; got '{run.Status}'");
        Assert.True(run.FixturesCaptured == 10,
            $"FixturesCaptured must be updated to the second upsert's value (10); got {run.FixturesCaptured} — likely the update branch is dropping fields");
        Assert.True(run.ListingsExtracted == 25,
            $"ListingsExtracted must be updated to the second upsert's value (25); got {run.ListingsExtracted}");
        Assert.True(run.ModelsExtracted == 8,
            $"ModelsExtracted must be updated to the second upsert's value (8); got {run.ModelsExtracted}");
        Assert.True(run.DurationMs == 120000,
            $"DurationMs must be updated to the second upsert's value (120000ms); got {run.DurationMs}");
        Assert.True(run.CompletedAt is not null,
            $"Upsert with status='completed' must populate CompletedAt; got null for runId={runId}");
        Assert.True(run.CompletedAt!.Value > run.StartedAt,
            $"CompletedAt ({run.CompletedAt}) must be after StartedAt ({run.StartedAt}) for an upserted completed run");
    }

    /// <summary>
    /// Admins can list pipeline runs with pagination.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPipelineRuns_AsAdmin_ReturnsPagedResults()
    {
        // Seed a pipeline run
        await CreateTestPipelineRun("list-test");

        var response = await _adminClient.GetAsync("/api/extraction-captures/pipeline-runs?page=1&pageSize=10");

        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Admin GET pipeline-runs must return 200 OK; got {response.StatusCode}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        Assert.True(body.GetProperty("data").GetProperty("totalCount").GetInt32() >= 1,
            "Seeded one pipeline run via CreateTestPipelineRun — totalCount must be >= 1");
        Assert.True(body.GetProperty("data").GetProperty("items").GetArrayLength() >= 1,
            "Seeded one pipeline run via CreateTestPipelineRun — items array must contain at least 1 entry");
    }

    /// <summary>
    /// Pipeline runs can be filtered by status.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPipelineRuns_FilterByStatus_ReturnsOnlyMatchingRuns()
    {
        var runId = $"test-status-filter-{Guid.NewGuid():N}";
        await CreateTestPipelineRun(runId, status: "completed");

        var response = await _adminClient.GetAsync("/api/extraction-captures/pipeline-runs?status=completed");

        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Admin GET pipeline-runs?status=completed must return 200 OK; got {response.StatusCode}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        foreach (var item in body.GetProperty("data").GetProperty("items").EnumerateArray())
        {
            var itemStatus = item.GetProperty("status").GetString();
            Assert.True(itemStatus == "completed",
                $"GET pipeline-runs?status=completed must filter server-side; every item in the page must have status='completed', but found item with status='{itemStatus}'");
        }
    }

    /// <summary>
    /// Latest pipeline run endpoint returns the most recently created run.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetLatestPipelineRun_WhenExists_ReturnsLatest()
    {
        var latestRunId = $"test-latest-{Guid.NewGuid():N}";
        await CreateTestPipelineRun(latestRunId, status: "completed");

        var response = await _adminClient.GetAsync("/api/extraction-captures/pipeline-runs/latest");

        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Latest pipeline-run endpoint must return 200 OK when at least one run exists; got {response.StatusCode}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        Assert.True(body.GetProperty("id").GetInt32() > 0,
            "Latest run must surface a positive DB id");
    }

    #endregion

    #region Capture Deletion

    /// <summary>
    /// Admin can delete a specific capture.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task DeleteCapture_ExistingCapture_ReturnsNoContent()
    {
        var captureId = await CreateTestCapture("https://yachtworld.com/boats/delete-test");

        var response = await _adminClient.DeleteAsync($"/api/extraction-captures/{captureId}");

        Assert.True(response.StatusCode == HttpStatusCode.NoContent,
            $"DELETE on existing capture must return 204 NoContent; got {response.StatusCode}");

        // Verify it's actually gone
        var getResponse = await _adminClient.GetAsync($"/api/extraction-captures/{captureId}");
        Assert.True(getResponse.StatusCode == HttpStatusCode.NotFound,
            $"After DELETE, follow-up GET of capture {captureId} must be 404 (not 200/410); got {getResponse.StatusCode}");
    }

    /// <summary>
    /// Deleting a non-existent capture returns 404.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task DeleteCapture_NonExistentId_ReturnsNotFound()
    {
        var response = await _adminClient.DeleteAsync("/api/extraction-captures/999999");

        Assert.True(response.StatusCode == HttpStatusCode.NotFound,
            $"DELETE on non-existent capture id must return 404 (not 204/500); got {response.StatusCode}");
    }

    #endregion

    #region Capture Comparison

    /// <summary>
    /// Admin can compare two captures side by side.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task CompareCaptures_TwoValidCaptures_ReturnsComparison()
    {
        var captureId1 = await CreateTestCapture("https://yachtworld.com/boats/compare-1");
        var captureId2 = await CreateTestCapture("https://yachtworld.com/boats/compare-2");

        var response = await _adminClient.GetAsync(
            $"/api/extraction-captures/compare/{captureId1}/{captureId2}");

        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Compare endpoint must return 200 OK for two valid capture ids; got {response.StatusCode}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        Assert.True(body.TryGetProperty("original", out _),
            "Compare response must include an 'original' object describing the first capture");
        Assert.True(body.TryGetProperty("comparison", out _),
            "Compare response must include a 'comparison' object describing the second capture");
    }

    /// <summary>
    /// Comparing with a non-existent capture returns 404.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task CompareCaptures_OneNonExistent_ReturnsNotFound()
    {
        var captureId1 = await CreateTestCapture("https://yachtworld.com/boats/compare-one");

        var response = await _adminClient.GetAsync(
            $"/api/extraction-captures/compare/{captureId1}/999999");

        Assert.True(response.StatusCode == HttpStatusCode.NotFound,
            $"Compare endpoint must return 404 when one of the two ids is missing (not 200 with partial data); got {response.StatusCode}");
    }

    #endregion

    #region Step Detail Retrieval

    /// <summary>
    /// Admin can retrieve a specific step from a capture.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetStep_ExistingCaptureAndStep_ReturnsStepDetail()
    {
        var captureId = await CreateTestCapture("https://yachtworld.com/boats/step-test");

        var response = await _adminClient.GetAsync(
            $"/api/extraction-captures/{captureId}/steps/1");

        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"GET step 1 of seeded capture must return 200 OK; got {response.StatusCode}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        var stageName = body.GetProperty("stageName").GetString();
        Assert.True(stageName == "content_fetch",
            $"GET step 1 must return the first seeded step (stageName='content_fetch' per CreateTestCapture helper); got '{stageName}' — step ordering or step-by-id lookup is wrong");
    }

    /// <summary>
    /// Requesting a non-existent step returns 404.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetStep_NonExistentStep_ReturnsNotFound()
    {
        var captureId = await CreateTestCapture("https://yachtworld.com/boats/no-step-test");

        var response = await _adminClient.GetAsync(
            $"/api/extraction-captures/{captureId}/steps/999");

        Assert.True(response.StatusCode == HttpStatusCode.NotFound,
            $"GET non-existent step (stepNumber=999) on existing capture must return 404 (not 200/500); got {response.StatusCode}");
    }

    #endregion

    #region DOM Replay Endpoints

    /// <summary>
    /// Checking DOM replay availability for a capture that has none returns 404.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetDomReplay_NoDomReplayData_ReturnsNotFound()
    {
        var captureId = await CreateTestCapture("https://yachtworld.com/boats/no-dom-replay");

        var response = await _adminClient.GetAsync(
            $"/api/extraction-captures/{captureId}/dom-replay");

        Assert.True(response.StatusCode == HttpStatusCode.NotFound,
            $"GET dom-replay must return 404 when capture has no DOM replay artifact (not 200 with empty body); got {response.StatusCode}");
    }

    /// <summary>
    /// has-dom-replay endpoint returns false when no DOM replay data exists.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task HasDomReplay_NoDomReplayData_ReturnsFalse()
    {
        var captureId = await CreateTestCapture("https://yachtworld.com/boats/has-dom-replay-check");

        var response = await _adminClient.GetAsync(
            $"/api/extraction-captures/{captureId}/has-dom-replay");

        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"has-dom-replay endpoint must always return 200 OK with a boolean (not 404); got {response.StatusCode}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        // ApiResponse<T> wraps the payload in a "data" envelope: {success, data: {hasDomReplay}}.
        Assert.True(body.TryGetProperty("data", out var data),
            "has-dom-replay endpoint must return an ApiResponse with a 'data' property");
        Assert.False(data.GetProperty("hasDomReplay").GetBoolean(),
            "Capture seeded without DOM replay artifact must report hasDomReplay=false");
    }

    #endregion

    #region Bulk Delete

    /// <summary>
    /// Admin can bulk delete old captures.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task BulkDeleteCaptures_OlderThanDate_ReturnsDeletedCount()
    {
        // Create captures that should be deleted (they're created "now", so use future date)
        await CreateTestCapture("https://yachtworld.com/boats/bulk-delete-1");
        await CreateTestCapture("https://yachtworld.com/boats/bulk-delete-2");

        var bulkDeleteRequest = new
        {
            olderThan = DateTime.UtcNow.AddHours(1).ToString("o"),
            onlyFailed = false
        };

        var response = await _adminClient.PostAsJsonAsync(
            "/api/extraction-captures/bulk-delete", bulkDeleteRequest);

        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"Bulk-delete endpoint must return 200 OK with a deletedCount (not 204/500); got {response.StatusCode}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        Assert.True(body.GetProperty("data").GetProperty("deletedCount").GetInt32() >= 0,
            "Bulk-delete deletedCount must be a non-negative integer");
    }

    #endregion

    #region End-to-End Pipeline Flow

    /// <summary>
    /// Full end-to-end test: Python creates a pipeline run -> sends captures -> admin views stats.
    /// This validates the entire extraction pipeline integration path.
    /// </summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task FullPipelineFlow_CreateRunThenCapturesThenViewStats()
    {
        // Step 1: Python reports a new pipeline run starting
        var runId = $"e2e-run-{Guid.NewGuid():N}";
        using var pythonClient = _factory.CreateClient();

        var startRunRequest = new PipelineRunStatusRequest
        {
            PythonRunId = runId,
            Status = "capturing",
            StartedAt = DateTime.UtcNow,
            FixturesCaptured = 0,
            TriggeredBy = "integration_test"
        };
        var startRunHttp = await CreateSignedRequest(
            HttpMethod.Post, "/api/extraction-captures/pipeline-run-status", startRunRequest);
        var startResponse = await pythonClient.SendAsync(startRunHttp);
        Assert.True(startResponse.IsSuccessStatusCode,
            $"E2E step 1: Python's pipeline-run-status start call must succeed; got {startResponse.StatusCode}: {await startResponse.Content.ReadAsStringAsync()}");

        // Step 2: Python sends extraction captures as they complete
        var captureRequest = new CreateExtractionPipelineCaptureRequest
        {
            SourceUrl = "https://yachtworld.com/boats/e2e-1",
            ExtractionSuccess = true,
            FinalStage = "extraction_complete",
            TotalDurationMs = 4500,
            QualityScore = 0.92,
            QualityLevel = "EXCELLENT",
            ExtractedData = new Dictionary<string, object>
            {
                ["make"] = "Bavaria",
                ["model"] = "Cruiser 46",
                ["year"] = 2021,
                ["price"] = 320000
            },
            Steps = new List<CreateExtractionPipelineStepRequest>
            {
                new()
                {
                    StepNumber = 1,
                    StageName = "content_fetch",
                    Timestamp = DateTime.UtcNow.AddSeconds(-5),
                    DurationMs = 1500,
                    Success = true,
                    FieldCount = 0,
                    ErrorCount = 0,
                    WarningCount = 0
                },
                new()
                {
                    StepNumber = 2,
                    StageName = "llm_extraction",
                    Timestamp = DateTime.UtcNow.AddSeconds(-3),
                    DurationMs = 3000,
                    Success = true,
                    LlmModel = "test-model",
                    TokenCount = 450,
                    FieldCount = 4,
                    ErrorCount = 0,
                    WarningCount = 0,
                    CompletenessScore = 0.95,
                    SemanticRelevanceScore = 0.90
                }
            }
        };
        var captureHttp = await CreateSignedRequest(
            HttpMethod.Post, "/api/extraction-captures", captureRequest);
        var captureResponse = await pythonClient.SendAsync(captureHttp);
        Assert.True(captureResponse.StatusCode == HttpStatusCode.Created,
            $"E2E step 2: Python's capture POST must return 201 Created; got {captureResponse.StatusCode}: {await captureResponse.Content.ReadAsStringAsync()}");

        // Step 3: Python reports pipeline run completed
        var completeRunRequest = new PipelineRunStatusRequest
        {
            PythonRunId = runId,
            Status = "completed",
            FixturesCaptured = 1,
            ListingsExtracted = 1,
            ModelsExtracted = 1,
            CompletedAt = DateTime.UtcNow,
            DurationMs = 5000
        };
        var completeRunHttp = await CreateSignedRequest(
            HttpMethod.Post, "/api/extraction-captures/pipeline-run-status", completeRunRequest);
        var completeResponse = await pythonClient.SendAsync(completeRunHttp);
        Assert.True(completeResponse.IsSuccessStatusCode,
            $"E2E step 3: Python's pipeline-run-status completion upsert must succeed; got {completeResponse.StatusCode}: {await completeResponse.Content.ReadAsStringAsync()}");

        // Step 4: Admin views the results
        var statsResponse = await _adminClient.GetAsync("/api/extraction-captures/stats");
        Assert.True(statsResponse.StatusCode == HttpStatusCode.OK,
            $"E2E step 4: Admin GET stats must return 200 OK after pipeline run; got {statsResponse.StatusCode}");

        var latestRunResponse = await _adminClient.GetAsync("/api/extraction-captures/pipeline-runs/latest");
        Assert.True(latestRunResponse.StatusCode == HttpStatusCode.OK,
            $"E2E step 4: Admin GET latest pipeline-run must return 200 OK after run completion; got {latestRunResponse.StatusCode}");

        // Step 5: Verify the pipeline run was fully persisted
        using var scope = _factory.TestServices.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var persistedRun = await context.FixturePipelineRuns
            .FirstOrDefaultAsync(r => r.PythonRunId == runId);

        Assert.True(persistedRun is not null,
            $"E2E step 5: FixturePipelineRuns row for PythonRunId={runId} must exist after the full Python-driven start→capture→complete flow; otherwise the upsert path is dropping rows silently");
        Assert.True(persistedRun!.Status == "completed",
            $"E2E final persisted status must be 'completed' (final upsert in the start→capture→complete flow); got '{persistedRun.Status}'");
        Assert.True(persistedRun.FixturesCaptured == 1,
            $"E2E flow captured 1 fixture — persisted FixturesCaptured must reflect that; got {persistedRun.FixturesCaptured}");
        Assert.True(persistedRun.ListingsExtracted == 1,
            $"E2E flow extracted 1 listing — persisted ListingsExtracted must reflect that; got {persistedRun.ListingsExtracted}");
        Assert.True(persistedRun.TriggeredBy == "integration_test",
            $"TriggeredBy must round-trip from the start payload ('integration_test'); got '{persistedRun.TriggeredBy}' — server is overwriting or defaulting this field");
        Assert.True(persistedRun.PythonRunId == runId,
            $"PythonRunId is the upsert key — it must match the runId the test sent ({runId}); got '{persistedRun.PythonRunId}'");
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Creates a test extraction capture via the API and returns its ID.
    /// Uses signed API key authentication matching what the Python service sends.
    /// </summary>
    private async Task<int> CreateTestCapture(string sourceUrl, bool success = true)
    {
        var request = new CreateExtractionPipelineCaptureRequest
        {
            SourceUrl = sourceUrl,
            ExtractionSuccess = success,
            FinalStage = success ? "extraction_complete" : "llm_extraction",
            TotalDurationMs = success ? 4000 : 8000,
            OverallError = success ? null : "Test failure",
            QualityScore = success ? 0.85 : 0.0,
            QualityLevel = success ? "GOOD" : "FAILED",
            Steps = new List<CreateExtractionPipelineStepRequest>
            {
                new()
                {
                    StepNumber = 1,
                    StageName = "content_fetch",
                    Timestamp = DateTime.UtcNow.AddSeconds(-4),
                    DurationMs = 1500,
                    Success = true,
                    FieldCount = 0,
                    ErrorCount = 0,
                    WarningCount = 0
                },
                new()
                {
                    StepNumber = 2,
                    StageName = "llm_extraction",
                    Timestamp = DateTime.UtcNow.AddSeconds(-2),
                    DurationMs = 2500,
                    Success = success,
                    Error = success ? null : "Test failure",
                    LlmModel = "test-model",
                    TokenCount = 400,
                    FieldCount = success ? 4 : 0,
                    ErrorCount = success ? 0 : 1,
                    WarningCount = 0,
                    CompletenessScore = success ? 0.85 : 0.0,
                    SemanticRelevanceScore = success ? 0.80 : 0.0
                }
            }
        };

        using var client = _factory.CreateClient();
        var httpRequest = await CreateSignedRequest(HttpMethod.Post, "/api/extraction-captures", request);
        var response = await client.SendAsync(httpRequest);

        Assert.True(response.IsSuccessStatusCode,
            $"Failed to create test capture: {response.StatusCode} - {await response.Content.ReadAsStringAsync()}");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(_jsonOptions);
        return body.GetProperty("id").GetInt32();
    }

    /// <summary>
    /// Creates a test pipeline run directly in the database and returns its PythonRunId.
    /// </summary>
    private async Task<string> CreateTestPipelineRun(string runIdSuffix, string status = "capturing")
    {
        var runId = $"test-{runIdSuffix}-{Guid.NewGuid():N}";

        using var client = _factory.CreateClient();
        var request = new PipelineRunStatusRequest
        {
            PythonRunId = runId,
            Status = status,
            StartedAt = DateTime.UtcNow,
            FixturesCaptured = status == "completed" ? 5 : 0,
            ListingsExtracted = status == "completed" ? 10 : 0,
            ModelsExtracted = status == "completed" ? 3 : 0,
            CompletedAt = status == "completed" ? DateTime.UtcNow : null,
            DurationMs = status == "completed" ? 60000 : null,
            TriggeredBy = "test"
        };

        var httpRequest = await CreateSignedRequest(
            HttpMethod.Post, "/api/extraction-captures/pipeline-run-status", request);
        var response = await client.SendAsync(httpRequest);
        Assert.True(response.IsSuccessStatusCode,
            $"Failed to create test pipeline run: {response.StatusCode}");

        return runId;
    }

    /// <summary>
    /// Creates an HttpRequestMessage with the X-API-Key, X-Timestamp, and X-Signature headers
    /// that the ApiKeyAuthenticationAttribute requires for HMAC-signed requests.
    /// Matches the signing logic used by the Python scraper service's aspnet_client.py.
    /// </summary>
    private static async Task<HttpRequestMessage> CreateSignedRequest<T>(
        HttpMethod method, string path, T body)
    {
        var jsonBody = JsonSerializer.Serialize(body, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();

        // Build the signature payload: METHOD\nPATH\nTIMESTAMP\nBODY
        var payload = $"{method.Method}\n{path}\n{timestamp}\n{jsonBody}";

        // Calculate HMAC-SHA256 signature
        var keyBytes = Encoding.UTF8.GetBytes(TestSigningSecret);
        var dataBytes = Encoding.UTF8.GetBytes(payload);
        using var hmac = new HMACSHA256(keyBytes);
        var hashBytes = hmac.ComputeHash(dataBytes);
        var signature = Convert.ToBase64String(hashBytes);

        var request = new HttpRequestMessage(method, path)
        {
            Content = new StringContent(jsonBody, Encoding.UTF8, "application/json")
        };

        request.Headers.Add("X-API-Key", TestApiKey);
        request.Headers.Add("X-Timestamp", timestamp);
        request.Headers.Add("X-Signature", signature);

        return request;
    }

    #endregion
}
