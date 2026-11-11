using Moq;
using SailNexus.Services.Boats;
using System.Net;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Boats;

/// <summary>
/// Unit tests for <see cref="BoatUrlDiscoveryService"/> — the narrow
/// URL-discovery surface carved out of the former
/// BoatDataScrapingService god-class as part of T-0688.
///
/// Covers:
/// - FindSpecificationUrlsAsync (was on the god-interface)
/// - CanScrapeUrlAsync (was on the god-interface)
/// </summary>
public class BoatUrlDiscoveryServiceTests : TestBase
{
    private readonly Mock<IHttpClientFactory> _mockHttpClientFactory;
    private readonly Mock<ILogger<BoatUrlDiscoveryService>> _mockLogger;
    private readonly BoatUrlDiscoveryService _sut;

    public BoatUrlDiscoveryServiceTests()
    {
        _mockHttpClientFactory = new Mock<IHttpClientFactory>();
        _mockLogger = CreateMockLogger<BoatUrlDiscoveryService>();

        SetupHttpClientFactory(HttpStatusCode.OK, "{}");

        _sut = new BoatUrlDiscoveryService(
            _mockHttpClientFactory.Object,
            _mockLogger.Object);
    }

    private void SetupHttpClientFactory(HttpStatusCode statusCode, string content)
    {
        var mockHandler = new MockHttpMessageHandler(
            new HttpResponseMessage(statusCode) { Content = new StringContent(content) });
        var httpClient = new HttpClient(mockHandler);
        _mockHttpClientFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);
    }

    private BoatUrlDiscoveryService CreateServiceWithHttpClient(HttpStatusCode statusCode, string content)
    {
        var mockHandler = new MockHttpMessageHandler(
            new HttpResponseMessage(statusCode) { Content = new StringContent(content) });
        var httpClient = new HttpClient(mockHandler);

        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);

        return new BoatUrlDiscoveryService(mockFactory.Object, _mockLogger.Object);
    }

    private BoatUrlDiscoveryService CreateServiceWithHttpException(Exception exception)
    {
        var mockHandler = new MockHttpMessageHandler(exception);
        var httpClient = new HttpClient(mockHandler);

        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);

        return new BoatUrlDiscoveryService(mockFactory.Object, _mockLogger.Object);
    }

    #region FindSpecificationUrlsAsync Tests

    [Fact]
    public async Task FindSpecificationUrlsAsync_WithValidMakeModel_ReturnsUrls()
    {
        var make = "Catalina";
        var model = "34";

        var sut = CreateServiceWithHttpClient(
            HttpStatusCode.OK,
            "<html>Catalina 34 LOA Beam specifications</html>");

        var result = await sut.FindSpecificationUrlsAsync(make, model);

        Assert.NotNull(result);
        Assert.IsAssignableFrom<IEnumerable<string>>(result);
        Assert.NotEmpty(result);
        Assert.All(result, url => Assert.True(
            Uri.IsWellFormedUriString(url, UriKind.Absolute),
            $"URL '{url}' is not a well-formed absolute URI"));
    }

    [Fact]
    public async Task FindSpecificationUrlsAsync_WithInvalidMakeModel_ReturnsEmptyList()
    {
        var sut = CreateServiceWithHttpClient(HttpStatusCode.NotFound, "");

        var result = await sut.FindSpecificationUrlsAsync("NonExistent", "Model123");

        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public async Task FindSpecificationUrlsAsync_WithHttpException_ReturnsEmptyList()
    {
        var sut = CreateServiceWithHttpException(new HttpRequestException("Network error"));

        var result = await sut.FindSpecificationUrlsAsync("Beneteau", "Oceanis 40");

        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Theory]
    [InlineData("Beneteau", "Oceanis 41")]
    [InlineData("Hunter", "33")]
    [InlineData("Jeanneau", "Sun Odyssey 49")]
    [InlineData("C&C", "30")]
    [InlineData("J/Boats", "24")]
    public async Task FindSpecificationUrlsAsync_WithVariousManufacturers_ReturnsListType(string make, string model)
    {
        var sut = CreateServiceWithHttpClient(
            HttpStatusCode.OK,
            $"<html>{make} {model} LOA Beam specifications</html>");

        var result = await sut.FindSpecificationUrlsAsync(make, model);

        Assert.NotNull(result);
        Assert.IsAssignableFrom<IEnumerable<string>>(result);
        Assert.NotEmpty(result);
        Assert.All(result, url => Assert.True(
            Uri.IsWellFormedUriString(url, UriKind.Absolute),
            $"URL '{url}' is not a well-formed absolute URI"));
    }

    [Fact]
    public async Task FindSpecificationUrlsAsync_WithCancellationDuringHttpRequest_ReturnsEmptyList()
    {
        var cts = new CancellationTokenSource();

        var tcs = new TaskCompletionSource<HttpResponseMessage>();
        var mockHandler = new MockHttpMessageHandler(() => tcs.Task);
        var httpClient = new HttpClient(mockHandler);
        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);

        var sut = new BoatUrlDiscoveryService(mockFactory.Object, _mockLogger.Object);

        var task = sut.FindSpecificationUrlsAsync("Catalina", "34", cts.Token);
        cts.Cancel();
        tcs.SetCanceled();

        var result = await task;

        Assert.NotNull(result);
        Assert.Empty(result);
    }

    #endregion

    #region CanScrapeUrlAsync Tests

    [Fact]
    public async Task CanScrapeUrlAsync_WithBoatSpecsPage_ReturnsTrue()
    {
        var sut = CreateServiceWithHttpClient(
            HttpStatusCode.OK,
            "<html>Length Overall LOA Beam Draft Displacement specifications</html>");

        var result = await sut.CanScrapeUrlAsync("https://sailboatdata.com/sailboat/catalina-34");

        Assert.True(result);
    }

    [Fact]
    public async Task CanScrapeUrlAsync_WithNonBoatPage_ReturnsFalse()
    {
        var sut = CreateServiceWithHttpClient(
            HttpStatusCode.OK,
            "<html>This is a random page with no boat data</html>");

        var result = await sut.CanScrapeUrlAsync("https://example.com/random-page");

        Assert.False(result);
    }

    [Fact]
    public async Task CanScrapeUrlAsync_WithUnreachableUrl_ReturnsFalse()
    {
        var sut = CreateServiceWithHttpException(new HttpRequestException("Network error"));

        var result = await sut.CanScrapeUrlAsync("https://unreachable-domain.invalid");

        Assert.False(result);
    }

    [Fact]
    public async Task CanScrapeUrlAsync_With404Response_ReturnsFalse()
    {
        var sut = CreateServiceWithHttpClient(HttpStatusCode.NotFound, "");

        var result = await sut.CanScrapeUrlAsync("https://sailboatdata.com/sailboat/nonexistent-boat");

        Assert.False(result);
    }

    [Theory]
    [InlineData("beam")]
    [InlineData("draft")]
    [InlineData("displacement")]
    [InlineData("specifications")]
    [InlineData("sail area")]
    [InlineData("rigging")]
    public async Task CanScrapeUrlAsync_WithBoatSpecIndicator_ReturnsTrue(string indicator)
    {
        var sut = CreateServiceWithHttpClient(
            HttpStatusCode.OK,
            $"<html>This page contains {indicator} information</html>");

        var result = await sut.CanScrapeUrlAsync("https://example.com/boat-specs");

        Assert.True(result);
    }

    [Theory]
    [InlineData("https://sailboatdata.com/sailboat/test")]
    [InlineData("https://www.ybw.com/boat-reviews/test")]
    [InlineData("https://yachtworld.com/boats/test")]
    [InlineData("https://example.com/page")]
    public async Task CanScrapeUrlAsync_SupportsVariousDomains(string url)
    {
        var sut = CreateServiceWithHttpClient(
            HttpStatusCode.OK,
            "<html>specifications beam draft displacement</html>");

        var result = await sut.CanScrapeUrlAsync(url);

        Assert.True(result);
    }

    #endregion

    #region Constructor Tests

    [Fact]
    public void Constructor_WithValidDependencies_CreatesService()
    {
        var sut = new BoatUrlDiscoveryService(_mockHttpClientFactory.Object, _mockLogger.Object);

        Assert.NotNull(sut);
    }

    #endregion
}
