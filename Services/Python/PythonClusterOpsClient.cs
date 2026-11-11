using System.Net.Http.Json;
using System.Text.Json;
using SailNexus.Services.Integration;

namespace SailNexus.Services.Python;

public sealed class PythonClusterOpsClient : IPythonClusterOpsClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ILogger<PythonClusterOpsClient> _logger;

    public PythonClusterOpsClient(
        IPythonScraperHttpClient pythonClient,
        ILogger<PythonClusterOpsClient> logger)
    {
        _pythonClient = pythonClient;
        _logger = logger;
    }

    public Task<ClusterLabelSuggestionsDto?> SuggestLabelAsync(
        string clusterKey,
        string? algorithm,
        string? marketCategory,
        string? currentLabel,
        IReadOnlyList<ClusterMemberPayload> representativeItems,
        CancellationToken ct = default)
        => PostAsync<ClusterLabelSuggestionsDto>(
            "/api/v1/semantic/clusters/suggest-label",
            new
            {
                clusterKey,
                algorithm,
                marketCategory,
                currentLabel,
                representativeItems = MapMembers(representativeItems),
            },
            timeout: TimeSpan.FromSeconds(60),
            ct);

    public Task<ClusterQualityFromPythonDto?> ComputeQualityAsync(
        string clusterKey,
        IReadOnlyList<ClusterMemberPayload> members,
        IReadOnlyList<ClusterMemberPayload>? otherMembers,
        CancellationToken ct = default)
        => PostAsync<ClusterQualityFromPythonDto>(
            "/api/v1/semantic/clusters/quality",
            new
            {
                clusterKey,
                members = MapMembers(members),
                otherMembers = MapMembers(otherMembers ?? Array.Empty<ClusterMemberPayload>()),
            },
            timeout: TimeSpan.FromSeconds(90),
            ct);

    public Task<ClusterSplitResultDto?> SplitAsync(
        string clusterKey,
        IReadOnlyList<ClusterMemberPayload> members,
        string algorithm,
        int k,
        int randomSeed,
        CancellationToken ct = default)
        => PostAsync<ClusterSplitResultDto>(
            "/api/v1/semantic/clusters/split",
            new
            {
                clusterKey,
                members = MapMembers(members),
                algorithm,
                k,
                randomSeed,
            },
            timeout: TimeSpan.FromSeconds(120),
            ct);

    public Task<ResyncCentroidResultDto?> ResyncCentroidAsync(
        string clusterKey,
        IReadOnlyList<ClusterMemberPayload> members,
        string collection,
        CancellationToken ct = default)
        => PostAsync<ResyncCentroidResultDto>(
            "/api/v1/semantic/clusters/resync-centroid",
            new
            {
                clusterKey,
                members = MapMembers(members),
                collection,
            },
            timeout: TimeSpan.FromSeconds(120),
            ct);

    private static IEnumerable<object> MapMembers(IEnumerable<ClusterMemberPayload> members)
        => members.Select(m => new
        {
            itemId = m.ItemId,
            title = m.Title,
            make = m.Make,
            model = m.Model,
            year = m.Year,
            price = m.Price,
            length = m.Length,
            description = m.Description,
        });

    private async Task<T?> PostAsync<T>(string path, object body, TimeSpan timeout, CancellationToken ct)
        where T : class
    {
        try
        {
            using var client = _pythonClient.CreateClient(timeout);
            var url = _pythonClient.BuildUrl(path);
            var response = await client.PostAsJsonAsync(url, body, JsonOptions, ct);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(ct);
                _logger.LogWarning(
                    "Python cluster ops call {Path} returned {Status}: {Body}",
                    path, (int)response.StatusCode, Truncate(errorBody, 500));
                return null;
            }
            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Python cluster ops call {Path} threw", path);
            return null;
        }
    }

    private static string Truncate(string s, int max)
        => s.Length <= max ? s : s[..max] + "…";
}
