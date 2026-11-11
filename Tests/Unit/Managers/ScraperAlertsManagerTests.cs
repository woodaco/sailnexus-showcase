using Moq;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.DTOs.Scrapers;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Scrapers;
using SailNexus.Monitoring;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for ScraperAlertsManager covering scraper alert CRUD operations,
/// alert testing, system health monitoring, and alert dismissal.
/// </summary>
public class ScraperAlertsManagerTests : TestBase
{
    private readonly Mock<IScraperAlertsRepository> _mockAlertsRepository;
    private readonly Mock<IScraperRunRepository> _mockScraperRunRepository;
    private readonly Mock<IScraperAlertsEngine> _mockAlertsEngine;
    private readonly Mock<IAuditTrailService> _mockAuditTrailService;
    private readonly Mock<IHealthService> _mockHealthService;
    private readonly Mock<ILogger<ScraperAlertsManager>> _mockLogger;
    private readonly ScraperAlertsManager _sut;

    public ScraperAlertsManagerTests()
    {
        _mockAlertsRepository = new Mock<IScraperAlertsRepository>();
        _mockScraperRunRepository = new Mock<IScraperRunRepository>();
        _mockAlertsEngine = new Mock<IScraperAlertsEngine>();
        _mockAuditTrailService = new Mock<IAuditTrailService>();
        _mockHealthService = new Mock<IHealthService>();
        _mockLogger = CreateMockLogger<ScraperAlertsManager>();

        _sut = new ScraperAlertsManager(
            _mockAlertsRepository.Object,
            _mockScraperRunRepository.Object,
            _mockAlertsEngine.Object,
            _mockAuditTrailService.Object,
            _mockHealthService.Object,
            _mockLogger.Object
        );
    }

    #region GetScraperAlertsAsync Tests

    [Fact]
    public async Task GetScraperAlertsAsync_ShouldReturnAllAlerts()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Error Alert", ScraperAlertType.ErrorThreshold),
            CreateTestAlert(2, "Runtime Alert", ScraperAlertType.RuntimeExceeded)
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        var result = await _sut.GetScraperAlertsAsync();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, a => a.Name == "Error Alert");
        Assert.Contains(result, a => a.Name == "Runtime Alert");
    }

    [Fact]
    public async Task GetScraperAlertsAsync_WithNoAlerts_ShouldReturnEmptyList()
    {
        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperAlert>());

        var result = await _sut.GetScraperAlertsAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetScraperAlertsAsync_ShouldMapAllPropertiesCorrectly()
    {
        var alert = CreateTestAlert(1, "Test Alert", ScraperAlertType.FailureRate);
        alert.Condition = "failures > 10";
        alert.ThresholdValue = 10;
        alert.NotificationEmails = "admin@test.com,ops@test.com";
        alert.CreatedBy = "testuser";

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperAlert> { alert });

        var result = await _sut.GetScraperAlertsAsync();

        var dto = result.First();
        Assert.Equal(1, dto.Id);
        Assert.Equal("Test Alert", dto.Name);
        Assert.Equal("FailureRate", dto.AlertType);
        Assert.Equal("failures > 10", dto.Condition);
        Assert.Equal(10, dto.ThresholdValue);
        Assert.Equal("admin@test.com,ops@test.com", dto.NotificationEmails);
        Assert.Equal("testuser", dto.CreatedBy);
        Assert.Equal("Test Scraper", dto.ScraperName);
    }

    #endregion

    #region CreateScraperAlertAsync Tests

    [Fact]
    public async Task CreateScraperAlertAsync_WithValidRequest_ShouldCreateAndReturnAlert()
    {
        var request = new CreateScraperAlertRequest
        {
            ScraperConfigurationId = 1,
            Name = "New Alert",
            AlertType = "ErrorThreshold",
            Condition = "errors > 5",
            ThresholdValue = 5,
            IsActive = true,
            NotificationEmails = "admin@example.com"
        };
        var userId = "user123";

        _mockAlertsRepository.Setup(x => x.AddAsync(It.IsAny<ScraperAlert>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperAlert a, CancellationToken _) => { a.Id = 1; return a; });

        _mockAuditTrailService.Setup(x => x.LogActionAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int?>(),
            It.IsAny<string>(), It.IsAny<object>(), It.IsAny<object>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        var result = await _sut.CreateScraperAlertAsync(request, userId);

        Assert.NotNull(result);
        Assert.Equal("New Alert", result.Name);
        Assert.Equal("ErrorThreshold", result.AlertType);
        Assert.True(result.IsActive);
        _mockAlertsRepository.Verify(x => x.AddAsync(It.IsAny<ScraperAlert>(), It.IsAny<CancellationToken>()), Times.Once);
        _mockAuditTrailService.Verify(x => x.LogActionAsync(
            "CreateAlert", "ScraperAlert", 1, userId, It.IsAny<object>(), It.IsAny<object>(), "Alert created"),
            Times.Once);
    }

    [Fact]
    public async Task CreateScraperAlertAsync_WithInvalidAlertType_ShouldThrowArgumentException()
    {
        var request = new CreateScraperAlertRequest
        {
            Name = "Invalid Alert",
            AlertType = "InvalidType"
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.CreateScraperAlertAsync(request, "user123"));
    }

    [Fact]
    public async Task CreateScraperAlertAsync_WithAllAlertTypes_ShouldCreateSuccessfully()
    {
        var alertTypes = new[] { "ErrorThreshold", "FailureRate", "RuntimeExceeded", "NoDataFound", "CustomCondition" };
        _mockAlertsRepository.Setup(x => x.AddAsync(It.IsAny<ScraperAlert>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperAlert a, CancellationToken _) => { a.Id = 1; return a; });

        foreach (var alertType in alertTypes)
        {
            var request = new CreateScraperAlertRequest
            {
                Name = $"{alertType} Alert",
                AlertType = alertType,
                ScraperConfigurationId = 1
            };

            var result = await _sut.CreateScraperAlertAsync(request, "user");

            Assert.Equal(alertType, result.AlertType);
        }
    }

    [Fact]
    public async Task CreateScraperAlertAsync_ShouldSetCreatedByFromUserId()
    {
        var request = new CreateScraperAlertRequest
        {
            Name = "Test Alert",
            AlertType = "ErrorThreshold",
            ScraperConfigurationId = 1
        };
        var userId = "specific-user-123";

        ScraperAlert? capturedAlert = null;
        _mockAlertsRepository.Setup(x => x.AddAsync(It.IsAny<ScraperAlert>(), It.IsAny<CancellationToken>()))
            .Callback<ScraperAlert, CancellationToken>((a, _) => capturedAlert = a)
            .ReturnsAsync((ScraperAlert a, CancellationToken _) => { a.Id = 1; return a; });

        await _sut.CreateScraperAlertAsync(request, userId);

        Assert.NotNull(capturedAlert);
        Assert.Equal(userId, capturedAlert.CreatedBy);
    }

    #endregion

    #region UpdateScraperAlertAsync Tests

    [Fact]
    public async Task UpdateScraperAlertAsync_WithValidData_ShouldUpdateAlert()
    {
        var existingAlert = CreateTestAlert(1, "Old Name", ScraperAlertType.ErrorThreshold);
        var request = new UpdateScraperAlertRequest
        {
            Name = "Updated Name",
            AlertType = "FailureRate",
            Condition = "failures > 10",
            ThresholdValue = 10,
            IsActive = false,
            NotificationEmails = "new@example.com"
        };
        var userId = "user123";

        _mockAlertsRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingAlert);

        _mockAlertsRepository.Setup(x => x.UpdateAsync(It.IsAny<ScraperAlert>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperAlert a, CancellationToken _) => a);

        var result = await _sut.UpdateScraperAlertAsync(1, request, userId);

        Assert.Equal("Updated Name", result.Name);
        Assert.Equal("FailureRate", result.AlertType);
        Assert.False(result.IsActive);
        _mockAuditTrailService.Verify(x => x.LogDataChangeAsync(
            "ScraperAlert", 1, "UpdateAlert", It.IsAny<object>(), It.IsAny<object>(), userId),
            Times.Once);
    }

    [Fact]
    public async Task UpdateScraperAlertAsync_WithNonExistentAlert_ShouldThrowArgumentException()
    {
        _mockAlertsRepository.Setup(x => x.GetByIdAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperAlert?)null);

        var request = new UpdateScraperAlertRequest
        {
            Name = "Test",
            AlertType = "ErrorThreshold"
        };

        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UpdateScraperAlertAsync(999, request, "user123"));
        Assert.Equal("Alert not found", exception.Message);
    }

    [Fact]
    public async Task UpdateScraperAlertAsync_ShouldPreserveScraperConfigurationId()
    {
        var existingAlert = CreateTestAlert(1, "Alert", ScraperAlertType.ErrorThreshold);
        existingAlert.ScraperConfigurationId = 42;

        var request = new UpdateScraperAlertRequest
        {
            Name = "Updated",
            AlertType = "FailureRate",
            ThresholdValue = 5,
            IsActive = true,
            NotificationEmails = "test@test.com"
        };

        _mockAlertsRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingAlert);

        _mockAlertsRepository.Setup(x => x.UpdateAsync(It.IsAny<ScraperAlert>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperAlert a, CancellationToken _) => a);

        var result = await _sut.UpdateScraperAlertAsync(1, request, "user");

        Assert.Equal(42, result.ScraperConfigurationId);
    }

    [Fact]
    public async Task UpdateScraperAlertAsync_WithInvalidAlertType_ShouldThrowArgumentException()
    {
        var existingAlert = CreateTestAlert(1, "Alert", ScraperAlertType.ErrorThreshold);
        var request = new UpdateScraperAlertRequest
        {
            Name = "Updated",
            AlertType = "InvalidAlertType"
        };

        _mockAlertsRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingAlert);

        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UpdateScraperAlertAsync(1, request, "user123"));
    }

    #endregion

    #region DeleteScraperAlertAsync Tests

    [Fact]
    public async Task DeleteScraperAlertAsync_WithExistingAlert_ShouldDelete()
    {
        var alert = CreateTestAlert(1, "To Delete", ScraperAlertType.ErrorThreshold);
        var userId = "user123";

        _mockAlertsRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        _mockAlertsRepository.Setup(x => x.DeleteByIdAsync(1))
            .Returns(Task.CompletedTask);

        await _sut.DeleteScraperAlertAsync(1, userId);

        _mockAlertsRepository.Verify(x => x.DeleteByIdAsync(1), Times.Once);
        _mockAuditTrailService.Verify(x => x.LogActionAsync(
            "DeleteAlert", "ScraperAlert", 1, userId, It.IsAny<object>(), It.IsAny<object>(), "Alert deleted"),
            Times.Once);
    }

    [Fact]
    public async Task DeleteScraperAlertAsync_WithNonExistentAlert_ShouldThrowArgumentException()
    {
        _mockAlertsRepository.Setup(x => x.GetByIdAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperAlert?)null);

        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.DeleteScraperAlertAsync(999, "user123"));
        Assert.Equal("Alert not found", exception.Message);
    }

    [Fact]
    public async Task DeleteScraperAlertAsync_ShouldLogDeletedAlertAsOldValue()
    {
        var alert = CreateTestAlert(1, "To Delete", ScraperAlertType.ErrorThreshold);
        var userId = "user123";

        _mockAlertsRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        _mockAlertsRepository.Setup(x => x.DeleteByIdAsync(1))
            .Returns(Task.CompletedTask);

        await _sut.DeleteScraperAlertAsync(1, userId);

        _mockAuditTrailService.Verify(x => x.LogActionAsync(
            "DeleteAlert", "ScraperAlert", 1, userId,
            It.Is<object>(o => o == alert),
            It.IsAny<object>(),
            "Alert deleted"),
            Times.Once);
    }

    #endregion

    #region TestAlertAsync Tests

    [Fact]
    public async Task TestAlertAsync_WithExistingAlert_ShouldReturnTestResult()
    {
        var alert = CreateTestAlert(1, "Test Alert", ScraperAlertType.ErrorThreshold);
        var testResult = new AlertTestResultDto
        {
            IsTriggered = true,
            Message = "Alert condition met"
        };

        _mockAlertsRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(alert, It.IsAny<int>()))
            .Returns(testResult);

        var result = await _sut.TestAlertAsync(1);

        Assert.True(result.IsTriggered);
        Assert.Equal("Alert condition met", result.Message);
    }

    [Fact]
    public async Task TestAlertAsync_WithNonExistentAlert_ShouldThrowArgumentException()
    {
        _mockAlertsRepository.Setup(x => x.GetByIdAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperAlert?)null);

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.TestAlertAsync(999));
        Assert.Equal("Alert not found", exception.Message);
    }

    [Fact]
    public async Task TestAlertAsync_WhenAlertNotTriggered_ShouldReturnFalse()
    {
        var alert = CreateTestAlert(1, "Test Alert", ScraperAlertType.ErrorThreshold);
        var testResult = new AlertTestResultDto
        {
            IsTriggered = false,
            Message = "Alert condition not met"
        };

        _mockAlertsRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(alert, It.IsAny<int>()))
            .Returns(testResult);

        var result = await _sut.TestAlertAsync(1);

        Assert.False(result.IsTriggered);
    }

    [Fact]
    public async Task TestAlertAsync_ShouldDelegateToAlertsEngine()
    {
        // Arrange - using FailureRate type so it delegates to EvaluateFailureRateCondition
        var alert = CreateTestAlert(1, "Test", ScraperAlertType.FailureRate);

        _mockAlertsRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        _mockAlertsEngine.Setup(x => x.EvaluateFailureRateCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto());

        await _sut.TestAlertAsync(1);

        // Assert - FailureRate alerts delegate to EvaluateFailureRateCondition
        _mockAlertsEngine.Verify(x => x.EvaluateFailureRateCondition(alert, It.IsAny<int>(), It.IsAny<int>()), Times.Once);
    }

    #endregion

    #region GetSystemHealthAsync Tests

    [Fact]
    public async Task GetSystemHealthAsync_WhenAllComponentsHealthy_ShouldReturnHealthyStatus()
    {
        var dbHealth = new HealthComponentDto { Name = "Database", Status = "Healthy" };
        var scraperHealth = new HealthComponentDto { Name = "Scraper", Status = "Healthy" };

        _mockHealthService.Setup(x => x.GetDatabaseHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(dbHealth);
        _mockHealthService.Setup(x => x.GetScraperHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(scraperHealth);

        var result = await _sut.GetSystemHealthAsync();

        Assert.Equal("Healthy", result.Status);
        Assert.Equal(2, result.Components.Count);
    }

    [Fact]
    public async Task GetSystemHealthAsync_WhenComponentUnhealthy_ShouldReturnUnhealthyStatus()
    {
        var dbHealth = new HealthComponentDto { Name = "Database", Status = "Unhealthy", Message = "Connection failed" };
        var scraperHealth = new HealthComponentDto { Name = "Scraper", Status = "Healthy" };

        _mockHealthService.Setup(x => x.GetDatabaseHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(dbHealth);
        _mockHealthService.Setup(x => x.GetScraperHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(scraperHealth);

        var result = await _sut.GetSystemHealthAsync();

        Assert.Equal("Unhealthy", result.Status);
    }

    [Fact]
    public async Task GetSystemHealthAsync_WhenComponentWarning_ShouldReturnWarningStatus()
    {
        var dbHealth = new HealthComponentDto { Name = "Database", Status = "Healthy" };
        var scraperHealth = new HealthComponentDto { Name = "Scraper", Status = "Warning", Message = "Slow response" };

        _mockHealthService.Setup(x => x.GetDatabaseHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(dbHealth);
        _mockHealthService.Setup(x => x.GetScraperHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(scraperHealth);

        var result = await _sut.GetSystemHealthAsync();

        Assert.Equal("Warning", result.Status);
    }

    [Fact]
    public async Task GetSystemHealthAsync_WhenHealthServiceThrows_ShouldIncludeErrorComponent()
    {
        _mockHealthService.Setup(x => x.GetDatabaseHealthAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Health check failed"));

        var result = await _sut.GetSystemHealthAsync();

        Assert.Contains(result.Components, c => c.Name == "HealthService" && c.Status == "Unhealthy");
    }

    [Fact]
    public async Task GetSystemHealthAsync_WhenUnhealthyTakesPriorityOverWarning()
    {
        var dbHealth = new HealthComponentDto { Name = "Database", Status = "Warning" };
        var scraperHealth = new HealthComponentDto { Name = "Scraper", Status = "Unhealthy" };

        _mockHealthService.Setup(x => x.GetDatabaseHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(dbHealth);
        _mockHealthService.Setup(x => x.GetScraperHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(scraperHealth);

        var result = await _sut.GetSystemHealthAsync();

        Assert.Equal("Unhealthy", result.Status);
    }

    [Fact]
    public async Task GetSystemHealthAsync_ShouldIncludeTimestamp()
    {
        var dbHealth = new HealthComponentDto { Name = "Database", Status = "Healthy" };
        var scraperHealth = new HealthComponentDto { Name = "Scraper", Status = "Healthy" };

        _mockHealthService.Setup(x => x.GetDatabaseHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(dbHealth);
        _mockHealthService.Setup(x => x.GetScraperHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(scraperHealth);

        var beforeCall = DateTime.UtcNow;

        var result = await _sut.GetSystemHealthAsync();

        var afterCall = DateTime.UtcNow;

        Assert.True(result.Timestamp >= beforeCall && result.Timestamp <= afterCall);
    }

    [Fact]
    public async Task GetSystemHealthAsync_WhenExceptionContainsMessage_ShouldIncludeInErrorComponent()
    {
        var errorMessage = "Specific health service error";
        _mockHealthService.Setup(x => x.GetDatabaseHealthAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception(errorMessage));

        var result = await _sut.GetSystemHealthAsync();

        var errorComponent = result.Components.FirstOrDefault(c => c.Name == "HealthService");
        Assert.NotNull(errorComponent);
        Assert.Equal(errorMessage, errorComponent.Message);
    }

    #endregion

    #region GetActiveAlertsAsync Tests

    [Fact]
    public async Task GetActiveAlertsAsync_WithTriggeredAlerts_ShouldReturnActiveAlerts()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Alert 1", ScraperAlertType.ErrorThreshold, isActive: true),
            CreateTestAlert(2, "Alert 2", ScraperAlertType.FailureRate, isActive: true)
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        _mockAlertsEngine.Setup(x => x.EvaluateFailureRateCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        var result = await _sut.GetActiveAlertsAsync();

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetActiveAlertsAsync_WithNoTriggeredAlerts_ShouldReturnEmptyList()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Alert 1", ScraperAlertType.ErrorThreshold, isActive: true)
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = false });

        var result = await _sut.GetActiveAlertsAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetActiveAlertsAsync_WhenEngineThrows_ShouldContinueAndReturnPartialResults()
    {
        // Arrange - both alerts are ErrorThreshold type for simpler error simulation
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Alert 1", ScraperAlertType.ErrorThreshold, isActive: true),
            CreateTestAlert(2, "Alert 2", ScraperAlertType.ErrorThreshold, isActive: true)
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        var callCount = 0;
        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(() =>
            {
                callCount++;
                if (callCount == 1) throw new Exception("Engine error");
                return new AlertTestResultDto { IsTriggered = true, Message = "Triggered" };
            });

        var result = await _sut.GetActiveAlertsAsync();

        // Assert - Both alerts are returned because errors are treated as triggered alerts
        // (see EvaluateAlertAsync which sets IsTriggered = true on exception)
        Assert.Equal(2, result.Count);
        // First alert should have error message
        Assert.Contains(result, a => a.AlertId == 1 && a.Message!.Contains("Engine error"));
        // Second alert should have normal triggered message
        Assert.Contains(result, a => a.AlertId == 2 && a.Message == "Triggered");
    }

    [Fact]
    public async Task GetActiveAlertsAsync_ShouldIgnoreInactiveAlerts()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Active Alert", ScraperAlertType.ErrorThreshold, isActive: true),
            CreateTestAlert(2, "Inactive Alert", ScraperAlertType.ErrorThreshold, isActive: false)
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        var result = await _sut.GetActiveAlertsAsync();

        Assert.Single(result);
        Assert.Equal("Active Alert", result.First().AlertName);
    }

    [Fact]
    public async Task GetActiveAlertsAsync_WhenRepositoryThrows_ShouldReturnEmptyList()
    {
        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Repository error"));

        var result = await _sut.GetActiveAlertsAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetActiveAlertsAsync_WhenRepositoryReturnsNull_ShouldReturnEmptyList()
    {
        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((List<ScraperAlert>)null!);

        var result = await _sut.GetActiveAlertsAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetActiveAlertsAsync_ShouldSetCorrectSeverityBasedOnAlertType()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Error", ScraperAlertType.ErrorThreshold, isActive: true),
            CreateTestAlert(2, "Runtime", ScraperAlertType.RuntimeExceeded, isActive: true)
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockScraperRunRepository.Setup(x => x.GetLatestRunForScraperAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperRun?)null);

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        _mockAlertsEngine.Setup(x => x.EvaluateRuntimeExceededCondition(It.IsAny<ScraperAlert>(), It.IsAny<ScraperRun?>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        var result = await _sut.GetActiveAlertsAsync();

        Assert.Equal("High", result.First(a => a.AlertName == "Error").Severity);
        Assert.Equal("Medium", result.First(a => a.AlertName == "Runtime").Severity);
    }

    [Fact]
    public async Task GetActiveAlertsAsync_WhenScraperConfigurationNull_ShouldUseUnknownScraperName()
    {
        var alert = new ScraperAlert
        {
            Id = 1,
            Name = "Test Alert",
            AlertType = ScraperAlertType.ErrorThreshold,
            IsActive = true,
            ScraperConfiguration = null!
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperAlert> { alert });

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        var result = await _sut.GetActiveAlertsAsync();

        Assert.Equal("Unknown Scraper", result.First().ScraperName);
    }

    #endregion

    #region DismissAlertAsync Tests

    [Fact]
    public async Task DismissAlertAsync_WithExistingAlert_ShouldSetLastDismissedAtAndKeepActive()
    {
        var alert = CreateTestAlert(1, "To Dismiss", ScraperAlertType.ErrorThreshold, isActive: true);
        var userId = "user123";

        _mockAlertsRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        _mockAlertsRepository.Setup(x => x.UpdateAsync(It.IsAny<ScraperAlert>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperAlert a, CancellationToken _) => a);

        await _sut.DismissAlertAsync(1, userId);

        // Assert - should set LastDismissedAt but keep IsActive = true
        _mockAlertsRepository.Verify(x => x.UpdateAsync(It.Is<ScraperAlert>(a =>
            a.IsActive == true && a.LastDismissedAt != null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DismissAlertAsync_WithNonExistentAlert_ShouldThrowArgumentException()
    {
        _mockAlertsRepository.Setup(x => x.GetByIdAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperAlert?)null);

        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.DismissAlertAsync(999, "user123"));
        Assert.Equal("Alert not found in Imperial records", exception.Message);
    }

    [Fact]
    public async Task DismissAlertAsync_ShouldLogAuditTrail()
    {
        var alert = CreateTestAlert(1, "To Dismiss", ScraperAlertType.ErrorThreshold, isActive: true);
        var userId = "admin_user";

        _mockAlertsRepository.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(alert);

        _mockAlertsRepository.Setup(x => x.UpdateAsync(It.IsAny<ScraperAlert>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperAlert a, CancellationToken _) => a);

        await _sut.DismissAlertAsync(1, userId);

        _mockAuditTrailService.Verify(x => x.LogActionAsync(
            "DismissAlert", "ScraperAlert", 1, userId,
            It.IsAny<object>(), It.IsAny<object>(),
            "Alert dismissed by Imperial command"),
            Times.Once);
    }

    #endregion

    #region GetCriticalAlertsAsync Tests

    [Fact]
    public async Task GetCriticalAlertsAsync_ShouldOnlyReturnHighSeverityAlerts()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Error Alert", ScraperAlertType.ErrorThreshold, isActive: true), // High severity
            CreateTestAlert(2, "Runtime Alert", ScraperAlertType.RuntimeExceeded, isActive: true), // Medium severity
            CreateTestAlert(3, "Failure Alert", ScraperAlertType.FailureRate, isActive: true) // High severity
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockScraperRunRepository.Setup(x => x.GetLatestRunForScraperAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperRun?)null);

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        _mockAlertsEngine.Setup(x => x.EvaluateRuntimeExceededCondition(It.IsAny<ScraperAlert>(), It.IsAny<ScraperRun?>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        _mockAlertsEngine.Setup(x => x.EvaluateFailureRateCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        var result = await _sut.GetCriticalAlertsAsync();

        Assert.Equal(2, result.Count);
        Assert.All(result, a => Assert.Equal("High", a.Severity));
    }

    [Fact]
    public async Task GetCriticalAlertsAsync_WithNoHighSeverityTriggered_ShouldReturnEmptyList()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Runtime Alert", ScraperAlertType.RuntimeExceeded, isActive: true), // Medium
            CreateTestAlert(2, "NoData Alert", ScraperAlertType.NoDataFound, isActive: true) // Medium
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockScraperRunRepository.Setup(x => x.GetLatestRunForScraperAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperRun?)null);

        _mockAlertsEngine.Setup(x => x.EvaluateRuntimeExceededCondition(It.IsAny<ScraperAlert>(), It.IsAny<ScraperRun?>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        _mockAlertsEngine.Setup(x => x.EvaluateNoDataFoundCondition(It.IsAny<ScraperAlert>(), It.IsAny<List<ScraperRun>>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        var result = await _sut.GetCriticalAlertsAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetCriticalAlertsAsync_WhenRepositoryThrows_ShouldReturnEmptyList()
    {
        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.GetCriticalAlertsAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetCriticalAlertsAsync_ShouldIgnoreInactiveAlerts()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Active Error", ScraperAlertType.ErrorThreshold, isActive: true),
            CreateTestAlert(2, "Inactive Error", ScraperAlertType.ErrorThreshold, isActive: false)
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        var result = await _sut.GetCriticalAlertsAsync();

        Assert.Single(result);
        Assert.Equal("Active Error", result.First().AlertName);
    }

    [Fact]
    public async Task GetCriticalAlertsAsync_WhenAlertNotTriggered_ShouldNotInclude()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Error Alert", ScraperAlertType.ErrorThreshold, isActive: true)
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = false });

        var result = await _sut.GetCriticalAlertsAsync();

        Assert.Empty(result);
    }

    #endregion

    #region SilenceNonCriticalAlertsAsync Tests

    [Fact]
    public async Task SilenceNonCriticalAlertsAsync_ShouldSilenceNonHighSeverityAlerts()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Error Alert", ScraperAlertType.ErrorThreshold, isActive: true),
            CreateTestAlert(2, "Runtime Alert", ScraperAlertType.RuntimeExceeded, isActive: true),
            CreateTestAlert(3, "NoData Alert", ScraperAlertType.NoDataFound, isActive: true)
        };
        var userId = "admin";

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockScraperRunRepository.Setup(x => x.GetLatestRunForScraperAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperRun?)null);

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true });

        _mockAlertsEngine.Setup(x => x.EvaluateRuntimeExceededCondition(It.IsAny<ScraperAlert>(), It.IsAny<ScraperRun?>()))
            .Returns(new AlertTestResultDto { IsTriggered = true });

        _mockAlertsEngine.Setup(x => x.EvaluateNoDataFoundCondition(It.IsAny<ScraperAlert>(), It.IsAny<List<ScraperRun>>()))
            .Returns(new AlertTestResultDto { IsTriggered = true });

        _mockAlertsRepository.Setup(x => x.UpdateAsync(It.IsAny<ScraperAlert>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperAlert a, CancellationToken _) => a);

        var result = await _sut.SilenceNonCriticalAlertsAsync(userId);

        Assert.Equal(2, result); // RuntimeExceeded and NoDataFound are non-critical
    }

    [Fact]
    public async Task SilenceNonCriticalAlertsAsync_WithNoTriggeredAlerts_ShouldReturnZero()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Runtime Alert", ScraperAlertType.RuntimeExceeded, isActive: true)
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetLatestRunForScraperAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperRun?)null);

        _mockAlertsEngine.Setup(x => x.EvaluateRuntimeExceededCondition(It.IsAny<ScraperAlert>(), It.IsAny<ScraperRun?>()))
            .Returns(new AlertTestResultDto { IsTriggered = false });

        var result = await _sut.SilenceNonCriticalAlertsAsync("admin");

        Assert.Equal(0, result);
    }

    [Fact]
    public async Task SilenceNonCriticalAlertsAsync_ShouldNotSilenceHighSeverityAlerts()
    {
        var errorAlert = CreateTestAlert(1, "Error Alert", ScraperAlertType.ErrorThreshold, isActive: true);
        var failureAlert = CreateTestAlert(2, "Failure Alert", ScraperAlertType.FailureRate, isActive: true);
        var alerts = new List<ScraperAlert> { errorAlert, failureAlert };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true });

        _mockAlertsEngine.Setup(x => x.EvaluateFailureRateCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true });

        var result = await _sut.SilenceNonCriticalAlertsAsync("admin");

        Assert.Equal(0, result);
        _mockAlertsRepository.Verify(x => x.UpdateAsync(It.IsAny<ScraperAlert>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SilenceNonCriticalAlertsAsync_WhenAlertsAreSilenced_ShouldLogAuditTrail()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Runtime Alert", ScraperAlertType.RuntimeExceeded, isActive: true)
        };
        var userId = "admin";

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetLatestRunForScraperAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperRun?)null);

        _mockAlertsEngine.Setup(x => x.EvaluateRuntimeExceededCondition(It.IsAny<ScraperAlert>(), It.IsAny<ScraperRun?>()))
            .Returns(new AlertTestResultDto { IsTriggered = true });

        _mockAlertsRepository.Setup(x => x.UpdateAsync(It.IsAny<ScraperAlert>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperAlert a, CancellationToken _) => a);

        await _sut.SilenceNonCriticalAlertsAsync(userId);

        _mockAuditTrailService.Verify(x => x.LogActionAsync(
            "SilenceNonCriticalAlerts", "ScraperAlert", 0, userId,
            It.IsAny<object>(), It.IsAny<object>(),
            It.Is<string>(s => s.Contains("1 alerts snoozed"))),
            Times.Once);
    }

    [Fact]
    public async Task SilenceNonCriticalAlertsAsync_WithNoSilencedAlerts_ShouldNotLogAuditTrail()
    {
        var alerts = new List<ScraperAlert>
        {
            CreateTestAlert(1, "Error Alert", ScraperAlertType.ErrorThreshold, isActive: true)
        };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true });

        await _sut.SilenceNonCriticalAlertsAsync("admin");

        _mockAuditTrailService.Verify(x => x.LogActionAsync(
            "SilenceNonCriticalAlerts", It.IsAny<string>(), It.IsAny<int?>(),
            It.IsAny<string>(), It.IsAny<object>(), It.IsAny<object>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task SilenceNonCriticalAlertsAsync_ShouldSetSnoozedUntilAndKeepActive()
    {
        var alert = CreateTestAlert(1, "Runtime Alert", ScraperAlertType.RuntimeExceeded, isActive: true);
        var alerts = new List<ScraperAlert> { alert };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        _mockScraperRunRepository.Setup(x => x.GetLatestRunForScraperAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperRun?)null);

        _mockAlertsEngine.Setup(x => x.EvaluateRuntimeExceededCondition(It.IsAny<ScraperAlert>(), It.IsAny<ScraperRun?>()))
            .Returns(new AlertTestResultDto { IsTriggered = true });

        ScraperAlert? updatedAlert = null;
        _mockAlertsRepository.Setup(x => x.UpdateAsync(It.IsAny<ScraperAlert>(), It.IsAny<CancellationToken>()))
            .Callback<ScraperAlert, CancellationToken>((a, _) => updatedAlert = a)
            .ReturnsAsync((ScraperAlert a, CancellationToken _) => a);

        await _sut.SilenceNonCriticalAlertsAsync("admin");

        // Assert - should set SnoozedUntil but keep IsActive = true
        Assert.NotNull(updatedAlert);
        Assert.True(updatedAlert.IsActive);
        Assert.NotNull(updatedAlert.SnoozedUntil);
        Assert.True(updatedAlert.SnoozedUntil > DateTime.UtcNow);
    }

    #endregion

    #region Alert Severity Tests

    [Theory]
    [InlineData(ScraperAlertType.ErrorThreshold, "High")]
    [InlineData(ScraperAlertType.FailureRate, "High")]
    [InlineData(ScraperAlertType.RuntimeExceeded, "Medium")]
    [InlineData(ScraperAlertType.NoDataFound, "Medium")]
    // Note: CustomCondition is excluded because it has no evaluator and returns IsTriggered=false by default
    public async Task GetActiveAlertsAsync_ShouldReturnCorrectSeverityForEachAlertType(
        ScraperAlertType alertType, string expectedSeverity)
    {
        var alert = CreateTestAlert(1, "Test Alert", alertType, isActive: true);
        var alerts = new List<ScraperAlert> { alert };

        _mockAlertsRepository.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(alerts);

        // Mock all repository methods needed for different alert types
        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockScraperRunRepository.Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockScraperRunRepository.Setup(x => x.GetLatestRunForScraperAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScraperRun?)null);

        // Mock all evaluation methods for different alert types
        _mockAlertsEngine.Setup(x => x.EvaluateErrorThresholdCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        _mockAlertsEngine.Setup(x => x.EvaluateFailureRateCondition(It.IsAny<ScraperAlert>(), It.IsAny<int>(), It.IsAny<int>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        _mockAlertsEngine.Setup(x => x.EvaluateRuntimeExceededCondition(It.IsAny<ScraperAlert>(), It.IsAny<ScraperRun?>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        _mockAlertsEngine.Setup(x => x.EvaluateNoDataFoundCondition(It.IsAny<ScraperAlert>(), It.IsAny<List<ScraperRun>>()))
            .Returns(new AlertTestResultDto { IsTriggered = true, Message = "Triggered" });

        var result = await _sut.GetActiveAlertsAsync();

        Assert.Single(result);
        Assert.Equal(expectedSeverity, result.First().Severity);
    }

    #endregion

    #region Helper Methods

    private static ScraperAlert CreateTestAlert(
        int id,
        string name,
        ScraperAlertType alertType,
        bool isActive = true)
    {
        return new ScraperAlert
        {
            Id = id,
            Name = name,
            AlertType = alertType,
            IsActive = isActive,
            ScraperConfigurationId = 1,
            Condition = "condition",
            ThresholdValue = 5,
            NotificationEmails = "test@example.com",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "system",
            ScraperConfiguration = new ScraperConfiguration
            {
                Id = 1,
                Name = "Test Scraper"
            }
        };
    }

    #endregion
}
