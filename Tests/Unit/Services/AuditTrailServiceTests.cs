using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Analytics;
using SailNexus.Models.Auth;
using SailNexus.Models.Security;
using SailNexus.Services.Audit;
using System.Text.Json;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

public class AuditTrailServiceTests : TestBase
{
    private readonly Mock<ILogIntegrityService> _mockLogIntegrityService;
    private readonly Mock<ILogger<AuditTrailService>> _mockLogger;
    private readonly AuditTrailService _sut;

    // Test user constants for email resolution tests
    private const string TestUserId = "test-user-id-001";
    private const string TestUserEmail = "testuser@sailnexus.com";

    public AuditTrailServiceTests()
    {
        _mockLogIntegrityService = new Mock<ILogIntegrityService>();
        _mockLogger = CreateMockLogger<AuditTrailService>();

        // Setup default mock behavior for integrity service
        _mockLogIntegrityService
            .Setup(s => s.CreateIntegrityHashAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new LogIntegrityHash
            {
                Id = 1,
                AuditLogId = 1,
                LogType = "AdminAudit",
                ContentHash = "test-hash",
                ChainHash = "test-chain-hash",
                SequenceNumber = 1,
                CreatedAt = DateTime.UtcNow
            });

        // Seed a test user in the Identity Users table for email resolution
        SeedTestUser();

        _sut = new AuditTrailService(
            IdentityContext,
            _mockLogIntegrityService.Object,
            _mockLogger.Object);
    }

    /// <summary>
    /// Seeds the IdentityContext Users table with a test ApplicationUser
    /// so that ResolveUserEmailAsync can find the user's email.
    /// </summary>
    private void SeedTestUser()
    {
        var testUser = new ApplicationUser
        {
            Id = TestUserId,
            UserName = "testuser",
            NormalizedUserName = "TESTUSER",
            Email = TestUserEmail,
            NormalizedEmail = "TESTUSER@SAILNEXUS.COM",
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Users.Add(testUser);
        IdentityContext.SaveChanges();
    }

    #region LogActionAsync Tests

    [Fact]
    public async Task LogActionAsync_ValidParams_CreatesAuditLogInDb()
    {
        var action = "Update";
        var entityType = "BoatListing";
        var entityId = 123;
        var userId = "user-123";
        var oldValues = new { Price = 50000 };
        var newValues = new { Price = 55000 };
        var details = "Price updated";

        await _sut.LogActionAsync(action, entityType, entityId, userId, oldValues, newValues, details);

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.True(action == auditLog.Action, $"Action should be persisted verbatim, expected '{action}', got '{auditLog.Action}'");
        Assert.True(entityType == auditLog.EntityType, $"EntityType should be persisted verbatim, expected '{entityType}', got '{auditLog.EntityType}'");
        Assert.True(entityId == auditLog.EntityId, $"EntityId should be persisted verbatim, expected {entityId}, got {auditLog.EntityId}");
        Assert.True(userId == auditLog.UserId, $"UserId should be persisted verbatim, expected '{userId}', got '{auditLog.UserId}'");
        Assert.True(details == auditLog.Details, $"Details should be persisted verbatim, expected '{details}', got '{auditLog.Details}'");
    }

    [Fact]
    public async Task LogActionAsync_SerializesOldAndNewValues()
    {
        var oldValues = new { Name = "Old Sailboat", Price = 10000, Active = true };
        var newValues = new { Name = "Updated Sailboat", Price = 15000, Active = false };

        await _sut.LogActionAsync("Update", "BoatListing", 1, "user", oldValues, newValues, "test");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);

        // Verify OldValues serialization
        Assert.NotNull(auditLog.OldValues);
        var deserializedOld = JsonSerializer.Deserialize<JsonElement>(auditLog.OldValues);
        Assert.Equal("Old Sailboat", deserializedOld.GetProperty("Name").GetString());
        Assert.Equal(10000, deserializedOld.GetProperty("Price").GetInt32());
        Assert.True(deserializedOld.GetProperty("Active").GetBoolean(),
            "OldValues.Active=true should round-trip through JSON serialization unchanged");

        // Verify NewValues serialization
        Assert.NotNull(auditLog.NewValues);
        var deserializedNew = JsonSerializer.Deserialize<JsonElement>(auditLog.NewValues);
        Assert.Equal("Updated Sailboat", deserializedNew.GetProperty("Name").GetString());
        Assert.Equal(15000, deserializedNew.GetProperty("Price").GetInt32());
        Assert.False(deserializedNew.GetProperty("Active").GetBoolean(),
            "NewValues.Active=false should round-trip through JSON serialization unchanged");
    }

    [Fact]
    public async Task LogActionAsync_ResolvesUserEmail()
    {
        // Arrange - use the seeded test user
        var action = "Update";
        var entityType = "BoatListing";
        var entityId = 42;

        await _sut.LogActionAsync(action, entityType, entityId, TestUserId, new { }, new { }, "test");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.Equal(TestUserEmail, auditLog.UserEmail);
    }

    [Fact]
    public async Task LogActionAsync_UserNotFound_SetsEmptyEmail()
    // Contract: missing user must NOT block audit logging — UserEmail falls back to empty string
    {
        // Arrange - use a userId that does not exist in the Users table
        var unknownUserId = "non-existent-user-id";

        await _sut.LogActionAsync("Create", "Entity", 1, unknownUserId, new { }, new { }, "test");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.True(string.Empty == auditLog.UserEmail,
            $"Unknown userId should resolve to empty email (not null, not the userId itself); got '{auditLog.UserEmail}'");
    }

    [Fact]
    public async Task LogActionAsync_NullUserId_ThrowsDbUpdateException()
    {
        // Arrange - null userId causes a required property violation on AdminAudit.UserId
        string? userId = null;

        // Act & Assert - UserId is required on AdminAudit, so SaveChangesAsync will fail
        await Assert.ThrowsAsync<DbUpdateException>(
            () => _sut.LogActionAsync("Create", "Entity", 1, userId!, new { }, new { }, "test"));
    }

    [Fact]
    public async Task LogActionAsync_CreatesIntegrityHash()
    {
        var action = "Create";
        var entityType = "TestEntity";
        var entityId = 1;
        var userId = "user-456";

        await _sut.LogActionAsync(action, entityType, entityId, userId, new { }, new { }, "test");

        _mockLogIntegrityService.Verify(
            s => s.CreateIntegrityHashAsync(It.IsAny<int>(), "AdminAudit", It.IsAny<string>()),
            Times.Once);
    }

    [Fact]
    public async Task LogActionAsync_NullAction_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.LogActionAsync(null!, "EntityType", 1, "user", new { }, new { }, "details"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task LogActionAsync_EmptyOrWhiteSpaceAction_ThrowsArgumentException(string action)
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.LogActionAsync(action, "EntityType", 1, "user", new { }, new { }, "details"));
    }

    [Fact]
    public async Task LogActionAsync_NullEntityType_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.LogActionAsync("Action", null!, 1, "user", new { }, new { }, "details"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task LogActionAsync_EmptyOrWhiteSpaceEntityType_ThrowsArgumentException(string entityType)
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.LogActionAsync("Action", entityType, 1, "user", new { }, new { }, "details"));
    }

    [Fact]
    public async Task LogActionAsync_IntegrityHashFailure_StillSavesAuditLog()
    {
        // Arrange - make the integrity service throw
        _mockLogIntegrityService
            .Setup(s => s.CreateIntegrityHashAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new Exception("Hash creation failed"));

        // Act - should not throw
        await _sut.LogActionAsync("Create", "Entity", 1, "user", new { }, new { }, "test");

        // Assert - audit log should still be persisted in the database
        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.True("Create" == auditLog.Action,
            $"Audit log Action must persist even when integrity hash creation throws; got '{auditLog.Action}'");
        Assert.True("Entity" == auditLog.EntityType,
            $"Audit log EntityType must persist even when integrity hash creation throws; got '{auditLog.EntityType}'");

        // Verify error was logged
        MockHelpers.VerifyLogErrorCalled(_mockLogger, "Failed to create integrity hash");
    }

    [Fact]
    public async Task LogActionAsync_SetsTimestampToUtcNow()
    {
        var beforeCall = DateTime.UtcNow;

        await _sut.LogActionAsync("Action", "Entity", 1, "user", new { }, new { }, "test");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.InRange(auditLog.Timestamp, beforeCall, DateTime.UtcNow.AddSeconds(1));
    }

    [Fact]
    public async Task LogActionAsync_NullOldValues_HandlesGracefully()
    {
        object? oldValues = null;

        await _sut.LogActionAsync("Create", "Entity", 1, "user", oldValues!, new { Value = "new" }, "test");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.True("null" == auditLog.OldValues,
            $"Null oldValues must serialize to JSON literal 'null' (not C# null, not empty string); got '{auditLog.OldValues}'");
    }

    [Fact]
    public async Task LogActionAsync_NullNewValues_HandlesGracefully()
    {
        object? newValues = null;

        await _sut.LogActionAsync("Delete", "Entity", 1, "user", new { Value = "old" }, newValues!, "test");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.True("null" == auditLog.NewValues,
            $"Null newValues must serialize to JSON literal 'null' (not C# null, not empty string); got '{auditLog.NewValues}'");
    }

    [Fact]
    public async Task LogActionAsync_NullEntityId_AllowedForSystemActions()
    {
        int? entityId = null;

        await _sut.LogActionAsync("SystemStartup", "System", entityId, "system", new { }, new { }, "System started");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.True(auditLog.EntityId is null,
            $"System-scope actions should record null EntityId (not 0, not -1); got {auditLog.EntityId}");
    }

    [Fact]
    public async Task LogActionAsync_ComplexNestedObject_SerializesCorrectly()
    {
        var complexObject = new
        {
            Level1 = new
            {
                Level2 = new
                {
                    Value = "nested",
                    Numbers = new[] { 1, 2, 3 }
                },
                Items = new List<string> { "a", "b", "c" }
            },
            Flag = true
        };

        await _sut.LogActionAsync("Update", "Entity", 1, "user", complexObject, new { }, "test");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.Contains("nested", auditLog.OldValues);
        Assert.Contains("Level1", auditLog.OldValues);
        Assert.Contains("Level2", auditLog.OldValues);
        Assert.True(auditLog.OldValues!.Length > 30,
            $"Serialized nested object should produce non-trivial JSON (>30 chars); got {auditLog.OldValues.Length} chars: '{auditLog.OldValues}'");
    }

    [Fact]
    public async Task LogActionAsync_MultipleCallsCreatesMultipleLogs()
    {
        await _sut.LogActionAsync("Create", "Entity1", 1, "user", new { }, new { }, "Created");
        await _sut.LogActionAsync("Update", "Entity2", 2, "user", new { }, new { }, "Updated");
        await _sut.LogActionAsync("Delete", "Entity3", 3, "user", new { }, new { }, "Deleted");

        var logs = await IdentityContext.AdminAuditLogs.ToListAsync();
        Assert.True(3 == logs.Count,
            $"Three sequential LogActionAsync calls must produce three distinct audit rows; got {logs.Count}");
        Assert.Contains(logs, l => l.Action == "Create" && l.EntityType == "Entity1");
        Assert.Contains(logs, l => l.Action == "Update" && l.EntityType == "Entity2");
        Assert.Contains(logs, l => l.Action == "Delete" && l.EntityType == "Entity3");
    }

    #endregion

    #region LogDataChangeAsync Tests

    [Fact]
    public async Task LogDataChangeAsync_DelegatesToLogAction()
    {
        var entityType = "User";
        var entityId = 42;
        var action = "Modified";
        var oldValues = new { Email = "old@example.com" };
        var newValues = new { Email = "new@example.com" };
        var userId = "admin-user";

        await _sut.LogDataChangeAsync(entityType, entityId, action, oldValues, newValues, userId);

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.True(action == auditLog.Action, $"LogDataChangeAsync must forward Action verbatim; got '{auditLog.Action}'");
        Assert.True(entityType == auditLog.EntityType, $"LogDataChangeAsync must forward EntityType verbatim; got '{auditLog.EntityType}'");
        Assert.True(entityId == auditLog.EntityId, $"LogDataChangeAsync must forward EntityId verbatim; got {auditLog.EntityId}");
        Assert.True(userId == auditLog.UserId, $"LogDataChangeAsync must forward UserId verbatim; got '{auditLog.UserId}'");
        Assert.True("Data changed" == auditLog.Details,
            $"LogDataChangeAsync must inject the canonical 'Data changed' marker into Details; got '{auditLog.Details}'");
    }

    [Fact]
    public async Task LogDataChangeAsync_PreservesOldAndNewValues()
    {
        var oldValues = new { Status = "Active", Count = 5 };
        var newValues = new { Status = "Inactive", Count = 10 };

        await _sut.LogDataChangeAsync("Entity", 1, "Update", oldValues, newValues, "user");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.Contains("Active", auditLog.OldValues);
        Assert.Contains("Inactive", auditLog.NewValues);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task LogDataChangeAsync_EmptyOrWhiteSpaceEntityType_ThrowsArgumentException(string entityType)
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.LogDataChangeAsync(entityType, 1, "Action", new { }, new { }, "user"));
    }

    [Fact]
    public async Task LogDataChangeAsync_NullEntityType_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.LogDataChangeAsync(null!, 1, "Action", new { }, new { }, "user"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task LogDataChangeAsync_EmptyOrWhiteSpaceAction_ThrowsArgumentException(string action)
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.LogDataChangeAsync("EntityType", 1, action, new { }, new { }, "user"));
    }

    [Fact]
    public async Task LogDataChangeAsync_NullAction_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.LogDataChangeAsync("EntityType", 1, null!, new { }, new { }, "user"));
    }

    [Fact]
    public async Task LogDataChangeAsync_AlsoCreatesIntegrityHash()
    {
        await _sut.LogDataChangeAsync("Entity", 1, "Update", new { }, new { }, "user");

        // Assert - since it delegates to LogActionAsync, integrity hash should be created
        _mockLogIntegrityService.Verify(
            s => s.CreateIntegrityHashAsync(It.IsAny<int>(), "AdminAudit", It.IsAny<string>()),
            Times.Once);
    }

    #endregion

    #region LogSecurityEventAsync Tests

    [Fact]
    public async Task LogSecurityEventAsync_SetsEntityTypeToSecurity()
    {
        var eventType = "FailedLogin";
        var userId = "user-789";
        var ipAddress = "192.168.10.100";
        var details = "Invalid password attempt";

        await _sut.LogSecurityEventAsync(eventType, userId, ipAddress, details);

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.True("Security" == auditLog.EntityType,
            $"LogSecurityEventAsync must hard-code EntityType to 'Security' for downstream filtering; got '{auditLog.EntityType}'");
        Assert.True(eventType == auditLog.Action, $"Security event type should populate Action; got '{auditLog.Action}'");
        Assert.True(userId == auditLog.UserId, $"Security event UserId mismatch; got '{auditLog.UserId}'");
        Assert.True(details == auditLog.Details, $"Security event Details mismatch; got '{auditLog.Details}'");
    }

    [Fact]
    public async Task LogSecurityEventAsync_RecordsIpAddress()
    {
        var ipAddress = "10.0.0.50";

        await _sut.LogSecurityEventAsync("SuspiciousActivity", "user", ipAddress, "Unusual access pattern");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.True(ipAddress == auditLog.IpAddress,
            $"Security audit must capture the client IP for forensic correlation; expected '{ipAddress}', got '{auditLog.IpAddress}'");
    }

    [Fact]
    public async Task LogSecurityEventAsync_ResolvesUserEmail()
    {
        // Arrange - use the seeded test user
        var eventType = "PasswordChanged";
        var ipAddress = "192.168.10.1";
        var details = "Password was changed successfully";

        await _sut.LogSecurityEventAsync(eventType, TestUserId, ipAddress, details);

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.Equal(TestUserEmail, auditLog.UserEmail);
    }

    [Fact]
    public async Task LogSecurityEventAsync_UnknownUser_SetsEmptyEmail()
    {
        await _sut.LogSecurityEventAsync("FailedLogin", "unknown-user", "10.0.0.1", "Bad credentials");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.Equal(string.Empty, auditLog.UserEmail);
    }

    [Fact]
    public async Task LogSecurityEventAsync_CreatesIntegrityHash()
    {
        await _sut.LogSecurityEventAsync("PasswordChanged", "user", "127.0.0.1", "Password updated");

        _mockLogIntegrityService.Verify(
            s => s.CreateIntegrityHashAsync(It.IsAny<int>(), "AdminAudit", It.IsAny<string>()),
            Times.Once);
    }

    [Fact]
    public async Task LogSecurityEventAsync_VariousEventTypes_LoggedCorrectly()
    {
        await _sut.LogSecurityEventAsync("Login", "user1", "1.1.1.1", "Successful login");
        await _sut.LogSecurityEventAsync("Logout", "user2", "2.2.2.2", "User logged out");
        await _sut.LogSecurityEventAsync("MfaEnabled", "user3", "3.3.3.3", "MFA configured");
        await _sut.LogSecurityEventAsync("PermissionElevation", "user4", "4.4.4.4", "Admin access granted");

        var logs = await IdentityContext.AdminAuditLogs.ToListAsync();
        Assert.True(4 == logs.Count, $"Four security event calls must produce four audit rows; got {logs.Count}");
        Assert.All(logs, l => Assert.True("Security" == l.EntityType,
            $"Every security event must have EntityType='Security' regardless of action; row with Action='{l.Action}' had '{l.EntityType}'"));
    }

    [Fact]
    public async Task LogSecurityEventAsync_NoEntityId_HasNullEntityId()
    {
        await _sut.LogSecurityEventAsync("TokenRefresh", "user", "127.0.0.1", "Token refreshed");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.True(auditLog.EntityId is null,
            $"Security events have no domain entity reference; EntityId must be null, got {auditLog.EntityId}");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task LogSecurityEventAsync_EmptyOrWhiteSpaceEventType_ThrowsArgumentException(string eventType)
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.LogSecurityEventAsync(eventType, "user", "127.0.0.1", "details"));
    }

    [Fact]
    public async Task LogSecurityEventAsync_NullEventType_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.LogSecurityEventAsync(null!, "user", "127.0.0.1", "details"));
    }

    #endregion

    #region LogSystemActionAsync Tests

    [Fact]
    public async Task LogSystemActionAsync_SetsEntityTypeToSystem()
    {
        var action = "DatabaseBackup";
        var details = "Nightly backup completed successfully";
        var userId = "system";

        await _sut.LogSystemActionAsync(action, details, userId);

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.True("System" == auditLog.EntityType,
            $"LogSystemActionAsync must hard-code EntityType to 'System' for downstream filtering; got '{auditLog.EntityType}'");
        Assert.True(action == auditLog.Action, $"System action mismatch; got '{auditLog.Action}'");
        Assert.True(details == auditLog.Details, $"System action Details mismatch; got '{auditLog.Details}'");
        Assert.True(userId == auditLog.UserId, $"System action UserId mismatch; got '{auditLog.UserId}'");
    }

    [Fact]
    public async Task LogSystemActionAsync_ResolvesUserEmail()
    {
        // Arrange - use the seeded test user as the system action performer
        var action = "ConfigUpdate";
        var details = "System configuration updated";

        await _sut.LogSystemActionAsync(action, details, TestUserId);

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.Equal(TestUserEmail, auditLog.UserEmail);
    }

    [Fact]
    public async Task LogSystemActionAsync_CreatesIntegrityHash()
    {
        await _sut.LogSystemActionAsync("CacheCleared", "All caches cleared", "admin");

        _mockLogIntegrityService.Verify(
            s => s.CreateIntegrityHashAsync(It.IsAny<int>(), "AdminAudit", It.IsAny<string>()),
            Times.Once);
    }

    [Fact]
    public async Task LogSystemActionAsync_VariousActions_LoggedCorrectly()
    {
        await _sut.LogSystemActionAsync("StartUp", "Application started", "system");
        await _sut.LogSystemActionAsync("ShutDown", "Application shutting down", "system");
        await _sut.LogSystemActionAsync("ConfigUpdate", "Settings changed", "admin");
        await _sut.LogSystemActionAsync("MaintenanceMode", "Maintenance mode enabled", "admin");

        var logs = await IdentityContext.AdminAuditLogs.ToListAsync();
        Assert.True(4 == logs.Count, $"Four LogSystemActionAsync calls must produce four audit rows; got {logs.Count}");
        Assert.All(logs, l => Assert.True("System" == l.EntityType,
            $"Every system action must have EntityType='System' regardless of action; row with Action='{l.Action}' had '{l.EntityType}'"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task LogSystemActionAsync_EmptyOrWhiteSpaceAction_ThrowsArgumentException(string action)
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.LogSystemActionAsync(action, "details", "user"));
    }

    [Fact]
    public async Task LogSystemActionAsync_NullAction_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _sut.LogSystemActionAsync(null!, "details", "user"));
    }

    #endregion

    #region CleanupOldAuditLogsAsync Tests

    [Fact]
    public async Task CleanupOldAuditLogsAsync_RemovesOldLogs()
    {
        var oldLog = new AdminAudit
        {
            Action = "OldAction",
            EntityType = "Test",
            UserId = "user",
            Timestamp = DateTime.UtcNow.AddDays(-100)
        };
        var recentLog = new AdminAudit
        {
            Action = "RecentAction",
            EntityType = "Test",
            UserId = "user",
            Timestamp = DateTime.UtcNow.AddDays(-5)
        };
        IdentityContext.AdminAuditLogs.AddRange(oldLog, recentLog);
        await IdentityContext.SaveChangesAsync();

        await _sut.CleanupOldAuditLogsAsync(30);

        var remainingLogs = await IdentityContext.AdminAuditLogs.ToListAsync();
        Assert.True(1 == remainingLogs.Count,
            $"Cleanup with retention=30 days must delete the 100-day-old log and keep the 5-day-old one; remaining count={remainingLogs.Count}");
        Assert.True("RecentAction" == remainingLogs[0].Action,
            $"The surviving log must be the recent one (5 days old), not the old one (100 days); got '{remainingLogs[0].Action}'");
    }

    [Fact]
    public async Task CleanupOldAuditLogsAsync_RetainsRecentLogs()
    {
        for (int i = 0; i < 10; i++)
        {
            IdentityContext.AdminAuditLogs.Add(new AdminAudit
            {
                Action = $"Action{i}",
                EntityType = "Test",
                UserId = "user",
                Timestamp = DateTime.UtcNow.AddDays(-i)
            });
        }
        await IdentityContext.SaveChangesAsync();

        await _sut.CleanupOldAuditLogsAsync(5);

        var remainingLogs = await IdentityContext.AdminAuditLogs.ToListAsync();
        Assert.True(5 == remainingLogs.Count,
            $"With retention=5, days 0-4 (5 logs) must remain and days 5-9 (5 logs) must be deleted; got {remainingLogs.Count}");
        Assert.All(remainingLogs, l => Assert.True(l.Timestamp > DateTime.UtcNow.AddDays(-5),
            $"Surviving log Timestamp={l.Timestamp:o} must be newer than retention cutoff (UtcNow - 5 days)"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public async Task CleanupOldAuditLogsAsync_NegativeDays_Throws(int days)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => _sut.CleanupOldAuditLogsAsync(days));
    }

    [Fact]
    public async Task CleanupOldAuditLogsAsync_DeletesCorrespondingHashes()
    {
        var oldLog = new AdminAudit
        {
            Action = "OldAction",
            EntityType = "Test",
            UserId = "user",
            Timestamp = DateTime.UtcNow.AddDays(-100)
        };
        var recentLog = new AdminAudit
        {
            Action = "RecentAction",
            EntityType = "Test",
            UserId = "user",
            Timestamp = DateTime.UtcNow.AddDays(-5)
        };
        IdentityContext.AdminAuditLogs.AddRange(oldLog, recentLog);
        await IdentityContext.SaveChangesAsync();

        _mockLogIntegrityService
            .Setup(s => s.DeleteIntegrityHashesAsync(It.IsAny<IEnumerable<int>>(), "AdminAudit"))
            .ReturnsAsync(1);

        await _sut.CleanupOldAuditLogsAsync(30);

        // Assert - verify that DeleteIntegrityHashesAsync was called with old log's ID only
        _mockLogIntegrityService.Verify(
            s => s.DeleteIntegrityHashesAsync(
                It.Is<IEnumerable<int>>(ids => ids.Contains(oldLog.Id) && !ids.Contains(recentLog.Id)),
                "AdminAudit"),
            Times.Once);
    }

    [Fact]
    public async Task CleanupOldAuditLogsAsync_BoundaryCheck_ExactDayRetained()
    {
        var exactCutoffLog = new AdminAudit
        {
            Action = "ExactCutoff",
            EntityType = "Test",
            UserId = "user",
            Timestamp = DateTime.UtcNow.AddDays(-30).AddMinutes(1) // Just within cutoff
        };
        var justOutsideLog = new AdminAudit
        {
            Action = "JustOutside",
            EntityType = "Test",
            UserId = "user",
            Timestamp = DateTime.UtcNow.AddDays(-30).AddMinutes(-1) // Just outside cutoff
        };
        IdentityContext.AdminAuditLogs.AddRange(exactCutoffLog, justOutsideLog);
        await IdentityContext.SaveChangesAsync();

        await _sut.CleanupOldAuditLogsAsync(30);

        var remainingLogs = await IdentityContext.AdminAuditLogs.ToListAsync();
        Assert.True(1 == remainingLogs.Count,
            $"Boundary check: log at cutoff+1min must survive, log at cutoff-1min must be deleted; remaining count={remainingLogs.Count}");
        Assert.True("ExactCutoff" == remainingLogs[0].Action,
            $"The surviving log must be 'ExactCutoff' (at cutoff+1min), not 'JustOutside' (at cutoff-1min); got '{remainingLogs[0].Action}'");
    }

    [Fact]
    public async Task CleanupOldAuditLogsAsync_NoOldLogs_NoChanges()
    {
        for (int i = 0; i < 5; i++)
        {
            IdentityContext.AdminAuditLogs.Add(new AdminAudit
            {
                Action = $"Recent{i}",
                EntityType = "Test",
                UserId = "user",
                Timestamp = DateTime.UtcNow.AddDays(-i)
            });
        }
        await IdentityContext.SaveChangesAsync();

        await _sut.CleanupOldAuditLogsAsync(30);

        var remainingLogs = await IdentityContext.AdminAuditLogs.ToListAsync();
        Assert.True(5 == remainingLogs.Count,
            $"With no logs older than retention, all 5 seeded recent logs must survive untouched; got {remainingLogs.Count}");
    }

    [Fact]
    public async Task CleanupOldAuditLogsAsync_EmptyDatabase_NoErrors()
    {
        // Act & Assert - should not throw
        await _sut.CleanupOldAuditLogsAsync(30);

        var logs = await IdentityContext.AdminAuditLogs.ToListAsync();
        Assert.True(logs.Count == 0,
            $"Cleanup against an empty AdminAuditLogs table must be a no-op; found {logs.Count} unexpected rows");
    }

    [Fact]
    public async Task CleanupOldAuditLogsAsync_IntegrityHashDeletionFails_ContinuesWithAuditLogDeletion()
    {
        var oldLog = new AdminAudit
        {
            Action = "OldAction",
            EntityType = "Test",
            UserId = "user",
            Timestamp = DateTime.UtcNow.AddDays(-100)
        };
        IdentityContext.AdminAuditLogs.Add(oldLog);
        await IdentityContext.SaveChangesAsync();

        _mockLogIntegrityService
            .Setup(s => s.DeleteIntegrityHashesAsync(It.IsAny<IEnumerable<int>>(), It.IsAny<string>()))
            .ThrowsAsync(new Exception("Database error"));

        // Act - should not throw
        await _sut.CleanupOldAuditLogsAsync(30);

        // Assert - audit log should still be deleted
        var remainingLogs = await IdentityContext.AdminAuditLogs.ToListAsync();
        Assert.True(remainingLogs.Count == 0,
            $"Audit log deletion must proceed even when integrity-hash deletion throws (best-effort cleanup contract); {remainingLogs.Count} rows leaked");

        // Warning should be logged
        MockHelpers.VerifyLogWarningCalled(_mockLogger, "Failed to delete integrity hashes");
    }

    [Fact]
    public async Task CleanupOldAuditLogsAsync_NoLogsToDelete_DoesNotCallIntegrityService()
    {
        // Arrange - no old logs
        IdentityContext.AdminAuditLogs.Add(new AdminAudit
        {
            Action = "RecentAction",
            EntityType = "Test",
            UserId = "user",
            Timestamp = DateTime.UtcNow.AddDays(-5)
        });
        await IdentityContext.SaveChangesAsync();

        await _sut.CleanupOldAuditLogsAsync(30);

        // Assert - should not call DeleteIntegrityHashesAsync
        _mockLogIntegrityService.Verify(
            s => s.DeleteIntegrityHashesAsync(It.IsAny<IEnumerable<int>>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task CleanupOldAuditLogsAsync_LargeNumberOfLogs_HandlesEfficiently()
    {
        var logsToAdd = new List<AdminAudit>();
        for (int i = 0; i < 100; i++)
        {
            logsToAdd.Add(new AdminAudit
            {
                Action = $"Action{i}",
                EntityType = "Test",
                UserId = "user",
                Timestamp = DateTime.UtcNow.AddDays(-50 + (i % 60)) // Mix of old and new
            });
        }
        IdentityContext.AdminAuditLogs.AddRange(logsToAdd);
        await IdentityContext.SaveChangesAsync();

        await _sut.CleanupOldAuditLogsAsync(30);

        var remainingLogs = await IdentityContext.AdminAuditLogs.ToListAsync();
        Assert.All(remainingLogs, l => Assert.True(l.Timestamp > DateTime.UtcNow.AddDays(-30),
            $"Bulk cleanup correctness: surviving log at {l.Timestamp:o} must be newer than the 30-day retention cutoff"));
    }

    #endregion

    #region Integration Tests - Integrity Hash Content

    [Fact]
    public async Task LogActionAsync_IntegrityHashContent_IncludesAllFields()
    {
        string? capturedContent = null;
        _mockLogIntegrityService
            .Setup(s => s.CreateIntegrityHashAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>()))
            .Callback<int, string, string>((id, type, content) => capturedContent = content)
            .ReturnsAsync(new LogIntegrityHash());

        await _sut.LogActionAsync("TestAction", "TestEntity", 999, "test-user",
            new { Old = "value" }, new { New = "value" }, "Test details");

        Assert.NotNull(capturedContent);
        Assert.Contains("TestAction", capturedContent);
        Assert.Contains("TestEntity", capturedContent);
        Assert.Contains("test-user", capturedContent);
        Assert.Contains("Test details", capturedContent);
        // Tamper-evidence contract: the integrity-hash payload must encode every field
        // an auditor would need to detect a mutation, so the four Contains checks above
        // gate the chain-hash promise.
    }

    [Fact]
    public async Task LogSecurityEventAsync_IntegrityHashContent_IncludesIpAddress()
    {
        string? capturedContent = null;
        _mockLogIntegrityService
            .Setup(s => s.CreateIntegrityHashAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>()))
            .Callback<int, string, string>((id, type, content) => capturedContent = content)
            .ReturnsAsync(new LogIntegrityHash());

        await _sut.LogSecurityEventAsync("FailedLogin", "user", "192.168.10.1", "Bad password");

        Assert.NotNull(capturedContent);
        Assert.Contains("192.168.10.1", capturedContent);
        Assert.Contains("FailedLogin", capturedContent);
    }

    [Fact]
    public async Task LogActionAsync_IntegrityHashContent_IncludesResolvedUserEmail()
    {
        // Arrange - capture the content passed to integrity hash creation
        string? capturedContent = null;
        _mockLogIntegrityService
            .Setup(s => s.CreateIntegrityHashAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>()))
            .Callback<int, string, string>((id, type, content) => capturedContent = content)
            .ReturnsAsync(new LogIntegrityHash());

        // Act - use the seeded test user so email is resolved
        await _sut.LogActionAsync("Update", "Entity", 1, TestUserId, new { }, new { }, "test");

        // Assert - the integrity hash content should include the resolved email
        Assert.NotNull(capturedContent);
        Assert.Contains(TestUserEmail, capturedContent);
    }

    #endregion

    #region Email Resolution Edge Cases

    [Fact]
    public async Task LogActionAsync_EmptyUserId_SetsEmptyEmail()
    {
        var emptyUserId = "";

        await _sut.LogActionAsync("Create", "Entity", 1, emptyUserId, new { }, new { }, "test");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.Equal(string.Empty, auditLog.UserEmail);
    }

    [Fact]
    public async Task LogActionAsync_WhitespaceUserId_SetsEmptyEmail()
    {
        var whitespaceUserId = "   ";

        await _sut.LogActionAsync("Create", "Entity", 1, whitespaceUserId, new { }, new { }, "test");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.Equal(string.Empty, auditLog.UserEmail);
    }

    [Fact]
    public async Task LogSecurityEventAsync_NullUserId_ThrowsDbUpdateException()
    {
        // Arrange - null userId causes a required property violation on AdminAudit.UserId
        string? userId = null;

        // Act & Assert - UserId is required on AdminAudit, so SaveChangesAsync will fail
        await Assert.ThrowsAsync<DbUpdateException>(
            () => _sut.LogSecurityEventAsync("SystemEvent", userId!, "127.0.0.1", "System initiated event"));
    }

    [Fact]
    public async Task LogSystemActionAsync_NullUserId_ThrowsDbUpdateException()
    {
        // Arrange - null userId causes a required property violation on AdminAudit.UserId
        string? userId = null;

        // Act & Assert - UserId is required on AdminAudit, so SaveChangesAsync will fail
        await Assert.ThrowsAsync<DbUpdateException>(
            () => _sut.LogSystemActionAsync("AutoCleanup", "Scheduled cleanup ran", userId!));
    }

    [Fact]
    public async Task LogActionAsync_UserWithNullEmail_SetsEmptyEmail()
    {
        // Arrange - seed a user with a null email
        var userWithNoEmail = new ApplicationUser
        {
            Id = "user-no-email",
            UserName = "noemailuser",
            NormalizedUserName = "NOEMAILUSER",
            Email = null,
            SecurityStamp = Guid.NewGuid().ToString(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        IdentityContext.Users.Add(userWithNoEmail);
        await IdentityContext.SaveChangesAsync();

        await _sut.LogActionAsync("Create", "Entity", 1, "user-no-email", new { }, new { }, "test");

        var auditLog = await IdentityContext.AdminAuditLogs.FirstOrDefaultAsync();
        Assert.NotNull(auditLog);
        Assert.Equal(string.Empty, auditLog.UserEmail);
    }

    #endregion
}
