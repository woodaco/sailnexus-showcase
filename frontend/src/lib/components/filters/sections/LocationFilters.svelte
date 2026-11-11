<script lang="ts">
	import { MapPin, Compass, Target, RefreshCw, X } from '@lucide/svelte';
	import { filterStore } from '$lib/stores/filterStore.svelte';
	import { Input } from '$lib/components/ui/input';
	import * as Button from '$lib/components/ui/button';
	import * as Accordion from '$lib/components/ui/accordion';
	import Badge from '$lib/components/ui/badge/badge.svelte';

	interface Props {
		onFilterChange?: () => void;
		compact?: boolean;
	}

	let { onFilterChange, compact = false }: Props = $props();

	// Geographic search state
	let userLocation = $state<{ lat: number; lng: number; label: string } | null>(null);
	let searchRadius = $state(100);
	let geoLoading = $state(false);
	let geoError = $state<string | null>(null);
	let locationText = $state('');

	// Popular locations
	const popularLocations = ['Florida', 'California', 'Washington', 'Maine', 'Caribbean'];

	// Get current location using browser geolocation
	async function getCurrentLocation() {
		if (!navigator.geolocation) {
			geoError = 'Geolocation is not supported by your browser';
			return;
		}

		geoLoading = true;
		geoError = null;

		try {
			const position = await new Promise<GeolocationPosition>((resolve, reject) => {
				navigator.geolocation.getCurrentPosition(resolve, reject, {
					enableHighAccuracy: true,
					timeout: 10000,
					maximumAge: 300000
				});
			});

			userLocation = {
				lat: position.coords.latitude,
				lng: position.coords.longitude,
				label: `${position.coords.latitude.toFixed(4)}, ${position.coords.longitude.toFixed(4)}`
			};

			filterStore.setLocation(position.coords.latitude, position.coords.longitude, searchRadius);
			onFilterChange?.();
		} catch (err) {
			if (err instanceof GeolocationPositionError) {
				switch (err.code) {
					case err.PERMISSION_DENIED:
						geoError = 'Location permission denied. Please enable location access.';
						break;
					case err.POSITION_UNAVAILABLE:
						geoError = 'Location information unavailable.';
						break;
					case err.TIMEOUT:
						geoError = 'Location request timed out.';
						break;
					default:
						geoError = 'An error occurred getting your location.';
				}
			} else {
				geoError = 'Failed to get your location.';
			}
		} finally {
			geoLoading = false;
		}
	}

	function clearGeoLocation() {
		userLocation = null;
		geoError = null;
		filterStore.clearLocation();
		onFilterChange?.();
	}

	function setSearchRadius(radius: number) {
		searchRadius = radius;
		if (userLocation) {
			filterStore.setLocation(userLocation.lat, userLocation.lng, radius);
			onFilterChange?.();
		}
	}

	function setPopularLocation(loc: string) {
		locationText = loc;
		// Note: Location text isn't in filterStore yet, but we track it locally
		onFilterChange?.();
	}
</script>

<!-- Location Section -->
<Accordion.Item value="location" class="border border-border/40 rounded-xl overflow-hidden">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-3">
			<div class="p-1.5 bg-red-500/10 rounded-lg">
				<MapPin class="w-4 h-4 text-red-600 dark:text-red-400" />
			</div>
			<div class="text-left">
				<span class="font-semibold">Location</span>
				<div class="text-xs text-muted-foreground">Where to search</div>
			</div>
			{#if locationText}
				<Badge variant="secondary" class="ml-2 text-xs">
					{locationText}
				</Badge>
			{/if}
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-3">
			<div class="space-y-2">
				<label for="location">City or Region</label>
				<Input
					id="location"
					type="text"
					placeholder="Enter location..."
					bind:value={locationText}
				/>
			</div>

			<!-- Popular Locations -->
			{#if !compact}
				<div class="space-y-3">
					<label class="text-sm font-medium text-muted-foreground flex items-center gap-2">
						<Compass class="w-3 h-3" />
						Popular Locations
					</label>
					<div class="flex flex-wrap gap-2">
						{#each popularLocations as loc}
							<Button.Root
								variant="outline"
								size="sm"
								onclick={() => setPopularLocation(loc)}
								class="text-xs hover:bg-primary/10 hover:border-primary/40 transition-colors duration-150"
							>
								{loc}
							</Button.Root>
						{/each}
					</div>
				</div>
			{/if}
		</div>
	</Accordion.Content>
</Accordion.Item>

<!-- Geographic Radius Search -->
<Accordion.Item value="geographic" class="border border-border/40 rounded-xl overflow-hidden">
	<Accordion.Trigger class="w-full px-3 py-2.5 hover:no-underline hover:bg-muted/50 rounded-t-xl transition-colors duration-150 data-[state=open]:bg-muted/30">
		<div class="flex items-center gap-3">
			<div class="p-1.5 bg-blue-500/10 rounded-lg">
				<Target class="w-4 h-4 text-blue-600 dark:text-blue-400" />
			</div>
			<div class="text-left">
				<span class="font-semibold">Search Near Me</span>
				<div class="text-xs text-muted-foreground">Find boats within radius</div>
			</div>
			{#if userLocation}
				<Badge variant="secondary" class="ml-2 text-xs">
					{searchRadius} mi
				</Badge>
			{/if}
		</div>
	</Accordion.Trigger>
	<Accordion.Content>
		<div class="px-3 pb-4 space-y-4">
			<!-- Use My Location Button -->
			{#if !userLocation}
				<Button.Root
					variant="outline"
					class="w-full justify-center gap-2"
					onclick={getCurrentLocation}
					disabled={geoLoading}
				>
					{#if geoLoading}
						<RefreshCw class="w-4 h-4 animate-spin" />
						<span>Getting location...</span>
					{:else}
						<MapPin class="w-4 h-4" />
						<span>Use My Location</span>
					{/if}
				</Button.Root>
			{:else}
				<!-- Location Display -->
				<div class="flex items-center justify-between p-3 bg-blue-500/10 rounded-lg">
					<div class="flex items-center gap-2">
						<MapPin class="w-4 h-4 text-blue-600" />
						<div>
							<div class="text-sm font-medium">Your Location</div>
							<div class="text-xs text-muted-foreground">{userLocation.label}</div>
						</div>
					</div>
					<Button.Root
						variant="ghost"
						size="sm"
						onclick={clearGeoLocation}
						class="text-red-500 hover:text-red-600 hover:bg-red-500/10"
					>
						<X class="w-4 h-4" />
					</Button.Root>
				</div>

				<!-- Radius Slider -->
				<div class="space-y-3">
					<div class="flex items-center justify-between">
						<label class="text-sm font-medium" for="search-radius-slider">Search Radius</label>
						<span class="text-sm font-semibold text-blue-600">{searchRadius} miles</span>
					</div>
					<input
						id="search-radius-slider"
						type="range"
						min="10"
						max="500"
						step="10"
						bind:value={searchRadius}
						onchange={() => setSearchRadius(searchRadius)}
						class="w-full accent-blue-600"
					/>
					<div class="flex justify-between text-xs text-muted-foreground">
						<span>10 mi</span>
						<span>250 mi</span>
						<span>500 mi</span>
					</div>
				</div>

				<!-- Quick Radius Options -->
				{#if !compact}
					<div class="flex flex-wrap gap-2">
						{#each [25, 50, 100, 200, 500] as radius}
							<Button.Root
								variant={searchRadius === radius ? 'default' : 'outline'}
								size="sm"
								onclick={() => setSearchRadius(radius)}
								class="text-xs"
							>
								{radius} mi
							</Button.Root>
						{/each}
					</div>
				{/if}
			{/if}

			<!-- Error Display -->
			{#if geoError}
				<div
					class="p-3 bg-red-500/10 text-red-600 dark:text-red-400 rounded-lg text-sm flex items-start gap-2"
				>
					<MapPin class="w-4 h-4 mt-0.5 flex-shrink-0" />
					<span>{geoError}</span>
				</div>
			{/if}
		</div>
	</Accordion.Content>
</Accordion.Item>
