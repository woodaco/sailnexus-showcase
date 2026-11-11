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

        public async Task<LlmTemplateMetrics> RecordMetricsAsync(LlmTemplateMetrics metrics, CancellationToken cancellationToken = default)
        {
            try
            {
                metrics.CreatedAt = DateTime.UtcNow;
                metrics.MetricDate = DateTime.UtcNow.Date;

                _context.LlmTemplateMetrics.Add(metrics);
                await _context.SaveChangesAsync(cancellationToken);

                _logger.LogInformation("Recorded metrics for domain {Domain} on {Date}",
                    metrics.Domain, metrics.MetricDate);

                return metrics;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error recording metrics for domain {Domain}", metrics.Domain);
                throw;
            }
        }

        public async Task<IEnumerable<LlmTemplateMetrics>> GetMetricsByDomainAsync(string domain, DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _context.LlmTemplateMetrics
                    .Where(m => m.Domain == domain &&
                               m.MetricDate >= startDate.Date &&
                               m.MetricDate <= endDate.Date)
                    .OrderBy(m => m.MetricDate)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving metrics for domain {Domain}", domain);
                throw;
            }
        }

        public async Task<IEnumerable<LlmTemplateMetrics>> GetMetricsByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
        {
            try
            {
                return await _context.LlmTemplateMetrics
                    .Where(m => m.MetricDate >= startDate.Date && m.MetricDate <= endDate.Date)
                    .OrderBy(m => m.MetricDate)
                    .ThenBy(m => m.Domain)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving metrics for date range {StartDate} to {EndDate}", startDate, endDate);
                throw;
            }
        }

        public async Task<Dictionary<string, decimal>> GetDomainSuccessRatesAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                var results = await _dbSet
                    .Where(t => t.ValidationAttempts > 0)
                    .GroupBy(t => t.Domain)
                    .Select(g => new
                    {
                        Domain = g.Key,
                        SuccessRate = g.Average(t => t.SuccessRate)
                    })
                    .ToDictionaryAsync(x => x.Domain, x => x.SuccessRate, cancellationToken);

                return results;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calculating domain success rates");
                throw;
            }
        }

        public async Task<Dictionary<LlmTemplateStatus, int>> GetTemplateStatusCountsAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                return await _dbSet
                    .GroupBy(t => t.Status)
                    .Select(g => new { Status = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.Status, x => x.Count, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving template status counts");
                throw;
            }
        }


    }
}
