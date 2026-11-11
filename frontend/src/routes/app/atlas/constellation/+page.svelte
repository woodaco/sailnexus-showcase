<script lang="ts">
  /**
   * Full-screen wrapper for the Constellation Atlas. Strips the
   * normal /app layout chrome for a true immersive experience.
   */
  import { ArrowLeft } from '@lucide/svelte';
  // ConstellationAtlas drags in Three.js (~150KB gzipped) — lazy-load so
  // the back-link + dark frame paint instantly while WebGL boots.
  const ConstellationAtlasLazy = import('$lib/components/atlas/ConstellationAtlas.svelte').then(
    (m) => m.default
  );
</script>

<svelte:head>
  <title>Constellation Atlas — SailNexus</title>
  <meta name="description" content="A WebGL sky-map of the complete sailing knowledge atlas — every chapter a star, every prerequisite an arc." />
</svelte:head>

<div class="fixed inset-0 bg-black">
  {#await ConstellationAtlasLazy}
    <div class="absolute inset-0 flex items-center justify-center text-white/60 text-sm">
      Loading constellation…
    </div>
  {:then ConstellationAtlas}
    <ConstellationAtlas />
  {:catch err}
    <div class="absolute inset-0 flex items-center justify-center text-red-400 text-sm">
      Failed to load constellation: {err?.message ?? 'unknown error'}
    </div>
  {/await}

  <!-- Back link -->
  <a
    href="/app/atlas"
    class="absolute top-24 left-4 z-20 inline-flex items-center gap-2 px-3 py-2 rounded-xl bg-white/10 hover:bg-white/20 text-white border border-white/20 backdrop-blur-md transition-colors"
  >
    <ArrowLeft class="w-4 h-4" />
    Back to the Atlas
  </a>
</div>
