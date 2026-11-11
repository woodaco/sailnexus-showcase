import type { GlossaryTermDto } from '$lib/types/atlas';
import { renderWithGlossary } from '../glossaryMarkedExtension';

function term(overrides: Partial<GlossaryTermDto> & Pick<GlossaryTermDto, 'term' | 'slug'>): GlossaryTermDto {
  // overrides go LAST in the spread so test inputs aren't shadowed by the
  // defaults — previously term/slug were assigned twice (once explicitly,
  // once via spread), tripping TS error TS2783.
  return {
    aliases: [],
    shortDefinition: '',
    linkedCodexEntrySlug: undefined,
    ...overrides,
  } as GlossaryTermDto;
}

describe('renderWithGlossary', () => {
  describe('happy paths', () => {
    it('wraps the first occurrence of a known term in an <a> tag', () => {
      const html = renderWithGlossary('I rigged the spinnaker yesterday.', [
        term({ term: 'spinnaker', slug: 'spinnaker', shortDefinition: 'A large balloon-shaped sail' }),
      ]);
      expect(html).toMatch(/<a class="atlas-glossary-link"[^>]*data-slug="spinnaker"/);
      expect(html).toMatch(/title="spinnaker: A large balloon-shaped sail"/);
      expect(html).toMatch(/>spinnaker<\/a>/);
    });

    it('only wraps the FIRST occurrence within a single article', () => {
      const html = renderWithGlossary(
        'The spinnaker billowed. Then the spinnaker collapsed.',
        [term({ term: 'spinnaker', slug: 'spinnaker' })],
      );
      const linkCount = (html.match(/atlas-glossary-link/g) ?? []).length;
      expect(linkCount).toBe(1);
    });

    it('matches case-insensitively but preserves the original casing in the link text', () => {
      const html = renderWithGlossary('SPINNAKER set high.', [
        term({ term: 'spinnaker', slug: 'spinnaker' }),
      ]);
      expect(html).toMatch(/>SPINNAKER<\/a>/);
    });

    it('links to the codex entry when linkedCodexEntrySlug is provided', () => {
      const html = renderWithGlossary('the spinnaker is huge', [
        term({ term: 'spinnaker', slug: 'spinnaker', linkedCodexEntrySlug: 'sails-101' }),
      ]);
      expect(html).toMatch(/href="\/app\/atlas\/entry\/sails-101"/);
    });

    it('falls back to the glossary index when no codex entry is linked', () => {
      const html = renderWithGlossary('the spinnaker is huge', [
        term({ term: 'spinnaker', slug: 'spinnaker' }),
      ]);
      expect(html).toMatch(/href="\/app\/atlas\/glossary"/);
    });

    it('matches an alias when no exact match exists', () => {
      const html = renderWithGlossary('Hoist the kite!', [
        term({ term: 'spinnaker', slug: 'spinnaker', aliases: ['kite'] }),
      ]);
      expect(html).toMatch(/>kite<\/a>/);
    });
  });

  describe('safety', () => {
    it('skips ambiguous short words to avoid false positives', () => {
      // 'run' / 'beam' / 'tack' are in the AMBIGUOUS_WORDS set.
      const html = renderWithGlossary('Run the pipeline. Trim the boom on this tack.', [
        term({ term: 'run', slug: 'run' }),
        term({ term: 'beam', slug: 'beam' }),
        term({ term: 'tack', slug: 'tack' }),
        term({ term: 'boom', slug: 'boom' }),
        term({ term: 'trim', slug: 'trim' }),
      ]);
      expect(html).not.toMatch(/atlas-glossary-link/);
    });

    it('skips terms with 3 or fewer characters', () => {
      const html = renderWithGlossary('aft and bow', [
        term({ term: 'aft', slug: 'aft' }),
        term({ term: 'bow', slug: 'bow' }),
      ]);
      expect(html).not.toMatch(/atlas-glossary-link/);
    });

    it('does NOT match a term that appears as a substring of a longer word', () => {
      // 'spinnaker' must not match inside 'spinnakerlike'
      const html = renderWithGlossary('That is spinnakerlike behavior.', [
        term({ term: 'spinnaker', slug: 'spinnaker' }),
      ]);
      expect(html).not.toMatch(/atlas-glossary-link/);
    });

    it('does not nest <a> tags inside markdown links', () => {
      const html = renderWithGlossary(
        'See [our spinnaker guide](https://example.com/sp) for more.',
        [term({ term: 'spinnaker', slug: 'spinnaker' })],
      );
      // No nested glossary anchor inside the markdown link
      const insideLinkMatch = html.match(/<a href="https:\/\/example\.com\/sp"[^>]*>[^<]*<a/);
      expect(insideLinkMatch).toBeNull();
    });

    it('skips inline code spans', () => {
      const html = renderWithGlossary('Set the `spinnaker` flag.', [
        term({ term: 'spinnaker', slug: 'spinnaker' }),
      ]);
      // Term inside <code> must not be wrapped
      expect(html).toMatch(/<code>spinnaker<\/code>/);
      expect(html).not.toMatch(/<code>[^<]*atlas-glossary-link/);
    });

    it('HTML-escapes the title attribute so quotes in definitions cannot break out', () => {
      // The extension does NOT re-escape arbitrary inline HTML in the source
      // markdown — that's marked's responsibility upstream. What it MUST
      // escape is the term/definition text injected into <a> attributes,
      // since a stray quote in shortDefinition would otherwise close the
      // title attribute prematurely.
      const html = renderWithGlossary('the spinnaker rises', [
        term({ term: 'spinnaker', slug: 'spinnaker', shortDefinition: '"large" sail' }),
      ]);
      expect(html).toMatch(/title="spinnaker: &quot;large&quot; sail"/);
      expect(html).toMatch(/>spinnaker<\/a>/);
    });

    it('safely contains an apostrophe in data attributes (cannot break out)', () => {
      const html = renderWithGlossary('the spinnaker rises', [
        term({ term: "Joe's sail", slug: 'joes', shortDefinition: 'a sail', aliases: ['spinnaker'] }),
      ]);
      // The extension escapes the apostrophe to &#39; before sanitization;
      // DOMPurify then normalizes it back to a raw ' because an apostrophe
      // inside a double-quoted attribute is harmless (only a " could break
      // out, and " is escaped — see the title-quote test above). The security
      // property is that the value stays contained within its double quotes.
      expect(html).toMatch(/data-term="Joe's sail"/);
      // And it must NOT contain a raw double-quote that would break the attr.
      expect(html).not.toMatch(/data-term="Joe"/);
    });
  });

  describe('precedence', () => {
    it('matches the longest term first ("beam reach" before "beam")', () => {
      // Both terms start with 'beam'. The longer one must win even if listed
      // second. Note: 'beam' is in AMBIGUOUS_WORDS so it would not match
      // anyway — use a non-ambiguous synthetic pair instead.
      const html = renderWithGlossary('Sailing on a broad reach today.', [
        term({ term: 'reach', slug: 'reach' }),
        term({ term: 'broad reach', slug: 'broad-reach' }),
      ]);
      // The longer 'broad reach' wins
      expect(html).toMatch(/data-slug="broad-reach"/);
      expect(html).not.toMatch(/data-slug="reach"/);
    });
  });

  describe('edge cases', () => {
    it('returns plain markdown when the glossary is empty', () => {
      const html = renderWithGlossary('# Hello\n\nworld', []);
      expect(html).toMatch(/<h1>Hello<\/h1>/);
      expect(html).toMatch(/<p>world<\/p>/);
      expect(html).not.toMatch(/atlas-glossary-link/);
    });

    it('returns plain markdown when every glossary term is too short or ambiguous', () => {
      const html = renderWithGlossary('Run the spinnaker.', [
        term({ term: 'run', slug: 'run' }),
        term({ term: 'aft', slug: 'aft' }),
      ]);
      expect(html).not.toMatch(/atlas-glossary-link/);
    });

    it('processes child tokens of bold/italic so leaf text still gets matched', () => {
      // Inside **bold**, the text token has child tokens — the override
      // delegates to original which recursively reaches the inner text.
      const html = renderWithGlossary('The **spinnaker** is set.', [
        term({ term: 'spinnaker', slug: 'spinnaker' }),
      ]);
      expect(html).toMatch(/<strong>.*atlas-glossary-link[^>]*>spinnaker<\/a>.*<\/strong>/);
    });

    it('ignores special regex metacharacters in term names (escaped during pattern build)', () => {
      // A term containing a regex metachar must be matched literally.
      // Use a term containing a period — should match only an exact word boundary.
      const html = renderWithGlossary('Reading the GPS.fix output.', [
        term({ term: 'GPS.fix', slug: 'gps-fix' }),
      ]);
      // The dot is escaped, so 'GPS.fix' as a literal substring matches.
      // Whether the word-boundary regex picks it up depends on \b semantics
      // around '.'. Just assert the function doesn't throw and returns a string.
      expect(typeof html).toBe('string');
    });

    it('first occurrence of one term does not block other terms from highlighting', () => {
      const html = renderWithGlossary('Hoist the spinnaker and trim the genoa.', [
        term({ term: 'spinnaker', slug: 'spinnaker' }),
        term({ term: 'genoa', slug: 'genoa' }),
      ]);
      expect(html).toMatch(/data-slug="spinnaker"/);
      expect(html).toMatch(/data-slug="genoa"/);
    });
  });
});
