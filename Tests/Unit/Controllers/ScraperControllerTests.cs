using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Moq;
using SailNexus.Controllers.Scrapers;
using SailNexus.Infrastructure;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Scrapers;
using SailNexus.Services;
using SailNexus.Services.Scrapers;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Controllers;

public class ScraperManagementControllerTests : TestBase
{
    private readonly Mock<IScraperCrudManager> _mockScraperManager;
    private readonly Mock<IScraperAdminManager> _mockScraperAdmin;
    private readonly Mock<IScraperLifecycleManager> _mockScraperLifecycle;
    private readonly Mock<IScraperRunControlManager> _mockScraperRunControl;
    private readonly Mock<IScraperDataManager> _mockScraperDataManager;
    private readonly Mock<IScraperTemplateManager> _mockTemplateManager;
    private readonly Mock<IPythonScraperHealthService> _mockPythonHealth;
    private readonly Mock<IPythonScraperWorkerAdminService> _mockPythonAdmin;
    private readonly Mock<ISubscriptionEnforcementService> _mockSubscriptionEnforcement;
    private readonly Mock<IUserService> _mockUserService;
    private readonly Mock<IHubContext<ScraperHub>> _mockHubContext;
    private readonly Mock<ICacheService> _mockCacheService;
    private readonly Mock<ILogger<ScraperManagementController>> _mockLogger;
    private readonly ScraperManagementController _sut;

    public ScraperManagementControllerTests()
    {
        // T-0688 sub-slice 3: IScraperManager god-interface deleted. The
        // ScraperManagementController took 10 of its 30+ methods (CRUD +
        // Toggle + Clone + a couple of admin lifecycle dispatches);
        // mock the narrow interfaces that now back those callsites.
        _mockScraperManager = new Mock<IScraperCrudManager>();
        _mockScraperAdmin = new Mock<IScraperAdminManager>();
        _mockScraperLifecycle = new Mock<IScraperLifecycleManager>();
        _mockScraperRunControl = new Mock<IScraperRunControlManager>();
        _mockScraperDataManager = new Mock<IScraperDataManager>();
        _mockTemplateManager = new Mock<IScraperTemplateManager>();
        _mockPythonHealth = new Mock<IPythonScraperHealthService>();
        _mockPythonAdmin = new Mock<IPythonScraperWorkerAdminService>();
        _mockSubscriptionEnforcement = new Mock<ISubscriptionEnforcementService>();
        _mockUserService = new Mock<IUserService>();
        _mockHubContext = MockHelpers.CreateScraperHubContext();
        _mockCacheService = new Mock<ICacheService>();
        _mockLogger = CreateMockLogger<ScraperManagementController>();

        // Setup default user service
        _mockUserService.Setup(x => x.GetUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Setup subscription enforcement to allow by default for tests
        _mockSubscriptionEnforcement.Setup(x => x.CanCreateScraperAsync(It.IsAny<int>()))
            .ReturnsAsync(EnforcementResult.Allow("scrapers", 0, -1));

        // IDesign: Controller only injects Managers, not Repositories/DbContext
        _sut = new ScraperManagementController(
            _mockScraperManager.Object,
            _mockScraperAdmin.Object,
            _mockScraperLifecycle.Object,
            _mockScraperRunControl.Object,
            _mockPythonHealth.Object,
            _mockPythonAdmin.Object,
            _mockLogger.Object);

        _sut.ControllerContext = MockHelpers.CreateAdminControllerContext();
    }

    #region GetAllScrapers Tests

    [Fact]
    public async Task GetAllScrapers_ShouldReturnListOfScrapers()
    {
        var scrapers = new List<ScraperConfiguration>
        {
            new ScraperConfiguration { Id = 1, Name = "Scraper 1", IsActive = true, Status = ScraperStatus.Idle },
            new ScraperConfiguration { Id = 2, Name = "Scraper 2", IsActive = true, Status = ScraperStatus.Running }
        };
        _mockScraperManager.Setup(x => x.GetAllScrapersAsync(It.IsAny<CancellationToken>())).ReturnsAsync(scrapers);

        var result = await _sut.GetAllScrapers();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<ScraperConfigurationDto>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Equal(2, paged.Items.Count);
    }

    [Fact]
    public async Task GetAllScrapers_WithActiveOnly_ShouldReturnOnlyActiveScrapers()
    {
        var scrapers = new List<ScraperConfiguration>
        {
            new ScraperConfiguration { Id = 1, Name = "Active Scraper", IsActive = true, Status = ScraperStatus.Idle },
            new ScraperConfiguration { Id = 2, Name = "Inactive Scraper", IsActive = false, Status = ScraperStatus.Idle }
        };
        _mockScraperManager.Setup(x => x.GetAllScrapersAsync(It.IsAny<CancellationToken>())).ReturnsAsync(scrapers);

        var result = await _sut.GetAllScrapers(activeOnly: true);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<ScraperConfigurationDto>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Single(paged.Items);
        Assert.Equal("Active Scraper", paged.Items[0].Name);
    }

    [Fact]
    public async Task GetAllScrapers_WhenExceptionThrown_ShouldReturn500()
    {
        _mockScraperManager.Setup(x => x.GetAllScrapersAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.GetAllScrapers();

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetAllScrapers_WhenServiceUnavailable_ShouldReturn503()
    {
        _mockScraperManager.Setup(x => x.GetAllScrapersAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Service unavailable"));

        var result = await _sut.GetAllScrapers();

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(503, statusCodeResult.StatusCode);
    }

    #endregion

    #region GetActiveScrapers Tests

    [Fact]
    public async Task GetActiveScrapers_ShouldReturnOnlyActiveScrapers()
    {
        var scrapers = new List<ScraperConfiguration>
        {
            new ScraperConfiguration { Id = 1, Name = "Active 1", IsActive = true, Status = ScraperStatus.Idle },
            new ScraperConfiguration { Id = 2, Name = "Inactive", IsActive = false, Status = ScraperStatus.Idle },
            new ScraperConfiguration { Id = 3, Name = "Active 2", IsActive = true, Status = ScraperStatus.Running }
        };
        _mockScraperManager.Setup(x => x.GetAllScrapersAsync(It.IsAny<CancellationToken>())).ReturnsAsync(scrapers);

        var result = await _sut.GetActiveScrapers();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<ScraperConfigurationDto>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Equal(2, paged.Items.Count);
        Assert.All(paged.Items, s => Assert.True(s.IsActive, $"GetActiveScrapers must filter out inactive rows; scraper Id={s.Id} Name='{s.Name}' came back with IsActive=false"));
    }

    #endregion

    #region GetScraper Tests

    [Fact]
    public async Task GetScraper_WithValidId_ShouldReturnScraper()
    {
        var scraper = new ScraperConfiguration
        {
            Id = 1,
            Name = "Test Scraper",
            Description = "A test scraper",
            TargetUrl = "https://example.com",
            IsActive = true,
            Status = ScraperStatus.Idle
        };
        _mockScraperManager.Setup(x => x.GetScraperAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(scraper);

        var result = await _sut.GetScraper(1);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<ScraperConfigurationDto>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedScraper = apiResponse.Data!;
        Assert.Equal(1, returnedScraper.Id);
        Assert.Equal("Test Scraper", returnedScraper.Name);
    }

    [Fact]
    public async Task GetScraper_WithNonExistentId_ShouldReturnNotFound()
    {
        _mockScraperManager.Setup(x => x.GetScraperAsync(999, It.IsAny<CancellationToken>())).ReturnsAsync((ScraperConfiguration?)null);

        var result = await _sut.GetScraper(999);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetScraper_WithInvalidId_ShouldReturnBadRequest()
    {
        // Note: The route constraint [Range(1, int.MaxValue)] enforces id >= 1 at the routing level,
        // but the controller also has an explicit check for id <= 0.
        // Since this is a unit test calling the method directly, the validation logic in the controller runs.
        // However, the route constraint "{id:int:min(1)}" means routing won't even reach the method for -1.
        // For proper unit testing of the controller logic, we test with a valid route but have the manager return null.
        // The BadRequest path (id <= 0) cannot be reached through normal routing due to the constraint.

        // For this test to work, we need to call with a value that passes routing but the controller rejects.
        // Since route constraint is min(1), values <= 0 won't route to this action.
        // Let's test the actual controller logic by calling with 0 (though in real scenarios this wouldn't route)

        // Note: Due to route constraint "{id:int:min(1)}", calling GetScraper with id <= 0 would not
        // normally reach the controller action. This test verifies the defense-in-depth validation.
        var result = await _sut.GetScraper(-1);

        // Assert - The controller has explicit check: if (id <= 0) return BadRequest
        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetScraper_WhenExceptionThrown_ShouldReturn500()
    {
        _mockScraperManager.Setup(x => x.GetScraperAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.GetScraper(1);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion

    #region CreateScraper Tests

    [Fact]
    public async Task CreateScraper_WithValidRequest_ShouldReturnCreatedScraper()
    {
        var request = new CreateScraperRequest
        {
            Name = "New Scraper",
            Description = "A new scraper",
            TargetUrl = "https://example.com"
        };
        var createdScraper = new ScraperConfiguration
        {
            Id = 1,
            Name = "New Scraper",
            Description = "A new scraper",
            TargetUrl = "https://example.com"
        };

        _mockScraperManager.Setup(x => x.CreateScraperAsync(It.IsAny<CreateScraperRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(createdScraper);

        var result = await _sut.CreateScraper(request);

        var createdResult = Assert.IsType<CreatedAtActionResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<ScraperConfigurationDto>>(createdResult.Value);
        Assert.True(apiResponse.Success);
        var returnedScraper = apiResponse.Data!;
        Assert.Equal(1, returnedScraper.Id);
        Assert.Equal("New Scraper", returnedScraper.Name);
    }

    [Fact]
    public async Task CreateScraper_WithInvalidModel_ShouldReturnBadRequest()
    {
        var request = new CreateScraperRequest();
        _sut.ModelState.AddModelError("Name", "Required");

        var result = await _sut.CreateScraper(request);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task CreateScraper_WhenExceptionThrown_ShouldReturn500()
    {
        var request = new CreateScraperRequest { Name = "Test" };
        _mockScraperManager.Setup(x => x.CreateScraperAsync(It.IsAny<CreateScraperRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.CreateScraper(request);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion

    #region UpdateScraper Tests

    [Fact]
    public async Task UpdateScraper_WithValidRequest_ShouldReturnUpdatedScraper()
    {
        var request = new UpdateScraperRequest
        {
            Name = "Updated Scraper",
            IsActive = false
        };
        var updatedScraper = new ScraperConfiguration
        {
            Id = 1,
            Name = "Updated Scraper",
            IsActive = false
        };

        _mockScraperManager.Setup(x => x.UpdateScraperAsync(1, It.IsAny<UpdateScraperRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(updatedScraper);

        var result = await _sut.UpdateScraper(1, request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<ScraperConfigurationDto>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedScraper = apiResponse.Data!;
        Assert.Equal("Updated Scraper", returnedScraper.Name);
        Assert.False(returnedScraper.IsActive);
    }

    [Fact]
    public async Task UpdateScraper_WithNonExistentId_ShouldReturnNotFound()
    {
        var request = new UpdateScraperRequest { Name = "Updated" };
        _mockScraperManager.Setup(x => x.UpdateScraperAsync(999, It.IsAny<UpdateScraperRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentException("Scraper not found"));

        var result = await _sut.UpdateScraper(999, request);

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status404NotFound, objectResult.StatusCode);
    }

    [Fact]
    public async Task UpdateScraper_WhenExceptionThrown_ShouldReturn500()
    {
        var request = new UpdateScraperRequest { Name = "Test" };
        _mockScraperManager.Setup(x => x.UpdateScraperAsync(1, It.IsAny<UpdateScraperRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.UpdateScraper(1, request);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion

    #region DeleteScraper Tests

    [Fact]
    public async Task DeleteScraper_WithValidId_ShouldReturnNoContent()
    {
        _mockScraperManager.Setup(x => x.DeleteScraperAsync(1, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var result = await _sut.DeleteScraper(1);

        Assert.IsType<NoContentResult>(result.Result);
    }

    [Fact]
    public async Task DeleteScraper_WhenExceptionThrown_ShouldReturn500()
    {
        _mockScraperManager.Setup(x => x.DeleteScraperAsync(1, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.DeleteScraper(1);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion
}
