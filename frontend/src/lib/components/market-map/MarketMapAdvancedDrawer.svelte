<script lang="ts">
  import { Settings } from '@lucide/svelte';
  import { Button } from '$lib/components/ui/button';
  import { Input } from '$lib/components/ui/input';
  import type { ClusteringAlgorithm, ReclusterRequest } from '$lib/types/marketMap';

  interface Props {
    open: boolean;
    submitting: boolean;
    onClose: () => void;
    onSubmit: (request: ReclusterRequest) => void;
  }

  let { open, submitting, onClose, onSubmit }: Props = $props();

  let algorithm = $state<ClusteringAlgorithm>('SemanticHybrid');
  let minClusterSize = $state(3);
  let maxClusters = $state(50);
  let similarityThreshold = $state(0.75);
  let semanticWeight = $state(0.7);
  let marketWeight = $state(0.3);
  let randomSeed = $state(42);
  let maxListings = $state(0);
  let enableOutlierDetection = $state(true);

  function submit() {
    onSubmit({
      algorithm,
      minClusterSize,
      maxClusters,
      similarityThreshold,
      semanticWeight,
      marketWeight,
      enableOutlierDetection,
      randomSeed,
      maxListings,
    });
  }
</script>

{#if open}
  <div class="fixed inset-0 z-50 bg-background/80" role="dialog" aria-modal="true" aria-label="Clustering admin controls">
    <div class="absolute right-0 top-0 h-full w-full max-w-md overflow-y-auto border-l border-border bg-card p-6 shadow-2xl">
      <div class="mb-4 flex items-center justify-between">
        <div>
          <h2 class="flex items-center gap-2 text-lg font-semibold">
            <Settings class="h-4 w-4" aria-hidden="true" />
            Clustering controls
          </h2>
          <p class="text-xs text-muted-foreground">Admin only — these settings hit production.</p>
        </div>
        <Button variant="ghost" size="sm" onclick={onClose}>Close</Button>
      </div>

      <div class="space-y-4">
        <div>
          <label class="text-xs font-medium uppercase tracking-wide text-muted-foreground" for="algo-select">
            Algorithm
          </label>
          <select
            id="algo-select"
            class="mt-1 w-full rounded-md border border-border bg-background px-3 py-2 text-sm"
            bind:value={algorithm}
          >
            <option value="KMeans">K-means</option>
            <option value="DBSCAN">DBSCAN</option>
            <option value="Hierarchical">Hierarchical</option>
            <option value="SemanticHybrid">Semantic hybrid (auto-pick)</option>
            <option value="MarketBased">Market-based</option>
          </select>
        </div>

        <div>
          <label class="text-xs font-medium uppercase tracking-wide text-muted-foreground" for="min-size">
            Minimum cluster size: {minClusterSize}
          </label>
          <input
            id="min-size"
            type="range"
            bind:value={minClusterSize}
            min={2}
            max={20}
            step={1}
            class="mt-2 w-full"
          />
        </div>

        <div>
          <label class="text-xs font-medium uppercase tracking-wide text-muted-foreground" for="max-clusters">
            Maximum clusters: {maxClusters}
          </label>
          <input
            id="max-clusters"
            type="range"
            bind:value={maxClusters}
            min={5}
            max={100}
            step={1}
            class="mt-2 w-full"
          />
        </div>

        <div>
          <label class="text-xs font-medium uppercase tracking-wide text-muted-foreground" for="threshold">
            Similarity threshold: {similarityThreshold.toFixed(2)}
          </label>
          <input
            id="threshold"
            type="range"
            bind:value={similarityThreshold}
            min={0.3}
            max={0.95}
            step={0.01}
            class="mt-2 w-full"
          />
        </div>

        <div>
          <label class="text-xs font-medium uppercase tracking-wide text-muted-foreground" for="sem-weight">
            Semantic weight: {semanticWeight.toFixed(2)}
          </label>
          <input
            id="sem-weight"
            type="range"
            bind:value={semanticWeight}
            min={0}
            max={1}
            step={0.05}
            class="mt-2 w-full"
          />
        </div>

        <div>
          <label class="text-xs font-medium uppercase tracking-wide text-muted-foreground" for="mkt-weight">
            Market weight: {marketWeight.toFixed(2)}
          </label>
          <input
            id="mkt-weight"
            type="range"
            bind:value={marketWeight}
            min={0}
            max={1}
            step={0.05}
            class="mt-2 w-full"
          />
        </div>

        <div>
          <label class="text-xs font-medium uppercase tracking-wide text-muted-foreground" for="seed">
            Random seed
          </label>
          <Input id="seed" type="number" bind:value={randomSeed} class="mt-1" />
        </div>

        <div>
          <label class="text-xs font-medium uppercase tracking-wide text-muted-foreground" for="max-listings">
            Max listings (0 = all)
          </label>
          <Input id="max-listings" type="number" bind:value={maxListings} min={0} class="mt-1" />
        </div>

        <label class="flex items-center gap-2 text-sm">
          <input type="checkbox" bind:checked={enableOutlierDetection} />
          Enable outlier detection
        </label>
      </div>

      <div class="mt-6 flex justify-end gap-2">
        <Button variant="ghost" onclick={onClose}>Cancel</Button>
        <Button onclick={submit} disabled={submitting}>
          {submitting ? 'Submitting…' : 'Re-cluster now'}
        </Button>
      </div>
    </div>
  </div>
{/if}
