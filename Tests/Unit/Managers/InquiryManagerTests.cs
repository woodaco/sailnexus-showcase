using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Listings;
using SailNexus.Services;
using SailNexus.Services.Journey;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for <see cref="InquiryManager"/> covering broker inquiries,
/// showing requests, survey requests, and financing inquiries.
/// </summary>
public class InquiryManagerTests : IDisposable
{
    private readonly SailboatNexusContext _context;
    private readonly Mock<IFinancingEngine> _mockFinancingEngine;
    private readonly Mock<IJourneyLiveBroadcaster> _mockJourneyBroadcaster;
    private readonly Mock<IUserService> _mockUserService;
    private readonly Mock<ILogger<InquiryManager>> _mockLogger;
    private readonly InquiryManager _sut;
    private bool _disposed;

    public InquiryManagerTests()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"InquiryManagerTest_{Guid.NewGuid()}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new SailboatNexusContext(options);
        _context.Database.EnsureCreated();

        _mockFinancingEngine = new Mock<IFinancingEngine>();
        _mockJourneyBroadcaster = new Mock<IJourneyLiveBroadcaster>();
        _mockUserService = new Mock<IUserService>();
        _mockLogger = new Mock<ILogger<InquiryManager>>();

        _sut = new InquiryManager(
            _context,
            _mockFinancingEngine.Object,
            _mockJourneyBroadcaster.Object,
            _mockUserService.Object,
            _mockLogger.Object);
    }

    private async Task<BoatListing> SeedBoatAsync(decimal price = 50000m)
    {
        var boat = new BoatListing
        {
            Title = "Test Boat",
            Make = "TestMake",
            Model = "TestModel",
            Year = 2020,
            Price = price,
            Currency = "USD",
            Source = "Manual",
            SourceUrl = "https://example.com/boat/1",
            FirstSeenDate = DateTime.UtcNow,
            LastSeenDate = DateTime.UtcNow,
            LastUpdatedDate = DateTime.UtcNow,
            IsActive = true
        };
        _context.BoatListings.Add(boat);
        await _context.SaveChangesAsync();
        return boat;
    }

    #region SubmitBrokerInquiryAsync

    [Fact]
    public async Task SubmitBrokerInquiryAsync_ValidBoatAndRequest_ReturnsSuccess()
    {
        var boat = await SeedBoatAsync();
        var request = new ContactBrokerRequest
        {
            UserName = "Alice",
            UserEmail = "alice@example.com",
            PreferredContactMethod = "Email",
            Message = "I'm interested",
        };

        var result = await _sut.SubmitBrokerInquiryAsync(boat.Id, request, userId: null);

        Assert.True(result.Success);
        Assert.NotNull(result.InquiryId);
        Assert.Equal(1, await _context.BrokerInquiries.CountAsync());
    }

    [Fact]
    public async Task SubmitBrokerInquiryAsync_NonExistentBoat_ReturnsFailure()
    {
        var request = new ContactBrokerRequest
        {
            UserName = "Alice",
            UserEmail = "alice@example.com",
            PreferredContactMethod = "Email",
            Message = "Hi",
        };

        var result = await _sut.SubmitBrokerInquiryAsync(boatId: 9999, request, userId: null);

        Assert.False(result.Success);
        Assert.Null(result.InquiryId);
        Assert.Equal(0, await _context.BrokerInquiries.CountAsync());
    }

    #endregion

    #region ScheduleShowingAsync

    [Fact]
    public async Task ScheduleShowingAsync_ValidBoatAndRequest_ReturnsSuccess()
    {
        var boat = await SeedBoatAsync();
        var request = new ScheduleShowingRequest
        {
            ContactName = "Bob",
            ContactEmail = "bob@example.com",
            PreferredDate1 = DateTime.UtcNow.AddDays(7),
            PreferredTimeSlot = "Morning",
        };

        var result = await _sut.ScheduleShowingAsync(boat.Id, request, userId: null);

        Assert.True(result.Success);
        Assert.NotNull(result.RequestId);
        Assert.Equal(1, await _context.ShowingRequests.CountAsync());
    }

    [Fact]
    public async Task ScheduleShowingAsync_NonExistentBoat_ReturnsFailure()
    {
        var request = new ScheduleShowingRequest
        {
            ContactName = "Bob",
            ContactEmail = "bob@example.com",
            PreferredDate1 = DateTime.UtcNow.AddDays(7),
            PreferredTimeSlot = "Morning",
        };

        var result = await _sut.ScheduleShowingAsync(boatId: 9999, request, userId: null);

        Assert.False(result.Success);
        Assert.Null(result.RequestId);
    }

    #endregion

    #region RequestSurveyAsync

    [Fact]
    public async Task RequestSurveyAsync_ValidBoatAndRequest_ReturnsSuccess()
    {
        var boat = await SeedBoatAsync();
        var request = new SurveyRequestDto
        {
            ContactName = "Carol",
            ContactEmail = "carol@example.com",
            SurveyType = "PrePurchase",
            PreferredStartDate = DateTime.UtcNow.AddDays(14),
        };

        var result = await _sut.RequestSurveyAsync(boat.Id, request, userId: null);

        Assert.True(result.Success);
        Assert.NotNull(result.RequestId);
        Assert.Equal(1, await _context.SurveyRequests.CountAsync());
    }

    #endregion

    #region SubmitFinancingInquiryAsync

    [Fact]
    public async Task SubmitFinancingInquiryAsync_ValidBoat_ComputesFinancingAndPersistsInquiry()
    {
        var boat = await SeedBoatAsync(price: 100000m);
        _mockFinancingEngine
            .Setup(f => f.CalculateFinancing(
                It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<int>(), It.IsAny<string>()))
            .Returns(new FinancingCalculationResult
            {
                BoatPrice = 100000m,
                MonthlyPayment = 950m,
                EstimatedAPR = 7.5m,
                LoanTermMonths = 120,
                CreditTier = "Good",
            });

        var request = new FinancingInquiryRequest
        {
            ContactName = "Dan",
            ContactEmail = "dan@example.com",
            BoatPrice = 0m, // fall back to listing price
            DownPaymentPercent = 20m,
            LoanTermMonths = 120,
            CreditScoreRange = "Good",
            WantsPartnerContact = true,
        };

        var (inquiryResult, calculation) = await _sut.SubmitFinancingInquiryAsync(boat.Id, request, userId: null);

        Assert.True(inquiryResult.Success);
        Assert.NotNull(inquiryResult.InquiryId);
        Assert.Equal(950m, calculation.MonthlyPayment);
        Assert.Equal(1, await _context.FinancingInquiries.CountAsync());
    }

    [Fact]
    public async Task SubmitFinancingInquiryAsync_NonExistentBoat_ReturnsFailureAndNeverCallsEngine()
    {
        var request = new FinancingInquiryRequest
        {
            ContactName = "Dan",
            ContactEmail = "dan@example.com",
            BoatPrice = 0m,
            DownPaymentPercent = 20m,
            LoanTermMonths = 120,
            CreditScoreRange = "Good",
        };

        var (inquiryResult, _) = await _sut.SubmitFinancingInquiryAsync(boatId: 9999, request, userId: null);

        Assert.False(inquiryResult.Success);
        Assert.Null(inquiryResult.InquiryId);
        _mockFinancingEngine.Verify(
            f => f.CalculateFinancing(It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<int>(), It.IsAny<string>()),
            Times.Never);
    }

    #endregion

    #region CalculateFinancingAsync

    [Fact]
    public async Task CalculateFinancingAsync_ProvidedPrice_UsesProvidedPriceAndDoesNotPersist()
    {
        _mockFinancingEngine
            .Setup(f => f.CalculateFinancing(80000m, It.IsAny<decimal>(), It.IsAny<int>(), It.IsAny<string>()))
            .Returns(new FinancingCalculationResult { BoatPrice = 80000m, MonthlyPayment = 800m });

        var request = new FinancingCalculationRequest
        {
            BoatPrice = 80000m,
            DownPaymentPercent = 25m,
            LoanTermMonths = 120,
            CreditScoreRange = "Good",
        };

        var result = await _sut.CalculateFinancingAsync(boatId: 9999, request);

        Assert.Equal(800m, result.MonthlyPayment);
        Assert.Equal(0, await _context.FinancingInquiries.CountAsync());
    }

    [Fact]
    public async Task CalculateFinancingAsync_NoProvidedPriceAndMissingBoat_ReturnsBoatNotFoundNotes()
    {
        var request = new FinancingCalculationRequest
        {
            BoatPrice = 0m,
            DownPaymentPercent = 20m,
            LoanTermMonths = 120,
            CreditScoreRange = "Good",
        };

        var result = await _sut.CalculateFinancingAsync(boatId: 9999, request);

        Assert.Contains("9999", result.Notes ?? string.Empty);
        _mockFinancingEngine.Verify(
            f => f.CalculateFinancing(It.IsAny<decimal>(), It.IsAny<decimal>(), It.IsAny<int>(), It.IsAny<string>()),
            Times.Never);
    }

    #endregion

    #region VerifyBoatExistsAsync / GetBoatPriceAsync

    [Fact]
    public async Task VerifyBoatExistsAsync_ExistingBoat_ReturnsTrue()
    {
        var boat = await SeedBoatAsync();

        var exists = await _sut.VerifyBoatExistsAsync(boat.Id);

        Assert.True(exists);
    }

    [Fact]
    public async Task VerifyBoatExistsAsync_MissingBoat_ReturnsFalse()
    {
        var exists = await _sut.VerifyBoatExistsAsync(boatId: 9999);

        Assert.False(exists);
    }

    [Fact]
    public async Task GetBoatPriceAsync_ExistingBoat_ReturnsPrice()
    {
        var boat = await SeedBoatAsync(price: 42_500m);

        var price = await _sut.GetBoatPriceAsync(boat.Id);

        Assert.Equal(42_500m, price);
    }

    [Fact]
    public async Task GetBoatPriceAsync_MissingBoat_ReturnsNull()
    {
        var price = await _sut.GetBoatPriceAsync(boatId: 9999);

        Assert.Null(price);
    }

    #endregion

    public void Dispose()
    {
        if (_disposed) return;
        _context.Dispose();
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
