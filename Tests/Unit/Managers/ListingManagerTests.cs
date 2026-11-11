using Moq;
using SailNexus.DTOs.Boats;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;
using SailNexus.Services.DataQuality;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for <see cref="ListingManager"/> covering CRUD on user-submitted
/// boat listings (search is exercised separately at the controller level
/// because it goes through <c>IListingRepository.GetQueryable()</c>).
/// </summary>
public class ListingManagerTests
{
    private readonly Mock<IListingRepository> _mockListingRepository;
    private readonly Mock<IImageRepository> _mockImageRepository;
    private readonly Mock<IAuditTrailService> _mockAuditService;
    private readonly Mock<IDataQualityService> _mockDataQualityService;
    private readonly Mock<ILogger<ListingManager>> _mockLogger;
    private readonly ListingManager _sut;

    public ListingManagerTests()
    {
        _mockListingRepository = new Mock<IListingRepository>();
        _mockImageRepository = new Mock<IImageRepository>();
        _mockAuditService = new Mock<IAuditTrailService>();
        _mockDataQualityService = new Mock<IDataQualityService>();
        _mockLogger = new Mock<ILogger<ListingManager>>();

        _sut = new ListingManager(
            _mockListingRepository.Object,
            _mockImageRepository.Object,
            _mockAuditService.Object,
            _mockDataQualityService.Object,
            _mockLogger.Object);
    }

    #region CreateListingAsync

    [Fact]
    public async Task CreateListingAsync_ValidRequest_PersistsListingAndAuditsCreate()
    {
        var request = new CreateListingRequest
        {
            Title = "1985 Catalina 30",
            Description = "Well-maintained sloop",
            Make = "Catalina",
            Model = "30",
            Year = 1985,
            LengthOverall = 30m,
            Price = 25000m,
        };
        _mockListingRepository
            .Setup(r => r.AddAsync(It.IsAny<BoatListing>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((BoatListing l, CancellationToken _) => l);

        var result = await _sut.CreateListingAsync(request, userId: "user-1", userIpAddress: "127.0.0.1");

        Assert.NotNull(result);
        Assert.Equal("Catalina", result.Make);
        Assert.Equal(25000m, result.Price);
        Assert.Equal("Manual", result.Source);
        Assert.True(result.IsActive);
        _mockListingRepository.Verify(r => r.AddAsync(It.Is<BoatListing>(l => l.Title == request.Title), It.IsAny<CancellationToken>()), Times.Once);
        _mockAuditService.Verify(
            a => a.LogActionAsync(
                "CREATE_LISTING", "BoatListing", It.IsAny<int?>(),
                "user-1", "127.0.0.1", request, It.IsAny<string>()),
            Times.Once);
    }

    #endregion

    #region UpdateListingAsync

    [Fact]
    public async Task UpdateListingAsync_ExistingListing_UpdatesAndAuditsUpdate()
    {
        var existing = new BoatListing
        {
            Id = 5,
            Title = "Original",
            Make = "Beneteau",
            Model = "First 30",
            Price = 30000m,
            Source = "Manual",
            SourceUrl = "https://example.com/5",
        };
        _mockListingRepository.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var request = new UpdateListingRequest
        {
            Id = 5,
            Title = "Refreshed",
            Description = "Updated copy",
            Make = "Beneteau",
            Model = "First 30",
            Price = 27500m,
        };

        var result = await _sut.UpdateListingAsync(5, request, userId: "user-1", userIpAddress: "127.0.0.1");

        Assert.Equal("Refreshed", result.Title);
        Assert.Equal(27500m, result.Price);
        _mockListingRepository.Verify(r => r.UpdateAsync(existing, It.IsAny<CancellationToken>()), Times.Once);
        _mockListingRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _mockAuditService.Verify(
            a => a.LogActionAsync(
                "UPDATE_LISTING", "BoatListing", 5,
                "user-1", "127.0.0.1", request, It.IsAny<string>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateListingAsync_MissingListing_ThrowsArgumentException()
    {
        _mockListingRepository.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((BoatListing?)null);
        var request = new UpdateListingRequest { Id = 99, Title = "x", Make = "x", Model = "x", Price = 1 };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UpdateListingAsync(99, request, userId: "user-1"));

        _mockListingRepository.Verify(r => r.UpdateAsync(It.IsAny<BoatListing>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region GetListingAsync

    [Fact]
    public async Task GetListingAsync_ExistingId_ReturnsListing()
    {
        var existing = new BoatListing
        {
            Id = 7,
            Title = "Sun Odyssey 32",
            Source = "Manual",
            SourceUrl = "https://example.com/7",
        };
        _mockListingRepository.Setup(r => r.GetByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await _sut.GetListingAsync(7);

        Assert.Same(existing, result);
    }

    [Fact]
    public async Task GetListingAsync_MissingId_ThrowsArgumentException()
    {
        _mockListingRepository.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((BoatListing?)null);

        await Assert.ThrowsAsync<ArgumentException>(() => _sut.GetListingAsync(99));
    }

    #endregion

    #region DeleteListingAsync

    [Fact]
    public async Task DeleteListingAsync_ExistingListing_SoftDeletesAndReturnsTrue()
    {
        var existing = new BoatListing
        {
            Id = 12,
            Title = "x",
            IsActive = true,
            Source = "Manual",
            SourceUrl = "https://example.com/12",
        };
        _mockListingRepository.Setup(r => r.GetByIdAsync(12, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await _sut.DeleteListingAsync(12, userId: "user-1");

        Assert.True(result);
        Assert.False(existing.IsActive);
        _mockListingRepository.Verify(r => r.UpdateAsync(existing, It.IsAny<CancellationToken>()), Times.Once);
        _mockListingRepository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _mockAuditService.Verify(
            a => a.LogActionAsync(
                "DELETE_LISTING", "BoatListing", 12,
                "user-1", null, null, It.IsAny<string>()),
            Times.Once);
    }

    [Fact]
    public async Task DeleteListingAsync_MissingListing_ReturnsFalseAndDoesNotAudit()
    {
        _mockListingRepository.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((BoatListing?)null);

        var result = await _sut.DeleteListingAsync(99, userId: "user-1");

        Assert.False(result);
        _mockListingRepository.Verify(r => r.UpdateAsync(It.IsAny<BoatListing>(), It.IsAny<CancellationToken>()), Times.Never);
        _mockAuditService.Verify(
            a => a.LogActionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int?>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<object?>(), It.IsAny<string>()),
            Times.Never);
    }

    #endregion

    #region SearchListingsAsync — guard validation

    [Fact]
    public async Task SearchListingsAsync_MinPriceGreaterThanMaxPrice_ThrowsArgumentException()
    {
        var request = new SearchRequest { MinPrice = 100m, MaxPrice = 10m };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.SearchListingsAsync(request));
    }

    [Fact]
    public async Task SearchListingsAsync_SqlInjectionAttempt_ThrowsAndLogsSecurityEvent()
    {
        var request = new SearchRequest { Query = "1; drop table BoatListings" };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.SearchListingsAsync(request, currentUserId: "user-1", userIpAddress: "127.0.0.1"));

        _mockAuditService.Verify(
            a => a.LogSecurityEventAsync(
                "SQL_INJECTION_ATTEMPT", "user-1", "127.0.0.1", It.IsAny<string>()),
            Times.Once);
    }

    #endregion
}
