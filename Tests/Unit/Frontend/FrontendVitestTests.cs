using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using Xunit;
using Xunit.Abstractions;

namespace SailNexus.Tests.Unit.Frontend;

/// <summary>
/// Runs all Vitest frontend tests and reports results individually in VS Test Explorer.
/// Each Vitest test suite appears as a separate test in Test Explorer via [MemberData].
///
/// This works from both VS Test Explorer (click Run) and `dotnet test` by invoking
/// node.exe directly with vitest.mjs — no batch files or PATH-dependent commands.
///
/// Set SKIP_FRONTEND_TESTS=true to skip during backend-only iterations.
/// </summary>
[Trait("Category", "Frontend")]
public class FrontendVitestTests
{
    private readonly ITestOutputHelper _output;
    private static readonly string SolutionDir = FindSolutionDir();
    private static readonly string FrontendDir = Path.Combine(SolutionDir, "frontend");
    private static readonly string JunitXmlPath = Path.Combine(FrontendDir, "test-results", "junit.xml");
    private static readonly Lazy<(int ExitCode, List<TestCaseData> Tests, string DiagnosticInfo)> _vitestResults = new(RunVitest);

    public FrontendVitestTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static string FindSolutionDir()
    {
        // Strategy 1: Walk up from AppContext.BaseDirectory (works from dotnet test and VS)
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SailNexus.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        // Strategy 2: Walk up from current directory
        dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SailNexus.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        // Strategy 3: Try known path
        var knownPath = @"C:\Users\W\source\repos\SailNexus";
        if (File.Exists(Path.Combine(knownPath, "SailNexus.sln")))
            return knownPath;

        // Fallback
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
    }

    /// <summary>
    /// Validates that the Vitest test suite runs successfully as a whole.
    /// This is the primary test - if Vitest runs and all tests pass, this passes.
    /// </summary>
    [Fact]
    [Trait("Category", "Frontend")]
    public void AllFrontendTestsPass()
    {
        if (ShouldSkip) { _output.WriteLine("SKIP_FRONTEND_TESTS is set — skipping"); return; }

        var (exitCode, tests, diagnosticInfo) = _vitestResults.Value;

        _output.WriteLine(diagnosticInfo);

        var totalTests = tests.Count;
        var passedTests = tests.Count(t => t.Passed);
        var failedTests = tests.Count(t => !t.Passed);

        _output.WriteLine($"Frontend Test Results: {passedTests}/{totalTests} passed, {failedTests} failed");

        foreach (var test in tests.Where(t => !t.Passed))
        {
            _output.WriteLine($"FAILED: [{test.Suite}] {test.Name}");
            if (!string.IsNullOrEmpty(test.FailureMessage))
                _output.WriteLine($"  Error: {test.FailureMessage}");
        }

        Assert.True(totalTests > 0,
            $"No frontend tests were discovered. Diagnostics:\n{diagnosticInfo}");
        Assert.Equal(0, failedTests);
        Assert.Equal(0, exitCode);
    }

    /// <summary>
    /// Reports each Vitest test file as an individual test in Test Explorer.
    /// </summary>
    [Theory]
    [Trait("Category", "Frontend")]
    [MemberData(nameof(GetTestSuites))]
    public void FrontendTestSuite(string suiteName, int expectedTests)
    {
        if (ShouldSkip) { _output.WriteLine("SKIP_FRONTEND_TESTS is set — skipping"); return; }

        var (_, tests, diagnosticInfo) = _vitestResults.Value;
        var suiteTests = tests.Where(t => t.Suite == suiteName).ToList();

        _output.WriteLine($"Suite: {suiteName}");
        _output.WriteLine($"Tests: {suiteTests.Count} (expected: {expectedTests})");

        var failures = suiteTests.Where(t => !t.Passed).ToList();
        foreach (var failure in failures)
        {
            _output.WriteLine($"FAILED: {failure.Name}");
            if (!string.IsNullOrEmpty(failure.FailureMessage))
                _output.WriteLine($"  {failure.FailureMessage}");
        }

        if (suiteName == "vitest-not-run")
        {
            Assert.Fail(
                $"Vitest could not be run. Diagnostics:\n{diagnosticInfo}");
        }

        Assert.Empty(failures);
        Assert.True(suiteTests.Count > 0, $"No tests found for suite '{suiteName}'");
    }

    public static IEnumerable<object[]> GetTestSuites()
    {
        var (_, tests, _) = _vitestResults.Value;

        if (tests.Count == 0)
        {
            yield return new object[] { "vitest-not-run", 0 };
            yield break;
        }

        var suites = tests.GroupBy(t => t.Suite)
            .OrderBy(g => g.Key)
            .Select(g => new object[] { g.Key, g.Count() });

        foreach (var suite in suites)
            yield return suite;
    }

    private static bool ShouldSkip =>
        string.Equals(Environment.GetEnvironmentVariable("SKIP_FRONTEND_TESTS"), "true", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Environment.GetEnvironmentVariable("SKIP_FRONTEND_TESTS"), "1", StringComparison.OrdinalIgnoreCase);

    private static (int ExitCode, List<TestCaseData> Tests, string DiagnosticInfo) RunVitest()
    {
        var tests = new List<TestCaseData>();
        var diag = new List<string>();

        diag.Add($"SolutionDir: {SolutionDir}");
        diag.Add($"FrontendDir: {FrontendDir}");
        diag.Add($"FrontendDir exists: {Directory.Exists(FrontendDir)}");
        diag.Add($"JunitXmlPath: {JunitXmlPath}");
        diag.Add($"AppContext.BaseDirectory: {AppContext.BaseDirectory}");
        diag.Add($"CurrentDirectory: {Directory.GetCurrentDirectory()}");

        if (!Directory.Exists(FrontendDir))
        {
            diag.Add("ERROR: Frontend directory not found!");
            return (-1, tests, string.Join("\n", diag));
        }

        // Delete stale junit.xml to ensure fresh results — never use cached data
        if (File.Exists(JunitXmlPath))
        {
            try
            {
                File.Delete(JunitXmlPath);
                diag.Add("Deleted stale junit.xml");
            }
            catch (Exception ex)
            {
                diag.Add($"WARNING: Could not delete stale junit.xml: {ex.Message}");
            }
        }

        // Ensure test-results directory exists
        var testResultsDir = Path.GetDirectoryName(JunitXmlPath)!;
        if (!Directory.Exists(testResultsDir))
        {
            Directory.CreateDirectory(testResultsDir);
            diag.Add($"Created directory: {testResultsDir}");
        }

        // Find node.exe (absolute path — no PATH dependency)
        var nodePath = FindNodePath();
        if (nodePath == null)
        {
            diag.Add($"ERROR: node not found in any known location (platform: {RuntimeInformation.OSDescription})");
            return (-1, tests, string.Join("\n", diag));
        }
        diag.Add($"node: {nodePath}");

        // Find vitest.mjs (the actual entry point, bypasses batch file wrappers)
        var vitestMjs = Path.Combine(FrontendDir, "node_modules", "vitest", "vitest.mjs");
        if (!File.Exists(vitestMjs))
        {
            diag.Add($"ERROR: vitest.mjs not found at: {vitestMjs}");
            diag.Add("Have you run 'npm install' in the frontend/ directory?");
            return (-1, tests, string.Join("\n", diag));
        }
        diag.Add($"vitest.mjs: {vitestMjs}");

        // Build process: node.exe <vitest.mjs> run
        var psi = new ProcessStartInfo
        {
            FileName = nodePath,
            Arguments = $"\"{vitestMjs}\" run",
            WorkingDirectory = FrontendDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        // Set up environment so vitest/node can find everything
        var nodeDir = Path.GetDirectoryName(nodePath)!;
        var nodeBinDir = Path.Combine(FrontendDir, "node_modules", ".bin");
        var currentPath = psi.Environment.ContainsKey("PATH") ? psi.Environment["PATH"] : "";
        var pathSep = Path.PathSeparator; // ';' on Windows, ':' on Linux/macOS
        psi.Environment["PATH"] = $"{nodeDir}{pathSep}{nodeBinDir}{pathSep}{currentPath}";
        psi.Environment["NODE_PATH"] = Path.Combine(FrontendDir, "node_modules");
        // Signal CI mode so Vitest skips interactive features and optimizes output
        psi.Environment["CI"] = "true";

        diag.Add($"PATH prepended: {nodeDir}{pathSep}{nodeBinDir}");
        diag.Add("Running: node vitest.mjs run");

        try
        {
            return ExecuteProcess(psi, tests, diag);
        }
        catch (Exception ex)
        {
            diag.Add($"Execution failed: {ex.Message}");
            return (-1, tests, string.Join("\n", diag));
        }
    }

    private static (int ExitCode, List<TestCaseData> Tests, string DiagnosticInfo) ExecuteProcess(
        ProcessStartInfo psi, List<TestCaseData> tests, List<string> diag)
    {
        using var process = Process.Start(psi);
        if (process == null)
        {
            diag.Add("ERROR: Process.Start returned null");
            return (-1, tests, string.Join("\n", diag));
        }

        // Read stdout/stderr asynchronously to prevent deadlock
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        var exited = process.WaitForExit(600_000); // 10 minute timeout (CI runners are slower)
        if (!exited)
        {
            diag.Add("ERROR: Process timed out after 10 minutes");
            try { process.Kill(entireProcessTree: true); } catch { }
            return (-1, tests, string.Join("\n", diag));
        }

        var exitCode = process.ExitCode;
        var stdout = stdoutTask.Result;
        var stderr = stderrTask.Result;

        diag.Add($"Process exit code: {exitCode}");

        // Log stderr (up to 2000 chars — vitest errors were being truncated at 500)
        if (!string.IsNullOrEmpty(stderr))
        {
            var stderrTrimmed = stderr.Length > 2000 ? stderr[..2000] + "..." : stderr;
            diag.Add($"Stderr ({stderr.Length} chars): {stderrTrimmed.Trim()}");
        }

        // Log stdout tail (last 500 chars has the vitest summary)
        if (!string.IsNullOrEmpty(stdout))
        {
            var tail = stdout.Length > 500 ? stdout[^500..] : stdout;
            diag.Add($"Stdout tail ({stdout.Length} chars total): {tail.Trim()}");
        }

        // Parse JUnit XML
        if (File.Exists(JunitXmlPath))
        {
            tests = ParseJunitXml(JunitXmlPath);
            diag.Add($"Parsed {tests.Count} tests from JUnit XML");
        }
        else
        {
            diag.Add($"WARNING: JUnit XML not found at {JunitXmlPath} after running vitest");
            if (exitCode != 0)
                diag.Add("Vitest likely failed before producing output — check stderr above");
        }

        return (exitCode, tests, string.Join("\n", diag));
    }

    private static bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    private static string? FindNodePath()
    {
        if (IsWindows)
        {
            var candidates = new[]
            {
                @"C:\Program Files\nodejs\node.exe",
                @"C:\Program Files (x86)\nodejs\node.exe",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs", "node.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "nodejs", "node.exe"),
            };

            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate))
                    return candidate;
            }

            // Check nvm-windows locations
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var nvmDir = Path.Combine(appData, "nvm");
            if (Directory.Exists(nvmDir))
            {
                try
                {
                    var nvmSymlink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs", "node.exe");
                    if (File.Exists(nvmSymlink))
                        return nvmSymlink;

                    var versionDirs = Directory.GetDirectories(nvmDir, "v*");
                    foreach (var vDir in versionDirs.OrderByDescending(d => d))
                    {
                        var nodeInVersion = Path.Combine(vDir, "node.exe");
                        if (File.Exists(nodeInVersion))
                            return nodeInVersion;
                    }
                }
                catch { }
            }

            // Check Volta location
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var voltaNode = Path.Combine(localAppData, "Volta", "tools", "image", "node");
            if (Directory.Exists(voltaNode))
            {
                try
                {
                    var versionDirs = Directory.GetDirectories(voltaNode);
                    foreach (var vDir in versionDirs.OrderByDescending(d => d))
                    {
                        var nodeInVersion = Path.Combine(vDir, "node.exe");
                        if (File.Exists(nodeInVersion))
                            return nodeInVersion;
                    }
                }
                catch { }
            }
        }
        else
        {
            // Linux/macOS common paths
            var candidates = new[]
            {
                "/usr/bin/node",
                "/usr/local/bin/node",
            };

            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate))
                    return candidate;
            }

            // Check nvm (Linux/macOS): ~/.nvm/versions/node/v*/bin/node
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var nvmDir = Path.Combine(home, ".nvm", "versions", "node");
            if (Directory.Exists(nvmDir))
            {
                try
                {
                    var versionDirs = Directory.GetDirectories(nvmDir, "v*");
                    foreach (var vDir in versionDirs.OrderByDescending(d => d))
                    {
                        var nodeInVersion = Path.Combine(vDir, "bin", "node");
                        if (File.Exists(nodeInVersion))
                            return nodeInVersion;
                    }
                }
                catch { }
            }
        }

        // Last resort: try `which` (Linux/macOS) or `where` (Windows) to find node on PATH
        try
        {
            var findCommand = IsWindows ? "where" : "which";
            var psi = new ProcessStartInfo
            {
                FileName = findCommand,
                Arguments = "node",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc != null)
            {
                var output = proc.StandardOutput.ReadToEnd().Trim();
                proc.WaitForExit(5000);
                if (proc.ExitCode == 0 && !string.IsNullOrEmpty(output))
                {
                    var firstLine = output.Split('\n')[0].Trim();
                    if (File.Exists(firstLine))
                        return firstLine;
                }
            }
        }
        catch { }

        return null;
    }

    private static List<TestCaseData> ParseJunitXml(string xmlPath)
    {
        var results = new List<TestCaseData>();

        try
        {
            var doc = XDocument.Load(xmlPath);
            var testSuites = doc.Descendants("testsuite");

            foreach (var suite in testSuites)
            {
                var suiteName = suite.Attribute("name")?.Value ?? "Unknown";

                foreach (var testCase in suite.Elements("testcase"))
                {
                    var name = testCase.Attribute("name")?.Value ?? "Unknown";
                    var className = testCase.Attribute("classname")?.Value ?? suiteName;
                    var failure = testCase.Element("failure");

                    results.Add(new TestCaseData
                    {
                        Suite = className,
                        Name = name,
                        Passed = failure == null,
                        FailureMessage = failure?.Attribute("message")?.Value ?? failure?.Value
                    });
                }
            }
        }
        catch
        {
            // If XML parsing fails, return empty
        }

        return results;
    }

    public class TestCaseData
    {
        public string Suite { get; set; } = "";
        public string Name { get; set; } = "";
        public bool Passed { get; set; }
        public string? FailureMessage { get; set; }
    }
}
