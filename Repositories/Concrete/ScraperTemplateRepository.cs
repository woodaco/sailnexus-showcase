using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class ScraperTemplateRepository : GenericRepository<ScraperTemplate>, IScraperTemplateRepository
{
    public ScraperTemplateRepository(SailboatNexusContext context) : base(context)
    {
    }

    public async Task<List<ScraperTemplate>> SearchTemplatesAsync(string? scraperType, bool? isBuiltIn, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _dbSet.AsQueryable();

        if (isBuiltIn.HasValue)
        {
            query = query.Where(t => t.IsBuiltIn == isBuiltIn.Value);
        }

        // EF Core warns (and paging can be unstable) when Skip/Take is used without a deterministic OrderBy.
        // Default to "most recently updated" and then Id for stable ordering.
        query = query
            .OrderByDescending(t => t.UpdatedAt)
            .ThenBy(t => t.Id);

        return await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperTemplate>> GetBuiltInTemplatesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.Where(t => t.IsBuiltIn).ToListAsync(cancellationToken);
    }

    public async Task<int> GetTemplateUsageCountAsync(int templateId, CancellationToken cancellationToken = default)
    {
        return await _context.ScraperConfigurations.CountAsync(c => c.ScraperTemplateId == templateId, cancellationToken);
    }

    public async Task SeedBuiltInTemplatesAsync(CancellationToken cancellationToken = default)
    {
        if (await _dbSet.AnyAsync(t => t.IsBuiltIn, cancellationToken))
            return;

        var templates = new List<ScraperTemplate>
        {
            new ScraperTemplate
            {
                Name = "YachtWorld Basic",
                Description = "Basic YachtWorld scraper for sailboats under $100K",

                ConfigurationJson = @"{""baseUrl"": ""https://www.yachtworld.com/boats-for-sale/type-sail/"", ""selectors"": {""listing"": "".search-result"", ""title"": "".boat-title"", ""price"": "".price""}}",
                IsBuiltIn = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new ScraperTemplate
            {
                Name = "Boats.com Sailboats",
                Description = "Boats.com scraper for sailboat listings",

                ConfigurationJson = @"{""baseUrl"": ""https://www.boats.com/boats-for-sale/sailboat/"", ""selectors"": {""listing"": "".listing-item"", ""title"": "".boat-name"", ""price"": "".price-display""}}",
                IsBuiltIn = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            new ScraperTemplate
            {
                Name = "BoatListings Basic",
                Description = "BoatListings.com basic scraper",

                ConfigurationJson = @"{""baseUrl"": ""https://www.boatlistings.com/view/"", ""selectors"": {""listing"": "".listing-row"", ""title"": "".boat-title"", ""price"": "".asking-price""}}",
                IsBuiltIn = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            }
        };

        await _dbSet.AddRangeAsync(templates);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
