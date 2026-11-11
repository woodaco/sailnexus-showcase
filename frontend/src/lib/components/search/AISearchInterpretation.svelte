<script lang="ts">
  import { X, Sparkles } from '@lucide/svelte';
  import type { ExtractedSearchFiltersView } from '$lib/services/apiService';

  /**
   * AISearchInterpretation — shows the LLM's interpretation of a natural-language search
   * as a row of editable chips under the search bar. Clicking the × on a chip removes
   * that extracted field from the search, and the parent is expected to re-run the search
   * with the removed field name added to `excludedExtractedFields` on the request.
   *
   * This is the transparency surface that turns AI search from a black box into a
   * collaboration: users see exactly how their query was parsed and can override anything.
   */

  interface Chip {
    /**
     * Field name matching a property on ExtractedSearchFilters. Used when the user clicks ×
     * so the parent knows which field to add to excludedExtractedFields.
     */
    field: string;
    label: string;
  }

  let {
    extractedFilters,
    confidence = 0,
    onRemove
  }: {
    extractedFilters: ExtractedSearchFiltersView | undefined;
    confidence?: number;
    onRemove: (field: string) => void;
  } = $props();

  /** Format a number as a compact USD string: 200000 → "$200k", 1500000 → "$1.5M". */
  function formatPrice(n: number): string {
    if (n >= 1_000_000) return `$${(n / 1_000_000).toFixed(n % 1_000_000 === 0 ? 0 : 1)}M`;
    if (n >= 1_000) return `$${Math.round(n / 1_000)}k`;
    return `$${n}`;
  }

  const chips = $derived.by<Chip[]>(() => {
    const f = extractedFilters;
    if (!f) return [];
    const out: Chip[] = [];

    // Price range — single chip when both bounds present, else separate
    if (f.minPrice != null && f.maxPrice != null) {
      out.push({ field: 'MaxPrice', label: `${formatPrice(f.minPrice)}–${formatPrice(f.maxPrice)}` });
    } else if (f.maxPrice != null) {
      out.push({ field: 'MaxPrice', label: `Under ${formatPrice(f.maxPrice)}` });
    } else if (f.minPrice != null) {
      out.push({ field: 'MinPrice', label: `Over ${formatPrice(f.minPrice)}` });
    }

    // Length range
    if (f.minLength != null && f.maxLength != null) {
      out.push({ field: 'MaxLength', label: `${f.minLength}–${f.maxLength} ft` });
    } else if (f.maxLength != null) {
      out.push({ field: 'MaxLength', label: `Under ${f.maxLength} ft` });
    } else if (f.minLength != null) {
      out.push({ field: 'MinLength', label: `Over ${f.minLength} ft` });
    }

    // Year range
    if (f.minYear != null && f.maxYear != null) {
      out.push({ field: 'MaxYear', label: `${f.minYear}–${f.maxYear}` });
    } else if (f.maxYear != null) {
      out.push({ field: 'MaxYear', label: `Before ${f.maxYear}` });
    } else if (f.minYear != null) {
      out.push({ field: 'MinYear', label: `After ${f.minYear}` });
    }

    // Multi-value lists — one chip per value so users can surgically remove individual items.
    // Removing any one of them drops the whole field (simpler backend contract); if users
    // need per-item removal we can extend ExcludedExtractedFields to "Makes:Hunter" syntax later.
    for (const make of f.makes ?? []) {
      out.push({ field: 'Makes', label: make });
    }
    for (const type of f.boatTypes ?? []) {
      out.push({ field: 'BoatTypes', label: capitalize(type) });
    }
    for (const material of f.hullMaterials ?? []) {
      out.push({ field: 'HullMaterials', label: capitalize(material) });
    }
    for (const rig of f.rigTypes ?? []) {
      out.push({ field: 'RigTypes', label: capitalize(rig) });
    }
    for (const keel of f.keelTypes ?? []) {
      out.push({ field: 'KeelTypes', label: `${capitalize(keel)} keel` });
    }
    for (const condition of f.condition ?? []) {
      out.push({ field: 'Condition', label: capitalize(condition) });
    }

    // Locations
    for (const loc of f.locations ?? []) {
      if (!loc?.value) continue;
      out.push({ field: 'Locations', label: `Near ${loc.value}` });
    }

    // Features
    for (const feat of f.features ?? []) {
      if (!feat?.feature) continue;
      out.push({ field: 'Features', label: feat.feature });
    }

    // Intended use
    if (f.intendedUse && f.intendedUse.trim()) {
      out.push({ field: 'IntendedUse', label: capitalize(f.intendedUse) });
    }

    return out;
  });

  function capitalize(s: string | undefined | null): string {
    if (!s) return '';
    const t = s.trim();
    return t.charAt(0).toUpperCase() + t.slice(1);
  }

  /**
   * Confidence band: backend returns an integer 0-100 (see
   * BoatListingsManager.ComputeDynamicWeight). Bands per spec T-0158:
   *   >= 80   high   (green)
   *   60-79   medium (amber)
   *   <  60   low    (red, with refinement hint)
   */
  type ConfidenceBand = 'high' | 'medium' | 'low';

  const confidenceBand = $derived<ConfidenceBand>(
    confidence >= 80 ? 'high' : confidence >= 60 ? 'medium' : 'low'
  );

  const confidenceLabel = $derived(
    `AI interpreted with ${Math.round(confidence)}% confidence`
  );

  const confidenceTooltip =
    'How confident the AI is that it correctly understood your search. Based on how cleanly your query mapped to known fields (price, length, make, etc.). Below 60% means the result may miss your intent — try refining.';

  const confidenceClasses = $derived(
    confidenceBand === 'high'
      ? 'bg-emerald-100 dark:bg-emerald-900/40 border-emerald-300 dark:border-emerald-700/60 text-emerald-800 dark:text-emerald-200'
      : confidenceBand === 'medium'
        ? 'bg-amber-100 dark:bg-amber-900/40 border-amber-300 dark:border-amber-700/60 text-amber-800 dark:text-amber-200'
        : 'bg-red-100 dark:bg-red-900/40 border-red-300 dark:border-red-700/60 text-red-800 dark:text-red-200'
  );
</script>

{#if chips.length > 0}
  <div
    class="flex flex-wrap items-center gap-2 px-1 py-2 text-sm"
    data-testid="ai-search-interpretation"
  >
    <span class="inline-flex items-center gap-1.5 text-xs font-medium text-slate-500 dark:text-slate-400">
      <Sparkles class="w-3.5 h-3.5 text-purple-500" />
      Interpreted as:
    </span>

    {#each chips as chip (chip.field + chip.label)}
      <button
        type="button"
        onclick={() => onRemove(chip.field)}
        class="group inline-flex items-center gap-1 px-2.5 py-1 rounded-full bg-purple-100 dark:bg-purple-900/40 border border-purple-200 dark:border-purple-700/50 text-purple-700 dark:text-purple-300 text-xs font-medium hover:bg-purple-200 dark:hover:bg-purple-900/60 transition-colors"
        aria-label={`Remove ${chip.label} from interpreted filters`}
      >
        <span>{chip.label}</span>
        <X class="w-3 h-3 opacity-60 group-hover:opacity-100" />
      </button>
    {/each}

    {#if confidence > 0}
      <span
        class="ml-auto inline-flex items-center gap-1 px-2 py-0.5 rounded-full border text-[11px] font-semibold {confidenceClasses}"
        title={confidenceTooltip}
        data-testid="ai-search-confidence"
        data-confidence-band={confidenceBand}
      >
        {confidenceLabel}
      </span>
    {/if}
  </div>

  {#if confidence > 0 && confidenceBand === 'low'}
    <div
      class="px-1 pb-2 -mt-1 text-xs text-red-700 dark:text-red-300"
      data-testid="ai-search-confidence-hint"
    >
      Try refining your query — e.g.
      <span class="font-mono bg-red-50 dark:bg-red-900/30 px-1 py-0.5 rounded">
        '40ft sloop under $200k'
      </span>
    </div>
  {/if}
{/if}
