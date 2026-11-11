using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S01 bar: no Stripe.net service is constructed without a client, and
/// nothing reads or writes the process-global <c>StripeConfiguration</c>
/// key/client.
///
/// A parameterless <c>new CustomerService()</c> silently binds to
/// <c>StripeConfiguration.StripeClient</c> — after S01 an unconfigured
/// global client with no key — so it would bypass the injected client (and
/// the simulator) and fail only at run time against live Stripe. The service
/// type list comes from reflection over the Stripe.net assembly (every
/// concrete <c>Stripe.Service</c>), so a service type added by a Stripe.net
/// upgrade is covered without editing this test.
/// </summary>
[Trait("Category", "Architecture")]
public sealed class StripeSeamScanTests
{
    private static readonly string[] ExcludedDirectories =
        ["bin", "obj", "Tests", "node_modules", "frontend", "scraper_service", "Migrations"];

    private static readonly Regex GlobalConfigUse = new(
        @"\bStripeConfiguration\s*\.\s*(ApiKey|StripeClient|ClientId)\b",
        RegexOptions.Compiled);

    public static IReadOnlyList<Type> StripeServiceTypes { get; } = typeof(global::Stripe.Service).Assembly
        .GetExportedTypes()
        .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(global::Stripe.Service).IsAssignableFrom(t))
        // Only the services that CAN be built without a client are a hazard;
        // the namespace groupings (V1Services, BillingService …) have no
        // public parameterless constructor.
        .Where(t => t.GetConstructor(Type.EmptyTypes) != null)
        .ToList();

    [Fact]
    public void Reflection_FindsTheStripeServiceTypes()
    {
        // Guard against a vacuous scan: the reflected set must contain the
        // services the app actually uses, and every one must offer the
        // IStripeClient constructor the seam relies on.
        StripeServiceTypes.Select(t => t.FullName).Should().Contain(new[]
        {
            "Stripe.CustomerService", "Stripe.SubscriptionService", "Stripe.PriceService",
            "Stripe.ProductService", "Stripe.InvoiceService", "Stripe.ChargeService",
            "Stripe.PaymentMethodService", "Stripe.PaymentIntentService", "Stripe.SetupIntentService",
            "Stripe.RefundService", "Stripe.Checkout.SessionService",
        });
        StripeServiceTypes.Should().OnlyContain(
            t => t.GetConstructor(new[] { typeof(global::Stripe.IStripeClient) }) != null,
            "every Stripe.net service that can be built without a client can also be built over an injected one");
        StripeServiceTypes.Count.Should().BeGreaterThan(100, "Stripe.net 47 exposes well over a hundred API services");
    }

    [Theory]
    [InlineData("var s = new CustomerService();")]
    [InlineData("_x ??= new Stripe.Checkout.SessionService( );")]
    [InlineData("var s = new global::Stripe.InvoiceService();")]
    [InlineData("private readonly ChargeService _charges = new();")]
    [InlineData("SubscriptionService subs = new ();")]
    public void Scanner_FlagsParameterlessConstruction(string line)
    {
        FindViolations("Sample.cs", "using Stripe;\n" + line).Should().NotBeEmpty();
    }

    [Theory]
    [InlineData("var s = new CustomerService(_stripeClient);")]
    [InlineData("_x ??= new Stripe.Checkout.SessionService(client);")]
    [InlineData("var m = new Mock<CustomerService>();")]
    [InlineData("var s = new MyCustomerService();")]
    public void Scanner_AllowsClientConstruction(string line)
    {
        FindViolations("Sample.cs", "using Stripe;\n" + line).Should().BeEmpty();
    }

    [Fact]
    public void Scanner_IgnoresSameNamedTypesInFilesThatDoNotImportStripe()
    {
        // e.g. an app type called TokenService; only Stripe-importing files (or
        // Stripe.-qualified names) are in scope.
        FindViolations("Sample.cs", "var s = new TokenService();").Should().BeEmpty();
        FindViolations("Sample.cs", "var s = new Stripe.TokenService();").Should().NotBeEmpty();
    }

    [Fact]
    public void ProductionSource_BuildsEveryStripeServiceOverAClient_AndNeverTouchesGlobalConfig()
    {
        var root = RepoRoot();
        var files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !IsExcluded(Path.GetRelativePath(root, f)))
            .ToList();
        files.Should().Contain(f => f.EndsWith(Path.Combine("Services", "Users", "SubscriptionStripeContext.cs")),
            "the scan must cover the production Stripe wiring");

        var violations = files
            .SelectMany(f => FindViolations(Path.GetRelativePath(root, f), File.ReadAllText(f)))
            .ToList();

        violations.Should().BeEmpty(
            "every Stripe.net service must be built as new XService(stripeClient) over the injected " +
            "IStripeClient, and StripeConfiguration's global key/client must not be used (REFACTOR_PLAN S01)");
    }

    // One alternation over every reflected service name, built once. In a
    // Stripe-importing file the simple (SessionService) and namespace-tail
    // (Checkout.SessionService) spellings count; elsewhere only the
    // Stripe.-qualified spelling can mean a Stripe type.
    private static readonly Regex AnyNameConstruction = BuildConstructionRegex(qualifiedOnly: false);
    private static readonly Regex QualifiedConstruction = BuildConstructionRegex(qualifiedOnly: true);

    private static Regex BuildConstructionRegex(bool qualifiedOnly)
    {
        var spellings = StripeServiceTypes
            .SelectMany(t => qualifiedOnly
                ? new[] { t.FullName! }
                : new[] { t.FullName!, t.FullName!["Stripe.".Length..], t.Name })
            .Distinct()
            .OrderByDescending(n => n.Length)
            .Select(Regex.Escape);
        var names = $@"(?:global::)?(?:{string.Join("|", spellings)})";
        // new X()  |  X field = new()
        return new Regex(
            $@"(?<![\w.<])new\s+{names}\s*\(\s*\)|(?<![\w.<]){names}\s+\w+\s*=\s*new\s*\(\s*\)",
            RegexOptions.Compiled);
    }

    public static IReadOnlyList<string> FindViolations(string relativePath, string source)
    {
        var importsStripe = Regex.IsMatch(source, @"^\s*using\s+(static\s+)?Stripe(\.[A-Za-z.]+)?\s*;", RegexOptions.Multiline);
        var violations = new List<string>();
        var lines = source.Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            var line = StripComment(lines[i]);
            if (GlobalConfigUse.IsMatch(line))
            {
                violations.Add($"{relativePath}:{i + 1}: global StripeConfiguration use: {line.Trim()}");
            }

            var construction = importsStripe ? AnyNameConstruction : QualifiedConstruction;
            foreach (Match m in construction.Matches(line))
            {
                violations.Add($"{relativePath}:{i + 1}: Stripe service built without a client ({m.Value.Trim()}): {line.Trim()}");
            }
        }

        return violations;
    }

    private static string StripComment(string line)
    {
        var idx = line.IndexOf("//", StringComparison.Ordinal);
        return idx >= 0 ? line[..idx] : line;
    }

    private static bool IsExcluded(string relativePath)
    {
        var segments = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return segments.Take(segments.Length - 1)
            .Any(s => s.StartsWith('.') || ExcludedDirectories.Contains(s, StringComparer.Ordinal));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "SailNexus.sln")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("SailNexus.sln not found above the test assembly");
    }
}
