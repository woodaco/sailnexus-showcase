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

        public async Task<int> PromoteTemplateToProductionAsync(int templateId, CancellationToken cancellationToken = default)
        {
            try
            {
                var template = await _dbSet.FindAsync(templateId, cancellationToken);
                if (template == null)
                {
                    return 0;
                }

                // Create scraper template from LLM template
                var scraperTemplate = new ScraperTemplate
                {
                    Name = $"{template.WebsiteName} Auto-Generated",
                    Description = $"LLM-generated template for {template.Domain}",

                    TargetUrl = template.TargetUrl,
                    ConfigurationJson = template.GeneratedTemplateJson,
                    DifficultyLevel = DTOs.Scrapers.TemplateDifficultyLevel.Medium,
                    IsActive = true,
                    IsBuiltIn = false,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    CreatedBy = "LLM System",
                    Version = "1.0"
                };

                _context.ScraperTemplates.Add(scraperTemplate);
                await _context.SaveChangesAsync(cancellationToken);

                // Update LLM template
                template.PromotedToScraperTemplateId = scraperTemplate.Id;
                template.Status = LlmTemplateStatus.Promoted;
                template.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Promoted LLM template {TemplateId} to production scraper template {ScraperConfigurationId}",
                    templateId, scraperTemplate.Id);

                return scraperTemplate.Id;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error promoting template {TemplateId} to production", templateId);
                throw;
            }
        }

        public async Task<int> BulkUpdateTemplateStatusAsync(Expression<Func<LlmGeneratedTemplate, bool>> predicate, LlmTemplateStatus newStatus, CancellationToken cancellationToken = default)
        {
            try
            {
                var templates = await _dbSet
                    .Where(predicate)
                    .ToListAsync(cancellationToken);

                foreach (var template in templates)
                {
                    template.Status = newStatus;
                    template.UpdatedAt = DateTime.UtcNow;
                }

                var count = await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Bulk updated {Count} templates to status {Status}", count, newStatus);
                return count;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error bulk updating template status to {Status}", newStatus);
                throw;
            }
        }

        public async Task<int> CleanupOldTemplatesAsync(DateTime cutoffDate, CancellationToken cancellationToken = default)
        {
            try
            {
                var templatesToDelete = await _dbSet
                    .Where(t => t.Status == LlmTemplateStatus.Archived && t.UpdatedAt < cutoffDate)
                    .ToListAsync(cancellationToken);

                _dbSet.RemoveRange(templatesToDelete);
                var count = await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Cleaned up {Count} old templates before {CutoffDate}", count, cutoffDate);
                return count;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cleaning up old templates before {CutoffDate}", cutoffDate);
                throw;
            }
        }



        public async Task<IEnumerable<LlmGeneratedTemplate>> SearchTemplatesAsync(
            string? searchTerm = null,
            string? domain = null,
            LlmTemplateStatus? status = null,
            decimal? minConfidenceScore = null,
            bool? requiresReview = null,
            int skip = 0,
            int take = 20,
            string orderBy = "GeneratedAt",
            bool descending = true, CancellationToken cancellationToken = default)
        {
            try
            {
                var query = _dbSet.AsQueryable();

                if (!string.IsNullOrWhiteSpace(searchTerm))
                {
                    query = query.Where(t => t.Domain.Contains(searchTerm) ||
                                           t.WebsiteName.Contains(searchTerm) ||
                                           t.TargetUrl.Contains(searchTerm));
                }

                if (!string.IsNullOrWhiteSpace(domain))
                {
                    query = query.Where(t => t.Domain == domain);
                }

                if (status.HasValue)
                {
                    query = query.Where(t => t.Status == status.Value);
                }

                if (minConfidenceScore.HasValue)
                {
                    query = query.Where(t => t.ConfidenceScore >= minConfidenceScore.Value);
                }

                if (requiresReview.HasValue)
                {
                    query = query.Where(t => t.RequiresHumanReview == requiresReview.Value);
                }

                // Dynamic ordering
                query = orderBy.ToLower() switch
                {
                    "domain" => descending ? query.OrderByDescending(t => t.Domain) : query.OrderBy(t => t.Domain),
                    "confidencescore" => descending ? query.OrderByDescending(t => t.ConfidenceScore) : query.OrderBy(t => t.ConfidenceScore),
                    "successrate" => descending ? query.OrderByDescending(t => t.SuccessRate) : query.OrderBy(t => t.SuccessRate),
                    "status" => descending ? query.OrderByDescending(t => t.Status) : query.OrderBy(t => t.Status),
                    _ => descending ? query.OrderByDescending(t => t.GeneratedAt) : query.OrderBy(t => t.GeneratedAt)
                };

                return await query
                    .Skip(skip)
                    .Take(take)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching templates with criteria");
                throw;
            }
        }



        public async Task<Dictionary<string, object>> GetTemplatePerformanceStatsAsync(int templateId)
        {
            try
            {
                var template = await GetByIdAsync(templateId);
                if (template == null)
                {
                    return new Dictionary<string, object>();
                }

                var validations = await GetValidationHistoryAsync(templateId, 100);
                var avgExtractionTime = validations.Any() ? validations.Average(v => v.ProcessingDuration.TotalMilliseconds) : 0;
                var avgDataQuality = validations.Any() ? validations.Average(v => v.DataQualityScore) : 0;

                return new Dictionary<string, object>
                {
                    ["TemplateId"] = templateId,
                    ["Domain"] = template.Domain,
                    ["SuccessRate"] = template.SuccessRate,
                    ["TotalValidations"] = template.ValidationAttempts,
                    ["SuccessfulExtractions"] = template.SuccessfulExtractions,
                    ["FailedExtractions"] = template.FailedExtractions,
                    ["AverageExtractionTimeMs"] = avgExtractionTime,
                    ["AverageDataQualityScore"] = avgDataQuality,
                    ["LastValidated"] = template.LastValidatedAt,
                    ["LastSuccessful"] = template.LastSuccessfulExtractionAt,
                    ["Status"] = template.Status.ToString(),
                    ["ConfidenceScore"] = template.ConfidenceScore
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving performance stats for template {TemplateId}", templateId);
                throw;
            }
        }

        public async Task<IEnumerable<dynamic>> GetTopPerformingTemplatesAsync(int limit = 10, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _dbSet
                    .Where(t => t.ValidationAttempts > 10 && t.IsActive)
                    .OrderByDescending(t => t.SuccessRate)
                    .ThenByDescending(t => t.ConfidenceScore)
                    .Select(t => new
                    {
                        t.Id,
                        t.Domain,
                        t.WebsiteName,
                        t.SuccessRate,
                        t.ConfidenceScore,
                        t.ValidationAttempts,
                        t.SuccessfulExtractions,
                        t.Status,
                        t.LastSuccessfulExtractionAt
                    })
                    .Take(limit)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving top performing templates");
                throw;
            }
        }

        public async Task<IEnumerable<dynamic>> GetFailingTemplatesAsync(decimal maxSuccessRate = 0.5m, int limit = 10, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _dbSet
                    .Where(t => t.ValidationAttempts > 5 &&
                               t.SuccessRate < maxSuccessRate &&
                               t.IsActive &&
                               t.Status != LlmTemplateStatus.Deprecated)
                    .OrderBy(t => t.SuccessRate)
                    .ThenByDescending(t => t.ValidationAttempts)
                    .Select(t => new
                    {
                        t.Id,
                        t.Domain,
                        t.WebsiteName,
                        t.SuccessRate,
                        t.ConfidenceScore,
                        t.ValidationAttempts,
                        t.FailedExtractions,
                        t.LastValidationError,
                        t.Status,
                        t.LastValidatedAt
                    })
                    .Take(limit)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving failing templates");
                throw;
            }
        }



        public async Task<bool> TemplateExistsAsync(string domain, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _dbSet
                    .AnyAsync(t => t.Domain == domain && t.IsActive, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking if template exists for domain {Domain}", domain);
                throw;
            }
        }

        public async Task<int> GetTemplateCountAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                return await _dbSet.CountAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting template count");
                throw;
            }
        }

        public async Task<DateTime?> GetLastGenerationTimeAsync(string domain, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _dbSet
                    .Where(t => t.Domain == domain)
                    .MaxAsync(t => (DateTime?)t.GeneratedAt, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting last generation time for domain {Domain}", domain);
                throw;
            }
        }

    }
}
