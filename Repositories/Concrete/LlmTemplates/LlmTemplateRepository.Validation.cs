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

        public async Task<LlmTemplateValidationResult> AddValidationResultAsync(LlmTemplateValidationResult result, CancellationToken cancellationToken = default)
        {
            try
            {
                result.ValidatedAt = DateTime.UtcNow;

                _context.LlmTemplateValidationResults.Add(result);

                // Update template statistics
                var template = await _dbSet.FindAsync(result.LlmTemplateId, cancellationToken);
                if (template != null)
                {
                    template.ValidationAttempts++;
                    if (result.WasSuccessful)
                    {
                        template.SuccessfulExtractions++;
                        template.LastSuccessfulExtractionAt = result.ValidatedAt;
                    }
                    else
                    {
                        template.FailedExtractions++;
                        template.LastValidationError = result.ValidationError;
                    }
                    template.LastValidatedAt = result.ValidatedAt;
                    template.UpdatedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Added validation result for template {TemplateId}, Success: {Success}",
                    result.LlmTemplateId, result.WasSuccessful);

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding validation result for template {TemplateId}", result.LlmTemplateId);
                throw;
            }
        }

        public async Task<IEnumerable<LlmTemplateValidationResult>> GetValidationHistoryAsync(int templateId, int limit = 10, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _context.LlmTemplateValidationResults
                    .Where(v => v.LlmTemplateId == templateId)
                    .OrderByDescending(v => v.ValidatedAt)
                    .Take(limit)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving validation history for template {TemplateId}", templateId);
                throw;
            }
        }

        public async Task<LlmTemplateValidationResult?> GetLatestValidationAsync(int templateId, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _context.LlmTemplateValidationResults
                    .Where(v => v.LlmTemplateId == templateId)
                    .OrderByDescending(v => v.ValidatedAt)
                    .FirstOrDefaultAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving latest validation for template {TemplateId}", templateId);
                throw;
            }
        }



        public async Task<LlmTemplateRefinement> AddRefinementAsync(LlmTemplateRefinement refinement, CancellationToken cancellationToken = default)
        {
            try
            {
                refinement.RefinedAt = DateTime.UtcNow;

                _context.LlmTemplateRefinements.Add(refinement);

                // Update template with new refinement
                var template = await _dbSet.FindAsync(refinement.LlmTemplateId, cancellationToken);
                if (template != null)
                {
                    template.ConfidenceScore = refinement.NewConfidenceScore;
                    template.GeneratedTemplateJson = refinement.RefinedTemplateJson;
                    template.Status = LlmTemplateStatus.RequiresRefinement;
                    template.UpdatedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Added refinement iteration {Iteration} for template {TemplateId}",
                    refinement.RefinementIteration, refinement.LlmTemplateId);

                return refinement;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding refinement for template {TemplateId}", refinement.LlmTemplateId);
                throw;
            }
        }

        public async Task<IEnumerable<LlmTemplateRefinement>> GetRefinementHistoryAsync(int templateId, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _context.LlmTemplateRefinements
                    .Where(r => r.LlmTemplateId == templateId)
                    .OrderBy(r => r.RefinementIteration)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving refinement history for template {TemplateId}", templateId);
                throw;
            }
        }

        public async Task<IEnumerable<LlmTemplateRefinement>> GetRefinementsAsync(int templateId, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _context.LlmTemplateRefinements
                    .Where(r => r.LlmTemplateId == templateId)
                    .OrderByDescending(r => r.RefinedAt)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving refinements for template {TemplateId}", templateId);
                throw;
            }
        }

        public async Task<int> GetNextRefinementIterationAsync(int templateId, CancellationToken cancellationToken = default)
        {
            try
            {
                var maxIteration = await _context.LlmTemplateRefinements
                    .Where(r => r.LlmTemplateId == templateId)
                    .MaxAsync(r => (int?)r.RefinementIteration, cancellationToken) ?? 0;

                return maxIteration + 1;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting next refinement iteration for template {TemplateId}", templateId);
                throw;
            }
        }


    }
}
