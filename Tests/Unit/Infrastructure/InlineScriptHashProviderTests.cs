using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Infrastructure;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// The provider must allow the inline bootstrap of EVERY shell the backend
/// can serve. The regression these guard: T-0470 moved the SPA fallback
/// from index.html to app.html and the provider kept hashing only
/// index.html, so every client route shipped a CSP that blocked its own
/// bootstrap script and rendered blank.
/// </summary>
public class InlineScriptHashProviderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sn-csp-" + Guid.NewGuid().ToString("N"));

    private string Dist => Path.Combine(_root, "wwwroot", "dist");

    private static string Hash(string script)
        => $"'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script)))}'";

    private void WriteShell(string relative, params string[] inlineScripts)
    {
        var path = Path.Combine(Dist, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var body = string.Concat(inlineScripts.Select(s => $"<script>{s}</script>"));
        File.WriteAllText(path, $"<!doctype html><html><head><script src=\"/x.js\"></script></head><body>{body}</body></html>");
    }

    [Fact]
    public void HashShells_HashesEveryShellNotJustIndex()
    {
        const string theme = "(function setInitialMode(){})();";
        const string indexBoot = "{ __sveltekit_x = { base: new URL('.', location).pathname }; }";
        const string appBoot = "{ __sveltekit_x = { base: '' }; }";
        WriteShell("index.html", theme, indexBoot);
        WriteShell("app.html", theme, appBoot);
        WriteShell(Path.Combine("about", "index.html"), theme);

        var hashes = InlineScriptHashProvider.HashShells(Dist, NullLogger.Instance);

        Assert.Contains(Hash(indexBoot), hashes);
        Assert.Contains(Hash(appBoot), hashes);
        Assert.Contains(Hash(theme), hashes);
    }

    [Fact]
    public void HashShells_DeduplicatesBlocksSharedBetweenShells()
    {
        const string theme = "(function setInitialMode(){})();";
        WriteShell("index.html", theme);
        WriteShell("app.html", theme);

        var hashes = InlineScriptHashProvider.HashShells(Dist, NullLogger.Instance);

        Assert.Single(hashes);
        Assert.Equal(Hash(theme), hashes[0]);
    }

    [Fact]
    public void HashShells_SkipsExternalScripts()
    {
        WriteShell("app.html");

        var hashes = InlineScriptHashProvider.HashShells(Dist, NullLogger.Instance);

        Assert.Empty(hashes);
    }

    [Fact]
    public void HashShells_EmptyDistYieldsNoHashes()
    {
        Directory.CreateDirectory(Dist);

        var hashes = InlineScriptHashProvider.HashShells(Dist, NullLogger.Instance);

        Assert.Empty(hashes);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
