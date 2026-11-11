using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Atlas;
using SailNexus.Managers.Abstract.Atlas;
using SailNexus.Models.Atlas;

namespace SailNexus.Managers.Concrete.Atlas;

/// <inheritdoc/>
public class AtlasPillarManager : IAtlasPillarManager
{
    private readonly SailboatNexusContext _context;
    private readonly IAtlasProgressionWriter _progressionWriter;

    public AtlasPillarManager(
        SailboatNexusContext context,
        IAtlasProgressionWriter progressionWriter)
    {
        _context = context;
        _progressionWriter = progressionWriter;
    }

    public async Task<List<PillarDto>> GetPillarsAsync(
        string? aspNetUserId,
        CancellationToken ct = default)
    {
        var pillars = await _context.AtlasPillars
            .AsNoTracking()
            .OrderBy(p => p.SortOrder)
            .ToListAsync(ct);

        var entryCounts = await _progressionWriter.PillarEntryCountsAsync(ct);
        var topicCounts = await _progressionWriter.PillarTopicCountsAsync(ct);
        var userRollups = await _progressionWriter.PillarUserRollupsAsync(aspNetUserId, ct);

        return pillars.Select(p => _progressionWriter.ToPillarDto(p, entryCounts, topicCounts, userRollups)).ToList();
    }

    public async Task<PillarDto> GetPillarBySlugAsync(
        string pillarSlug,
        string? aspNetUserId,
        CancellationToken ct = default)
    {
        var pillar = await _context.AtlasPillars
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == pillarSlug, ct)
            ?? throw new KeyNotFoundException($"Pillar '{pillarSlug}' not found");

        var entryCounts = await _progressionWriter.PillarEntryCountsAsync(ct);
        var topicCounts = await _progressionWriter.PillarTopicCountsAsync(ct);
        var userRollups = await _progressionWriter.PillarUserRollupsAsync(aspNetUserId, ct);

        return _progressionWriter.ToPillarDto(pillar, entryCounts, topicCounts, userRollups);
    }

    public async Task<List<TopicDto>> GetTopicsAsync(
        string pillarSlug,
        CancellationToken ct = default)
    {
        var pillar = await _context.AtlasPillars
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == pillarSlug, ct)
            ?? throw new KeyNotFoundException($"Pillar '{pillarSlug}' not found");

        var entryCounts = await _context.AtlasCodexEntries
            .Where(e => e.PillarId == pillar.Id && e.Status == CodexStatus.Published)
            .GroupBy(e => e.TopicId)
            .Select(g => new { TopicId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TopicId, x => x.Count, ct);

        var topics = await _context.AtlasTopics
            .AsNoTracking()
            .Where(t => t.PillarId == pillar.Id)
            .OrderBy(t => t.SortOrder)
            .ToListAsync(ct);

        return topics.Select(t => new TopicDto
        {
            Id = t.Id,
            PillarId = t.PillarId,
            PillarSlug = pillar.Slug,
            Slug = t.Slug,
            Name = t.Name,
            Tagline = t.Tagline,
            Description = t.Description,
            IconName = t.IconName,
            SortOrder = t.SortOrder,
            EntryCount = entryCounts.GetValueOrDefault(t.Id, 0),
        }).ToList();
    }
}
