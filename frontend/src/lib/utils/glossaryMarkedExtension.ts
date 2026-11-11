import { marked, Renderer } from 'marked';
import type { Tokens } from 'marked';
import DOMPurify from 'dompurify';
import { browser } from '$app/environment';
import type { GlossaryTermDto } from '$lib/types/atlas';

/**
 * Sanitize the rendered HTML through DOMPurify before mounting (W9-8).
 *
 * The codex body is stored as MDX in the DB and rendered via marked at
 * runtime. Any author/seed content slipping in unsanitized HTML (e.g.
 * `<script>` or `onerror=` attributes) would execute when mounted via
 * `{@html}` — DOMPurify strips that surface entirely.
 *
 * DOMPurify is browser-only; on SSR (the prerenderer runs marketing
 * routes through Node) it has no DOM to sanitize against, so we
 * fall through to the rendered string. The codex reader is itself
 * an authenticated /app route that never prerenders, so this branch
 * only fires for non-renderer call sites.
 */
export function sanitizeAtlasHtml(html: string): string {
  if (!browser) return html;
  return DOMPurify.sanitize(html, {
    ADD_ATTR: ['class', 'data-slug', 'data-term', 'title', 'href'],
    USE_PROFILES: { html: true },
  });
}

/**
 * HTML-escape a string (same transform marked's default text renderer
 * applies to leaf text tokens).
 */
function escapeHtml(s: string): string {
  return s
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

/**
 * Renders markdown with glossary terms automatically highlighted.
 *
 * Each first occurrence of a known sailing term (or alias) in plain
 * text becomes an `<a>` tag with a tooltip title and a link to its
 * codex entry (or the glossary index).
 *
 * Implementation notes for marked v17:
 *  - The `Renderer.text()` method receives a `Tokens.Text | Tokens.Escape`
 *    object. When the token contains child `tokens` (inline markup like
 *    bold/italic) the default implementation calls `parser.parseInline`
 *    recursively, so leaf text nodes still reach our override.
 *  - We override `link()` to set `insideLink` so we never nest `<a>` tags.
 *  - `codespan` and `code` never pass through `text()`, so code blocks are
 *    safe from replacement.
 *  - The lexer does NOT HTML-escape `.text` on tokens — the default
 *    renderer's internal `T()` helper does that. Since we bypass the
 *    default renderer for matched text, we must escape non-match
 *    segments ourselves, while leaving injected `<a>` HTML intact.
 */
// Words that are both common English AND sailing terms — too ambiguous
// to auto-highlight in running prose. They cause false positives like
// "Run the pipeline" being highlighted as the sailing term "run".
const AMBIGUOUS_WORDS = new Set([
  'run', 'running', 'head', 'foot', 'course', 'beam',
  'draft', 'draught', 'port', 'fix', 'bearing', 'heading',
  'heel', 'trim', 'cabin', 'mast', 'boom', 'furl',
  'reef', 'tack', 'sheet', 'luff', 'clew', 'leech',
]);

export function renderWithGlossary(
  mdx: string,
  glossary: GlossaryTermDto[]
): string {
  // Build a lookup map, excluding ambiguous short words that cause
  // false positives in non-sailing text.
  const lookup = new Map<string, GlossaryTermDto>();
  for (const term of glossary) {
    const key = term.term.toLowerCase();
    if (!AMBIGUOUS_WORDS.has(key) && key.length > 3) {
      lookup.set(key, term);
    }
    for (const alias of term.aliases) {
      const ak = alias.toLowerCase();
      if (!AMBIGUOUS_WORDS.has(ak) && ak.length > 3 && !lookup.has(ak)) {
        lookup.set(ak, term);
      }
    }
  }

  if (lookup.size === 0) {
    return sanitizeAtlasHtml(marked.parse(mdx, { async: false }) as string);
  }

  // Sort terms longest-first so "beam reach" matches before "beam".
  const sortedTerms = [...lookup.keys()].sort((a, b) => b.length - a.length);
  const escaped = sortedTerms.map((t) =>
    t.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
  );
  const pattern = new RegExp(`\\b(${escaped.join('|')})\\b`, 'gi');

  // Track which term slugs have already been highlighted (once per article).
  const matched = new Set<string>();

  // Flag to avoid nesting <a> inside <a> (markdown links).
  let insideLink = false;

  const renderer = new Renderer();

  // Stash originals so we can delegate when needed.
  const originalLink = renderer.link.bind(renderer);
  const originalText = renderer.text.bind(renderer);

  renderer.link = function (token: Tokens.Link): string {
    insideLink = true;
    const result = originalLink(token);
    insideLink = false;
    return result;
  };

  renderer.text = function (
    token: Tokens.Text | Tokens.Escape
  ): string {
    // If the token carries child tokens (bold, italic, etc.) the
    // default renderer calls parseInline which will recursively reach
    // leaf text nodes — delegate to the original so children are
    // processed.
    if ('tokens' in token && token.tokens && token.tokens.length > 0) {
      return originalText(token);
    }

    // Inside links we must not inject nested <a> tags — delegate.
    if (insideLink) {
      return originalText(token);
    }

    // Leaf text — split by glossary matches, HTML-escape the gaps,
    // and inject <a> tags for matches.
    const src = token.text;
    const parts: string[] = [];
    let lastIndex = 0;

    // Use an exec loop instead of replace so we can HTML-escape gaps
    // while leaving injected <a> tags as raw HTML.
    // Reset lastIndex in case the regex was used before.
    pattern.lastIndex = 0;
    let m: RegExpExecArray | null;
    while ((m = pattern.exec(src)) !== null) {
      const key = m[0].toLowerCase();
      const term = lookup.get(key);

      if (!term || matched.has(term.slug)) {
        // Not a valid match or already highlighted — treat as plain text.
        continue;
      }
      matched.add(term.slug);

      // Flush the gap before this match (HTML-escaped).
      if (m.index > lastIndex) {
        parts.push(escapeHtml(src.slice(lastIndex, m.index)));
      }

      const href = term.linkedCodexEntrySlug
        ? `/app/atlas/entry/${term.linkedCodexEntrySlug}`
        : `/app/atlas/glossary`;

      const safeDef = escapeHtml(term.shortDefinition || '');
      const safeTerm = escapeHtml(term.term);

      parts.push(
        `<a class="atlas-glossary-link" href="${href}"` +
          ` data-slug="${term.slug}"` +
          ` data-term="${safeTerm}"` +
          ` title="${safeTerm}: ${safeDef}"` +
          `>${escapeHtml(m[0])}</a>`
      );
      lastIndex = m.index + m[0].length;
    }

    // If no matches were injected, delegate to the default renderer
    // (which handles escaping itself).
    if (parts.length === 0) {
      return originalText(token);
    }

    // Flush trailing text.
    if (lastIndex < src.length) {
      parts.push(escapeHtml(src.slice(lastIndex)));
    }

    return parts.join('');
  };

  return sanitizeAtlasHtml(marked.parse(mdx, { renderer, async: false }) as string);
}
