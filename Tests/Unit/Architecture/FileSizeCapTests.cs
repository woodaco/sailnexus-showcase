using System.Reflection;
using Xunit;

namespace SailNexus.Tests.Unit.Architecture;

/// <summary>
/// Per-directory line-of-code caps from <c>docs/CLEANUP_CONVENTIONS.md</c>
/// (lines 24-38), enforced by scanning each tracked source file's line
/// count. Files in the hard-coded exemption set (already documented as
/// over-cap in those tables) are skipped; every other file in the directory
/// is asserted under its cap — positive proof the rule is live, not just
/// the exemptions.
/// </summary>
[Trait("Category", "Architecture")]
public class FileSizeCapTests
{
    /// <summary>
    /// Controllers (cap 800, per CLEANUP_CONVENTIONS.md line 30).
    /// </summary>
    private static readonly HashSet<string> ControllersExemptions =
    [
        "Controllers/Semantic/SemanticIntelligenceLearningController.cs",
        "Controllers/Users/AuthController.cs",
        "Controllers/Admin/TestFixturesController.cs",
    ];

    /// <summary>
    /// Managers/Concrete (cap 800, per CLEANUP_CONVENTIONS.md line 28).
    /// </summary>
    private static readonly HashSet<string> ManagersConcreteExemptions =
    [
        "Managers/Concrete/Recommendations/PersonalizedRecommendationManager.cs",
        "Managers/Concrete/UserManager.cs",
        "Managers/Concrete/Configuration/ConfigurationImportExportManager.cs",
        "Managers/Concrete/Semantic/SemanticProductionManager.cs",
    ];

    /// <summary>
    /// Services (cap 800 per CLEANUP_CONVENTIONS.md line 29, excluding
    /// <c>Services/Atlas/SeedContent/*</c> which line 37 exempts as pure
    /// data packs).
    /// </summary>
    private static readonly HashSet<string> ServicesExemptions =
    [
        "Services/Llm/Observability/LlmActivityStreamConsumerService.cs",
        "Services/Llm/Managed/ManagedLlmReconcilerHostedService.cs",
    ];

    /// <summary>
    /// Engines/Concrete (cap 600, per CLEANUP_CONVENTIONS.md line 31).
    /// </summary>
    private static readonly HashSet<string> EnginesConcreteExemptions =
    [
        "Engines/Concrete/DealAnalysisEngine.cs",
        "Engines/Concrete/LLMEngine.cs",
    ];

    /// <summary>
    /// Repositories/Concrete (cap 600, per CLEANUP_CONVENTIONS.md line 32).
    /// </summary>
    private static readonly HashSet<string> RepositoriesConcreteExemptions =
    [
        "Repositories/Concrete/ScheduleRepository.cs",
        "Repositories/Concrete/SemanticClusterItemRepository.cs",
        "Repositories/Concrete/Market/MarketAnalysisRepository.StatsHelpers.cs",
        "Repositories/Concrete/MarketIntelligenceRepository.cs",
    ];

    /// <summary>
    /// Hubs (cap 800, per CLEANUP_CONVENTIONS.md line 33).
    /// </summary>
    private static readonly HashSet<string> HubsExemptions =
    [
        "Hubs/NotificationHub.cs",
    ];

    /// <summary>
    /// Locate the repo root by walking up from the test assembly: the root
    /// is the first ancestor directory containing Program.cs (the .NET
    /// entry point the caps apply to).
    /// </summary>
    private static string GetRepoRoot()
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(
            typeof(FileSizeCapTests).Assembly.Location)!);
        for (var i = 0; i < 10 && dir is not null; i++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Program.cs"))
                && Directory.Exists(Path.Combine(dir.FullName, "Controllers")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException(
            "Could not locate the repo root (a directory containing Program.cs "
            + "and Controllers/) from the test assembly location.");
    }

    /// <summary>
    /// Shared check: every <c>.cs</c> file under <paramref name="directory"/>
    /// must be ≤ <paramref name="cap"/> lines unless its repo-relative path
    /// is in <paramref name="exemptions"/>. Skips paths starting with
    /// <paramref name="skipPrefix"/> if given (used for the
    /// SeedContent-exempt Services scan). Asserts the scan examined at
    /// least one non-exempt file, so an empty scan never passes vacuously.
    /// </summary>
    private static void AssertAllUnderCap(
        string directory,
        int cap,
        HashSet<string> exemptions,
        string? skipPrefix = null)
    {
        var root = GetRepoRoot();
        var searchDir = Path.Combine(root, directory);
        Assert.True(Directory.Exists(searchDir),
            $"Directory '{directory}' not found under repo root {root}.");

        var violations = new List<string>();
        var checkedCount = 0;

        foreach (var file in Directory.EnumerateFiles(searchDir, "*.cs", SearchOption.AllDirectories))
        {
            var relPath = Path.GetRelativePath(root, file)
                .Replace(Path.DirectorySeparatorChar, '/');

            if (skipPrefix is not null && relPath.StartsWith(skipPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            if (exemptions.Contains(relPath))
            {
                continue;
            }

            checkedCount++;
            var lineCount = File.ReadAllLines(file).Length;
            if (lineCount > cap)
            {
                violations.Add($"{relPath} ({lineCount} lines)");
            }
        }

        // Non-vacuity guard: prove the scan actually measured files.
        Assert.True(checkedCount > 0,
            $"Scan of '{directory}' checked zero files — layout probably changed.");

        Assert.True(violations.Count == 0,
            $"{checkedCount} files checked in {directory}; cap {cap}. Violations:\n  - "
            + string.Join("\n  - ", violations));
    }

    // One [Theory] per capped directory group. The directory list is
    // hard-coded from docs/CLEANUP_CONVENTIONS.md lines 28-35.

    public static readonly object?[][] DirectoryCaps =
    [
        new object?[] { "Controllers", 800, ControllersExemptions, null },
        new object?[] { "Managers/Concrete", 800, ManagersConcreteExemptions, null },
        new object?[] { "Services", 800, ServicesExemptions, "Services/Atlas/SeedContent/" },
        new object?[] { "Engines/Concrete", 600, EnginesConcreteExemptions, null },
        new object?[] { "Repositories/Concrete", 600, RepositoriesConcreteExemptions, null },
        new object?[] { "Hubs", 800, HubsExemptions, null },
    ];

    [Theory]
    [MemberData(nameof(DirectoryCaps))]
    public void EveryFile_MustBeUnderItsDirectoriesCap(
        string directory, int cap, HashSet<string> exemptions, string? skipPrefix)
    {
        AssertAllUnderCap(directory, cap, exemptions, skipPrefix);
    }

    [Fact]
    public void ProgramCs_IsExemptPerConventions()
    {
        // Program.cs carries a 120 LOC cap that the same document records
        // as a known pre-existing exception (CLEANUP_CONVENTIONS.md line
        // 34). Exempt unconditionally; assert only that it is found, so
        // the scan's coverage of the entry point is explicit.
        var root = GetRepoRoot();
        Assert.True(File.Exists(Path.Combine(root, "Program.cs")),
            "Program.cs not found at repo root.");
    }

    [Fact]
    public void ServiceCollectionExtensions_IsExemptPerConventions()
    {
        // Extensions/ServiceCollectionExtensions.cs has a 200 LOC cap
        // (CLEANUP_CONVENTIONS.md line 35) but is ~1339 lines today —
        // exempt as documented. Assert only that it is found.
        var root = GetRepoRoot();
        var extPath = Path.Combine(root, "Extensions", "ServiceCollectionExtensions.cs");
        Assert.True(File.Exists(extPath),
            "Extensions/ServiceCollectionExtensions.cs not found at repo root.");
    }
}
