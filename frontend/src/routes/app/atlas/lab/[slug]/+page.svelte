<script lang="ts">
  /**
   * Interactive Lab container page. Routes to the correct lab
   * component based on the URL slug. Each lab is a self-contained
   * Svelte component; this page provides the shell (back link,
   * title, XP award callback).
   *
   * W9-2: title/description/pillar metadata is fetched from
   * `/api/atlas/labs/{slug}` rather than a hardcoded LABS const.
   * The slug → Svelte-component map remains local because every
   * lab is a different bespoke UI that has to be bundled.
   */
  import { page } from '$app/stores';
  import { ArrowLeft, AlertTriangle, Loader2 } from '@lucide/svelte';
  import PointsOfSailLab from '$lib/components/atlas/labs/PointsOfSailLab.svelte';
  import KnotTyerLab from '$lib/components/atlas/labs/KnotTyerLab.svelte';
  import ColregsScenarioLab from '$lib/components/atlas/labs/ColregsScenarioLab.svelte';
  import SailTrimLab from '$lib/components/atlas/labs/SailTrimLab.svelte';
  import WeatherRoutingLab from '$lib/components/atlas/labs/WeatherRoutingLab.svelte';
  import CelestialNavLab from '$lib/components/atlas/labs/CelestialNavLab.svelte';
  import DockingSimLab from '$lib/components/atlas/labs/DockingSimLab.svelte';
  import AnchoringLab from '$lib/components/atlas/labs/AnchoringLab.svelte';
  import HeavyWeatherDecisionLab from '$lib/components/atlas/labs/HeavyWeatherDecisionLab.svelte';
  import BuoyageRecognitionLab from '$lib/components/atlas/labs/BuoyageRecognitionLab.svelte';
  import { atlasStore } from '$lib/stores/atlasStore.svelte';
  import { apiService } from '$lib/services/apiService';
  import type { AtlasLabDetailDto } from '$lib/types/atlas';

  const slug = $derived($page.params.slug);

  // Lab slug → Svelte component. Each lab is a self-contained interactive
  // experience; the component map stays in the SPA because bundling is
  // per-component. The DTO supplies title/description/pillar metadata.
  const LAB_COMPONENTS: Record<string, typeof PointsOfSailLab> = {
    'points-of-sail': PointsOfSailLab,
    'knot-tyer': KnotTyerLab,
    'colregs-scenario': ColregsScenarioLab,
    'sail-trim': SailTrimLab,
    'weather-routing': WeatherRoutingLab,
    'celestial-nav': CelestialNavLab,
    'docking-sim': DockingSimLab,
    'anchoring': AnchoringLab,
    'heavy-weather-decision': HeavyWeatherDecisionLab,
    'buoyage-recognition': BuoyageRecognitionLab,
  };

  let labDetail = $state<AtlasLabDetailDto | null>(null);
  let loading = $state(true);
  let error = $state<string | null>(null);
  let labComplete = $state(false);

  const labComponent = $derived(slug ? LAB_COMPONENTS[slug] ?? null : null);

  async function loadLab(labSlug: string) {
    loading = true;
    error = null;
    labComplete = false;
    try {
      const resp = await apiService.getAtlasLab(labSlug);
      if (resp.success && resp.data) {
        labDetail = resp.data;
      } else {
        labDetail = null;
        error = resp.message ?? 'Lab not found';
      }
    } catch (err) {
      labDetail = null;
      error = err instanceof Error ? err.message : 'Failed to load lab';
    } finally {
      loading = false;
    }
  }

  $effect(() => {
    if (slug) {
      void loadLab(slug);
    }
  });

  async function handleComplete(score: number) {
    labComplete = true;
    try {
      const resp = slug ? await apiService.completeAtlasLab(slug, score) : null;
      if (resp?.success && resp.data) {
        atlasStore.progress = resp.data.progress;
      } else {
        void atlasStore.refreshProgress();
      }
    } catch {
      void atlasStore.refreshProgress();
    }
  }
</script>

<svelte:head>
  <title>{labDetail?.title ?? 'Lab'} — SailNexus</title>
  {#if labDetail}
    <meta name="description" content={labDetail.description} />
  {/if}
</svelte:head>

<div class="container-wide py-8 space-y-8">
  <a
    href="/app/atlas"
    class="inline-flex items-center gap-2 text-sm text-neutral-600 dark:text-neutral-400 hover:text-ocean-600 dark:hover:text-ocean-400 transition-colors"
  >
    <ArrowLeft class="w-4 h-4" />
    Back to the Atlas
  </a>

  {#if loading}
    <div class="flex items-center justify-center py-20">
      <Loader2 class="w-6 h-6 text-ocean-500 animate-spin mr-2" />
      <span class="text-neutral-600 dark:text-neutral-300">Opening the lab…</span>
    </div>
  {:else if labDetail && labComponent}
    {@const LabComponent = labComponent}
    <header class="space-y-2">
      <h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font">
        {labDetail.title}
      </h1>
      <p class="text-neutral-600 dark:text-neutral-400">{labDetail.description}</p>
    </header>
    <LabComponent onComplete={handleComplete} />
    {#if labComplete}
      <div class="sr-only" data-testid="lab-complete-marker">Lab completed</div>
    {/if}
  {:else}
    <div class="text-center py-20">
      <AlertTriangle class="w-12 h-12 mx-auto text-coral-500 mb-4" />
      <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font">Lab not found</h2>
      <p class="text-neutral-600 dark:text-neutral-400 mt-2">
        {error ?? `The lab "${slug}" doesn't exist yet. More labs are shipping across all 15 pillars.`}
      </p>
      <a
        href="/app/atlas"
        class="inline-flex items-center gap-1 mt-4 text-sm text-ocean-600 dark:text-ocean-400 hover:underline"
      >
        Browse the Atlas
      </a>
    </div>
  {/if}
</div>
