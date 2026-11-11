using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace SailNexus.Tests.Unit.Configuration;

/// <summary>
/// docs/history/REFACTOR_PLAN.md S00: the Phase-5 walker identities (Free / Pro / Admin)
/// must be admitted by <c>POST /api/auth/dev-session</c> in Development, and
/// only there. The endpoint's allow-list is <c>Autonomy:QaTestUsers</c>,
/// layered exactly as the host layers it: appsettings.json then
/// appsettings.{Environment}.json. Arrays bind BY INDEX, so a Development list
/// that forgot the base entry would silently overwrite it — these tests read
/// the effective, layered value rather than one file.
/// </summary>
[Trait("Category", "Unit")]
public class WalkerIdentityConfigTests
{
    private static readonly string[] Walkers =
    {
        "walker-free@test.local",
        "walker-pro@test.local",
        "walker-admin@test.local",
    };

    private const string BaseQaUser = "autonomy@test.local";

    [Fact]
    public void Development_allow_list_admits_every_walker_and_keeps_the_base_qa_user()
    {
        var allowed = EffectiveQaTestUsers("Development");

        foreach (var walker in Walkers)
        {
            Assert.Contains(walker, allowed, StringComparer.OrdinalIgnoreCase);
        }
        Assert.Contains(BaseQaUser, allowed, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(allowed.Length, allowed.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Testing")]
    public void Walkers_are_never_allow_listed_outside_Development(string environment)
    {
        var allowed = EffectiveQaTestUsers(environment);

        foreach (var walker in Walkers)
        {
            Assert.DoesNotContain(walker, allowed, StringComparer.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Every_allow_listed_address_is_on_the_reserved_test_domain()
    {
        foreach (var email in EffectiveQaTestUsers("Development"))
        {
            Assert.EndsWith("@test.local", email, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Provisioning_script_and_config_name_the_same_walkers()
    {
        var script = File.ReadAllText(Path.Combine(RepoRoot(), "scripts", "dev-walkers.sh"));
        var scripted = Regex.Matches(script, @"^(FREE|PRO|ADMIN)_EMAIL=""([^""]+)""", RegexOptions.Multiline)
            .Select(m => m.Groups[2].Value)
            .ToArray();

        Assert.Equal(Walkers.OrderBy(w => w), scripted.OrderBy(w => w));
        // The SQL role grant is keyed on the admin walker's normalized email.
        Assert.Contains("'WALKER-ADMIN@TEST.LOCAL'", script);
    }

    [Fact]
    public void Walker_session_output_is_gitignored()
    {
        var ignore = File.ReadAllLines(Path.Combine(RepoRoot(), ".gitignore"));
        Assert.Contains(ignore, l => l.Trim() == "dev-data/walkers/");
    }

    private static string[] EffectiveQaTestUsers(string environment)
    {
        var root = RepoRoot();
        var config = new ConfigurationBuilder()
            .SetBasePath(root)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .Build();
        return config.GetSection("Autonomy:QaTestUsers").Get<string[]>() ?? Array.Empty<string>();
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(
            typeof(WalkerIdentityConfigTests).Assembly.Location)!);
        for (var i = 0; i < 10 && dir is not null; i++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Program.cs"))
                && Directory.Exists(Path.Combine(dir.FullName, "Controllers")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException("Could not locate the repo root from the test assembly location.");
    }
}
