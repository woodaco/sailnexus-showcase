using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.LlmTemplates;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using System.Linq.Expressions;

namespace SailNexus.Repositories.Concrete
{
    public partial class LlmTemplateRepository
    {

        public async Task<IEnumerable<WebsiteFieldMapping>> GetFieldMappingsAsync(int websiteAnalysisId, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _context.WebsiteFieldMappings
                    .Where(m => m.WebsiteAnalysisId == websiteAnalysisId)
                    .OrderBy(m => m.SailboatField)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving field mappings for analysis {AnalysisId}", websiteAnalysisId);
                throw;
            }
        }

        public async Task<WebsiteFieldMapping> CreateFieldMappingAsync(WebsiteFieldMapping mapping, CancellationToken cancellationToken = default)
        {
            try
            {
                mapping.CreatedAt = DateTime.UtcNow;
                mapping.UpdatedAt = DateTime.UtcNow;

                _context.WebsiteFieldMappings.Add(mapping);
                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Created field mapping for {Field} in analysis {AnalysisId}",
                    mapping.SailboatField, mapping.WebsiteAnalysisId);

                return mapping;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating field mapping for analysis {AnalysisId}", mapping.WebsiteAnalysisId);
                throw;
            }
        }

        public async Task<bool> UpdateFieldMappingsAsync(IEnumerable<WebsiteFieldMapping> mappings, CancellationToken cancellationToken = default)
        {
            try
            {
                foreach (var mapping in mappings)
                {
                    mapping.UpdatedAt = DateTime.UtcNow;
                    _context.Entry(mapping).State = EntityState.Modified;
                }

                var count = await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Updated {Count} field mappings", count);
                return count > 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating field mappings");
                throw;
            }
        }


    }
}
