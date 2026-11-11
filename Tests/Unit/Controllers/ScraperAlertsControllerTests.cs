using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Controllers.Notifications;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract;
using Xunit;

namespace SailNexus.Tests.Unit.Controllers;

public class ScraperAlertsControllerTests : TestBase
{
    private readonly Mock<IScraperAlertsManager> _mockAlertsManager;
    private readonly Mock<ILogger<ScraperAlertsController>> _mockLogger;
    private readonly ScraperAlertsController _sut;

    public ScraperAlertsControllerTests()
    {
        _mockAlertsManager = new Mock<IScraperAlertsManager>();
        _mockLogger = CreateMockLogger<ScraperAlertsController>();

        _sut = new ScraperAlertsController(
            _mockAlertsManager.Object,
            _mockLogger.Object);

        _sut.ControllerContext = MockHelpers.CreateAdminControllerContext();
    }

    #region GetScraperAlerts Tests

    [Fact]
    public async Task GetScraperAlerts_ShouldReturnListOfAlerts()
    {
        var alerts = new List<ScraperAlertDto>
        {
            new ScraperAlertDto { Id = 1, Name = "Alert 1", IsActive = true, AlertType = "Error" },
            new ScraperAlertDto { Id = 2, Name = "Alert 2", IsActive = true, AlertType = "Warning" }
        };
        _mockAlertsManager.Setup(x => x.GetScraperAlertsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(alerts);

        var result = await _sut.GetScraperAlerts();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<List<ScraperAlertDto>>>(okResult.Value);
        Assert.True(apiResponse.Success, $"GetScraperAlerts should return Success=true when manager returns alerts; message='{apiResponse.Message}'");
        Assert.Equal(2, apiResponse.Data!.Count);
        Assert.Contains("Retrieved 2 alerts", apiResponse.Message);
    }

    [Fact]
    public async Task GetScraperAlerts_WhenEmpty_ShouldReturnEmptyList()
    {
        var alerts = new List<ScraperAlertDto>();
        _mockAlertsManager.Setup(x => x.GetScraperAlertsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(alerts);

        var result = await _sut.GetScraperAlerts();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<List<ScraperAlertDto>>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetScraperAlerts should return Success=true even when the alert list is empty");
        Assert.Empty(apiResponse.Data!); // empty manager result must surface as an empty payload, not null
        Assert.Contains("Retrieved 0 alerts", apiResponse.Message);
    }

    [Fact]
    public async Task GetScraperAlerts_WhenExceptionThrown_ShouldReturnFailResponse()
    {
        _mockAlertsManager.Setup(x => x.GetScraperAlertsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.GetScraperAlerts();

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
        var apiResponse = Assert.IsType<ApiResponse<List<ScraperAlertDto>>>(statusCodeResult.Value);
        Assert.False(apiResponse.Success, "GetScraperAlerts should return Success=false when the manager throws");
        Assert.Equal("Error retrieving alerts", apiResponse.Message);
        Assert.Equal("RETRIEVE_ERROR", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task GetScraperAlerts_WhenExceptionThrown_ShouldLogError()
    {
        _mockAlertsManager.Setup(x => x.GetScraperAlertsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        await _sut.GetScraperAlerts();

        MockHelpers.VerifyLogErrorCalled(_mockLogger, "scraper alerts");
    }

    #endregion

    #region GetActiveAlerts Tests

    [Fact]
    public async Task GetActiveAlerts_ShouldReturnActiveAlerts()
    {
        var activeAlerts = new List<ActiveAlertDto>
        {
            new ActiveAlertDto { AlertId = 1, AlertType = "Error", Message = "Scraper failed", Severity = "High" },
            new ActiveAlertDto { AlertId = 2, AlertType = "Warning", Message = "Slow response", Severity = "Medium" }
        };
        _mockAlertsManager.Setup(x => x.GetActiveAlertsAsync()).ReturnsAsync(activeAlerts);

        var result = await _sut.GetActiveAlerts();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<List<ActiveAlertDto>>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetActiveAlerts should return Success=true when the manager yields active alerts");
        Assert.Equal(2, apiResponse.Data!.Count);
        Assert.Contains("Retrieved 2 active alerts", apiResponse.Message);
    }

    [Fact]
    public async Task GetActiveAlerts_WhenEmpty_ShouldReturnEmptyList()
    {
        var activeAlerts = new List<ActiveAlertDto>();
        _mockAlertsManager.Setup(x => x.GetActiveAlertsAsync()).ReturnsAsync(activeAlerts);

        var result = await _sut.GetActiveAlerts();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<List<ActiveAlertDto>>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetActiveAlerts should return Success=true even when there are no active alerts");
        Assert.Empty(apiResponse.Data!); // empty manager result must surface as an empty payload, not null
    }

    [Fact]
    public async Task GetActiveAlerts_WhenExceptionThrown_ShouldReturnFailResponse()
    {
        _mockAlertsManager.Setup(x => x.GetActiveAlertsAsync())
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.GetActiveAlerts();

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
        var apiResponse = Assert.IsType<ApiResponse<List<ActiveAlertDto>>>(statusCodeResult.Value);
        Assert.False(apiResponse.Success, "GetActiveAlerts should return Success=false when the manager throws");
        Assert.Equal("Error retrieving active alerts", apiResponse.Message);
        Assert.Equal("RETRIEVE_ERROR", apiResponse.Error?.Code);
    }

    #endregion

    #region CreateScraperAlert Tests

    [Fact]
    public async Task CreateScraperAlert_WithValidRequest_ShouldReturnCreatedAlert()
    {
        var request = new CreateScraperAlertRequest
        {
            Name = "New Alert",
            AlertType = "Error",
            ThresholdValue = 5,
            ScraperConfigurationId = 1,
            IsActive = true,
            NotificationEmails = "test@example.com"
        };
        var createdAlert = new ScraperAlertDto
        {
            Id = 1,
            Name = "New Alert",
            AlertType = "Error",
            ThresholdValue = 5,
            IsActive = true,
            ScraperConfigurationId = 1
        };

        _mockAlertsManager.Setup(x => x.CreateScraperAlertAsync(request, "1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(createdAlert);

        var result = await _sut.CreateScraperAlert(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<ScraperAlertDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "CreateScraperAlert should return Success=true when the manager creates the alert from a valid request");
        Assert.Equal(1, apiResponse.Data!.Id);
        Assert.Equal("New Alert", apiResponse.Data.Name);
        Assert.Equal("Alert created successfully", apiResponse.Message);
    }

    [Fact]
    public async Task CreateScraperAlert_WithValidRequest_ShouldCallManagerWithCorrectUserId()
    {
        var request = new CreateScraperAlertRequest
        {
            Name = "New Alert",
            AlertType = "Error",
            ThresholdValue = 5
        };
        var createdAlert = new ScraperAlertDto { Id = 1, Name = "New Alert" };

        _mockAlertsManager.Setup(x => x.CreateScraperAlertAsync(request, "1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(createdAlert);

        await _sut.CreateScraperAlert(request);

        _mockAlertsManager.Verify(x => x.CreateScraperAlertAsync(request, "1", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateScraperAlert_WhenExceptionThrown_ShouldReturnFailResponse()
    {
        var request = new CreateScraperAlertRequest { Name = "Test" };
        _mockAlertsManager.Setup(x => x.CreateScraperAlertAsync(request, "1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.CreateScraperAlert(request);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
        var apiResponse = Assert.IsType<ApiResponse<ScraperAlertDto>>(statusCodeResult.Value);
        Assert.False(apiResponse.Success, "CreateScraperAlert should return Success=false when the manager throws");
        Assert.Equal("Error creating alert", apiResponse.Message);
        Assert.Equal("CREATE_ERROR", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task CreateScraperAlert_WhenExceptionThrown_ShouldLogError()
    {
        var request = new CreateScraperAlertRequest { Name = "Test" };
        _mockAlertsManager.Setup(x => x.CreateScraperAlertAsync(request, "1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        await _sut.CreateScraperAlert(request);

        MockHelpers.VerifyLogErrorCalled(_mockLogger, "creating scraper alert");
    }

    [Fact]
    public async Task CreateScraperAlert_WhenNoUser_ShouldUseEmptyUserId()
    {
        _sut.ControllerContext = MockHelpers.CreateUnauthenticatedControllerContext();
        var request = new CreateScraperAlertRequest { Name = "Test" };
        var createdAlert = new ScraperAlertDto { Id = 1, Name = "Test" };

        _mockAlertsManager.Setup(x => x.CreateScraperAlertAsync(request, "", It.IsAny<CancellationToken>()))
            .ReturnsAsync(createdAlert);

        await _sut.CreateScraperAlert(request);

        _mockAlertsManager.Verify(x => x.CreateScraperAlertAsync(request, "", It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region UpdateScraperAlert Tests

    [Fact]
    public async Task UpdateScraperAlert_WithValidRequest_ShouldReturnUpdatedAlert()
    {
        var request = new UpdateScraperAlertRequest
        {
            Name = "Updated Alert",
            AlertType = "Warning",
            IsActive = false,
            ThresholdValue = 10,
            NotificationEmails = "updated@example.com"
        };
        var updatedAlert = new ScraperAlertDto
        {
            Id = 1,
            Name = "Updated Alert",
            AlertType = "Warning",
            IsActive = false,
            ThresholdValue = 10
        };

        _mockAlertsManager.Setup(x => x.UpdateScraperAlertAsync(1, request, "1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(updatedAlert);

        var result = await _sut.UpdateScraperAlert(1, request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<ScraperAlertDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "UpdateScraperAlert should return Success=true when manager updates the alert");
        Assert.Equal("Updated Alert", apiResponse.Data!.Name);
        Assert.False(apiResponse.Data.IsActive, "Updated alert should reflect the request's IsActive=false");
        Assert.Equal("Alert updated successfully", apiResponse.Message);
    }

    [Fact]
    public async Task UpdateScraperAlert_WithNonExistentId_ShouldReturnNotFound()
    {
        var request = new UpdateScraperAlertRequest { Name = "Updated" };
        _mockAlertsManager.Setup(x => x.UpdateScraperAlertAsync(999, request, "1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentException("Alert not found"));

        var result = await _sut.UpdateScraperAlert(999, request);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<ScraperAlertDto>>(notFoundResult.Value);
        Assert.False(apiResponse.Success, "UpdateScraperAlert should return Success=false for a non-existent alert id");
        Assert.Equal("Alert not found", apiResponse.Message);
        Assert.Equal("NOT_FOUND", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task UpdateScraperAlert_WhenExceptionThrown_ShouldReturnFailResponse()
    {
        var request = new UpdateScraperAlertRequest { Name = "Updated" };
        _mockAlertsManager.Setup(x => x.UpdateScraperAlertAsync(1, request, "1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.UpdateScraperAlert(1, request);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
        var apiResponse = Assert.IsType<ApiResponse<ScraperAlertDto>>(statusCodeResult.Value);
        Assert.False(apiResponse.Success, "UpdateScraperAlert should return Success=false when the manager throws");
        Assert.Equal("Error updating alert", apiResponse.Message);
        Assert.Equal("UPDATE_ERROR", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task UpdateScraperAlert_WhenExceptionThrown_ShouldLogErrorWithId()
    {
        var request = new UpdateScraperAlertRequest { Name = "Updated" };
        _mockAlertsManager.Setup(x => x.UpdateScraperAlertAsync(42, request, "1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        await _sut.UpdateScraperAlert(42, request);

        MockHelpers.VerifyLogErrorCalled(_mockLogger, "updating scraper alert");
    }

    #endregion

    #region DeleteScraperAlert Tests

    [Fact]
    public async Task DeleteScraperAlert_WithValidId_ShouldReturnSuccess()
    {
        _mockAlertsManager.Setup(x => x.DeleteScraperAlertAsync(1, "1", It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _sut.DeleteScraperAlert(1);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(apiResponse.Success, "DeleteScraperAlert should return Success=true on a successful delete");
        Assert.Equal("Alert deleted successfully", apiResponse.Message);
    }

    [Fact]
    public async Task DeleteScraperAlert_WithNonExistentId_ShouldReturnNotFound()
    {
        _mockAlertsManager.Setup(x => x.DeleteScraperAlertAsync(999, "1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentException("Alert not found"));

        var result = await _sut.DeleteScraperAlert(999);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<object>>(notFoundResult.Value);
        Assert.False(apiResponse.Success, "DeleteScraperAlert should return Success=false for a non-existent alert id");
        Assert.Equal("Alert not found", apiResponse.Message);
        Assert.Equal("NOT_FOUND", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task DeleteScraperAlert_WhenExceptionThrown_ShouldReturnFailResponse()
    {
        _mockAlertsManager.Setup(x => x.DeleteScraperAlertAsync(1, "1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.DeleteScraperAlert(1);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
        var apiResponse = Assert.IsType<ApiResponse<object>>(statusCodeResult.Value);
        Assert.False(apiResponse.Success, "DeleteScraperAlert should return Success=false when the manager throws");
        Assert.Equal("Error deleting alert", apiResponse.Message);
        Assert.Equal("DELETE_ERROR", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task DeleteScraperAlert_WhenExceptionThrown_ShouldLogErrorWithId()
    {
        _mockAlertsManager.Setup(x => x.DeleteScraperAlertAsync(42, "1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        await _sut.DeleteScraperAlert(42);

        MockHelpers.VerifyLogErrorCalled(_mockLogger, "deleting scraper alert");
    }

    [Fact]
    public async Task DeleteScraperAlert_ShouldCallManagerWithCorrectUserId()
    {
        _mockAlertsManager.Setup(x => x.DeleteScraperAlertAsync(1, "1", It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await _sut.DeleteScraperAlert(1);

        _mockAlertsManager.Verify(x => x.DeleteScraperAlertAsync(1, "1", It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region TestAlert Tests

    [Fact]
    public async Task TestAlert_WithValidId_ShouldReturnTestResult()
    {
        var testResult = new AlertTestResultDto
        {
            AlertId = 1,
            AlertName = "Test Alert",
            IsTriggered = true,
            Message = "Alert condition would trigger"
        };
        _mockAlertsManager.Setup(x => x.TestAlertAsync(1)).ReturnsAsync(testResult);

        var result = await _sut.TestAlert(1);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<AlertTestResultDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "TestAlert response should be successful");
        Assert.True(apiResponse.Data!.IsTriggered, "Test result should report the alert as triggered for matching conditions");
        Assert.Equal("Alert tested successfully", apiResponse.Message);
    }

    [Fact]
    public async Task TestAlert_WithNonExistentId_ShouldReturnNotFound()
    {
        _mockAlertsManager.Setup(x => x.TestAlertAsync(999))
            .ThrowsAsync(new ArgumentException("Alert not found"));

        var result = await _sut.TestAlert(999);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<AlertTestResultDto>>(notFoundResult.Value);
        Assert.False(apiResponse.Success, "TestAlert should return Success=false for a non-existent alert id");
        Assert.Equal("Alert not found", apiResponse.Message);
        Assert.Equal("NOT_FOUND", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task TestAlert_WhenAlertNotTriggered_ShouldReturnFalseTriggered()
    {
        var testResult = new AlertTestResultDto
        {
            AlertId = 1,
            AlertName = "Test Alert",
            IsTriggered = false,
            Message = "Alert condition not met"
        };
        _mockAlertsManager.Setup(x => x.TestAlertAsync(1)).ReturnsAsync(testResult);

        var result = await _sut.TestAlert(1);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<AlertTestResultDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "TestAlert should still report Success=true even when the alert does not trigger");
        Assert.False(apiResponse.Data!.IsTriggered, "Test result should report IsTriggered=false when the alert condition is not met");
    }

    [Fact]
    public async Task TestAlert_WhenExceptionThrown_ShouldReturnFailResponse()
    {
        _mockAlertsManager.Setup(x => x.TestAlertAsync(1))
            .ThrowsAsync(new Exception("Test failed"));

        var result = await _sut.TestAlert(1);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
        var apiResponse = Assert.IsType<ApiResponse<AlertTestResultDto>>(statusCodeResult.Value);
        Assert.False(apiResponse.Success, "TestAlert should return Success=false when the manager throws");
        Assert.Equal("Error testing alert", apiResponse.Message);
        Assert.Equal("TEST_ERROR", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task TestAlert_WhenExceptionThrown_ShouldLogErrorWithId()
    {
        _mockAlertsManager.Setup(x => x.TestAlertAsync(42))
            .ThrowsAsync(new Exception("Test failed"));

        await _sut.TestAlert(42);

        MockHelpers.VerifyLogErrorCalled(_mockLogger, "testing alert");
    }

    #endregion

    #region GetSystemHealth Tests

    [Fact]
    public async Task GetSystemHealth_ShouldReturnSystemHealth()
    {
        var systemHealth = new SystemHealthDto
        {
            Status = "Healthy",
            OverallStatus = "OK",
            Timestamp = DateTime.UtcNow,
            Components = new List<HealthComponentDto>
            {
                new HealthComponentDto { Name = "Database", Status = "Connected" }
            }
        };
        _mockAlertsManager.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetSystemHealth();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<SystemHealthDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetSystemHealth should return Success=true when the manager returns a health snapshot");
        Assert.Equal("Healthy", apiResponse.Data!.Status);
        Assert.Equal("OK", apiResponse.Data.OverallStatus);
        Assert.Equal("System health retrieved", apiResponse.Message);
    }

    [Fact]
    public async Task GetSystemHealth_WhenUnhealthy_ShouldReturnUnhealthyStatus()
    {
        var systemHealth = new SystemHealthDto
        {
            Status = "Unhealthy",
            OverallStatus = "Critical",
            Timestamp = DateTime.UtcNow,
            Components = new List<HealthComponentDto>()
        };
        _mockAlertsManager.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetSystemHealth();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<SystemHealthDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetSystemHealth response envelope should be Success=true even when the system itself is unhealthy");
        Assert.Equal("Unhealthy", apiResponse.Data!.Status);
    }

    [Fact]
    public async Task GetSystemHealth_WhenExceptionThrown_ShouldReturnFailResponse()
    {
        _mockAlertsManager.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.GetSystemHealth();

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
        var apiResponse = Assert.IsType<ApiResponse<SystemHealthDto>>(statusCodeResult.Value);
        Assert.False(apiResponse.Success, "GetSystemHealth should return Success=false when the manager throws");
        Assert.Equal("Error getting system health", apiResponse.Message);
        Assert.Equal("HEALTH_ERROR", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task GetSystemHealth_WhenExceptionThrown_ShouldLogError()
    {
        _mockAlertsManager.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        await _sut.GetSystemHealth();

        MockHelpers.VerifyLogErrorCalled(_mockLogger, "system health");
    }

    #endregion

    #region DismissAlert Tests

    [Fact]
    public async Task DismissAlert_WithValidId_ShouldReturnSuccess()
    {
        _mockAlertsManager.Setup(x => x.DismissAlertAsync(1, "1"))
            .Returns(Task.CompletedTask);

        var result = await _sut.DismissAlert(1);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(apiResponse.Success, "DismissAlert should return Success=true on a successful dismissal");
        Assert.Contains("Alert dismissed", apiResponse.Message);
    }

    [Fact]
    public async Task DismissAlert_WithNonExistentId_ShouldReturnNotFound()
    {
        _mockAlertsManager.Setup(x => x.DismissAlertAsync(999, "1"))
            .ThrowsAsync(new ArgumentException("Alert not found"));

        var result = await _sut.DismissAlert(999);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<object>>(notFoundResult.Value);
        Assert.False(apiResponse.Success, "DismissAlert should return Success=false for a non-existent alert id");
        Assert.Contains("Alert not found", apiResponse.Message);
        Assert.Equal("NOT_FOUND", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task DismissAlert_WhenExceptionThrown_ShouldReturnFailResponse()
    {
        _mockAlertsManager.Setup(x => x.DismissAlertAsync(1, "1"))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.DismissAlert(1);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
        var apiResponse = Assert.IsType<ApiResponse<object>>(statusCodeResult.Value);
        Assert.False(apiResponse.Success, "DismissAlert should return Success=false when the manager throws");
        Assert.Contains("Error dismissing alert", apiResponse.Message);
        Assert.Equal("DISMISS_ERROR", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task DismissAlert_ShouldCallManagerWithCorrectUserId()
    {
        _mockAlertsManager.Setup(x => x.DismissAlertAsync(1, "1"))
            .Returns(Task.CompletedTask);

        await _sut.DismissAlert(1);

        _mockAlertsManager.Verify(x => x.DismissAlertAsync(1, "1"), Times.Once);
    }

    [Fact]
    public async Task DismissAlert_WhenExceptionThrown_ShouldLogError()
    {
        _mockAlertsManager.Setup(x => x.DismissAlertAsync(42, "1"))
            .ThrowsAsync(new Exception("Database error"));

        await _sut.DismissAlert(42);

        MockHelpers.VerifyLogErrorCalled(_mockLogger, "dismissing alert");
    }

    #endregion

    #region GetCriticalAlerts Tests

    [Fact]
    public async Task GetCriticalAlerts_ShouldReturnOnlyCriticalAlerts()
    {
        var criticalAlerts = new List<ActiveAlertDto>
        {
            new ActiveAlertDto { AlertId = 1, AlertType = "Critical", Message = "System failure", Severity = "Critical" }
        };
        _mockAlertsManager.Setup(x => x.GetCriticalAlertsAsync()).ReturnsAsync(criticalAlerts);

        var result = await _sut.GetCriticalAlerts();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<List<ActiveAlertDto>>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetCriticalAlerts should return Success=true when the manager yields critical alerts");
        Assert.NotNull(apiResponse.Data); // critical alerts payload must be wrapped, not null, when manager returns results
        Assert.Single(apiResponse.Data); // exactly one critical alert was seeded by the test setup
        Assert.Equal("Critical", apiResponse.Data![0].AlertType);
        Assert.Contains("critical alerts", apiResponse.Message);
    }

    [Fact]
    public async Task GetCriticalAlerts_WhenEmpty_ShouldReturnEmptyList()
    {
        var criticalAlerts = new List<ActiveAlertDto>();
        _mockAlertsManager.Setup(x => x.GetCriticalAlertsAsync()).ReturnsAsync(criticalAlerts);

        var result = await _sut.GetCriticalAlerts();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<List<ActiveAlertDto>>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetCriticalAlerts should return Success=true even when there are no critical alerts");
        Assert.Empty(apiResponse.Data!); // empty critical-alerts result must surface as an empty payload, not null
    }

    [Fact]
    public async Task GetCriticalAlerts_WhenExceptionThrown_ShouldReturnFailResponse()
    {
        _mockAlertsManager.Setup(x => x.GetCriticalAlertsAsync())
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.GetCriticalAlerts();

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
        var apiResponse = Assert.IsType<ApiResponse<List<ActiveAlertDto>>>(statusCodeResult.Value);
        Assert.False(apiResponse.Success, "GetCriticalAlerts should return Success=false when the manager throws");
        Assert.Contains("Error retrieving critical alerts", apiResponse.Message);
        Assert.Equal("CRITICAL_ERROR", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task GetCriticalAlerts_WhenExceptionThrown_ShouldLogError()
    {
        _mockAlertsManager.Setup(x => x.GetCriticalAlertsAsync())
            .ThrowsAsync(new Exception("Database error"));

        await _sut.GetCriticalAlerts();

        MockHelpers.VerifyLogErrorCalled(_mockLogger, "critical alerts");
    }

    [Fact]
    public async Task GetCriticalAlerts_WithMultipleAlerts_ShouldReturnAll()
    {
        var criticalAlerts = new List<ActiveAlertDto>
        {
            new ActiveAlertDto { AlertId = 1, AlertType = "Critical", Message = "System failure 1" },
            new ActiveAlertDto { AlertId = 2, AlertType = "Critical", Message = "System failure 2" },
            new ActiveAlertDto { AlertId = 3, AlertType = "Critical", Message = "System failure 3" }
        };
        _mockAlertsManager.Setup(x => x.GetCriticalAlertsAsync()).ReturnsAsync(criticalAlerts);

        var result = await _sut.GetCriticalAlerts();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<List<ActiveAlertDto>>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetCriticalAlerts should return Success=true with multiple critical alerts");
        Assert.Equal(3, apiResponse.Data!.Count);
    }

    #endregion

    #region SilenceNonCriticalAlerts Tests

    [Fact]
    public async Task SilenceNonCriticalAlerts_ShouldReturnSilencedCount()
    {
        _mockAlertsManager.Setup(x => x.SilenceNonCriticalAlertsAsync("1")).ReturnsAsync(10);

        var result = await _sut.SilenceNonCriticalAlerts();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(apiResponse.Success, "SilenceNonCriticalAlerts should return Success=true and report the silenced count");
        Assert.Contains("10 non-critical alerts silenced", apiResponse.Message);
    }

    [Fact]
    public async Task SilenceNonCriticalAlerts_WhenNoAlertsToSilence_ShouldReturnZero()
    {
        _mockAlertsManager.Setup(x => x.SilenceNonCriticalAlertsAsync("1")).ReturnsAsync(0);

        var result = await _sut.SilenceNonCriticalAlerts();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(apiResponse.Success, "SilenceNonCriticalAlerts should return Success=true even when zero alerts were eligible to silence");
        Assert.Contains("0 non-critical alerts silenced", apiResponse.Message);
    }

    [Fact]
    public async Task SilenceNonCriticalAlerts_WhenExceptionThrown_ShouldReturnFailResponse()
    {
        _mockAlertsManager.Setup(x => x.SilenceNonCriticalAlertsAsync("1"))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.SilenceNonCriticalAlerts();

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
        var apiResponse = Assert.IsType<ApiResponse<object>>(statusCodeResult.Value);
        Assert.False(apiResponse.Success, "SilenceNonCriticalAlerts should return Success=false when the manager throws");
        Assert.Contains("bulk silence", apiResponse.Message);
        Assert.Equal("SILENCE_ERROR", apiResponse.Error?.Code);
    }

    [Fact]
    public async Task SilenceNonCriticalAlerts_ShouldCallManagerWithCorrectUserId()
    {
        _mockAlertsManager.Setup(x => x.SilenceNonCriticalAlertsAsync("1")).ReturnsAsync(5);

        await _sut.SilenceNonCriticalAlerts();

        _mockAlertsManager.Verify(x => x.SilenceNonCriticalAlertsAsync("1"), Times.Once);
    }

    [Fact]
    public async Task SilenceNonCriticalAlerts_WhenExceptionThrown_ShouldLogError()
    {
        _mockAlertsManager.Setup(x => x.SilenceNonCriticalAlertsAsync("1"))
            .ThrowsAsync(new Exception("Database error"));

        await _sut.SilenceNonCriticalAlerts();

        MockHelpers.VerifyLogErrorCalled(_mockLogger, "bulk silence");
    }

    #endregion

    #region Controller Context Tests

    [Fact]
    public async Task AllEndpoints_ShouldUseAdminControllerContext()
    {
        _sut.ControllerContext = MockHelpers.CreateAdminControllerContext(userId: 42, email: "admin@test.com");

        var alerts = new List<ScraperAlertDto>();
        _mockAlertsManager.Setup(x => x.GetScraperAlertsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(alerts);

        var result = await _sut.GetScraperAlerts();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        Assert.NotNull(okResult.Value); // controller should produce a populated ApiResponse body when run under an admin context
    }

    [Fact]
    public async Task CreateScraperAlert_WithDifferentUserId_ShouldPassCorrectUserId()
    {
        _sut.ControllerContext = MockHelpers.CreateAdminControllerContext(userId: 999);
        var request = new CreateScraperAlertRequest { Name = "Test" };
        var createdAlert = new ScraperAlertDto { Id = 1, Name = "Test" };

        _mockAlertsManager.Setup(x => x.CreateScraperAlertAsync(request, "999", It.IsAny<CancellationToken>()))
            .ReturnsAsync(createdAlert);

        await _sut.CreateScraperAlert(request);

        _mockAlertsManager.Verify(x => x.CreateScraperAlertAsync(request, "999", It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Edge Cases and Boundary Tests

    [Fact]
    public async Task GetScraperAlerts_WithLargeDataSet_ShouldReturnAllAlerts()
    {
        var alerts = Enumerable.Range(1, 100)
            .Select(i => new ScraperAlertDto { Id = i, Name = $"Alert {i}", IsActive = true })
            .ToList();
        _mockAlertsManager.Setup(x => x.GetScraperAlertsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(alerts);

        var result = await _sut.GetScraperAlerts();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<List<ScraperAlertDto>>>(okResult.Value);
        Assert.True(apiResponse.Success, "GetScraperAlerts should return Success=true even with a large (100-element) result set");
        Assert.Equal(100, apiResponse.Data!.Count);
    }

    [Fact]
    public async Task TestAlert_WithZeroId_ShouldCallManager()
    {
        var testResult = new AlertTestResultDto { AlertId = 0, IsTriggered = false };
        _mockAlertsManager.Setup(x => x.TestAlertAsync(0)).ReturnsAsync(testResult);

        var result = await _sut.TestAlert(0);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<AlertTestResultDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "TestAlert should not reject id=0 — the manager is the authority on id validity");
    }

    [Fact]
    public async Task UpdateScraperAlert_WithAllProperties_ShouldUpdateCorrectly()
    {
        var request = new UpdateScraperAlertRequest
        {
            Name = "Full Update Alert",
            AlertType = "Critical",
            Condition = "count > 100",
            ThresholdValue = 100,
            IsActive = true,
            NotificationEmails = "alert1@test.com,alert2@test.com"
        };
        var updatedAlert = new ScraperAlertDto
        {
            Id = 1,
            Name = "Full Update Alert",
            AlertType = "Critical",
            Condition = "count > 100",
            ThresholdValue = 100,
            IsActive = true,
            NotificationEmails = "alert1@test.com,alert2@test.com"
        };

        _mockAlertsManager.Setup(x => x.UpdateScraperAlertAsync(1, request, "1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(updatedAlert);

        var result = await _sut.UpdateScraperAlert(1, request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<ScraperAlertDto>>(okResult.Value);
        Assert.True(apiResponse.Success, "UpdateScraperAlert should return Success=true when every property on the request is populated");
        Assert.Equal("Full Update Alert", apiResponse.Data!.Name);
        Assert.Equal("Critical", apiResponse.Data.AlertType);
        Assert.Equal(100, apiResponse.Data.ThresholdValue);
    }

    #endregion
}
