using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Managers.Abstract.Analytics;
using SailNexus.Managers.Concrete.Analytics;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Managers.Analytics;

/// <summary>
/// Ownership-scoping tests for SegmentFilterResolver.
/// Verifies the userId ownership check prevents cross-user data leaks
/// and that the IsActive gate works correctly.
/// </summary>
public class SegmentFilterResolverTests : TestBase
{
    private readonly SailboatNexusContext _context;

    public SegmentFilterResolverTests()
    {
        _context = DbContext;
    }

    [Fact]
    public async Task LoadSegmentFilterAsync_CorrectOwner_ReturnsSegmentFilter()
    {
        // Arrange
        var userId = 1;
        var savedSearch = new SavedSearch
        {
            Id = 1,
            UserId = userId,
            Name = "Test Search",
            IsActive = true,
            Make = "Beneteau",
            Model = "Oceanis 381",
            MinPrice = 150000m,
            MaxPrice = 300000m,
            MinLength = 35m,
            MaxLength = 45m,
            MinYear = 2015,
            MaxYear = 2024,
            Location = "Pacific Northwest"
        };
        _context.SavedSearches.Add(savedSearch);
        await _context.SaveChangesAsync();

        var resolver = new SegmentFilterResolver(_context);

        // Act
        var result = await resolver.LoadSegmentFilterAsync(userId, savedSearch.Id);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(savedSearch.Id, result.SavedSearchId);
        Assert.Equal("Test Search", result.Name);
        Assert.Equal("Beneteau", result.Make);
        Assert.Equal("Oceanis 381", result.Model);
        Assert.Equal(150000m, result.MinPrice);
    }

    [Fact]
    public async Task LoadSegmentFilterAsync_WrongOwner_ReturnsNull()
    {
        // Arrange
        var savedSearch = new SavedSearch
        {
            Id = 1,
            UserId = 1,
            Name = "Owned by User 1",
            IsActive = true,
            Make = "Hunter",
            Model = "380",
            MinPrice = 100000m
        };
        _context.SavedSearches.Add(savedSearch);
        await _context.SaveChangesAsync();

        var resolver = new SegmentFilterResolver(_context);

        // Act — user 2 tries to resolve user 1's saved search
        var result = await resolver.LoadSegmentFilterAsync(userId: 2, savedSearchId: savedSearch.Id);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task LoadSegmentFilterAsync_NonExistentId_ReturnsNull()
    {
        // Arrange
        var resolver = new SegmentFilterResolver(_context);

        // Act
        var result = await resolver.LoadSegmentFilterAsync(userId: 1, savedSearchId: 9999);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task LoadSegmentFilterAsync_InactiveSearch_ReturnsNull()
    {
        // Arrange
        var savedSearch = new SavedSearch
        {
            Id = 1,
            UserId = 1,
            Name = "Inactive Search",
            IsActive = false,
            Make = "Catalina",
            Model = "315",
            MinPrice = 80000m
        };
        _context.SavedSearches.Add(savedSearch);
        await _context.SaveChangesAsync();

        var resolver = new SegmentFilterResolver(_context);

        // Act — correct owner but search is soft-deleted
        var result = await resolver.LoadSegmentFilterAsync(userId: 1, savedSearchId: savedSearch.Id);

        // Assert
        Assert.Null(result);
    }
}
