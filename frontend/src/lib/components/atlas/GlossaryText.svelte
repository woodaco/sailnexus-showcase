<script lang="ts">
  /**
   * Takes a plain string and renders it with known glossary terms
   * automatically wrapped in hover-to-define chips. Powers the
   * ambient learning layer — browsing boat specs, listing text, or
   * any other text on the site quietly exposes the user to the
   * glossary and earns XP on long hovers.
   *
   * Implementation: a lookup map built once from the atlas glossary.
   * Tokenizes the input into words and non-words, then maps each
   * word token to either a glossary term chip or a raw text segment.
   */
  import { atlasStore } from '$lib/stores/atlasStore.svelte';
  import GlossaryTermChip from './GlossaryTermChip.svelte';
  import type { GlossaryTermDto } from '$lib/types/atlas';

  interface Props {
    text: string;
    /** Skip rendering chips (fallback for performance-critical slots). */
    disabled?: boolean;
  }

  let { text, disabled = false }: Props = $props();

  const glossary = $derived(atlasStore.glossary);

  // Words that are both common English AND sailing terms — too ambiguous
  // to auto-highlight in free-text contexts like listing descriptions.
  // These terms still exist in the glossary and will highlight when they
  // appear as SPEC VALUES (e.g., a field labeled "Rig Type: Cutter") but
  // not when they appear in running prose.
  const AMBIGUOUS_WORDS = new Set([
    'run', 'running', 'head', 'foot', 'course', 'beam',
    'draft', 'draught', 'port', 'fix', 'bearing', 'heading',
    'heel', 'trim', 'cabin', 'mast', 'boom', 'furl',
    'reef', 'tack', 'sheet', 'luff', 'clew', 'leech',
  ]);

  // Lowercased term → term object lookup, excluding ambiguous short words.
  const lookup = $derived.by(() => {
    const map = new Map<string, GlossaryTermDto>();
    for (const term of glossary) {
      const key = term.term.toLowerCase();
      // Skip ambiguous words — they cause false positives in descriptions
      if (AMBIGUOUS_WORDS.has(key)) continue;
      // Skip very short terms (≤ 3 chars) that are likely false positives
      if (key.length <= 3) continue;
      map.set(key, term);
      for (const alias of term.aliases) {
        const ak = alias.toLowerCase();
        if (AMBIGUOUS_WORDS.has(ak) || ak.length <= 3) continue;
        if (!map.has(ak)) {
          map.set(ak, term);
        }
      }
    }
    return map;
  });

  // Tokenize + match in one pass. Uses String.matchAll (not the
  // stateful regex API) so it's re-runnable without resetting state.
  const segments = $derived.by<Array<
    { kind: 'text'; value: string } | { kind: 'term'; value: string; term: GlossaryTermDto }
  >>(() => {
    if (disabled || !text || lookup.size === 0) {
      return [{ kind: 'text', value: text ?? '' }];
    }

    const pattern = /([A-Za-z][A-Za-z\-']*)|([^A-Za-z]+)/g;
    const result: Array<
      { kind: 'text'; value: string } | { kind: 'term'; value: string; term: GlossaryTermDto }
    > = [];
    const matched = new Set<string>(); // highlight a given term once per blob

    const tokens: Array<{ text: string; isWord: boolean }> = [];
    for (const m of text.matchAll(pattern)) {
      if (m[1]) tokens.push({ text: m[1], isWord: true });
      else if (m[2]) tokens.push({ text: m[2], isWord: false });
    }

    let buffer = '';
    const flushBuffer = () => {
      if (buffer.length > 0) {
        result.push({ kind: 'text', value: buffer });
        buffer = '';
      }
    };

    for (const tok of tokens) {
      if (!tok.isWord) {
        buffer += tok.text;
        continue;
      }
      const key = tok.text.toLowerCase();
      const term = lookup.get(key);
      if (term && !matched.has(term.slug)) {
        matched.add(term.slug);
        flushBuffer();
        result.push({ kind: 'term', value: tok.text, term });
      } else {
        buffer += tok.text;
      }
    }
    flushBuffer();
    return result;
  });
</script>

{#each segments as seg, i (i)}
  {#if seg.kind === 'text'}{seg.value}{:else}<GlossaryTermChip term={seg.term}
    >{seg.value}</GlossaryTermChip
  >{/if}
{/each}
