using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Controllers.Configuration;
using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;
using SailNexus.Models.Scheduling;
using Xunit;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.DTOs.Common;

namespace SailNexus.Tests.Unit.Controllers;

/// <summary>
/// Unit tests for SystemSettingsController
/// Uses mocked ISystemSettingsManager for testing controller behavior
/// </summary>
public class SystemSettingsControllerTests : TestBase
{
    private readonly Mock<ISystemSettingsManager> _mockConfigManager;
    private readonly Mock<ILogger<SystemSettingsController>> _mockLogger;

    public SystemSettingsControllerTests()
    {
        _mockConfigManager = new Mock<ISystemSettingsManager>();
        _mockLogger = CreateMockLogger<SystemSettingsController>();
    }

    private SystemSettingsController CreateController()
    {
        var controller = new SystemSettingsController(
            _mockConfigManager.Object,
            _mockLogger.Object);

        controller.ControllerContext = MockHelpers.CreateAdminControllerContext();
        return controller;
    }

    #region GetSystemSettings Tests

    [Fact]
    public async Task GetSystemSettings_WhenSettingsExist_ShouldReturnSettings()
    {
        // Arrange
        var existingSettings = new SystemSettings
        {
            Id = 1,
            ApplicationName = "TestApp",
            Environment = "Production",
            Timezone = "EST",
            MaxConcurrentScrapers = 10,
            DefaultTimeout = 60,
            RetryAttempts = 5,
            EnableLogging = true,
            LogLevel = "Warning",
            LoadBalancingStrategy = LoadBalancingStrategy.LeastConnections,
            MinDelayBetweenScrapersSeconds = 45,
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            UpdatedAt = DateTime.UtcNow
        };

        _mockConfigManager.Setup(m => m.GetSystemSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingSettings);

        var controller = CreateController();

        // Act
        var result = await controller.GetSystemSettings();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var env = Assert.IsType<ApiResponse<SystemSettingsDto>>(okResult.Value);
        Assert.True(env.Success);
        var returnedSettings = env.Data!;
        Assert.Equal("TestApp", returnedSettings.ApplicationName);
        Assert.Equal("Production", returnedSettings.Environment);
        Assert.Equal("EST", returnedSettings.Timezone);
        Assert.Equal(10, returnedSettings.MaxConcurrentScrapers);
        Assert.Equal(60, returnedSettings.DefaultTimeout);
        Assert.Equal(5, returnedSettings.RetryAttempts);
        Assert.True(returnedSettings.EnableLogging, "Stored settings have EnableLogging=true; controller must surface that exact value");
        Assert.Equal("Warning", returnedSettings.LogLevel);
        Assert.Equal("LeastConnections", returnedSettings.LoadBalancingStrategy);
        Assert.Equal(45, returnedSettings.MinDelayBetweenScrapersSeconds);
    }

    [Fact]
    public async Task GetSystemSettings_WhenNoSettingsExist_ShouldReturnDefaults()
    {
        // Arrange
        var defaultSettings = new SystemSettings
        {
            Id = 1,
            ApplicationName = "SailNexus",
            Environment = "Development",
            Timezone = "UTC",
            MaxConcurrentScrapers = 3,
            DefaultTimeout = 30,
            RetryAttempts = 3,
            EnableLogging = true,
            LogLevel = "Information",
            LoadBalancingStrategy = LoadBalancingStrategy.RoundRobin,
            MinDelayBetweenScrapersSeconds = 30,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _mockConfigManager.Setup(m => m.GetSystemSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(defaultSettings);

        var controller = CreateController();

        // Act
        var result = await controller.GetSystemSettings();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var env = Assert.IsType<ApiResponse<SystemSettingsDto>>(okResult.Value);
        Assert.True(env.Success);
        var returnedSettings = env.Data!;

        // Verify default values
        Assert.Equal("SailNexus", returnedSettings.ApplicationName);
        Assert.Equal("Development", returnedSettings.Environment);
        Assert.Equal("UTC", returnedSettings.Timezone);
        Assert.Equal(3, returnedSettings.MaxConcurrentScrapers);
        Assert.Equal(30, returnedSettings.DefaultTimeout);
        Assert.Equal(3, returnedSettings.RetryAttempts);
        Assert.True(returnedSettings.EnableLogging, "Default system settings should have EnableLogging=true when no row exists");
        Assert.Equal("Information", returnedSettings.LogLevel);
        Assert.Equal("RoundRobin", returnedSettings.LoadBalancingStrategy);
        Assert.Equal(30, returnedSettings.MinDelayBetweenScrapersSeconds);
    }

    #endregion

    #region UpdateSystemSettings Tests

    [Fact]
    public async Task UpdateSystemSettings_WithValidRequest_ShouldReturnUpdatedSettings()
    {
        // Arrange
        var request = new UpdateSystemSettingsRequest
        {
            ApplicationName = "UpdatedName",
            Environment = "Production",
            Timezone = "PST",
            MaxConcurrentScrapers = 15,
            DefaultTimeout = 120,
            RetryAttempts = 7,
            EnableLogging = false,
            LogLevel = "Error",
            LoadBalancingStrategy = "WeightedRoundRobin",
            MinDelayBetweenScrapersSeconds = 90
        };

        var updatedSettings = new SystemSettings
        {
            Id = 1,
            ApplicationName = "UpdatedName",
            Environment = "Production",
            Timezone = "PST",
            MaxConcurrentScrapers = 15,
            DefaultTimeout = 120,
            RetryAttempts = 7,
            EnableLogging = false,
            LogLevel = "Error",
            LoadBalancingStrategy = LoadBalancingStrategy.WeightedRoundRobin,
            MinDelayBetweenScrapersSeconds = 90,
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            UpdatedAt = DateTime.UtcNow
        };

        _mockConfigManager.Setup(m => m.UpdateSystemSettingsAsync(
                It.IsAny<UpdateSystemSettingsRequest>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(updatedSettings);

        var controller = CreateController();

        // Act
        var result = await controller.UpdateSystemSettings(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var env = Assert.IsType<ApiResponse<SystemSettingsDto>>(okResult.Value);
        Assert.True(env.Success);
        var returnedSettings = env.Data!;
        Assert.Equal("UpdatedName", returnedSettings.ApplicationName);
        Assert.Equal("Production", returnedSettings.Environment);
        Assert.Equal("PST", returnedSettings.Timezone);
        Assert.Equal(15, returnedSettings.MaxConcurrentScrapers);
        Assert.Equal(120, returnedSettings.DefaultTimeout);
        Assert.Equal(7, returnedSettings.RetryAttempts);
        Assert.False(returnedSettings.EnableLogging);
        Assert.Equal("Error", returnedSettings.LogLevel);
        Assert.Equal("WeightedRoundRobin", returnedSettings.LoadBalancingStrategy);
        Assert.Equal(90, returnedSettings.MinDelayBetweenScrapersSeconds);
    }

    [Theory]
    [InlineData("RoundRobin", LoadBalancingStrategy.RoundRobin)]
    [InlineData("WeightedRoundRobin", LoadBalancingStrategy.WeightedRoundRobin)]
    [InlineData("LeastConnections", LoadBalancingStrategy.LeastConnections)]
    [InlineData("ResourceBased", LoadBalancingStrategy.ResourceBased)]
    [InlineData("Performance", LoadBalancingStrategy.Performance)]
    public async Task UpdateSystemSettings_WithValidLoadBalancingStrategy_ShouldUpdateStrategy(
        string strategyName, LoadBalancingStrategy expectedStrategy)
    {
        // Arrange
        var request = new UpdateSystemSettingsRequest
        {
            ApplicationName = "Test",
            Environment = "Dev",
            Timezone = "UTC",
            MaxConcurrentScrapers = 3,
            DefaultTimeout = 30,
            RetryAttempts = 3,
            EnableLogging = true,
            LogLevel = "Information",
            LoadBalancingStrategy = strategyName,
            MinDelayBetweenScrapersSeconds = 30
        };

        var updatedSettings = new SystemSettings
        {
            Id = 1,
            ApplicationName = "Test",
            Environment = "Dev",
            Timezone = "UTC",
            MaxConcurrentScrapers = 3,
            DefaultTimeout = 30,
            RetryAttempts = 3,
            EnableLogging = true,
            LogLevel = "Information",
            LoadBalancingStrategy = expectedStrategy,
            MinDelayBetweenScrapersSeconds = 30,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _mockConfigManager.Setup(m => m.UpdateSystemSettingsAsync(
                It.IsAny<UpdateSystemSettingsRequest>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(updatedSettings);

        var controller = CreateController();

        // Act
        var result = await controller.UpdateSystemSettings(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var env = Assert.IsType<ApiResponse<SystemSettingsDto>>(okResult.Value);
        Assert.True(env.Success);
        var returnedSettings = env.Data!;
        Assert.Equal(expectedStrategy.ToString(), returnedSettings.LoadBalancingStrategy);
    }

    #endregion

    #region ResetToDefaults Tests

    [Fact]
    public async Task ResetToDefaults_WithExistingSettings_ShouldReturnDefaultSettings()
    {
        // Arrange
        var defaultSettings = new SystemSettings
        {
            Id = 1,
            ApplicationName = "SailNexus",
            Environment = "Development",
            Timezone = "UTC",
            MaxConcurrentScrapers = 3,
            DefaultTimeout = 30,
            RetryAttempts = 3,
            EnableLogging = true,
            LogLevel = "Information",
            LoadBalancingStrategy = LoadBalancingStrategy.RoundRobin,
            MinDelayBetweenScrapersSeconds = 30,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _mockConfigManager.Setup(m => m.ResetSystemSettingsToDefaultsAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(defaultSettings);

        var controller = CreateController();

        // Act
        var result = await controller.ResetToDefaults();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var env = Assert.IsType<ApiResponse<SystemSettingsDto>>(okResult.Value);
        Assert.True(env.Success);
        var returnedSettings = env.Data!;

        // Verify default values
        Assert.Equal("SailNexus", returnedSettings.ApplicationName);
        Assert.Equal("Development", returnedSettings.Environment);
        Assert.Equal("UTC", returnedSettings.Timezone);
        Assert.Equal(3, returnedSettings.MaxConcurrentScrapers);
        Assert.Equal(30, returnedSettings.DefaultTimeout);
        Assert.Equal(3, returnedSettings.RetryAttempts);
        Assert.True(returnedSettings.EnableLogging, "Default system settings should have EnableLogging=true when no row exists");
        Assert.Equal("Information", returnedSettings.LogLevel);
        Assert.Equal("RoundRobin", returnedSettings.LoadBalancingStrategy);
        Assert.Equal(30, returnedSettings.MinDelayBetweenScrapersSeconds);
    }

    [Fact]
    public async Task ResetToDefaults_ShouldCallManagerMethod()
    {
        var defaultSettings = new SystemSettings
        {
            Id = 1,
            ApplicationName = "SailNexus",
            Environment = "Development",
            Timezone = "UTC",
            LoadBalancingStrategy = LoadBalancingStrategy.RoundRobin,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _mockConfigManager.Setup(m => m.ResetSystemSettingsToDefaultsAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(defaultSettings);

        var controller = CreateController();

        await controller.ResetToDefaults();

        _mockConfigManager.Verify(m => m.ResetSystemSettingsToDefaultsAsync(
            It.IsAny<string?>(),
            It.IsAny<string?>(),
            It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Logging Verification Tests

    [Fact]
    public async Task ResetToDefaults_ShouldLogInformation()
    {
        var defaultSettings = new SystemSettings
        {
            Id = 1,
            ApplicationName = "SailNexus",
            Environment = "Development",
            Timezone = "UTC",
            LoadBalancingStrategy = LoadBalancingStrategy.RoundRobin,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _mockConfigManager.Setup(m => m.ResetSystemSettingsToDefaultsAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(defaultSettings);

        var controller = CreateController();

        await controller.ResetToDefaults();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "System settings reset to defaults");
    }

    #endregion

    #region Error Handling Tests

    [Fact]
    public async Task GetSystemSettings_WhenExceptionOccurs_ShouldReturn500()
    {
        _mockConfigManager.Setup(m => m.GetSystemSettingsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var controller = CreateController();

        var result = await controller.GetSystemSettings();

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, objectResult.StatusCode);
    }

    [Fact]
    public async Task UpdateSystemSettings_WhenExceptionOccurs_ShouldReturn500()
    {
        var request = new UpdateSystemSettingsRequest
        {
            ApplicationName = "Test",
            Environment = "Dev",
            Timezone = "UTC",
            MaxConcurrentScrapers = 3,
            DefaultTimeout = 30,
            RetryAttempts = 3,
            EnableLogging = true,
            LogLevel = "Information",
            LoadBalancingStrategy = "RoundRobin",
            MinDelayBetweenScrapersSeconds = 30
        };

        _mockConfigManager.Setup(m => m.UpdateSystemSettingsAsync(
                It.IsAny<UpdateSystemSettingsRequest>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var controller = CreateController();

        var result = await controller.UpdateSystemSettings(request);

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, objectResult.StatusCode);
    }

    [Fact]
    public async Task ResetToDefaults_WhenExceptionOccurs_ShouldReturn500()
    {
        _mockConfigManager.Setup(m => m.ResetSystemSettingsToDefaultsAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var controller = CreateController();

        var result = await controller.ResetToDefaults();

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, objectResult.StatusCode);
    }

    #endregion
}
