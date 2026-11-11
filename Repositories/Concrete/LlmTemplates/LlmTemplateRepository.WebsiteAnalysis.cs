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

        public async Task<WebsiteAnalysis?> GetWebsiteAnalysisByDomainAsync(string domain, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _context.WebsiteAnalyses
                    .Include(w => w.FieldMappings)
                    .Include(w => w.GeneratedTemplates)
                    .FirstOrDefaultAsync(w => w.Domain == domain, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving website analysis for domain {Domain}", domain);
                throw;
            }
        }

        public async Task<WebsiteAnalysis?> GetLatestWebsiteAnalysisAsync(string targetUrl, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _context.WebsiteAnalyses
                    .Include(w => w.FieldMappings)
                    .Where(w => w.TargetUrl == targetUrl)
                    .OrderByDescending(w => w.AnalyzedAt)
                    .FirstOrDefaultAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving latest website analysis for URL {Url}", targetUrl);
                throw;
            }
        }

        public async Task<IEnumerable<WebsiteAnalysis>> GetWebsiteAnalysesRequiringReanalysisAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                var cutoffDate = DateTime.UtcNow.AddDays(-30);

                return await _context.WebsiteAnalyses
                    .Where(w => w.RequiresReanalysis ||
                               (w.LastReanalyzedAt == null && w.AnalyzedAt < cutoffDate) ||
                               (w.LastReanalyzedAt != null && w.LastReanalyzedAt < cutoffDate))
                    .OrderBy(w => w.LastReanalyzedAt ?? w.AnalyzedAt)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving website analyses requiring reanalysis");
                throw;
            }
        }

        public async Task<WebsiteAnalysis> CreateWebsiteAnalysisAsync(WebsiteAnalysis analysis, CancellationToken cancellationToken = default)
        {
            try
            {
                analysis.AnalyzedAt = DateTime.UtcNow;

                _context.WebsiteAnalyses.Add(analysis);
                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Created website analysis for domain {Domain} with ID {AnalysisId}",
                    analysis.Domain, analysis.Id);

                return analysis;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating website analysis for domain {Domain}", analysis.Domain);
                throw;
            }
        }

        public async Task<WebsiteAnalysis> UpdateWebsiteAnalysisAsync(WebsiteAnalysis analysis, CancellationToken cancellationToken = default)
        {
            try
            {
                analysis.LastReanalyzedAt = DateTime.UtcNow;
                analysis.ReanalysisCount++;

                _context.Entry(analysis).State = EntityState.Modified;
                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Updated website analysis {AnalysisId} for domain {Domain}",
                    analysis.Id, analysis.Domain);

                return analysis;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating website analysis {AnalysisId}", analysis.Id);
                throw;
            }
        }


    }
}
