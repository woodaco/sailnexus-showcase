<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { onMount } from 'svelte';
  import { page } from '$app/stores';
  import { authStore } from '$lib/stores/authStore.svelte';
  import { goto } from '$app/navigation';
  import LocationIntelligencePanel from '$lib/components/location/LocationIntelligencePanel.svelte';
  import * as Card from '$lib/components/ui/card';

  let userLocation = $state<{ lat: number; lon: number } | null>(null);
  let locationError = $state<string | null>(null);

  onMount(() => {
    // Check authentication. Preserve the intended destination so a sign-in
    // round-trip lands the user back on /app/location instead of the default
    // post-login page (T-0466).
    if (!authStore.isAuthenticated) {
      const target = encodeURIComponent($page.url.pathname + $page.url.search);
      goto(`/login?redirect=${target}`);
      return;
    }

    getUserLocation();
  });

  function getUserLocation() {
    if ('geolocation' in navigator) {
      navigator.geolocation.getCurrentPosition(
        (position) => {
          userLocation = {
            lat: position.coords.latitude,
            lon: position.coords.longitude
          };
        },
        (error) => {
          logger.warn('Geolocation error', { error: error instanceof Error ? error.message : String(error) });
          locationError = 'Location access denied. Using default location intelligence.';
          // Continue without user location - still functional
        },
        {
          enableHighAccuracy: true,
          timeout: 10000,
          maximumAge: 300000 // 5 minutes
        }
      );
    } else {
      locationError = 'Geolocation not supported. Using default location intelligence.';
    }
  }
</script>

<svelte:head>
  <title>Location Intelligence — SailNexus</title>
  <meta name="description" content="Discover the best locations for boat shopping with AI-powered market analysis and travel planning tools." />
</svelte:head>

<div class="container-wide py-6 space-y-6">
  <!-- Page Header -->
  <div class="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4">
    <div>
      <h1 class="text-3xl font-bold tracking-tight">Location Intelligence</h1>
      <p class="text-muted-foreground mt-2">
        Discover market hotspots, analyze travel costs, and find the best locations for your next boat purchase
      </p>
    </div>
    
    {#if locationError}
      <Card.Root class="max-w-md">
        <Card.Content class="p-4">
          <div class="flex items-start gap-3">
            <div class="w-2 h-2 bg-yellow-500 rounded-full mt-2 flex-shrink-0"></div>
            <div>
              <p class="text-sm font-medium">Location Notice</p>
              <p class="text-sm text-muted-foreground">{locationError}</p>
            </div>
          </div>
        </Card.Content>
      </Card.Root>
    {/if}
  </div>

  <!-- Location Intelligence Panel -->
  <LocationIntelligencePanel 
    userLocation={userLocation}
    compact={false}
  />
</div>

