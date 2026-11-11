<!-- Minimal stand-in for JourneyHeroGlobe — avoids Leaflet/canvas in happy-dom -->
<script lang="ts">
  let { title = null }: { title?: string | null } = $props();
</script>
<div data-testid="mock-globe" class="w-full h-full bg-neutral-900/20 dark:bg-neutral-800/20 rounded-lg">
  {#if title}<span class="sr-only">{title}</span>{/if}
</div>
