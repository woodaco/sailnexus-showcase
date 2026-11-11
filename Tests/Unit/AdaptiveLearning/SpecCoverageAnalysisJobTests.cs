using System.Linq;
using SailNexus.Jobs;
using Xunit;
using Proj = SailNexus.Jobs.SpecCoverageAnalysisJob.ListingSpecProjection;

namespace SailNexus.Tests.Unit.AdaptiveLearning;

/// <summary>
/// Pure-logic tests for the spec-coverage analyzer: host extraction,
/// population predicates, and the present-but-inconsistent gap rule that
/// drives PROMPT_HINT proposals.
/// </summary>
public class SpecCoverageAnalysisJobTests
{
    [Theory]
    [InlineData("https://www.yachtworld.com/boat/123", "yachtworld.com")]
    [InlineData("https://boattrader.com/listing/9", "boattrader.com")]
    [InlineData("not-a-url", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ExtractHost_normalizes_or_rejects(string? url, string? expected)
    {
        Assert.Equal(expected, SpecCoverageAnalysisJob.ExtractHost(url));
    }

    [Fact]
    public void IsPopulated_treats_null_and_nonpositive_numbers_as_missing()
    {
        Assert.True(SpecCoverageAnalysisJob.IsPopulated(new Proj { Draft = 5.5m }, "draft"));
        Assert.False(SpecCoverageAnalysisJob.IsPopulated(new Proj { Draft = 0m }, "draft"));
        Assert.False(SpecCoverageAnalysisJob.IsPopulated(new Proj { Draft = null }, "draft"));
        Assert.True(SpecCoverageAnalysisJob.IsPopulated(new Proj { RigType = "sloop" }, "rig_type"));
        Assert.False(SpecCoverageAnalysisJob.IsPopulated(new Proj { RigType = "  " }, "rig_type"));
    }

    [Fact]
    public void ComputeGaps_flags_only_present_but_inconsistent_specs()
    {
        // 10 listings on one host: draft filled on 4/10 (40% — a gap),
        // beam filled on 10/10 (well-covered — not a gap),
        // displacement filled on 0/10 (genuinely absent — not a gap).
        var items = Enumerable.Range(0, 10).Select(i => new Proj
        {
            Url = "https://www.example.com/boat/" + i,
            Draft = i < 4 ? 6.0m : (decimal?)null,
            Beam = 12.0m,
            Displacement = null,
        }).ToList();

        var byHost = SpecCoverageAnalysisJob.GroupByHost(items);
        Assert.Single(byHost);
        Assert.True(byHost.ContainsKey("example.com"));

        var gaps = SpecCoverageAnalysisJob.ComputeGaps(byHost, minSample: 8, low: 0.10, high: 0.85);

        Assert.Contains(gaps, g => g.Field == "draft");
        Assert.DoesNotContain(gaps, g => g.Field == "beam");          // fully covered
        Assert.DoesNotContain(gaps, g => g.Field == "displacement");  // never present

        var draft = gaps.First(g => g.Field == "draft");
        Assert.Equal(0.4, draft.FillRate, 3);
        Assert.Equal(10, draft.Sample);
        Assert.Equal("example.com", draft.Host);
    }

    [Fact]
    public void ComputeGaps_skips_hosts_below_min_sample()
    {
        var items = Enumerable.Range(0, 3).Select(i => new Proj
        {
            Url = "https://small.com/b/" + i,
            Draft = i == 0 ? 6m : (decimal?)null,
        }).ToList();

        var byHost = SpecCoverageAnalysisJob.GroupByHost(items);
        var gaps = SpecCoverageAnalysisJob.ComputeGaps(byHost, minSample: 8, low: 0.10, high: 0.85);

        Assert.Empty(gaps);
    }
}
