using System.Net.Http.Json;
using System.Text.Json;
using SailNexus.Tests.E2E.Fixtures;

namespace SailNexus.Tests.E2E.Helpers;

/// <summary>
/// Helper for managing test data via the backend's test-fixtures HTTP
/// surface. All seeding goes through
/// <c>/api/admin/test-fixtures/*</c> (see <see cref="TestFixturesClient"/>);
/// the test process never touches a DbContext or DI scope.
///
/// Constructed from an <see cref="E2ETestServerFixture"/> so callers
/// get the right base URL and API key automatically.
/// </summary>
public class ApiTestDataHelper
{
    private readonly HttpClient _client;
    private readonly TestFixturesClient _fixtures;
    private readonly List<TestDataRecord> _createdData = new();

    /// <summary>Cached snapshot lookup so multiple GetInternalUserId
    /// calls in the same scenario don't fan out to many HTTP calls.</summary>
    private readonly Dictionary<string, int> _internalUserIdCache = new();

    public ApiTestDataHelper(E2ETestServerFixture serverFixture)
    {
        _client = serverFixture.ApiClient;
        _fixtures = new TestFixturesClient(serverFixture);
    }

    // For tests that only need the unauthenticated API client (no
    // mutation helpers). Constructs a TestFixturesClient against the
    // same base URL as the supplied HttpClient.
    public ApiTestDataHelper(HttpClient client, string baseUrl, string apiKey)
    {
        _client = client;
        _fixtures = new TestFixturesClient(baseUrl, apiKey);
    }

    private async Task<int> GetInternalUserIdAsync(string aspNetUserId)
    {
        if (_internalUserIdCache.TryGetValue(aspNetUserId, out var cached)) return cached;
        var id = await _fixtures.GetInternalUserIdAsync(aspNetUserId);
        _internalUserIdCache[aspNetUserId] = id;
        return id;
    }

    /// <summary>Creates a boat listing via the test-fixtures endpoint.</summary>
    public async Task<int> CreateBoatAsync(CreateBoatRequest request)
    {
        var created = await _fixtures.CreateBoatAsync(
            title: request.Title,
            make: request.Make,
            model: request.Model,
            year: request.Year,
            price: request.Price,
            lengthOverall: request.LengthOverall,
            location: request.Location,
            hullMaterial: request.HullMaterial,
            rigType: request.RigType);
        _createdData.Add(new TestDataRecord("boat", created.Id));
        return created.Id;
    }

    /// <summary>
    /// Creates a price alert via the test-fixtures endpoint. Picks the
    /// first active user as owner — used by legacy tests that don't
    /// know the AspNet user id at the call site.
    /// </summary>
    public async Task<int> CreatePriceAlertAsync(CreatePriceAlertRequest request)
    {
        var snap = await _fixtures.GetSnapshotAsync();
        var firstUser = snap.Users.FirstOrDefault(u => u.IsActive)
            ?? throw new InvalidOperationException("No active seeded user found in snapshot");
        var internalId = await GetInternalUserIdAsync(firstUser.Id);
        var alert = await _fixtures.CreatePriceAlertAsync(
            userId: internalId,
            make: request.Make,
            model: request.Model,
            minPrice: request.MinPrice,
            maxPrice: request.MaxPrice,
            minLength: request.MinLength,
            maxLength: request.MaxLength,
            minYear: request.MinYear,
            maxYear: request.MaxYear,
            name: $"Test Alert - {request.Make ?? "Any"} {request.Model ?? string.Empty}".Trim(),
            isActive: true);
        _createdData.Add(new TestDataRecord("alert", alert.Id));
        return alert.Id;
    }

    public async Task<int> CreateSavedSearchAsync(CreateSavedSearchRequest request)
    {
        var response = await _client.PostAsJsonAsync("/api/saved-searches", request);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = result.GetProperty("id").GetInt32();
        _createdData.Add(new TestDataRecord("saved-search", id));
        return id;
    }

    public async Task AddToFavoritesAsync(int boatId)
    {
        var response = await _client.PostAsync($"/api/listings/{boatId}/favorite", null);
        response.EnsureSuccessStatusCode();
        _createdData.Add(new TestDataRecord("favorite", boatId));
    }

    public async Task RemoveFromFavoritesAsync(int boatId)
    {
        var response = await _client.DeleteAsync($"/api/listings/{boatId}/favorite");
        response.EnsureSuccessStatusCode();
    }

    public async Task<JsonElement?> GetBoatAsync(int boatId)
    {
        var response = await _client.GetAsync($"/api/boats/{boatId}");
        if (!response.IsSuccessStatusCode) return null;
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        if (result.TryGetProperty("data", out var data)) return data;
        return result;
    }

    /// <summary>
    /// Searches boats via the test-fixtures endpoint (which queries the
    /// real backend DB) for deterministic test reads.
    /// </summary>
    public async Task<BoatSearchResult> SearchBoatsAsync(
        string? make = null,
        decimal? minPrice = null,
        decimal? maxPrice = null,
        int? minYear = null,
        int? maxYear = null,
        int page = 1,
        int pageSize = 20)
    {
        var pageResult = await _fixtures.SearchBoatsAsync(
            make, minPrice, maxPrice, minYear, maxYear, page, pageSize);
        return new BoatSearchResult
        {
            Items = pageResult.Items.ToList(),
            TotalCount = pageResult.TotalCount,
            Page = pageResult.Page,
            PageSize = pageResult.PageSize,
            TotalPages = pageResult.TotalPages,
        };
    }

    public async Task<List<int>> GetFavoritesAsync()
    {
        var response = await _client.GetAsync("/api/listings/favorites");
        if (!response.IsSuccessStatusCode) return new List<int>();
        var result = await response.Content.ReadFromJsonAsync<List<JsonElement>>();
        return result?.Select(b =>
        {
            if (b.TryGetProperty("boatListingId", out var blId)) return blId.GetInt32();
            return b.GetProperty("id").GetInt32();
        }).ToList() ?? new List<int>();
    }

    public async Task<List<JsonElement>> GetPriceAlertsAsync()
    {
        var response = await _client.GetAsync("/api/notifications/alerts");
        if (!response.IsSuccessStatusCode) return new List<JsonElement>();
        return await response.Content.ReadFromJsonAsync<List<JsonElement>>() ?? new List<JsonElement>();
    }

    public async Task<List<JsonElement>> GetSavedSearchesAsync()
    {
        var response = await _client.GetAsync("/api/saved-searches");
        if (!response.IsSuccessStatusCode) return new List<JsonElement>();
        return await response.Content.ReadFromJsonAsync<List<JsonElement>>() ?? new List<JsonElement>();
    }

    public async Task CleanupAsync()
    {
        foreach (var record in _createdData.AsEnumerable().Reverse())
        {
            try
            {
                var endpoint = record.Type switch
                {
                    "boat" => $"/api/boats/{record.Id}",
                    "alert" => $"/api/notifications/alerts/{record.Id}",
                    "saved-search" => $"/api/saved-searches/{record.Id}",
                    "favorite" => $"/api/listings/{record.Id}/favorite",
                    _ => null,
                };
                if (endpoint != null) await _client.DeleteAsync(endpoint);
            }
            catch { /* best-effort cleanup */ }
        }
        _createdData.Clear();
    }

    public async Task<List<int>> CreateMultipleBoatsAsync(int count)
    {
        var ids = new List<int>();
        var makes = new[] { "Beneteau", "Catalina", "Hunter", "Jeanneau" };
        var random = new Random();

        for (var i = 0; i < count; i++)
        {
            var id = await CreateBoatAsync(new CreateBoatRequest
            {
                Title = $"E2E Test Boat {i + 1}",
                Make = makes[i % makes.Length],
                Model = $"Model {random.Next(30, 50)}",
                Year = 2015 + random.Next(10),
                Price = 50000 + random.Next(200000),
                LengthOverall = 30 + random.Next(20),
            });
            ids.Add(id);
        }

        return ids;
    }

    #region Extended Methods for E2E Tests

    public async Task<string> SetupFavoritesAsync(string userId, int count)
    {
        var internalId = await GetInternalUserIdAsync(userId);
        var result = await _fixtures.SetupFavoritesAsync(internalId, count, clearExisting: true);
        return result.FirstBoatId.ToString();
    }

    public async Task SetupSavedSearchesAsync(string userId, int count)
    {
        var internalId = await GetInternalUserIdAsync(userId);
        await _fixtures.ClearSavedSearchesAsync(internalId);
        for (var i = 0; i < count; i++)
        {
            var make = i % 2 == 0 ? "Catalina" : "Beneteau";
            var min = 40000 + (i * 10000);
            var max = 100000 + (i * 20000);
            var filtersJson = JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["make"] = make,
                ["minPrice"] = min,
                ["maxPrice"] = max,
            });
            await _fixtures.CreateSavedSearchAsync(
                userId: internalId,
                name: $"Test Search {i + 1}",
                make: make,
                minPrice: min,
                maxPrice: max,
                notificationsEnabled: i % 2 == 0,
                filtersJson: filtersJson,
                clearExisting: false);
        }
    }

    public async Task SetupPriceAlertsAsync(string userId, int count)
    {
        var internalId = await GetInternalUserIdAsync(userId);
        for (var i = 0; i < count; i++)
        {
            var make = i % 2 == 0 ? "Catalina" : "Beneteau";
            await _fixtures.CreatePriceAlertAsync(
                userId: internalId,
                make: make,
                minPrice: 50000m,
                maxPrice: 80000m + (i * 10000m),
                name: $"E2E Test Alert {i + 1}",
                isActive: true,
                clearExisting: i == 0);
        }
    }

    public async Task SetupRecentViewsAsync(string userId, int count)
    {
        var internalId = await GetInternalUserIdAsync(userId);
        await _fixtures.SetupRecentViewsAsync(internalId, count, clearExisting: true);
    }

    /// <summary>
    /// User preferences are not currently exposed via a fixtures endpoint
    /// (preferences live on the User entity and are seeded by the
    /// scenario seeders). Fall back to the public profile API which
    /// updates them on the authenticated user.
    /// </summary>
    public async Task SetupUserPreferencesAsync(string userId, object preferences)
    {
        await _client.PutAsJsonAsync("/api/auth/profile", preferences);
    }

    public async Task<string> CreateSavedSearchAsync(
        string userId, string name, object criteria, bool notificationsEnabled = false)
    {
        var criteriaJson = SailNexus.Services.Alerts.CriteriaSerializer.Serialize(criteria);
        var criteriaDict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(criteriaJson);

        string? make = null;
        decimal? minPrice = null;
        decimal? maxPrice = null;
        if (criteriaDict != null)
        {
            if (criteriaDict.TryGetValue("Make", out var makeEl)) make = makeEl.GetString();
            else if (criteriaDict.TryGetValue("make", out var makeEl2)) make = makeEl2.GetString();
            if (criteriaDict.TryGetValue("MinPrice", out var minEl)) minPrice = minEl.GetDecimal();
            else if (criteriaDict.TryGetValue("minPrice", out var minEl2)) minPrice = minEl2.GetDecimal();
            if (criteriaDict.TryGetValue("MaxPrice", out var maxEl)) maxPrice = maxEl.GetDecimal();
            else if (criteriaDict.TryGetValue("maxPrice", out var maxEl2)) maxPrice = maxEl2.GetDecimal();
        }

        var internalId = await GetInternalUserIdAsync(userId);
        var filtersJson = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["make"] = make,
            ["minPrice"] = minPrice,
            ["maxPrice"] = maxPrice,
        });
        var created = await _fixtures.CreateSavedSearchAsync(
            userId: internalId,
            name: name,
            make: make,
            minPrice: minPrice,
            maxPrice: maxPrice,
            notificationsEnabled: notificationsEnabled,
            filtersJson: filtersJson,
            clearExisting: false);
        _createdData.Add(new TestDataRecord("saved-search", created.Id));
        return created.Id.ToString();
    }

    public async Task CreateMatchingBoatsAsync(int count, object criteria)
    {
        var criteriaJson = SailNexus.Services.Alerts.CriteriaSerializer.Serialize(criteria);
        var criteriaDict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(criteriaJson);

        string? make = null;
        if (criteriaDict != null)
        {
            var key = criteriaDict.Keys.FirstOrDefault(k =>
                string.Equals(k, "make", StringComparison.OrdinalIgnoreCase));
            if (key != null && criteriaDict[key].ValueKind == JsonValueKind.String)
            {
                make = criteriaDict[key].GetString();
            }
        }
        make ??= "Generic";

        for (var i = 0; i < count; i++)
        {
            await CreateBoatAsync(new CreateBoatRequest
            {
                Title = $"Matching Boat {i + 1}",
                Make = make,
                Model = "Test Model",
                Year = 2022,
                Price = 75000,
                LengthOverall = 40,
            });
        }
    }

    public async Task ClearSavedSearchesAsync(string userId)
    {
        var internalId = await GetInternalUserIdAsync(userId);
        await _fixtures.ClearSavedSearchesAsync(internalId);
    }

    public async Task UpdateSavedSearchNewMatchCountAsync(int searchId, int newMatchCount)
    {
        await _fixtures.UpdateSavedSearchNewMatchCountAsync(searchId, newMatchCount);
    }

    public async Task<string> GetOrCreateBoatByNameAsync(string boatName)
    {
        var boats = await SearchBoatsAsync();
        var existingBoat = boats.Items.FirstOrDefault(b =>
            b.GetProperty("title").GetString()?.Contains(boatName, StringComparison.OrdinalIgnoreCase) == true);
        if (existingBoat.ValueKind != JsonValueKind.Undefined)
        {
            return existingBoat.GetProperty("id").GetInt32().ToString();
        }
        var id = await CreateBoatAsync(new CreateBoatRequest
        {
            Title = boatName,
            Make = "Test Make",
            Model = "Test Model",
            Year = 2020,
            Price = 95000,
            LengthOverall = 38,
        });
        return id.ToString();
    }

    public async Task<string> CreatePriceAlertAsync(
        string userId, string boatName, decimal targetPrice, string alertType,
        bool isPaused = false, int percentage = 0)
    {
        var boatIdStr = await GetOrCreateBoatByNameAsync(boatName);
        var internalId = await GetInternalUserIdAsync(userId);
        int? boatId = int.TryParse(boatIdStr, out var parsed) ? parsed : null;

        var alert = await _fixtures.CreatePriceAlertAsync(
            userId: internalId,
            boatListingId: boatId,
            targetPrice: targetPrice,
            percentageDrop: percentage > 0 ? percentage : null,
            name: boatName,
            isActive: !isPaused);
        _createdData.Add(new TestDataRecord("alert", alert.Id));
        return alert.Id.ToString();
    }

    public async Task CreatePriceAlertWithHistoryAsync(string userId, string boatName)
    {
        var boatIdStr = await GetOrCreateBoatByNameAsync(boatName);
        await CreatePriceAlertAsync(userId, boatName, 90000, "PriceDropsBelow");
        await UpdateBoatPriceAsync(boatIdStr, 95000);
        await UpdateBoatPriceAsync(boatIdStr, 92000);
        await UpdateBoatPriceAsync(boatIdStr, 88000);
    }

    public async Task UpdateBoatPriceAsync(string boatIdOrName, decimal newPrice)
    {
        var boatId = boatIdOrName;
        if (!int.TryParse(boatIdOrName, out _))
        {
            boatId = await GetOrCreateBoatByNameAsync(boatIdOrName);
        }
        if (int.TryParse(boatId, out var id))
        {
            await _fixtures.UpdateBoatPriceAsync(id, newPrice);
        }
    }

    public async Task MarkBoatAsSoldAsync(string boatName)
    {
        var boatIdStr = await GetOrCreateBoatByNameAsync(boatName);
        if (int.TryParse(boatIdStr, out var id))
        {
            await _fixtures.MarkBoatSoldAsync(id);
        }
    }

    public Task EnableTwoFactorAsync(string userId)
        => _client.PostAsJsonAsync("/api/mfa/enable", new { Code = "000000" });

    public Task ConnectGoogleAccountAsync(string userId) => Task.CompletedTask;
    public Task RequestAccountDeletionAsync(string userId) => Task.CompletedTask;

    public Task SetProfilePictureAsync(string userId)
        => _client.PutAsJsonAsync("/api/auth/profile", new { AvatarUrl = "https://test-images.com/avatar.png" });

    #endregion

    private record TestDataRecord(string Type, int Id);
}

public class CreateBoatRequest
{
    public string Title { get; set; } = string.Empty;
    public string Make { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int Year { get; set; }
    public decimal Price { get; set; }
    public decimal LengthOverall { get; set; }
    public string? Location { get; set; }
    public string? HullMaterial { get; set; }
    public string? RigType { get; set; }
}

public class CreatePriceAlertRequest
{
    public string? Make { get; set; }
    public string? Model { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
}

public class CreateSavedSearchRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Make { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
    public bool NotifyOnNewListings { get; set; }
}

public class BoatSearchResult
{
    public List<JsonElement> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
}
