using System.Security.Cryptography;
using System.Text;

namespace SailNexus.Infrastructure;

/// <summary>
/// Computes and caches the SHA-256 CSP hashes of every inline
/// <c>&lt;script&gt;</c> block (no <c>src=</c> attribute) baked into the
/// SvelteKit static SPA shell at build time.
///
/// The SvelteKit <c>adapter-static</c> emits inline bootstrap scripts in
/// EVERY HTML shell it writes under <c>wwwroot/dist</c> at build time —
/// <c>index.html</c> (the prerendered marketing homepage), <c>app.html</c>
/// (the client-rendered fallback shell that <c>MapFallbackToFile</c> serves
/// for <c>/login</c>, <c>/app/**</c>, <c>/admin/**</c> — see T-0470 in
/// Program.cs) and any other prerendered page. Those tags have no
/// <c>nonce</c> attribute (build time has no knowledge of the runtime
/// per-request nonce). To allow them under a strict CSP, the
/// <c>script-src</c> directive must list each inline block's SHA-256 hash
/// (CSP3 spec): <c>script-src 'self' 'nonce-{X}' 'sha256-{base64-hash}'</c>.
///
/// ALL SHELLS, NOT JUST index.html. Each shell's bootstrap script differs
/// (its <c>base</c> and entry-point list are per page), so hashing one
/// file allows exactly that file. When the fallback moved from
/// <c>index.html</c> to <c>app.html</c> this provider kept reading only
/// <c>index.html</c>, and every client route shipped a CSP that blocked
/// its own bootstrap: the browser rendered a blank page with a
/// script-src violation in the console, and every browser-driven E2E
/// scenario timed out waiting for the login form. So this hashes every
/// <c>*.html</c> under <c>wwwroot/dist</c> (recursively — prerendered
/// routes can nest) and de-duplicates: shells share the theme and font
/// bootstrap blocks, and CSP does not need a hash twice.
///
/// This service runs once at backend startup, hashes every inline script
/// it finds, caches the resulting list, and exposes it to
/// <see cref="SecurityHeadersMiddleware"/> which composes the final
/// <c>script-src</c> directive on every response.
///
/// The hashes are stable per-build. A new container image (rebuilt with
/// `compose up --build`) re-instantiates this singleton, which re-reads
/// the file and picks up any new hashes automatically. No manual sync.
/// </summary>
public interface IInlineScriptHashProvider
{
    /// <summary>
    /// Returns the cached CSP source expressions, e.g.
    /// <c>'sha256-AbCdEf...'</c>, ready to be concatenated into a
    /// <c>script-src</c> directive. Empty if the SPA shell wasn't
    /// readable at startup.
    /// </summary>
    IReadOnlyList<string> ScriptSrcHashes { get; }
}

public sealed class InlineScriptHashProvider : IInlineScriptHashProvider
{
    public IReadOnlyList<string> ScriptSrcHashes { get; }

    public InlineScriptHashProvider(IHostEnvironment environment, ILogger<InlineScriptHashProvider> logger)
    {
        var distPath = Path.Combine(environment.ContentRootPath, "wwwroot", "dist");
        if (!Directory.Exists(distPath))
        {
            logger.LogWarning(
                "InlineScriptHashProvider: SPA build output not found at {DistPath}. " +
                "Strict CSP will block any inline scripts the SvelteKit build emits. " +
                "This is expected if the .NET backend started before the frontend image was baked; " +
                "rebuild the backend container after the frontend build to fix.",
                distPath);
            ScriptSrcHashes = Array.Empty<string>();
            return;
        }

        try
        {
            ScriptSrcHashes = HashShells(distPath, logger);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "InlineScriptHashProvider: failed to compute inline-script hashes under {DistPath}. " +
                "Strict CSP will block any inline scripts the SvelteKit build emits.",
                distPath);
            ScriptSrcHashes = Array.Empty<string>();
        }
    }

    /// <summary>
    /// Hashes the inline scripts of every <c>*.html</c> under
    /// <paramref name="distPath"/>, in a stable order (path-sorted, then
    /// document order), de-duplicated on the hash. Exposed for tests.
    /// </summary>
    internal static IReadOnlyList<string> HashShells(string distPath, ILogger logger)
    {
        var shells = Directory.EnumerateFiles(distPath, "*.html", SearchOption.AllDirectories)
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();
        if (shells.Count == 0)
        {
            logger.LogWarning(
                "InlineScriptHashProvider: no *.html shell under {DistPath}; nothing to hash.", distPath);
            return Array.Empty<string>();
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var hashes = new List<string>();
        foreach (var shell in shells)
        {
            // Read the raw bytes — CSP3 hashes the script's literal byte
            // content with no Unicode normalization. Decode as UTF-8 only
            // long enough to find tag boundaries; hash the original bytes.
            var rawBytes = File.ReadAllBytes(shell);
            var html = Encoding.UTF8.GetString(rawBytes);
            var relative = Path.GetRelativePath(distPath, shell);
            var added = 0;
            foreach (var content in ExtractInlineScriptContents(html))
            {
                var hash = SHA256.HashData(Encoding.UTF8.GetBytes(content));
                var hashSource = $"'sha256-{Convert.ToBase64String(hash)}'";
                if (!seen.Add(hashSource)) continue;
                hashes.Add(hashSource);
                added++;

                // Log the first ~80 chars of each hashed block so the
                // operator can spot-check on first deploy that the right
                // scripts were hashed.
                var snippet = content.Length > 80 ? content[..80] + "…" : content;
                snippet = snippet.Replace('\n', ' ').Replace('\r', ' ').Trim();
                logger.LogInformation(
                    "InlineScriptHashProvider: hashed inline <script> in {Shell}: {Hash} (preview: {Snippet})",
                    relative, hashSource, snippet);
            }
            logger.LogInformation(
                "InlineScriptHashProvider: {Shell}: {Added} new inline-script hash(es)", relative, added);
        }

        logger.LogInformation(
            "InlineScriptHashProvider: cached {Count} distinct inline-script hash(es) from {ShellCount} shell(s) under {DistPath}",
            hashes.Count, shells.Count, distPath);
        return hashes;
    }

    /// <summary>
    /// Returns the raw text content of every inline <c>&lt;script&gt;</c>
    /// element in <paramref name="html"/>. Scripts with an <c>src=</c>
    /// attribute are skipped — they're external, not inline, and CSP3
    /// covers them via <c>script-src 'self'</c>.
    ///
    /// Per the HTML5 parsing spec, <c>&lt;script&gt;</c> contents have a
    /// special "raw text" rule: the only sequence that ends the element
    /// is literal <c>&lt;/script</c> followed by a tag-terminating char.
    /// This scanner mirrors that — once inside a script tag we scan for
    /// the first <c>&lt;/script</c> and ignore everything else.
    /// </summary>
    internal static List<string> ExtractInlineScriptContents(string html)
    {
        var results = new List<string>();
        var index = 0;

        while (index < html.Length)
        {
            // Locate the next <script tag opener (case-insensitive).
            var openIdx = IndexOfCaseInsensitive(html, "<script", index);
            if (openIdx < 0) break;

            // Find the end of the opening tag (first '>').
            var tagEndIdx = html.IndexOf('>', openIdx);
            if (tagEndIdx < 0) break;

            var openTag = html.Substring(openIdx, tagEndIdx - openIdx + 1);

            // Skip self-closing or src= scripts (external).
            if (HasSrcAttribute(openTag))
            {
                index = tagEndIdx + 1;
                continue;
            }

            // Body starts after '>'. Find the closing </script (per HTML5
            // raw-text rule, only literal </script ends the element).
            var bodyStart = tagEndIdx + 1;
            var closeIdx = IndexOfCaseInsensitive(html, "</script", bodyStart);
            if (closeIdx < 0) break; // malformed — bail out rather than mis-hash

            var contents = html.Substring(bodyStart, closeIdx - bodyStart);
            results.Add(contents);

            // Move past </script...> for the next iteration.
            var closeTagEnd = html.IndexOf('>', closeIdx);
            index = closeTagEnd < 0 ? html.Length : closeTagEnd + 1;
        }

        return results;
    }

    private static int IndexOfCaseInsensitive(string haystack, string needle, int startIndex)
        => haystack.IndexOf(needle, startIndex, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Lightweight check for an <c>src=</c> attribute inside an opening
    /// <c>&lt;script ...&gt;</c> tag. Matches the literal token
    /// <c>src=</c> preceded by whitespace so it doesn't false-positive on
    /// tag attributes that merely contain the substring.
    /// </summary>
    private static bool HasSrcAttribute(string openTag)
    {
        for (var i = 0; i < openTag.Length - 4; i++)
        {
            if (!char.IsWhiteSpace(openTag[i])) continue;
            if (openTag[i + 1] is 's' or 'S' &&
                openTag[i + 2] is 'r' or 'R' &&
                openTag[i + 3] is 'c' or 'C')
            {
                // Scan past optional whitespace to '=' .
                var j = i + 4;
                while (j < openTag.Length && char.IsWhiteSpace(openTag[j])) j++;
                if (j < openTag.Length && openTag[j] == '=') return true;
            }
        }
        return false;
    }
}
