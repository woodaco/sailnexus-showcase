<script lang="ts">
  import {
    X,
    GitCompare,
    Sailboat,
    Award,
    Eye,
    Filter,
    Info,
  } from '@lucide/svelte';
  import type { Boat } from '$lib/types/boat';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import * as Tabs from '$lib/components/ui/tabs';
  import * as Tooltip from '$lib/components/ui/tooltip';
  import { fly, scale } from 'svelte/transition';
  import { cubicOut } from 'svelte/easing';
  import {
    getComparisonCategories,
    isFieldHighlighted as isFieldHighlightedUtil,
    type ComparisonField,
  } from './modelComparisonCategories';

  interface Props {
    boats: Boat[];
    onRemove?: (boatId: number) => void;
    onClose?: () => void;
  }

  let { boats, onRemove, onClose }: Props = $props();

  let activeTab = $state('overview');
  let compactView = $state(false);

  const categories = (getComparisonCategories());

  function isFieldHighlighted(field: ComparisonField, boat: Boat): boolean {
    return isFieldHighlightedUtil(field, boat, boats);
  }
</script>

<div class="w-full bg-card rounded-2xl shadow-xl overflow-hidden border border-border" data-testid="model-comparison-matrix">
  <!-- Header -->
  <div class="sticky top-0 bg-card/95 backdrop-blur-xl border-b border-border px-6 py-5 z-10">
    <div class="flex flex-col lg:flex-row items-start lg:items-center justify-between gap-4">
      <div class="flex items-center space-x-4">
        <div class="w-11 h-11 bg-gradient-to-br from-indigo-500 to-purple-500 rounded-xl flex items-center justify-center shadow-lg">
          <GitCompare class="w-5 h-5 text-white" />
        </div>
        <div>
          <h2 class="text-xl font-bold text-foreground">
            Model Comparison
          </h2>
          <p class="text-sm text-muted-foreground">
            Comparing {boats.length} boat model{boats.length !== 1 ? 's' : ''}
          </p>
        </div>
      </div>

      <div class="flex items-center gap-3">
        <div class="flex items-center gap-1 bg-muted p-1 rounded-lg">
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

        {#if onClose}
          <Button.Root onclick={onClose} variant="ghost" size="icon">
            <X class="w-5 h-5" />
          </Button.Root>
        {/if}
      </div>
    </div>
  </div>

  <div class="flex-1 overflow-hidden">
    {#if boats.length === 0}
      <!-- Empty State -->
      <div class="flex items-center justify-center h-80">
        <div class="text-center">
          <div class="w-20 h-20 mx-auto mb-5 bg-muted rounded-full flex items-center justify-center">
            <GitCompare class="w-10 h-10 text-muted-foreground" />
          </div>
          <h3 class="text-xl font-bold text-foreground mb-2">No models to compare</h3>
          <p class="text-muted-foreground mb-5 max-w-sm">
            Select boat models from the boats page to compare their specifications side by side.
          </p>
        </div>
      </div>
    {:else}
      <div class="flex flex-col">
        <!-- Boat Model Headers -->
        <div class="px-6 pt-6 pb-4 overflow-x-auto">
          <div class="flex gap-4 min-w-max">
            <div class="w-56 flex-shrink-0"></div>
            {#each boats as boat, index}
              <div
                class="w-72 flex-shrink-0"
                in:scale={{ duration: 350, delay: index * 80, easing: cubicOut }}
              >
                <Card.Root class="relative overflow-hidden bg-card border border-border hover:border-indigo-300 dark:hover:border-indigo-700 transition-all duration-300">
                  {#if onRemove}
                    <Button.Root
                      onclick={() => onRemove?.(boat.id)}
                      variant="ghost"
                      size="icon"
                      class="absolute top-2 right-2 z-10 w-7 h-7 bg-card/80 backdrop-blur-sm hover:bg-destructive/10 transition-all duration-200"
                    >
                      <X class="w-3.5 h-3.5 text-muted-foreground hover:text-destructive" />
                    </Button.Root>
                  {/if}

                  <Card.Content class="p-0">
                    <!-- Boat Image -->
                    <div class="relative h-36 overflow-hidden bg-muted">
                      {#if boat.primaryImageUrl}
                        <img
                          src={boat.primaryImageUrl}
                          alt="{boat.make} {boat.model}"
                          class="w-full h-full object-cover transition-transform duration-500 hover:scale-110"
                        />
                      {:else if boat.images && boat.images.length > 0}
                        <img
                          src={boat.images.find((img) => img.isPrimary)?.url || boat.images[0]?.url}
                          alt="{boat.make} {boat.model}"
                          class="w-full h-full object-cover transition-transform duration-500 hover:scale-110"
                        />
                      {:else}
                        <div class="w-full h-full flex items-center justify-center">
                          <Sailboat class="w-10 h-10 text-muted-foreground" />
                        </div>
                      {/if}
                    </div>

                    <!-- Boat Info -->
                    <div class="p-4 space-y-2">
                      <div class="text-center">
                        <h3 class="text-base font-bold text-foreground leading-tight">
                          {boat.make} {boat.model}
                        </h3>
                        {#if boat.designer}
                          <p class="text-xs text-muted-foreground mt-1">by {boat.designer}</p>
                        {/if}
                      </div>

                      <!-- Quick Stats -->
                      <div class="grid grid-cols-2 gap-2 pt-1">
                        {#if boat.lengthOverall}
                          <div class="text-center bg-muted/50 rounded-md p-1.5">
                            <div class="text-[10px] text-muted-foreground">Length</div>
                            <div class="text-sm font-semibold text-foreground">{boat.lengthOverall}'</div>
                          </div>
                        {/if}
                        {#if boat.listingCount != null}
                          <div class="text-center bg-muted/50 rounded-md p-1.5">
                            <div class="text-[10px] text-muted-foreground">Listings</div>
                            <div class="text-sm font-semibold text-foreground">{boat.listingCount}</div>
                          </div>
                        {/if}
                      </div>
                    </div>
                  </Card.Content>
                </Card.Root>
              </div>
            {/each}
          </div>
        </div>

        <!-- Category Tabs -->
        <div class="px-6 pb-3">
          <Tabs.Root bind:value={activeTab} class="w-full">
            <Tabs.List class="flex flex-wrap gap-1 bg-muted p-1 rounded-xl">
              {#each categories as category, index}
                {@const IconComponent = category.icon}
                <Tabs.Trigger
                  value={category.id}
                  class="flex items-center gap-1.5 text-xs font-medium data-[state=active]:bg-background data-[state=active]:shadow-sm rounded-lg px-3 py-2 transition-all duration-200"
                >
                  <IconComponent class="w-3.5 h-3.5" />
                  <span class="hidden sm:inline">{category.label}</span>
                </Tabs.Trigger>
              {/each}
            </Tabs.List>
          </Tabs.Root>
        </div>

        <!-- Comparison Table Content -->
        <div class="flex-1 overflow-hidden">
          <Tabs.Root bind:value={activeTab} class="h-full flex flex-col">
            {#each categories as category}
              {@const IconComponent = category.icon}
              <Tabs.Content value={category.id} class="flex-1 overflow-auto px-6 pb-6">
                <div
                  class="space-y-3"
                  in:fly={{ y: 15, duration: 250, easing: cubicOut }}
                >
                  <!-- Category Header -->
                  <div class="flex items-center gap-3 mb-4">
                    <div class="w-10 h-10 bg-gradient-to-br from-indigo-500 to-purple-500 rounded-xl flex items-center justify-center shadow-md">
                      <IconComponent class="w-5 h-5 text-white" />
                    </div>
                    <div>
                      <h3 class="text-lg font-bold text-foreground">{category.label}</h3>
                      <p class="text-sm text-muted-foreground">Comparing {category.label.toLowerCase()} across models</p>
                    </div>
                  </div>

                  <!-- Comparison Grid -->
                  <div class="overflow-x-auto">
                    <div class="min-w-max">
                      <!-- Header Row -->
                      <div class="flex gap-4 mb-3">
                        <div class="w-56 flex-shrink-0"></div>
                        {#each boats as boat}
                          <div class="w-72 flex-shrink-0 text-center">
                            <div class="bg-muted/50 rounded-lg py-2 px-3 border border-border">
                              <div class="font-semibold text-sm text-foreground">{boat.make} {boat.model}</div>
                            </div>
                          </div>
                        {/each}
                      </div>

                      <!-- Rows -->
                      <div class="space-y-1.5">
                        {#each category.fields as field, fieldIndex}
                          <div
                            class="flex gap-4 items-center {compactView ? 'min-h-[40px]' : 'min-h-[52px]'}"
                            in:fly={{ x: -15, duration: 250, delay: fieldIndex * 40, easing: cubicOut }}
                          >
                            <!-- Field Label -->
                            <div class="w-56 flex-shrink-0">
                              <div class="h-full bg-muted/30 border-l-3 border-indigo-500 rounded-r-lg {compactView ? 'px-3 py-2' : 'px-4 py-3'} flex items-center justify-between">
                                <div>
                                  <div class="font-medium text-foreground text-sm">{field.label}</div>
                                  {#if field.tooltip && !compactView}
                                    <Tooltip.Root>
                                      <Tooltip.Trigger>
                                        <Info class="w-3 h-3 text-muted-foreground mt-0.5 cursor-help" />
                                      </Tooltip.Trigger>
                                      <Tooltip.Content>
                                        <p class="max-w-xs text-xs">{field.tooltip}</p>
                                      </Tooltip.Content>
                                    </Tooltip.Root>
                                  {/if}
                                </div>
                              </div>
                            </div>

                            <!-- Field Values -->
                            {#each boats as boat, boatIndex}
                              {@const value = field.getValue(boat)}
                              {@const formattedValue = field.format && value != null ? field.format(value) : value ?? 'N/A'}
                              {@const highlighted = isFieldHighlighted(field, boat)}

                              <div class="w-72 flex-shrink-0" in:scale={{ duration: 180, delay: boatIndex * 40 }}>
                                <Card.Root
                                  class="h-full transition-all duration-200 hover:scale-[1.02] {highlighted
                                    ? 'bg-green-50 dark:bg-green-950/30 border-green-200 dark:border-green-800 shadow-sm'
                                    : 'bg-card hover:bg-muted/30'}"
                                >
                                  <Card.Content class="{compactView ? 'p-2' : 'p-3'} text-center flex items-center justify-center h-full">
                                    <div class="w-full">
                                      <div class="text-sm font-semibold {highlighted ? 'text-green-700 dark:text-green-300' : 'text-foreground'}">
                                        {formattedValue}
                                      </div>

                                      {#if highlighted}
                                        <div class="flex items-center justify-center gap-1 text-green-600 dark:text-green-400 mt-0.5">
                                          <Award class="w-3 h-3" />
                                          <span class="text-[10px] font-medium">Best</span>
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
