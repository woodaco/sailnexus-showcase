<script lang="ts">
  import { Target, Plus, X } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Input from '$lib/components/ui/input/input.svelte';
  import Label from '$lib/components/ui/label/label.svelte';
  import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
  import type { BoatListing } from '$lib/types/boat';
  import { formatPrice } from '$lib/types/boat';

  interface Props {
    selectedBoats: BoatListing[];
    searchResults: BoatListing[];
    searchQuery: string;
    isSearching: boolean;
    onSearchQueryChange: (q: string) => void;
    onSearch: () => void;
    onAddBoat: (b: BoatListing) => void;
    onRemoveBoat: (id: number) => void;
  }

  let {
    selectedBoats,
    searchResults,
    searchQuery,
    isSearching,
    onSearchQueryChange,
    onSearch,
    onAddBoat,
    onRemoveBoat
  }: Props = $props();
</script>

<Card.Root>
  <Card.Header>
    <Card.Title class="flex items-center gap-2">
      <Target class="w-5 h-5" />
      Select Boats to Visit
    </Card.Title>
    <Card.Description>
      Choose the boats you want to inspect. We'll optimize your route for the best travel experience.
    </Card.Description>
  </Card.Header>
  <Card.Content class="space-y-4">
    <!-- Search Boats -->
    <div class="space-y-2">
      <Label for="search">Search for additional boats</Label>
      <div class="flex gap-2">
        <Input
          id="search"
          value={searchQuery}
          oninput={(e) => onSearchQueryChange((e.currentTarget as HTMLInputElement).value)}
          placeholder="Search by make, model, location..."
          class="flex-1"
        />
        <Button.Root onclick={onSearch} disabled={isSearching || !searchQuery.trim()}>
          {#if isSearching}
            <LoadingSpinner size="sm" />
          {:else}
            Search
          {/if}
        </Button.Root>
      </div>
    </div>

    <!-- Selected Boats -->
    <div>
      <h4 class="font-medium mb-3">Selected Boats ({selectedBoats.length})</h4>
      {#if selectedBoats.length === 0}
        <div class="text-center py-8 text-muted-foreground">
          <Target class="w-12 h-12 mx-auto mb-4" />
          <p>No boats selected yet</p>
          <p class="text-sm">Search and add boats to start planning your trip</p>
        </div>
      {:else}
        <div class="space-y-3">
          {#each selectedBoats as boat (boat.id)}
            <div class="flex items-center gap-3 p-3 border rounded-lg">
              <img
                src={boat.images?.[0]?.url || '/placeholder-boat.jpg'}
                alt="{boat.year} {boat.make} {boat.model}"
                class="w-16 h-16 object-cover rounded"
              />
              <div class="flex-1">
                <h5 class="font-medium">{boat.year} {boat.make} {boat.model}</h5>
                <p class="text-sm text-muted-foreground">
                  📍 {boat.city}, {boat.state} • {formatPrice(boat.price || 0)}
                </p>
              </div>
              <Button.Root
                variant="outline"
                size="sm"
                onclick={() => onRemoveBoat(boat.id)}
              >
                <X class="w-4 h-4" />
              </Button.Root>
            </div>
          {/each}
        </div>
      {/if}
    </div>

    <!-- Search Results -->
    {#if searchResults.length > 0}
      <div>
        <h4 class="font-medium mb-3">Search Results</h4>
        <div class="space-y-2 max-h-64 overflow-y-auto">
          {#each searchResults as boat (boat.id)}
            <div class="flex items-center gap-3 p-3 border rounded-lg">
              <img
                src={boat.images?.[0]?.url || '/placeholder-boat.jpg'}
                alt="{boat.year} {boat.make} {boat.model}"
                class="w-12 h-12 object-cover rounded"
              />
              <div class="flex-1">
                <h5 class="font-medium text-sm">{boat.year} {boat.make} {boat.model}</h5>
                <p class="text-xs text-muted-foreground">
                  📍 {boat.city}, {boat.state} • {formatPrice(boat.price || 0)}
                </p>
              </div>
              <Button.Root
                variant="outline"
                size="sm"
                onclick={() => onAddBoat(boat)}
                disabled={selectedBoats.some((b) => b.id === boat.id)}
              >
                <Plus class="w-4 h-4" />
              </Button.Root>
            </div>
          {/each}
        </div>
      </div>
    {/if}
  </Card.Content>
</Card.Root>
