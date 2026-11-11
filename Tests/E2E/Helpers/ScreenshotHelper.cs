using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.Helpers;

/// <summary>
/// Provides screenshot and video capture utilities for E2E tests.
/// Captures evidence on test failures and supports visual regression testing.
/// </summary>
public class ScreenshotHelper
{
    private readonly string _artifactsPath;
    private readonly bool _captureOnFailure;

    public ScreenshotHelper(string artifactsPath, bool captureOnFailure = true)
    {
        _artifactsPath = artifactsPath;
        _captureOnFailure = captureOnFailure;

        // Ensure directories exist
        Directory.CreateDirectory(Path.Combine(_artifactsPath, "screenshots"));
        Directory.CreateDirectory(Path.Combine(_artifactsPath, "videos"));
        Directory.CreateDirectory(Path.Combine(_artifactsPath, "traces"));
    }

    /// <summary>
    /// Captures a full page screenshot
    /// </summary>
    public async Task<string> CaptureFullPageAsync(IPage page, string testName, string? step = null)
    {
        var fileName = BuildFileName(testName, step, "png");
        var filePath = Path.Combine(_artifactsPath, "screenshots", fileName);

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = filePath,
            FullPage = true
        });

        return filePath;
    }

    /// <summary>
    /// Captures a viewport screenshot (visible area only)
    /// </summary>
    public async Task<string> CaptureViewportAsync(IPage page, string testName, string? step = null)
    {
        var fileName = BuildFileName(testName, step, "png");
        var filePath = Path.Combine(_artifactsPath, "screenshots", fileName);

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = filePath,
            FullPage = false
        });

        return filePath;
    }

    /// <summary>
    /// Captures a screenshot of a specific element
    /// </summary>
    public async Task<string> CaptureElementAsync(ILocator element, string testName, string elementName)
    {
        var fileName = BuildFileName(testName, elementName, "png");
        var filePath = Path.Combine(_artifactsPath, "screenshots", fileName);

        await element.ScreenshotAsync(new LocatorScreenshotOptions
        {
            Path = filePath
        });

        return filePath;
    }

    /// <summary>
    /// Captures a screenshot on test failure
    /// </summary>
    public async Task<string?> CaptureOnFailureAsync(IPage page, string testName, Exception exception)
    {
        if (!_captureOnFailure) return null;

        var fileName = BuildFileName(testName, "FAILED", "png");
        var filePath = Path.Combine(_artifactsPath, "screenshots", fileName);

        try
        {
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = filePath,
                FullPage = true
            });

            // Also save error details
            var errorFileName = BuildFileName(testName, "error", "txt");
            var errorFilePath = Path.Combine(_artifactsPath, "screenshots", errorFileName);
            await File.WriteAllTextAsync(errorFilePath, $"""
                Test: {testName}
                Time: {DateTime.UtcNow:O}
                URL: {page.Url}

                Exception Type: {exception.GetType().FullName}
                Message: {exception.Message}

                Stack Trace:
                {exception.StackTrace}
                """);

            return filePath;
        }
        catch
        {
            // Ignore screenshot failures during error handling
            return null;
        }
    }

    /// <summary>
    /// Captures HTML content of the page for debugging
    /// </summary>
    public async Task<string> CaptureHtmlAsync(IPage page, string testName, string? step = null)
    {
        var fileName = BuildFileName(testName, step, "html");
        var filePath = Path.Combine(_artifactsPath, "screenshots", fileName);

        var content = await page.ContentAsync();
        await File.WriteAllTextAsync(filePath, content);

        return filePath;
    }

    /// <summary>
    /// Captures console logs from the page
    /// </summary>
    public async Task<string> CaptureConsoleLogsAsync(IPage page, string testName, List<string> logs)
    {
        var fileName = BuildFileName(testName, "console", "log");
        var filePath = Path.Combine(_artifactsPath, "screenshots", fileName);

        var content = string.Join(Environment.NewLine, logs.Select((log, i) => $"[{i}] {log}"));
        await File.WriteAllTextAsync(filePath, content);

        return filePath;
    }

    /// <summary>
    /// Sets up console log capture for a page
    /// </summary>
    public List<string> SetupConsoleCapture(IPage page)
    {
        var logs = new List<string>();

        page.Console += (_, msg) =>
        {
            logs.Add($"[{msg.Type}] {msg.Text}");
        };

        page.PageError += (_, error) =>
        {
            logs.Add($"[ERROR] {error}");
        };

        return logs;
    }

    /// <summary>
    /// Saves video recording from a browser context
    /// </summary>
    public async Task<string?> SaveVideoAsync(IPage page, string testName)
    {
        var video = page.Video;
        if (video == null) return null;

        try
        {
            var sourcePath = await video.PathAsync();
            var fileName = BuildFileName(testName, null, "webm");
            var destPath = Path.Combine(_artifactsPath, "videos", fileName);

            // Wait a moment for video to finalize
            await Task.Delay(500);

            if (File.Exists(sourcePath))
            {
                File.Copy(sourcePath, destPath, overwrite: true);
                return destPath;
            }
        }
        catch
        {
            // Video saving failed, ignore
        }

        return null;
    }

    /// <summary>
    /// Captures a comparison screenshot for visual regression testing
    /// </summary>
    public async Task<VisualComparisonResult> CaptureForComparisonAsync(
        IPage page,
        string testName,
        string baselinePath)
    {
        var currentFileName = BuildFileName(testName, "current", "png");
        var currentPath = Path.Combine(_artifactsPath, "screenshots", currentFileName);

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = currentPath,
            FullPage = true
        });

        if (!File.Exists(baselinePath))
        {
            return new VisualComparisonResult
            {
                CurrentPath = currentPath,
                BaselinePath = null,
                HasBaseline = false,
                DiffPercentage = null
            };
        }

        // Note: Actual image comparison would require an image library
        // This is a placeholder for visual regression testing
        return new VisualComparisonResult
        {
            CurrentPath = currentPath,
            BaselinePath = baselinePath,
            HasBaseline = true,
            DiffPercentage = null // Would be calculated by image comparison
        };
    }

    /// <summary>
    /// Creates a timestamp-based filename
    /// </summary>
    private static string BuildFileName(string testName, string? suffix, string extension)
    {
        var sanitizedTestName = SanitizeFileName(testName);
        var timestamp = DateTime.UtcNow.ToString("HHmmss");

        return string.IsNullOrEmpty(suffix)
            ? $"{sanitizedTestName}_{timestamp}.{extension}"
            : $"{sanitizedTestName}_{suffix}_{timestamp}.{extension}";
    }

    /// <summary>
    /// Sanitizes a string for use as a filename
    /// </summary>
    private static string SanitizeFileName(string name)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = new string(name.Select(c => invalidChars.Contains(c) ? '_' : c).ToArray());

        // Truncate if too long
        return sanitized.Length > 100 ? sanitized[..100] : sanitized;
    }
}

/// <summary>
/// Result of a visual comparison between screenshots
/// </summary>
public class VisualComparisonResult
{
    public required string CurrentPath { get; init; }
    public string? BaselinePath { get; init; }
    public bool HasBaseline { get; init; }
    public double? DiffPercentage { get; init; }
    public string? DiffPath { get; init; }

    public bool IsMatch => HasBaseline && (DiffPercentage ?? 100) < 0.1;
}
