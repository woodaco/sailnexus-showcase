<script lang="ts">
  import {
    X,
    GitCompare,
    Star,
    Crown,
    Award,
    Eye,
    Settings,
    Filter,
    Sailboat,
    TrendingUp
  } from '@lucide/svelte';
  import type { BoatListing } from '$lib/types/boat';
  import * as Card from '$lib/components/ui/card';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import * as Button from '$lib/components/ui/button';
  import * as Tabs from '$lib/components/ui/tabs';
  import { fly, scale } from 'svelte/transition';
  import { cubicOut } from 'svelte/easing';
  import {
    buildComparisonCategories,
    isHighlighted,
    getWinner
  } from './comparison/comparisonCategories';
  import BoatHeaderCard from './comparison/BoatHeaderCard.svelte';

  interface Props {
    boats: BoatListing[];
    onRemove?: (boatId: number) => void;
    onClose?: () => void;
    onViewDetails?: (boat: BoatListing) => void;
  }

  let { boats, onRemove, onClose, onViewDetails }: Props = $props();
  
  // Enhanced state management
  let activeTab = $state('overview');
  let sortBy = $state('overall');
  let showAdvanced = $state(false);
  let compactView = $state(false);
  let highlightDifferences = $state(true);
  
  // Initialize active tab to first category
  const categories = $derived(buildComparisonCategories(showAdvanced));
  let winner = $derived(getWinner(boats));

  $effect(() => {
    if (categories.length > 0 && !activeTab) {
      activeTab = categories[0].label.toLowerCase();
    }
  });
</script>

<div class="w-full h-full bg-gradient-to-br from-slate-50 via-blue-50 to-cyan-50 dark:from-slate-900 dark:via-slate-800 dark:to-ocean-900 rounded-2xl shadow-2xl overflow-hidden">
  <!-- Enhanced Header -->
  <div class="sticky top-0 bg-white/95 dark:bg-slate-900/95 backdrop-blur-xl border-b border-ocean-200 dark:border-ocean-800 px-6 py-6 z-10">
    <div class="flex flex-col lg:flex-row items-start lg:items-center justify-between gap-4">
      <div class="flex items-center space-x-4">
        <div class="w-12 h-12 bg-gradient-to-br from-ocean-500 to-aqua-500 rounded-2xl flex items-center justify-center shadow-lg">
          <GitCompare class="w-6 h-6 text-white" />
        </div>
        <div>
          <h2 class="text-2xl font-bold bg-gradient-to-r from-ocean-600 to-aqua-600 bg-clip-text text-transparent">
            Boat Comparison Matrix
          </h2>
          <p class="text-muted-foreground flex items-center gap-2">
            <span>Comparing {boats.length} selected boats</span>
            {#if winner}
              <Badge variant="outline" class="bg-yellow-50 border-yellow-200 text-yellow-700">
                <Crown class="w-3 h-3 mr-1" />
                Winner: {winner.boat.make} {winner.boat.model}
              </Badge>
            {/if}
          </p>
        </div>
      </div>
      
      <div class="flex items-center gap-3">
        <!-- View Options -->
        <div class="flex items-center gap-2 bg-slate-100 dark:bg-slate-800 p-1 rounded-xl">
          <Button.Root
            variant={compactView ? 'ghost' : 'default'}
            size="sm"
            onclick={() => compactView = false}
            class="text-xs"
          >
            <Eye class="w-3 h-3 mr-1" />
            Detailed
          </Button.Root>
          <Button.Root
            variant={compactView ? 'default' : 'ghost'}
            size="sm"
            onclick={() => compactView = true}
            class="text-xs"
          >
            <Filter class="w-3 h-3 mr-1" />
            Compact
          </Button.Root>
        </div>
        
        <!-- Advanced Toggle -->
        <Button.Root
          variant={showAdvanced ? 'default' : 'outline'}
          size="sm"
          onclick={() => showAdvanced = !showAdvanced}
        >
          <Settings class="w-4 h-4 mr-2" />
          Advanced
        </Button.Root>
        
        <Button.Root onclick={onClose} variant="ghost" size="icon">
          <X class="w-5 h-5" />
        </Button.Root>
      </div>
    </div>
  </div>

  <div class="flex-1 overflow-hidden">
    {#if boats.length === 0}
      <!-- Enhanced Empty State -->
      <div class="flex items-center justify-center h-96">
        <div class="text-center">
          <div class="w-24 h-24 mx-auto mb-6 bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-900 dark:to-aqua-900 rounded-full flex items-center justify-center">
            <GitCompare class="w-12 h-12 text-ocean-400 dark:text-ocean-600" />
          </div>
          <h3 class="text-2xl font-bold text-foreground mb-3">No boats to compare</h3>
          <p class="text-muted-foreground mb-6 max-w-md">
            Select boats from the discovery page to add them to the comparison and see detailed side-by-side analysis.
          </p>
          <Button.Root onclick={onClose} class="bg-gradient-to-r from-ocean-500 to-aqua-500 text-white">
            <Sailboat class="w-4 h-4 mr-2" />
            Browse Boats
          </Button.Root>
        </div>
      </div>
    {:else}
      <!-- Main Comparison Content -->
      <div class="flex flex-col h-full">
        <!-- Winner Banner -->
        {#if winner && boats.length > 1}
          <div 
            class="mx-6 mt-6 mb-4 bg-gradient-to-r from-yellow-50 via-orange-50 to-yellow-50 dark:from-yellow-950 dark:via-orange-950 dark:to-yellow-950 border-2 border-yellow-200 dark:border-yellow-800 rounded-2xl p-6 shadow-lg"
            in:fly={{ y: -20, duration: 500, easing: cubicOut }}
          >
            <div class="flex items-center justify-between">
              <div class="flex items-center space-x-4">
                <div class="w-12 h-12 bg-gradient-to-br from-yellow-400 to-orange-500 rounded-full flex items-center justify-center shadow-lg animate-pulse">
                  <Crown class="w-6 h-6 text-white" />
                </div>
                <div>
                  <h4 class="text-lg font-bold text-yellow-800 dark:text-yellow-200">🏆 Recommended Choice</h4>
                  <p class="text-yellow-700 dark:text-yellow-300 flex items-center gap-2">
                    <span class="font-semibold">{winner.boat.year} {winner.boat.make} {winner.boat.model}</span>
                    <Badge variant="outline" class="bg-yellow-100 dark:bg-yellow-900 border-yellow-300 dark:border-yellow-700 text-yellow-800 dark:text-yellow-200 text-xs">
                      {winner.reason}
                    </Badge>
                  </p>
                </div>
              </div>
              {#if onViewDetails}
                <Button.Root
                  onclick={() => onViewDetails?.(winner.boat)}
                  size="sm"
                  class="bg-yellow-200 dark:bg-yellow-800 text-yellow-800 dark:text-yellow-200 hover:bg-yellow-300 dark:hover:bg-yellow-700"
                >
                  <Eye class="w-4 h-4 mr-2" />
                  View Winner
                </Button.Root>
              {/if}
            </div>
          </div>
        {/if}
        
        <!-- Navigation Tabs -->
        <div class="px-6 pb-4">
          <Tabs.Root bind:value={activeTab} class="w-full">
            <Tabs.List class="grid grid-cols-3 lg:grid-cols-6 gap-1 bg-slate-100 dark:bg-slate-800 p-1 rounded-xl">
              {#each categories as category, index}
                {@const IconComponent = category.icon}
                <div in:scale={{ duration: 200, delay: index * 50 }}>
                  <Tabs.Trigger 
                    value={category.label.toLowerCase()}
                    class="flex items-center gap-2 text-xs font-medium data-[state=active]:bg-white dark:data-[state=active]:bg-slate-700 data-[state=active]:shadow-md rounded-lg px-3 py-2 transition-all duration-200"
                  >
                    <IconComponent class="w-4 h-4" />
                    <span class="hidden sm:inline">{category.label}</span>
                  </Tabs.Trigger>
                </div>
              {/each}
            </Tabs.List>
          </Tabs.Root>
        </div>

        <!-- Enhanced Boat Headers -->
        <div class="px-6 pb-6 overflow-x-auto">
          <div class="flex gap-6 min-w-max">
            <div class="w-64 flex-shrink-0"></div> <!-- Spacer for labels -->
            {#each boats as boat, index (boat.id)}
              <BoatHeaderCard
                {boat}
                {index}
                isWinner={winner?.boat.id === boat.id}
                {onRemove}
                {onViewDetails}
              />
            {/each}
          </div>
        </div>

        <!-- Tab-based Comparison Content -->
        <div class="flex-1 overflow-hidden">
          <Tabs.Root bind:value={activeTab} class="h-full flex flex-col">
            {#each categories as category}
              {@const IconComponent = category.icon}
              <Tabs.Content value={category.label.toLowerCase()} class="flex-1 overflow-auto px-6 pb-6">
                <div 
                  class="space-y-4"
                  in:fly={{ y: 20, duration: 300, easing: cubicOut }}
                >
                  <!-- Category Header -->
                  <div class="flex items-center gap-4 mb-6">
                    <div class="w-12 h-12 bg-gradient-to-br from-ocean-500 to-aqua-500 rounded-2xl flex items-center justify-center shadow-lg">
                      <IconComponent class="w-6 h-6 text-white" />
                    </div>
                    <div>
                      <h3 class="text-2xl font-bold text-foreground">{category.label}</h3>
                      <p class="text-muted-foreground">Detailed comparison of {category.label.toLowerCase()}</p>
                    </div>
                  </div>
                  
                  <!-- Responsive Comparison Grid -->
                  <div class="overflow-x-auto">
                    <div class="min-w-max">
                      <!-- Header Row -->
                      <div class="flex gap-4 mb-4">
                        <div class="w-64 flex-shrink-0"></div> <!-- Spacer -->
                        {#each boats as boat, index}
                          <div class="w-80 flex-shrink-0 text-center">
                            <div class="bg-gradient-to-br from-slate-50 to-slate-100 dark:from-slate-800 dark:to-slate-900 rounded-xl p-4 border-2 {winner?.boat.id === boat.id ? 'border-yellow-400' : 'border-border'}">
                              <div class="text-lg font-bold text-foreground">{boat.make} {boat.model}</div>
                              <div class="text-sm text-muted-foreground">{boat.year}</div>
                            </div>
                          </div>
                        {/each}
                      </div>
                      
                      <!-- Comparison Rows -->
                      <div class="space-y-2">
                        {#each category.fields as field, fieldIndex}
                          <div 
                            class="flex gap-4 items-center min-h-[60px]"
                            in:fly={{ x: -20, duration: 300, delay: fieldIndex * 50, easing: cubicOut }}
                          >
                            <!-- Field Label -->
                            <div class="w-64 flex-shrink-0">
                              <Card.Root class="h-full bg-gradient-to-r from-slate-100 to-slate-50 dark:from-slate-800 dark:to-slate-900 border-l-4 border-ocean-500">
                                <Card.Content class="p-4 flex items-center justify-between h-full">
                                  <div>
                                    <div class="font-semibold text-foreground text-sm">{field.label}</div>
                                    {#if field.tooltip}
                                      <div class="text-xs text-muted-foreground mt-1">{field.tooltip}</div>
                                    {/if}
                                  </div>
                                  {#if field.showRating}
                                    <Star class="w-4 h-4 text-ocean-500" />
                                  {:else if field.showTrend}
                                    <TrendingUp class="w-4 h-4 text-aqua-500" />
                                  {/if}
                                </Card.Content>
                              </Card.Root>
                            </div>
                            
                            <!-- Field Values -->
                            {#each boats as boat, boatIndex}
                              {@const value = field.getValue(boat)}
                              {@const formattedValue = field.format && value != null ? field.format(value) : value || 'N/A'}
                              {@const highlighted = isHighlighted(field, boat, boats)}
                              
                              <div class="w-80 flex-shrink-0" in:scale={{ duration: 200, delay: boatIndex * 50 }}>
                                <Card.Root
                                  class="h-full transition-all duration-300 hover:scale-105 {highlighted ? 'bg-gradient-to-br from-green-50 to-emerald-50 dark:from-green-950 dark:to-emerald-950 border-2 border-green-200 dark:border-green-800 shadow-green-500/20 shadow-lg' : winner?.boat.id === boat.id ? 'bg-gradient-to-br from-yellow-50 to-orange-50 dark:from-yellow-950 dark:to-orange-950 border-yellow-200 dark:border-yellow-800' : 'bg-card hover:bg-muted/50'}"
                                >
                                  <Card.Content class="p-4 text-center h-full flex items-center justify-center">
                                    <div class="w-full">
                                      <div class="text-lg font-bold {highlighted ? 'text-green-800 dark:text-green-200' : 'text-foreground'} mb-1">
                                        {formattedValue}
                                      </div>

                                      {#if highlighted}
                                        <div class="flex items-center justify-center gap-1 text-green-600 dark:text-green-400">
                                          <Award class="w-4 h-4" />
                                          <span class="text-xs font-medium">Best</span>
                                        </div>
                                      {:else if winner?.boat.id === boat.id}
                                        <div class="flex items-center justify-center gap-1 text-yellow-600 dark:text-yellow-400">
                                          <Crown class="w-3 h-3" />
                                          <span class="text-xs">Winner</span>
                                        </div>
                                      {/if}
                                      
                                      {#if field.showRating && typeof value === 'number'}
                                        <div class="mt-2 w-full bg-slate-200 dark:bg-slate-700 rounded-full h-2 overflow-hidden">
                                          <div 
                                            class="h-full bg-gradient-to-r from-ocean-500 to-aqua-500 rounded-full transition-all duration-500"
                                            style="width: {Math.min(100, (value / 10) * 100)}%"
                                          ></div>
                                        </div>
                                      {/if}
                                    </div>
                                  </Card.Content>
                                </Card.Root>
                              </div>
                            {/each}
                          </div>
                        {/each}
                      </div>
                    </div>
                  </div>
                </div>
              </Tabs.Content>
            {/each}
          </Tabs.Root>
        </div>

      </div>
    {/if}
  </div>
</div>

<style>
  /* Enhanced glassmorphism and animations */
  :global(.comparison-card) {
    backdrop-filter: blur(20px);
    background: rgba(255, 255, 255, 0.1);
    border: 1px solid rgba(255, 255, 255, 0.2);
    box-shadow: 0 8px 32px rgba(0, 0, 0, 0.1);
  }
  
  :global(.dark .comparison-card) {
    background: rgba(0, 0, 0, 0.2);
    border: 1px solid rgba(255, 255, 255, 0.1);
    box-shadow: 0 8px 32px rgba(0, 0, 0, 0.3);
  }
  
  :global(.winner-glow) {
    animation: winner-pulse 2s ease-in-out infinite;
  }
  
  @keyframes winner-pulse {
    0%, 100% { box-shadow: 0 0 20px rgba(251, 191, 36, 0.5); }
    50% { box-shadow: 0 0 30px rgba(251, 191, 36, 0.8); }
  }
  
  :global(.rating-bar) {
    animation: fill-rating 1s ease-out forwards;
  }
  
  @keyframes fill-rating {
    from { width: 0%; }
    to { width: var(--rating-width); }
  }
</style>