<script lang="ts">
  /**
   * Paragraph-aware renderer for boat listing / boat model descriptions.
   *
   * The LLM extraction pipeline writes a single polished `description`
   * field (BoatListing.Description): an LLM-synthesized marketing
   * narrative with paragraph breaks as `\n\n`.
   *
   * Splits the string on `\n\n+` and renders each paragraph as a
   * `<p>` wrapping `<GlossaryText>` so glossary-term hover tooltips
   * keep working inside every paragraph.
   */
  import GlossaryText from '$lib/components/atlas/GlossaryText.svelte';

  interface Props {
    text?: string | null;
    /** Extra classes for the wrapping container (e.g. "line-clamp-4"). */
    class?: string;
  }

  let {
    text,
    class: customClass = '',
  }: Props = $props();

  function toParagraphs(value: string | null | undefined): string[] {
    if (!value) return [];
    return value
      .split(/\n{2,}/)
      .map((p) => p.trim())
      .filter((p) => p.length > 0);
  }

  const paragraphs = $derived(toParagraphs(text));
</script>

{#if paragraphs.length > 0}
  <div class={customClass}>
    {#each paragraphs as para, i (i)}
      <p class="text-neutral-700 dark:text-neutral-300 leading-relaxed{i > 0 ? ' mt-4' : ''}">
        <GlossaryText text={para} />
      </p>
    {/each}
  </div>
{/if}
