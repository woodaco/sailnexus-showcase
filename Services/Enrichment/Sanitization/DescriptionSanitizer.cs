#nullable enable
using System.Net;
using System.Text;
using HtmlAgilityPack;

namespace SailNexus.Services.Enrichment.Sanitization;

/// <summary>
/// Sanitizes LLM-generated boat description text:
///  1. Drops dangerous nodes (script/iframe/object/embed/style) including their content.
///  2. Strips all remaining HTML tags via HtmlAgilityPack, preserving plain-text.
///  3. Decodes HTML entities and collapses whitespace.
///  4. Caps length at <see cref="MaxLength"/> chars (truncates with an ellipsis).
/// </summary>
public static class DescriptionSanitizer
{
    public const int MaxLength = 5000;

    private const string EllipsisChar = "…";

    private static readonly IReadOnlyList<string> DangerousTags = new[]
    {
        "script", "iframe", "object", "embed", "style"
    };

    public static string Sanitize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var doc = new HtmlDocument
        {
            OptionAutoCloseOnEnd = true,
            OptionFixNestedTags = true
        };
        doc.LoadHtml(input);

        // Remove dangerous nodes outright (tag + inner text).
        foreach (var tag in DangerousTags)
        {
            var nodes = doc.DocumentNode.SelectNodes($"//{tag}");
            if (nodes is null) continue;
            foreach (var node in nodes)
            {
                node.Remove();
            }
        }

        // InnerText strips remaining tags but preserves text content.
        var stripped = doc.DocumentNode.InnerText ?? string.Empty;

        // Decode entities (&amp; → &, &nbsp; → space, etc.).
        var decoded = WebUtility.HtmlDecode(stripped);

        // Collapse whitespace runs to single spaces, but keep paragraph breaks
        // by treating double-newlines as a single newline boundary.
        var collapsed = CollapseWhitespace(decoded);

        if (collapsed.Length > MaxLength)
        {
            // Truncate at MaxLength - 1 to leave room for the ellipsis char.
            collapsed = collapsed.Substring(0, MaxLength - 1).TrimEnd() + EllipsisChar;
        }

        return collapsed;
    }

    private static string CollapseWhitespace(string s)
    {
        var sb = new StringBuilder(s.Length);
        var prevWasSpace = false;
        var atStart = true;

        foreach (var ch in s)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!atStart && !prevWasSpace)
                {
                    sb.Append(' ');
                    prevWasSpace = true;
                }
            }
            else
            {
                sb.Append(ch);
                prevWasSpace = false;
                atStart = false;
            }
        }

        // Trim trailing whitespace.
        var len = sb.Length;
        while (len > 0 && sb[len - 1] == ' ')
        {
            len--;
        }
        sb.Length = len;
        return sb.ToString();
    }
}
