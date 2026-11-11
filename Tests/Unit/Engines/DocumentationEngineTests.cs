using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Engines.Concrete;
using SailNexus.Models.Boats;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Models.Ownership;
using SailNexus.Models.Safety;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

/// <summary>
/// Unit tests for DocumentationEngine - manages boat documents, history, maintenance,
/// surveys, insurance, registration, ownership, safety, analytics, search, and batch operations.
/// Uses in-memory DbContext from TestBase plus mocked IUserService, IConfiguration, IWebHostEnvironment.
/// The IDocumentationRepository mock is wired to delegate to the in-memory DbContext so that
/// test data seeded via DbContext is visible to the engine.
/// </summary>
public class DocumentationEngineTests : TestBase
{
    private readonly DocumentationEngine _sut;
    private readonly Mock<IUserService> _mockUserService;
    private readonly Mock<ILogger<DocumentationEngine>> _mockLogger;
    private readonly Mock<IConfiguration> _mockConfiguration;
    private readonly Mock<IWebHostEnvironment> _mockEnvironment;
    private readonly Mock<IDocumentationRepository> _mockDocumentationRepository;

    private const string TestAspNetUserId = "aspnet-user-123";
    private const int TestInternalUserId = 42;
    private const int TestBoatId = 1;

    public DocumentationEngineTests()
    {
        _mockUserService = new Mock<IUserService>();
        _mockLogger = CreateMockLogger<DocumentationEngine>();
        _mockConfiguration = new Mock<IConfiguration>();
        _mockEnvironment = new Mock<IWebHostEnvironment>();
        _mockDocumentationRepository = new Mock<IDocumentationRepository>();

        // Default: map the test ASP.NET user ID to internal user ID
        _mockUserService
            .Setup(s => s.GetUserIdAsync(TestAspNetUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestInternalUserId);

        SetupRepositoryMock();

        _sut = new DocumentationEngine(
            _mockDocumentationRepository.Object,
            _mockUserService.Object,
            _mockLogger.Object,
            _mockConfiguration.Object,
            _mockEnvironment.Object);

        // Override file system delegates to avoid real I/O in tests
        _sut.FileExistsCheck = _ => false;
        _sut.FileDeleteAction = _ => { };
    }

    #region Repository Mock Setup

    /// <summary>
    /// Wires all repository mock methods to delegate to DbContext so that data seeded
    /// directly via DbContext is visible to the engine through the repository abstraction.
    /// </summary>
    private void SetupRepositoryMock()
    {
        // Document Management
        _mockDocumentationRepository
            .Setup(r => r.AddDocumentAsync(It.IsAny<BoatDocumentEntity>(), It.IsAny<CancellationToken>()))
            .Returns((BoatDocumentEntity entity, CancellationToken _) =>
            {
                DbContext.BoatDocuments.Add(entity);
                DbContext.SaveChanges();
                return Task.FromResult(entity.Id);
            });

        _mockDocumentationRepository
            .Setup(r => r.FindDocumentAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int id, CancellationToken _) => Task.FromResult(DbContext.BoatDocuments.FirstOrDefault(d => d.Id == id)));

        _mockDocumentationRepository
            .Setup(r => r.RemoveDocumentAsync(It.IsAny<BoatDocumentEntity>(), It.IsAny<CancellationToken>()))
            .Returns((BoatDocumentEntity entity, CancellationToken _) =>
            {
                DbContext.BoatDocuments.Remove(entity);
                DbContext.SaveChanges();
                return Task.CompletedTask;
            });

        _mockDocumentationRepository
            .Setup(r => r.GetDocumentsByBoatAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Returns((int boatId, string? category, CancellationToken _) =>
            {
                var query = DbContext.BoatDocuments.Where(d => d.BoatId == boatId);
                if (!string.IsNullOrEmpty(category))
                    query = query.Where(d => d.Category == category);
                return Task.FromResult(query.ToList());
            });

        _mockDocumentationRepository
            .Setup(r => r.UpdateDocumentAsync(It.IsAny<BoatDocumentEntity>(), It.IsAny<CancellationToken>()))
            .Returns((BoatDocumentEntity entity, CancellationToken _) =>
            {
                DbContext.SaveChanges();
                return Task.CompletedTask;
            });

        // History Management
        _mockDocumentationRepository
            .Setup(r => r.AddHistoryEntryAsync(It.IsAny<BoatHistoryEntry>(), It.IsAny<CancellationToken>()))
            .Returns((BoatHistoryEntry entry, CancellationToken _) =>
            {
                DbContext.BoatHistoryEntries.Add(entry);
                DbContext.SaveChanges();
                return Task.FromResult(entry.Id);
            });

        _mockDocumentationRepository
            .Setup(r => r.GetHistoryByBoatAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int boatId, CancellationToken _) =>
            {
                return Task.FromResult(
                    DbContext.BoatHistoryEntries
                        .Where(h => h.BoatId == boatId)
                        .OrderByDescending(h => h.EventDate)
                        .ToList());
            });

        _mockDocumentationRepository
            .Setup(r => r.FindHistoryEntryAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int id, CancellationToken _) => Task.FromResult(DbContext.BoatHistoryEntries.FirstOrDefault(h => h.Id == id)));

        _mockDocumentationRepository
            .Setup(r => r.RemoveHistoryEntryAsync(It.IsAny<BoatHistoryEntry>(), It.IsAny<CancellationToken>()))
            .Returns((BoatHistoryEntry entry, CancellationToken _) =>
            {
                DbContext.BoatHistoryEntries.Remove(entry);
                DbContext.SaveChanges();
                return Task.CompletedTask;
            });

        _mockDocumentationRepository
            .Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken _) =>
            {
                DbContext.SaveChanges();
                return Task.CompletedTask;
            });

        // Maintenance Records
        _mockDocumentationRepository
            .Setup(r => r.AddMaintenanceRecordAsync(It.IsAny<MaintenanceRecord>(), It.IsAny<CancellationToken>()))
            .Returns((MaintenanceRecord record, CancellationToken _) =>
            {
                DbContext.MaintenanceRecords.Add(record);
                DbContext.SaveChanges();
                return Task.FromResult(record.Id);
            });

        _mockDocumentationRepository
            .Setup(r => r.GetMaintenanceRecordsByBoatAsync(It.IsAny<int>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns((int boatId, DateTime? startDate, DateTime? endDate, CancellationToken _) =>
            {
                var query = DbContext.MaintenanceRecords.Where(m => m.BoatId == boatId);
                if (startDate.HasValue)
                    query = query.Where(m => m.MaintenanceDate >= startDate.Value);
                if (endDate.HasValue)
                    query = query.Where(m => m.MaintenanceDate <= endDate.Value);
                return Task.FromResult(query.OrderByDescending(m => m.MaintenanceDate).ToList());
            });

        _mockDocumentationRepository
            .Setup(r => r.FindMaintenanceRecordAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int id, CancellationToken _) => Task.FromResult(DbContext.MaintenanceRecords.FirstOrDefault(m => m.Id == id)));

        _mockDocumentationRepository
            .Setup(r => r.RemoveMaintenanceRecordAsync(It.IsAny<MaintenanceRecord>(), It.IsAny<CancellationToken>()))
            .Returns((MaintenanceRecord record, CancellationToken _) =>
            {
                DbContext.MaintenanceRecords.Remove(record);
                DbContext.SaveChanges();
                return Task.CompletedTask;
            });

        _mockDocumentationRepository
            .Setup(r => r.GetMaintenanceCostSumAsync(It.IsAny<int>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns((int boatId, DateTime? startDate, DateTime? endDate, CancellationToken _) =>
            {
                var query = DbContext.MaintenanceRecords.Where(m => m.BoatId == boatId);
                if (startDate.HasValue)
                    query = query.Where(m => m.MaintenanceDate >= startDate.Value);
                if (endDate.HasValue)
                    query = query.Where(m => m.MaintenanceDate <= endDate.Value);
                return Task.FromResult(query.Any() ? query.Sum(m => m.Cost) : 0m);
            });

        // Maintenance Scheduling
        _mockDocumentationRepository
            .Setup(r => r.AddMaintenanceScheduleAsync(It.IsAny<MaintenanceSchedule>(), It.IsAny<CancellationToken>()))
            .Returns((MaintenanceSchedule schedule, CancellationToken _) =>
            {
                DbContext.MaintenanceSchedules.Add(schedule);
                DbContext.SaveChanges();
                return Task.FromResult(schedule.Id);
            });

        _mockDocumentationRepository
            .Setup(r => r.GetActiveSchedulesByBoatAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int boatId, CancellationToken _) =>
            {
                return Task.FromResult(
                    DbContext.MaintenanceSchedules
                        .Where(s => s.BoatId == boatId && s.IsActive)
                        .ToList());
            });

        _mockDocumentationRepository
            .Setup(r => r.GetOverdueSchedulesByBoatAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int boatId, CancellationToken _) =>
            {
                return Task.FromResult(
                    DbContext.MaintenanceSchedules
                        .Where(s => s.BoatId == boatId && s.IsActive && s.NextDue.HasValue && s.NextDue.Value < DateTime.UtcNow)
                        .ToList());
            });

        _mockDocumentationRepository
            .Setup(r => r.FindMaintenanceScheduleAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int id, CancellationToken _) => Task.FromResult(DbContext.MaintenanceSchedules.FirstOrDefault(s => s.Id == id)));

        _mockDocumentationRepository
            .Setup(r => r.RemoveMaintenanceScheduleAsync(It.IsAny<MaintenanceSchedule>(), It.IsAny<CancellationToken>()))
            .Returns((MaintenanceSchedule schedule, CancellationToken _) =>
            {
                DbContext.MaintenanceSchedules.Remove(schedule);
                DbContext.SaveChanges();
                return Task.CompletedTask;
            });

        // Insurance Records - return null/empty defaults (no insurance seeded in most tests)
        _mockDocumentationRepository
            .Setup(r => r.GetCurrentInsuranceByBoatAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((InsuranceRecord?)null);

        _mockDocumentationRepository
            .Setup(r => r.GetInsuranceRecordsByBoatAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<InsuranceRecord>());

        // Registration Records - return null/empty defaults
        _mockDocumentationRepository
            .Setup(r => r.GetCurrentRegistrationByBoatAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((RegistrationRecord?)null);

        _mockDocumentationRepository
            .Setup(r => r.GetRegistrationRecordsByBoatAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<RegistrationRecord>());

        // Survey Reports - return empty defaults
        _mockDocumentationRepository
            .Setup(r => r.GetSurveyReportsByBoatAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SurveyReport>());

        // Safety Reports - return empty defaults
        _mockDocumentationRepository
            .Setup(r => r.GetSafetyReportsByBoatAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SafetyComplianceReport>());

        // Boat Listing
        _mockDocumentationRepository
            .Setup(r => r.FindBoatListingAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int id, CancellationToken _) => Task.FromResult(DbContext.BoatListings.FirstOrDefault(b => b.Id == id)));

        // Statistics — materialize with AsEnumerable() before GroupBy, since the
        // EF Core InMemory provider doesn't translate GroupBy+ToDictionary and
        // throws at runtime; the engine swallows that exception which yields a
        // spurious empty dictionary in tests.
        _mockDocumentationRepository
            .Setup(r => r.GetDocumentCategoryCountsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int boatId, CancellationToken _) =>
            {
                var result = DbContext.BoatDocuments
                    .Where(d => d.BoatId == boatId)
                    .AsEnumerable()
                    .GroupBy(d => d.Category)
                    .ToDictionary(g => g.Key, g => g.Count());
                return Task.FromResult(result);
            });

        _mockDocumentationRepository
            .Setup(r => r.GetMaintenanceCostByTypeAsync(It.IsAny<int>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns((int boatId, DateTime? startDate, DateTime? endDate, CancellationToken _) =>
            {
                var query = DbContext.MaintenanceRecords.Where(m => m.BoatId == boatId);
                if (startDate.HasValue)
                    query = query.Where(m => m.MaintenanceDate >= startDate.Value);
                if (endDate.HasValue)
                    query = query.Where(m => m.MaintenanceDate <= endDate.Value);
                var result = query
                    .AsEnumerable()
                    .GroupBy(m => m.MaintenanceType)
                    .ToDictionary(g => g.Key, g => g.Sum(m => m.Cost));
                return Task.FromResult(result);
            });

        // Search
        _mockDocumentationRepository
            .Setup(r => r.SearchDocumentEntitiesAsync(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((string searchTerm, string? category, int? userId, int maxResults, CancellationToken _) =>
            {
                var query = DbContext.BoatDocuments.AsQueryable();
                query = query.Where(d => d.Title.Contains(searchTerm) || d.Description.Contains(searchTerm));
                if (!string.IsNullOrEmpty(category))
                    query = query.Where(d => d.Category == category);
                if (userId.HasValue)
                    query = query.Where(d => d.UserId == userId.Value);
                return Task.FromResult(query.Take(maxResults).ToList());
            });

        _mockDocumentationRepository
            .Setup(r => r.SearchMaintenanceRecordsAsync(It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((string searchTerm, int? boatId, int maxResults, CancellationToken _) =>
            {
                var query = DbContext.MaintenanceRecords.AsQueryable();
                query = query.Where(m => m.Title.Contains(searchTerm) || m.Description.Contains(searchTerm));
                if (boatId.HasValue)
                    query = query.Where(m => m.BoatId == boatId.Value);
                return Task.FromResult(query.Take(maxResults).ToList());
            });

        // Batch Operations
        _mockDocumentationRepository
            .Setup(r => r.AddDocumentEntitiesAsync(It.IsAny<IEnumerable<BoatDocumentEntity>>(), It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<BoatDocumentEntity> entities, CancellationToken _) =>
            {
                DbContext.BoatDocuments.AddRange(entities);
                DbContext.SaveChanges();
                return Task.CompletedTask;
            });

        _mockDocumentationRepository
            .Setup(r => r.GetDocumentsUploadedBeforeAsync(It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .Returns((DateTime beforeDate, CancellationToken _) =>
            {
                return Task.FromResult(
                    DbContext.BoatDocuments
                        .Where(d => d.UploadedAt < beforeDate)
                        .ToList());
            });

        // Notifications
        _mockDocumentationRepository
            .Setup(r => r.GetExpiringDocumentAlertsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int boatId, int daysAhead, CancellationToken _) =>
            {
                var now = DateTime.UtcNow;
                var cutoff = now.AddDays(daysAhead);
                var alerts = DbContext.BoatDocuments
                    .Where(d => d.BoatId == boatId
                        && d.ExpirationDate.HasValue
                        && d.ExpirationDate.Value > now
                        && d.ExpirationDate.Value <= cutoff)
                    .Select(d => d.Title)
                    .ToList();
                return Task.FromResult(alerts);
            });

        _mockDocumentationRepository
            .Setup(r => r.GetOverdueMaintenanceAlertsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int boatId, CancellationToken _) =>
            {
                var now = DateTime.UtcNow;
                var alerts = DbContext.MaintenanceSchedules
                    .Where(s => s.BoatId == boatId && s.IsActive && s.NextDue.HasValue && s.NextDue.Value < now)
                    .Select(s => s.ItemName)
                    .ToList();
                return Task.FromResult(alerts);
            });

        // Report Generation Helpers
        _mockDocumentationRepository
            .Setup(r => r.CountDocumentsByBoatAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int boatId, CancellationToken _) => Task.FromResult(DbContext.BoatDocuments.Count(d => d.BoatId == boatId)));

        _mockDocumentationRepository
            .Setup(r => r.CountMaintenanceRecordsByBoatAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns((int boatId, CancellationToken _) => Task.FromResult(DbContext.MaintenanceRecords.Count(m => m.BoatId == boatId)));

        // Ownership - return null default (no ownership seeded)
        _mockDocumentationRepository
            .Setup(r => r.GetOwnershipHistoryByBoatAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((OwnershipHistory?)null);
    }

    #endregion

    #region Helpers

    private BoatDocument CreateTestBoatDocument(
        string title = "Test Document",
        string category = "General",
        string fileName = "test.pdf",
        string filePath = "/docs/test.pdf",
        bool isPublic = false,
        decimal? relatedCost = null,
        string? relatedVendor = null,
        DateTime? expirationDate = null)
    {
        return new BoatDocument
        {
            Title = title,
            Description = "Test description",
            Category = category,
            FileName = fileName,
            FilePath = filePath,
            ContentType = "application/pdf",
            FileSize = 1024,
            DocumentDate = DateTime.UtcNow,
            IsPublic = isPublic,
            RelatedCost = relatedCost,
            RelatedVendor = relatedVendor,
            ExpirationDate = expirationDate
        };
    }

    private BoatDocumentEntity CreateTestDocumentEntity(
        int boatId = TestBoatId,
        int userId = TestInternalUserId,
        string title = "Seeded Document",
        string category = "General",
        DateTime? uploadedAt = null,
        DateTime? expirationDate = null)
    {
        return new BoatDocumentEntity
        {
            BoatId = boatId,
            UserId = userId,
            Title = title,
            Description = "Seeded description",
            Category = category,
            FileName = "seeded.pdf",
            FilePath = "/docs/seeded.pdf",
            ContentType = "application/pdf",
            FileSize = 2048,
            DocumentDate = DateTime.UtcNow,
            UploadedAt = uploadedAt ?? DateTime.UtcNow,
            UploadedBy = TestAspNetUserId,
            IsPublic = false,
            ExpirationDate = expirationDate
        };
    }

    private BoatHistoryEntry CreateTestHistoryEntry(
        int boatId = TestBoatId,
        string title = "History Event",
        DateTime? eventDate = null,
        string createdBy = "user-1")
    {
        return new BoatHistoryEntry
        {
            BoatId = boatId,
            EventDate = eventDate ?? DateTime.UtcNow,
            EventType = "Ownership",
            Title = title,
            Description = "Test history event",
            CreatedBy = createdBy
        };
    }

    private MaintenanceRecord CreateTestMaintenanceRecord(
        int boatId = TestBoatId,
        string title = "Oil Change",
        string maintenanceType = "Engine",
        decimal cost = 250m,
        DateTime? maintenanceDate = null,
        DateTime? nextServiceDue = null,
        string createdBy = "user-1")
    {
        return new MaintenanceRecord
        {
            BoatId = boatId,
            MaintenanceDate = maintenanceDate ?? DateTime.UtcNow.AddDays(-30),
            MaintenanceType = maintenanceType,
            Title = title,
            Description = "Test maintenance record",
            Cost = cost,
            CreatedBy = createdBy,
            NextServiceDue = nextServiceDue
        };
    }

    private BoatListing CreateTestBoatListing(int id = TestBoatId)
    {
        return new BoatListing
        {
            Id = id,
            Title = "Test Sailboat",
            SourceUrl = "https://example.com/boat/1",
            Source = "TestSource",
            Make = "Beneteau",
            Model = "Oceanis 40",
            Year = 2020,
            Price = 150000m,
            LengthOverall = 40m,
            City = "Miami",
            State = "FL",
            RowVersion = new byte[] { 0, 0, 0, 0, 0, 0, 0, 1 }
        };
    }

    #endregion

    #region Document Management - Upload

    [Fact]
    public async Task UploadDocumentAsync_ValidDocument_ReturnsIdAndSavesToDb()
    {
        var document = CreateTestBoatDocument(title: "Insurance Certificate");

        var resultId = await _sut.UploadDocumentAsync(TestAspNetUserId, TestBoatId, document);

        Assert.True(resultId > 0, $"UploadDocumentAsync should return a positive generated id for a valid document; got {resultId}");
        var saved = await DbContext.BoatDocuments.FindAsync(resultId);
        Assert.NotNull(saved); // the upload must persist to the underlying store and be retrievable by the returned id
        Assert.Equal("Insurance Certificate", saved.Title);
        Assert.Equal(TestBoatId, saved.BoatId);
        Assert.Equal(TestInternalUserId, saved.UserId);
        Assert.Equal(TestAspNetUserId, saved.UploadedBy);
    }

    [Fact]
    public async Task UploadDocumentAsync_SetsUploadedAtToUtcNow()
    {
        var before = DateTime.UtcNow.AddSeconds(-1);
        var document = CreateTestBoatDocument();

        var resultId = await _sut.UploadDocumentAsync(TestAspNetUserId, TestBoatId, document);

        var saved = await DbContext.BoatDocuments.FindAsync(resultId);
        Assert.NotNull(saved); // upload must persist the document so UploadedAt can be inspected
        Assert.True(saved.UploadedAt >= before, $"UploadedAt ({saved.UploadedAt:o}) must be >= the pre-upload timestamp ({before:o}) — engine must stamp UtcNow on upload");
        Assert.True(saved.UploadedAt <= DateTime.UtcNow.AddSeconds(1), $"UploadedAt ({saved.UploadedAt:o}) must be <= now+1s — engine must not stamp a future timestamp");
    }

    #endregion

    #region Document Management - Delete

    [Fact]
    public async Task DeleteDocumentAsync_OwnDocument_ReturnsTrue()
    {
        var entity = CreateTestDocumentEntity();
        DbContext.BoatDocuments.Add(entity);
        await DbContext.SaveChangesAsync();

        var result = await _sut.DeleteDocumentAsync(entity.Id, TestAspNetUserId);

        Assert.True(result, "Owner deleting their own document should succeed (return true)");
        var deleted = await DbContext.BoatDocuments.FindAsync(entity.Id);
        Assert.Null(deleted); // a successful delete must physically remove the row, not just flag it
    }

    [Fact]
    public async Task DeleteDocumentAsync_WrongUser_ReturnsFalse()
    {
        var entity = CreateTestDocumentEntity(userId: 999);
        DbContext.BoatDocuments.Add(entity);
        await DbContext.SaveChangesAsync();

        var result = await _sut.DeleteDocumentAsync(entity.Id, TestAspNetUserId);

        Assert.False(result, "Delete by a non-owner must be rejected (return false) — ownership is enforced");
        var stillExists = await DbContext.BoatDocuments.FindAsync(entity.Id);
        Assert.NotNull(stillExists); // a rejected delete must leave the row intact in the store
    }

    [Fact]
    public async Task DeleteDocumentAsync_NotFound_ReturnsFalse()
    {
        var result = await _sut.DeleteDocumentAsync(99999, TestAspNetUserId);

        Assert.False(result, "Deleting a non-existent document id should return false rather than throw");
    }

    #endregion

    #region Document Management - Get

    [Fact]
    public async Task GetBoatDocumentsAsync_ReturnsCorrectDocuments()
    {
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(boatId: TestBoatId, title: "Doc 1"));
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(boatId: TestBoatId, title: "Doc 2"));
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(boatId: 999, title: "Other Boat Doc"));
        await DbContext.SaveChangesAsync();

        var result = await _sut.GetBoatDocumentsAsync(TestBoatId);

        Assert.Equal(2, result.Count);
        Assert.All(result, d => Assert.Equal(TestBoatId, d.BoatId));
    }

    [Fact]
    public async Task GetBoatDocumentsAsync_WithCategoryFilter_ReturnsFilteredDocuments()
    {
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(category: "Insurance"));
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(category: "Insurance"));
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(category: "Registration"));
        await DbContext.SaveChangesAsync();

        var result = await _sut.GetBoatDocumentsAsync(TestBoatId, category: "Insurance");

        Assert.Equal(2, result.Count);
        Assert.All(result, d => Assert.Equal("Insurance", d.Category));
    }

    [Fact]
    public async Task GetDocumentAsync_Found_ReturnsMappedDocument()
    {
        var entity = CreateTestDocumentEntity(title: "Survey Report");
        DbContext.BoatDocuments.Add(entity);
        await DbContext.SaveChangesAsync();

        var result = await _sut.GetDocumentAsync(entity.Id);

        Assert.NotNull(result); // GetDocumentAsync must return the mapped DTO when the underlying entity exists
        Assert.Equal("Survey Report", result.Title);
        Assert.Equal(entity.Id, result.Id);
    }

    [Fact]
    public async Task GetDocumentAsync_NotFound_ReturnsNull()
    {
        var result = await _sut.GetDocumentAsync(99999);

        Assert.Null(result); // GetDocumentAsync must return null (not throw) for an unknown id — keeps controllers' 404 path simple
    }

    #endregion

    #region Document Management - Update

    [Fact]
    public async Task UpdateDocumentAsync_OwnDocument_UpdatesAndReturnsTrue()
    {
        var entity = CreateTestDocumentEntity(title: "Old Title");
        DbContext.BoatDocuments.Add(entity);
        await DbContext.SaveChangesAsync();

        var updatedDoc = CreateTestBoatDocument(title: "New Title", category: "Updated");

        var result = await _sut.UpdateDocumentAsync(entity.Id, updatedDoc, TestAspNetUserId);

        Assert.True(result, "Owner updating their own document should succeed (return true)");
        var updated = await DbContext.BoatDocuments.FindAsync(entity.Id);
        Assert.NotNull(updated); // updated entity must still exist in the store after a successful update
        Assert.Equal("New Title", updated.Title);
        Assert.Equal("Updated", updated.Category);
    }

    [Fact]
    public async Task UpdateDocumentAsync_WrongUser_ReturnsFalse()
    {
        var entity = CreateTestDocumentEntity(userId: 999);
        DbContext.BoatDocuments.Add(entity);
        await DbContext.SaveChangesAsync();

        var updatedDoc = CreateTestBoatDocument(title: "Attempted Update");

        var result = await _sut.UpdateDocumentAsync(entity.Id, updatedDoc, TestAspNetUserId);

        Assert.False(result, "Update by a non-owner must be rejected (return false) — ownership is enforced");
    }

    [Fact]
    public async Task UpdateDocumentAsync_NotFound_ReturnsFalse()
    {
        var result = await _sut.UpdateDocumentAsync(99999, CreateTestBoatDocument(), TestAspNetUserId);

        Assert.False(result, "Updating a non-existent document id should return false rather than throw");
    }

    #endregion

    #region History Management

    [Fact]
    public async Task AddHistoryEntryAsync_SavesAndReturnsId()
    {
        var entry = CreateTestHistoryEntry(title: "Purchased Boat");

        var resultId = await _sut.AddHistoryEntryAsync("user-1", TestBoatId, entry);

        Assert.True(resultId > 0, $"AddHistoryEntryAsync should return a positive generated id; got {resultId}");
        var saved = await DbContext.BoatHistoryEntries.FindAsync(resultId);
        Assert.NotNull(saved); // history entry must persist and be retrievable by the returned id
        Assert.Equal("Purchased Boat", saved.Title);
        Assert.Equal(TestBoatId, saved.BoatId);
    }

    [Fact]
    public async Task GetBoatHistoryAsync_ReturnsOrderedByEventDateDescending()
    {
        var entry1 = CreateTestHistoryEntry(title: "Oldest", eventDate: DateTime.UtcNow.AddYears(-2));
        var entry2 = CreateTestHistoryEntry(title: "Middle", eventDate: DateTime.UtcNow.AddYears(-1));
        var entry3 = CreateTestHistoryEntry(title: "Newest", eventDate: DateTime.UtcNow);
        DbContext.BoatHistoryEntries.AddRange(entry1, entry2, entry3);
        await DbContext.SaveChangesAsync();

        var result = await _sut.GetBoatHistoryAsync(TestBoatId);

        Assert.Equal(3, result.Count);
        Assert.Equal("Newest", result[0].Title);
        Assert.Equal("Middle", result[1].Title);
        Assert.Equal("Oldest", result[2].Title);
    }

    [Fact]
    public async Task GetBoatHistoryAsync_EmptyBoat_ReturnsEmptyList()
    {
        var result = await _sut.GetBoatHistoryAsync(99999);

        Assert.Empty(result); // unknown boat id should yield an empty list, not null or throw
    }

    [Fact]
    public async Task VerifyHistoryEntryAsync_ExistingEntry_SetsVerifiedFields()
    {
        var entry = CreateTestHistoryEntry();
        DbContext.BoatHistoryEntries.Add(entry);
        await DbContext.SaveChangesAsync();

        var result = await _sut.VerifyHistoryEntryAsync(entry.Id, "verifier-user");

        Assert.True(result, "VerifyHistoryEntryAsync should succeed for an existing entry");
        var verified = await DbContext.BoatHistoryEntries.FindAsync(entry.Id);
        Assert.NotNull(verified); // history entry must still exist after verification
        Assert.True(verified.IsVerified, "IsVerified flag must be set to true after VerifyHistoryEntryAsync");
        Assert.Equal("verifier-user", verified.VerifiedBy);
        Assert.NotNull(verified.VerifiedDate); // VerifiedDate stamp must be populated when entry is verified
    }

    [Fact]
    public async Task VerifyHistoryEntryAsync_NotFound_ReturnsFalse()
    {
        var result = await _sut.VerifyHistoryEntryAsync(99999, "verifier-user");

        Assert.False(result, "Verifying a non-existent history entry id should return false rather than throw");
    }

    [Fact]
    public async Task DeleteHistoryEntryAsync_OwnEntry_DeletesAndReturnsTrue()
    {
        var entry = CreateTestHistoryEntry(createdBy: "user-1");
        DbContext.BoatHistoryEntries.Add(entry);
        await DbContext.SaveChangesAsync();

        var result = await _sut.DeleteHistoryEntryAsync(entry.Id, "user-1");

        Assert.True(result, "Creator deleting their own history entry should succeed");
        Assert.Null(await DbContext.BoatHistoryEntries.FindAsync(entry.Id)); // entry must be physically removed after a successful delete
    }

    [Fact]
    public async Task DeleteHistoryEntryAsync_WrongUser_ReturnsFalse()
    {
        var entry = CreateTestHistoryEntry(createdBy: "user-1");
        DbContext.BoatHistoryEntries.Add(entry);
        await DbContext.SaveChangesAsync();

        var result = await _sut.DeleteHistoryEntryAsync(entry.Id, "wrong-user");

        Assert.False(result, "Deleting a history entry created by another user must be rejected");
    }

    #endregion

    #region Maintenance Records

    [Fact]
    public async Task AddMaintenanceRecordAsync_SavesAndReturnsId()
    {
        var record = CreateTestMaintenanceRecord(title: "Engine Oil Change", cost: 350m);

        var resultId = await _sut.AddMaintenanceRecordAsync("user-1", TestBoatId, record);

        Assert.True(resultId > 0, $"AddMaintenanceRecordAsync should return a positive generated id; got {resultId}");
        var saved = await DbContext.MaintenanceRecords.FindAsync(resultId);
        Assert.NotNull(saved); // maintenance record must persist and be retrievable by the returned id
        Assert.Equal("Engine Oil Change", saved.Title);
        Assert.Equal(350m, saved.Cost);
        Assert.Equal(TestBoatId, saved.BoatId);
    }

    [Fact]
    public async Task GetBoatMaintenanceRecordsAsync_ReturnsOrderedByDateDescending()
    {
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(title: "Old", maintenanceDate: DateTime.UtcNow.AddMonths(-6)));
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(title: "Recent", maintenanceDate: DateTime.UtcNow.AddMonths(-1)));
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(title: "Oldest", maintenanceDate: DateTime.UtcNow.AddYears(-1)));
        await DbContext.SaveChangesAsync();

        var result = await _sut.GetBoatMaintenanceRecordsAsync(TestBoatId);

        Assert.Equal(3, result.Count);
        Assert.Equal("Recent", result[0].Title);
        Assert.Equal("Old", result[1].Title);
        Assert.Equal("Oldest", result[2].Title);
    }

    [Fact]
    public async Task GetBoatMaintenanceRecordsAsync_WithDateFilter_ReturnsFilteredRecords()
    {
        var startDate = DateTime.UtcNow.AddMonths(-3);
        var endDate = DateTime.UtcNow;

        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(title: "In Range", maintenanceDate: DateTime.UtcNow.AddMonths(-1)));
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(title: "Out of Range", maintenanceDate: DateTime.UtcNow.AddYears(-1)));
        await DbContext.SaveChangesAsync();

        var result = await _sut.GetBoatMaintenanceRecordsAsync(TestBoatId, startDate, endDate);

        Assert.Single(result); // exactly one record falls within the [-3 months, now] window — the other is outside the range
        Assert.Equal("In Range", result[0].Title);
    }

    [Fact]
    public async Task UpdateMaintenanceRecordAsync_OwnRecord_UpdatesAndReturnsTrue()
    {
        var record = CreateTestMaintenanceRecord(title: "Old Title", createdBy: "user-1");
        DbContext.MaintenanceRecords.Add(record);
        await DbContext.SaveChangesAsync();

        var updated = CreateTestMaintenanceRecord(title: "New Title", cost: 500m);

        var result = await _sut.UpdateMaintenanceRecordAsync(record.Id, updated, "user-1");

        Assert.True(result, "Creator updating their own maintenance record should succeed");
        var saved = await DbContext.MaintenanceRecords.FindAsync(record.Id);
        Assert.NotNull(saved); // record must still exist after a successful update
        Assert.Equal("New Title", saved.Title);
        Assert.Equal(500m, saved.Cost);
    }

    [Fact]
    public async Task UpdateMaintenanceRecordAsync_WrongUser_ReturnsFalse()
    {
        var record = CreateTestMaintenanceRecord(createdBy: "user-1");
        DbContext.MaintenanceRecords.Add(record);
        await DbContext.SaveChangesAsync();

        var result = await _sut.UpdateMaintenanceRecordAsync(record.Id, CreateTestMaintenanceRecord(), "wrong-user");

        Assert.False(result, "Update by a non-creator must be rejected — ownership is enforced");
    }

    [Fact]
    public async Task GetMaintenanceCostAsync_SumsCostsCorrectly()
    {
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(cost: 100m, maintenanceDate: DateTime.UtcNow.AddDays(-10)));
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(cost: 250m, maintenanceDate: DateTime.UtcNow.AddDays(-5)));
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(cost: 150m, maintenanceDate: DateTime.UtcNow.AddDays(-1)));
        await DbContext.SaveChangesAsync();

        var total = await _sut.GetMaintenanceCostAsync(TestBoatId);

        Assert.Equal(500m, total);
    }

    [Fact]
    public async Task GetMaintenanceCostAsync_EmptyBoat_ReturnsZero()
    {
        var total = await _sut.GetMaintenanceCostAsync(99999);

        Assert.Equal(0m, total);
    }

    #endregion

    #region Document Statistics

    [Fact]
    public async Task GetDocumentStatisticsAsync_GroupsByCategory()
    {
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(category: "Insurance"));
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(category: "Insurance"));
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(category: "Registration"));
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(category: "Survey"));
        await DbContext.SaveChangesAsync();

        var stats = await _sut.GetDocumentStatisticsAsync(TestBoatId);

        Assert.Equal(3, stats.Count);
        Assert.Equal(2, stats["Insurance"]);
        Assert.Equal(1, stats["Registration"]);
        Assert.Equal(1, stats["Survey"]);
    }

    [Fact]
    public async Task GetDocumentStatisticsAsync_EmptyBoat_ReturnsEmptyDictionary()
    {
        var stats = await _sut.GetDocumentStatisticsAsync(99999);

        Assert.Empty(stats); // unknown boat id should yield an empty statistics dictionary, not null or throw
    }

    [Fact]
    public async Task GetMaintenanceCostBreakdownAsync_GroupsByType()
    {
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(maintenanceType: "Engine", cost: 300m));
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(maintenanceType: "Engine", cost: 200m));
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(maintenanceType: "Hull", cost: 500m));
        await DbContext.SaveChangesAsync();

        var breakdown = await _sut.GetMaintenanceCostBreakdownAsync(TestBoatId);

        Assert.Equal(2, breakdown.Count);
        Assert.Equal(500m, breakdown["Engine"]);
        Assert.Equal(500m, breakdown["Hull"]);
    }

    #endregion

    #region Document Verification

    [Fact]
    public async Task VerifyDocumentAsync_NotFound_ReturnsNotVerifiedWithIssue()
    {
        var result = await _sut.VerifyDocumentAsync(99999);

        Assert.False(result.IsVerified, "VerifyDocumentAsync must report IsVerified=false for an unknown document id");
        Assert.Contains("Document not found", result.Issues);
    }

    [Fact]
    public async Task VerifyDocumentAsync_ExpiredDocument_ReportsExpiration()
    {
        var entity = CreateTestDocumentEntity(expirationDate: DateTime.UtcNow.AddDays(-30));
        DbContext.BoatDocuments.Add(entity);
        await DbContext.SaveChangesAsync();

        var result = await _sut.VerifyDocumentAsync(entity.Id);

        // Assert - File doesn't physically exist in tests, so file-not-found will be flagged.
        // But the expiration check should also flag.
        Assert.Contains(result.Issues, i => i.Contains("expired"));
    }

    [Fact]
    public async Task UpdateDocumentVerificationAsync_ExistingDocument_UpdatesMetadata()
    {
        var entity = CreateTestDocumentEntity();
        DbContext.BoatDocuments.Add(entity);
        await DbContext.SaveChangesAsync();

        var verificationResult = new DocumentVerificationResult
        {
            IsVerified = true,
            VerificationDate = DateTime.UtcNow,
            VerificationNotes = "All checks passed"
        };

        var result = await _sut.UpdateDocumentVerificationAsync(entity.Id, verificationResult, "admin-user");

        Assert.True(result, "UpdateDocumentVerificationAsync should succeed for an existing document");
        var updated = await DbContext.BoatDocuments.FindAsync(entity.Id);
        Assert.NotNull(updated); // updated document must still exist after the verification metadata write
        Assert.NotNull(updated.MetadataJson); // verification must populate MetadataJson with the audit trail
        Assert.Contains("Verified", updated.MetadataJson);
        Assert.Contains("admin-user", updated.MetadataJson);
    }

    [Fact]
    public async Task UpdateDocumentVerificationAsync_NotFound_ReturnsFalse()
    {
        var result = await _sut.UpdateDocumentVerificationAsync(99999, new DocumentVerificationResult(), "admin");

        Assert.False(result, "Verifying a non-existent document id should return false rather than throw");
    }

    #endregion

    #region Maintenance Scheduling

    [Fact]
    public async Task CreateMaintenanceScheduleAsync_SavesAndReturnsId()
    {
        var schedule = new MaintenanceSchedule
        {
            ItemName = "Bottom Paint",
            Category = "Hull",
            Description = "Annual bottom paint",
            IntervalMonths = 12,
            NextDue = DateTime.UtcNow.AddMonths(6),
            EstimatedCost = 3000m,
            Priority = "Medium",
            IsActive = true
        };

        var resultId = await _sut.CreateMaintenanceScheduleAsync("user-1", TestBoatId, schedule);

        Assert.True(resultId > 0, $"CreateMaintenanceScheduleAsync should return a positive generated id; got {resultId}");
        var saved = await DbContext.MaintenanceSchedules.FindAsync(resultId);
        Assert.NotNull(saved); // schedule must persist and be retrievable by the returned id
        Assert.Equal("Bottom Paint", saved.ItemName);
        Assert.Equal(TestBoatId, saved.BoatId);
    }

    [Fact]
    public async Task GetOverdueMaintenanceAsync_ReturnsOnlyOverdueActiveItems()
    {
        DbContext.MaintenanceSchedules.Add(new MaintenanceSchedule
        {
            BoatId = TestBoatId,
            ItemName = "Overdue Item",
            IsActive = true,
            NextDue = DateTime.UtcNow.AddDays(-10)
        });
        DbContext.MaintenanceSchedules.Add(new MaintenanceSchedule
        {
            BoatId = TestBoatId,
            ItemName = "Future Item",
            IsActive = true,
            NextDue = DateTime.UtcNow.AddMonths(6)
        });
        DbContext.MaintenanceSchedules.Add(new MaintenanceSchedule
        {
            BoatId = TestBoatId,
            ItemName = "Inactive Overdue",
            IsActive = false,
            NextDue = DateTime.UtcNow.AddDays(-5)
        });
        await DbContext.SaveChangesAsync();

        var result = await _sut.GetOverdueMaintenanceAsync(TestBoatId);

        Assert.Single(result); // only the active+overdue item qualifies — future and inactive-overdue rows must be filtered out
        Assert.Equal("Overdue Item", result[0].ItemName);
    }

    [Fact]
    public async Task MarkMaintenanceCompletedAsync_UpdatesScheduleNextDue()
    {
        var schedule = new MaintenanceSchedule
        {
            BoatId = TestBoatId,
            ItemName = "Oil Change",
            IntervalMonths = 6,
            IsActive = true,
            NextDue = DateTime.UtcNow.AddDays(-5)
        };
        DbContext.MaintenanceSchedules.Add(schedule);

        var maintenanceDate = DateTime.UtcNow;
        var record = CreateTestMaintenanceRecord(maintenanceDate: maintenanceDate);
        DbContext.MaintenanceRecords.Add(record);
        await DbContext.SaveChangesAsync();

        var result = await _sut.MarkMaintenanceCompletedAsync(schedule.Id, record.Id, "user-1");

        Assert.True(result, "MarkMaintenanceCompletedAsync should succeed for an existing schedule + record pair");
        var updated = await DbContext.MaintenanceSchedules.FindAsync(schedule.Id);
        Assert.NotNull(updated); // schedule must still exist after being marked completed
        Assert.Equal(maintenanceDate, updated.LastPerformed);
        // NextDue should be maintenanceDate + 6 months
        Assert.NotNull(updated.NextDue); // engine must roll NextDue forward by IntervalMonths after completion
        Assert.Equal(maintenanceDate.AddMonths(6).Date, updated.NextDue.Value.Date);
    }

    [Fact]
    public async Task MarkMaintenanceCompletedAsync_ScheduleNotFound_ReturnsFalse()
    {
        var result = await _sut.MarkMaintenanceCompletedAsync(99999, 1, "user-1");

        Assert.False(result, "MarkMaintenanceCompletedAsync should return false for an unknown schedule id rather than throw");
    }

    #endregion

    #region Batch Operations

    [Fact]
    public async Task BulkUploadDocumentsAsync_UploadsAllDocuments()
    {
        var documents = new List<BoatDocument>
        {
            CreateTestBoatDocument(title: "Bulk Doc 1"),
            CreateTestBoatDocument(title: "Bulk Doc 2"),
            CreateTestBoatDocument(title: "Bulk Doc 3")
        };

        var result = await _sut.BulkUploadDocumentsAsync(TestAspNetUserId, TestBoatId, documents);

        Assert.True(result, "BulkUploadDocumentsAsync should succeed for a list of valid documents");
        var saved = DbContext.BoatDocuments.Where(d => d.BoatId == TestBoatId).ToList();
        Assert.Equal(3, saved.Count);
    }

    [Fact]
    public async Task ArchiveOldDocumentsAsync_SetsArchivedMetadata()
    {
        var oldDoc = CreateTestDocumentEntity(uploadedAt: DateTime.UtcNow.AddYears(-2));
        var recentDoc = CreateTestDocumentEntity(uploadedAt: DateTime.UtcNow.AddDays(-5));
        DbContext.BoatDocuments.AddRange(oldDoc, recentDoc);
        await DbContext.SaveChangesAsync();

        var result = await _sut.ArchiveOldDocumentsAsync(DateTime.UtcNow.AddYears(-1));

        Assert.True(result, "ArchiveOldDocumentsAsync should succeed when there are documents older than the cutoff");
        var archived = await DbContext.BoatDocuments.FindAsync(oldDoc.Id);
        Assert.NotNull(archived); // old doc must still exist after archive (archive flags metadata, doesn't delete)
        Assert.NotNull(archived.MetadataJson); // archive must populate MetadataJson with the archive marker
        Assert.Contains("Archived", archived.MetadataJson);

        var notArchived = await DbContext.BoatDocuments.FindAsync(recentDoc.Id);
        Assert.NotNull(notArchived); // recent doc (younger than cutoff) must still exist
        // Recent doc should not have Archived metadata (or have null/empty MetadataJson)
        if (!string.IsNullOrEmpty(notArchived.MetadataJson))
        {
            Assert.DoesNotContain("Archived", notArchived.MetadataJson);
        }
    }

    #endregion

    #region Search and Discovery

    [Fact]
    public async Task SearchDocumentsAsync_MatchesTitle()
    {
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(title: "Marine Survey 2024"));
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(title: "Insurance Policy"));
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(title: "Survey Addendum"));
        await DbContext.SaveChangesAsync();

        var result = await _sut.SearchDocumentsAsync("Survey");

        Assert.Equal(2, result.Count);
        Assert.All(result, d => Assert.Contains("Survey", d.Title));
    }

    [Fact]
    public async Task SearchMaintenanceRecordsAsync_MatchesTitleOrDescription()
    {
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(title: "Engine Oil Change"));
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(title: "Hull Cleaning"));
        await DbContext.SaveChangesAsync();

        var result = await _sut.SearchMaintenanceRecordsAsync("Engine");

        Assert.Single(result); // only one record matches "Engine" — Hull Cleaning must be filtered out
        Assert.Equal("Engine Oil Change", result[0].Title);
    }

    #endregion

    #region Report Generation

    [Fact]
    public async Task GenerateBoatReportAsync_SummaryType_ReturnsNonEmptyBytes()
    {
        var boat = CreateTestBoatListing();
        DbContext.BoatListings.Add(boat);
        await DbContext.SaveChangesAsync();

        var options = new BoatReportOptions { IncludeDocuments = true, IncludeMaintenanceHistory = true };

        var result = await _sut.GenerateBoatReportAsync(TestBoatId, BoatReportType.Summary, options);

        Assert.NotNull(result); // GenerateBoatReportAsync must return a populated byte buffer for a known boat
        Assert.NotEmpty(result); // generated report must not be zero-length
        var text = System.Text.Encoding.UTF8.GetString(result);
        Assert.Contains("Beneteau", text);
        Assert.Contains("Oceanis 40", text);
    }

    [Fact]
    public async Task GenerateBoatReportAsync_BoatNotFound_ThrowsArgumentException()
    {
        var options = new BoatReportOptions();

        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.GenerateBoatReportAsync(99999, BoatReportType.Summary, options));
    }

    [Fact]
    public async Task GenerateMaintenanceReportAsync_IncludesRecordDetails()
    {
        DbContext.MaintenanceRecords.Add(CreateTestMaintenanceRecord(
            title: "Sail Replacement",
            maintenanceType: "Sails",
            cost: 5000m));
        await DbContext.SaveChangesAsync();

        var result = await _sut.GenerateMaintenanceReportAsync(TestBoatId);

        var text = System.Text.Encoding.UTF8.GetString(result);
        Assert.Contains("Sail Replacement", text);
        Assert.Contains("Sails", text);
        Assert.Contains("5,000", text);
    }

    #endregion

    #region Notifications and Alerts

    [Fact]
    public async Task GetExpiringDocumentsAsync_ReturnsDocumentsExpiringSoon()
    {
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(
            title: "Expiring Soon",
            expirationDate: DateTime.UtcNow.AddDays(15)));
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(
            title: "Far Future",
            expirationDate: DateTime.UtcNow.AddYears(1)));
        DbContext.BoatDocuments.Add(CreateTestDocumentEntity(
            title: "Already Expired",
            expirationDate: DateTime.UtcNow.AddDays(-5)));
        await DbContext.SaveChangesAsync();

        var result = await _sut.GetExpiringDocumentsAsync(TestBoatId, daysAhead: 30);

        Assert.Single(result); // only the 15-day-out doc falls in the (now, now+30d] window — far-future and already-expired must be excluded
        Assert.Contains("Expiring Soon", result[0]);
    }

    [Fact]
    public async Task GetOverdueMaintenanceAlertsAsync_ReturnsOverdueAlerts()
    {
        DbContext.MaintenanceSchedules.Add(new MaintenanceSchedule
        {
            BoatId = TestBoatId,
            ItemName = "Oil Change",
            IsActive = true,
            NextDue = DateTime.UtcNow.AddDays(-10)
        });
        DbContext.MaintenanceSchedules.Add(new MaintenanceSchedule
        {
            BoatId = TestBoatId,
            ItemName = "Future Task",
            IsActive = true,
            NextDue = DateTime.UtcNow.AddMonths(6)
        });
        await DbContext.SaveChangesAsync();

        var result = await _sut.GetOverdueMaintenanceAlertsAsync(TestBoatId);

        Assert.Single(result); // only the overdue (NextDue in the past) schedule should produce an alert; future task must be excluded
        Assert.Contains("Oil Change", result[0]);
    }

    #endregion

    #region Analytics - Documentation Score

    [Fact]
    public async Task GetDocumentationScoreAsync_EmptyBoat_ReturnsZeroScores()
    {
        var score = await _sut.GetDocumentationScoreAsync(99999);

        Assert.Equal(0m, score.MaintenanceScore);
        Assert.Equal(0m, score.InsuranceScore);
        Assert.Equal(0m, score.OverallScore);
    }

    [Fact]
    public async Task AnalyzeDocumentationGapsAsync_NoInsuranceOrRegistration_ReturnsGaps()
    {
        // Act - no insurance or registration seeded
        var gaps = await _sut.AnalyzeDocumentationGapsAsync(TestBoatId);

        Assert.True(gaps.Count >= 2, $"Boat with no insurance and no registration must surface at least 2 gaps; got {gaps.Count}");
        Assert.Contains(gaps, g => g.DocumentType == "Insurance");
        Assert.Contains(gaps, g => g.DocumentType == "Registration");
    }

    #endregion
}
