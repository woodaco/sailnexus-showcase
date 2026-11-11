using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using SailNexus.Constants;
using Xunit;

namespace SailNexus.Tests.Integration.Security;

/// <summary>
/// S22 (FIND-085): Pending and Rejected user submissions are not public. Detail answers 404 to
/// anonymous callers and to other signed-in users, and 200 to the submitter and to moderators;
/// every list/search surface shows the public catalogue only, for every caller.
///
/// Real tokens from <c>/api/auth/login</c> through the production JwtBearer scheme
/// (<see cref="SessionSecurityCharacterizationFactory"/>); in-memory EF, no docker stack.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public sealed class ListingVisibilityTests : IClassFixture<SessionSecurityCharacterizationFactory>, IAsyncLifetime
{
    private readonly SessionSecurityCharacterizationFactory _factory;

    public ListingVisibilityTests(SessionSecurityCharacterizationFactory factory)
    {
        _factory = factory;
    }

    public Task InitializeAsync() => _factory.SeedTestDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    public enum Caller { Anonymous, OtherUser, Owner, Moderator, Admin }

    // ============================================================
    // Detail: GET /api/listings/{id} and GET /api/listings/details/{id}
    // ============================================================

    [Theory]
    [InlineData("Pending", Caller.Anonymous, HttpStatusCode.NotFound)]
    [InlineData("Pending", Caller.OtherUser, HttpStatusCode.NotFound)]
    [InlineData("Pending", Caller.Owner, HttpStatusCode.OK)]
    [InlineData("Pending", Caller.Moderator, HttpStatusCode.OK)]
    [InlineData("Pending", Caller.Admin, HttpStatusCode.OK)]
    [InlineData("Rejected", Caller.Anonymous, HttpStatusCode.NotFound)]
    [InlineData("Rejected", Caller.OtherUser, HttpStatusCode.NotFound)]
    [InlineData("Rejected", Caller.Owner, HttpStatusCode.OK)]
    [InlineData("Rejected", Caller.Moderator, HttpStatusCode.OK)]
    [InlineData("Approved", Caller.Anonymous, HttpStatusCode.OK)]
    [InlineData("Approved", Caller.OtherUser, HttpStatusCode.OK)]
    public async Task Detail_IsVisibleOnlyToTheRightCallers(string status, Caller caller, HttpStatusCode expected)
    {
        var (client, ownerDomainId) = await ClientForAsync(caller);
        using var _ = client;
        var title = $"S22 detail {status} {Guid.NewGuid():N}";
        var listingId = await _factory.SeedListingAsync(title, status, submittedByUserId: ownerDomainId);

        var response = await client.GetAsync($"/api/listings/{listingId}");
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(expected, "{0} listing read by {1} (body: {2})", status, caller, raw);
        if (expected == HttpStatusCode.OK)
        {
            using var body = JsonDocument.Parse(raw);
            body.RootElement.GetProperty("data").GetProperty("id").GetInt32().Should().Be(listingId);
        }
        else
        {
            raw.Should().NotContain(title, "a hidden listing leaks nothing, not even its title");
        }
    }

    [Theory]
    [InlineData("Pending", Caller.Anonymous, HttpStatusCode.NotFound)]
    [InlineData("Pending", Caller.OtherUser, HttpStatusCode.NotFound)]
    [InlineData("Pending", Caller.Owner, HttpStatusCode.OK)]
    [InlineData("Pending", Caller.Moderator, HttpStatusCode.OK)]
    [InlineData("Rejected", Caller.Anonymous, HttpStatusCode.NotFound)]
    [InlineData("Approved", Caller.Anonymous, HttpStatusCode.OK)]
    public async Task DetailsModal_IsVisibleOnlyToTheRightCallers(string status, Caller caller, HttpStatusCode expected)
    {
        var (client, ownerDomainId) = await ClientForAsync(caller);
        using var _ = client;
        var listingId = await _factory.SeedListingAsync($"S22 modal {status} {Guid.NewGuid():N}", status, submittedByUserId: ownerDomainId);

        var response = await client.GetAsync($"/api/listings/details/{listingId}");

        response.StatusCode.Should().Be(expected, "{0} listing modal read by {1} (body: {2})",
            status, caller, await response.Content.ReadAsStringAsync());
    }

    // ============================================================
    // Search and list surfaces: the public catalogue for everyone
    // ============================================================

    [Theory]
    [InlineData(Caller.Anonymous)]
    [InlineData(Caller.OtherUser)]
    [InlineData(Caller.Owner)]
    [InlineData(Caller.Moderator)]
    public async Task Search_ListsApprovedListingsOnly_ForEveryCaller(Caller caller)
    {
        var (client, ownerDomainId) = await ClientForAsync(caller);
        using var _ = client;
        var token = $"s22search{Guid.NewGuid():N}";
        var approvedId = await _factory.SeedListingAsync($"{token} approved", "Approved", submittedByUserId: ownerDomainId);
        var pendingId = await _factory.SeedListingAsync($"{token} pending", "Pending", submittedByUserId: ownerDomainId);
        var rejectedId = await _factory.SeedListingAsync($"{token} rejected", "Rejected", submittedByUserId: ownerDomainId);

        var response = await client.GetAsync($"/api/listings?query={token}&pageSize=50");
        var raw = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);

        using var body = JsonDocument.Parse(raw);
        var data = body.RootElement.GetProperty("data");
        var ids = data.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetInt32()).ToList();
        ids.Should().Equal(new[] { approvedId }, "only the approved listing is in search results for {0}", caller);
        ids.Should().NotContain(new[] { pendingId, rejectedId });
        data.GetProperty("totalCount").GetInt32().Should().Be(1, "the total counts public rows only");
    }

    [Fact]
    public async Task SearchSuggestions_DoNotSurfaceNonApprovedListings()
    {
        var token = $"S22Make{Guid.NewGuid():N}"[..20];
        await _factory.SeedListingAsync($"S22 suggestions pending {token}", "Pending", make: token);

        using var anon = _factory.CreateClient();
        var response = await anon.GetAsync($"/api/listings/search-suggestions?query={token}");
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);
        raw.Should().NotContain(token, "a pending listing's make is not suggested");
    }

    [Fact]
    public async Task Compare_TreatsANonApprovedListingAsUnknown()
    {
        var approvedId = await _factory.SeedListingAsync($"S22 compare approved {Guid.NewGuid():N}", "Approved");
        var pendingTitle = $"S22 compare pending {Guid.NewGuid():N}";
        var pendingId = await _factory.SeedListingAsync(pendingTitle, "Pending");

        using var anon = _factory.CreateDeviceClient(); // anonymous, with the SPA's CSRF pair
        var response = await anon.PostAsJsonAsync("/api/listings/compare", new { boatIds = new[] { approvedId, pendingId } });
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, "a pending id is treated as invalid (body: {0})", raw);
        raw.Should().NotContain(pendingTitle);
    }

    [Fact]
    public async Task Similar_ForANonApprovedListing_IsEmpty()
    {
        var pendingId = await _factory.SeedListingAsync($"S22 similar pending {Guid.NewGuid():N}", "Pending");
        await _factory.SeedListingAsync($"S22 similar approved {Guid.NewGuid():N}", "Approved");

        using var anon = _factory.CreateClient();
        var response = await anon.GetAsync($"/api/listings/{pendingId}/similar");
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);
        using var body = JsonDocument.Parse(raw);
        body.RootElement.GetProperty("data").GetProperty("items").GetArrayLength()
            .Should().Be(0, "a non-public listing has no public 'similar' list");
    }

    // ============================================================
    // Helpers
    // ============================================================

    /// <summary>
    /// Returns a client for <paramref name="caller"/> and the domain user id that owns the seeded
    /// listings: the caller's own id for <see cref="Caller.Owner"/>, otherwise a separate submitter.
    /// </summary>
    private async Task<(HttpClient Client, int OwnerDomainId)> ClientForAsync(Caller caller)
    {
        var submitter = await _factory.SeedUserAsync("s22-submitter");
        if (caller == Caller.Anonymous)
        {
            return (_factory.CreateClient(), submitter.DomainUserId);
        }

        var roles = caller switch
        {
            Caller.Moderator => new[] { RoleNames.Moderator },
            Caller.Admin => new[] { RoleNames.Admin },
            _ => Array.Empty<string>(),
        };
        var user = caller == Caller.Owner ? submitter : await _factory.SeedUserAsync($"s22-{caller.ToString().ToLowerInvariant()}", roles: roles);

        var device = _factory.CreateDeviceClient();
        var session = await _factory.LoginAsync(device, user.Email);
        device.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return (device, submitter.DomainUserId);
    }
}
