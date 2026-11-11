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

        public override async Task<LlmGeneratedTemplate?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _dbSet
                    .Include(t => t.ValidationResults)
                    .Include(t => t.Refinements)
                    .Include(t => t.PromotedToScraperTemplate)
                    .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving template with ID {TemplateId}", id);
                throw;
            }
        }

        public async Task<LlmGeneratedTemplate?> GetTemplateByDomainAsync(string domain, bool includeInactive = false, CancellationToken cancellationToken = default)
        {
            try
            {
                var query = _dbSet
                    .Include(t => t.ValidationResults)
                    .Include(t => t.Refinements)
                    .Where(t => t.Domain == domain);

                if (!includeInactive)
                {
                    query = query.Where(t => t.IsActive);
                }

                return await query
                    .OrderByDescending(t => t.GeneratedAt)
                    .FirstOrDefaultAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving template for domain {Domain}", domain);
                throw;
            }
        }

        public async Task<IEnumerable<LlmGeneratedTemplate>> GetTemplatesByStatusAsync(LlmTemplateStatus status, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _dbSet
                    .Where(t => t.Status == status)
                    .OrderByDescending(t => t.GeneratedAt)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving templates with status {Status}", status);
                throw;
            }
        }

        public async Task<IEnumerable<LlmGeneratedTemplate>> GetActiveTemplatesAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                return await _dbSet
                    .Where(t => t.IsActive && t.Status == LlmTemplateStatus.ProductionReady)
                    .OrderBy(t => t.Domain)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving active templates");
                throw;
            }
        }

        public async Task<IEnumerable<LlmGeneratedTemplate>> GetTemplatesRequiringValidationAsync(int limit = 10, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _dbSet
                    .Where(t => t.Status == LlmTemplateStatus.ValidationPending ||
                               t.Status == LlmTemplateStatus.Generated ||
                               (t.Status == LlmTemplateStatus.ValidationFailed && t.ValidationAttempts < 3))
                    .OrderBy(t => t.ValidationAttempts)
                    .ThenByDescending(t => t.ConfidenceScore)
                    .Take(limit)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving templates requiring validation");
                throw;
            }
        }

        public async Task<IEnumerable<LlmGeneratedTemplate>> GetTemplatesForRefinementAsync(decimal minSuccessRate = 0.7m, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _dbSet
                    .Where(t => t.IsActive &&
                               t.ValidationAttempts > 5 &&
                               t.SuccessRate < minSuccessRate &&
                               t.Status != LlmTemplateStatus.Deprecated)
                    .OrderBy(t => t.SuccessRate)
                    .ThenByDescending(t => t.ValidationAttempts)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving templates for refinement");
                throw;
            }
        }


        public async Task<bool> ArchiveTemplateAsync(int id, CancellationToken cancellationToken = default)
        {
            try
            {
                var template = await _dbSet.FindAsync(id, cancellationToken);
                if (template == null)
                {
                    return false;
                }

                template.Status = LlmTemplateStatus.Archived;
                template.IsActive = false;
                template.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Archived LLM template {TemplateId}", id);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error archiving template {TemplateId}", id);
                throw;
            }
        }


    }
}
