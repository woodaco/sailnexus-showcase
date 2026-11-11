<script lang="ts">
	import { goto } from '$app/navigation';
	import { Car, Plane, Ship, ArrowRight, MapPin, Navigation, Route } from '@lucide/svelte';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { formatPrice } from '$lib/types/boat';

	interface TravelEstimate {
		drivingCost?: number;
		flyingCost?: number;
		shippingCost?: number;
		distance?: number;
		recommendedMethod?: 'drive' | 'fly' | 'ship';
		drivingTime?: string;
	}

	interface Props {
		boatLocation: string;
		userLocation?: string;
		travelData?: TravelEstimate;
		distance?: number;
		onSignupClick?: () => void;
	}

	let {
		boatLocation,
		userLocation,
		travelData,
		distance,
		onSignupClick
	}: Props = $props();

	// Calculate cost range for teaser
	let minCost = $derived(
		Math.min(
			travelData?.drivingCost || Infinity,
			travelData?.flyingCost || Infinity,
			travelData?.shippingCost || Infinity
		)
	);

	let maxCost = $derived(
		Math.max(
			travelData?.drivingCost || 0,
			travelData?.flyingCost || 0,
			travelData?.shippingCost || 0
		)
	);

	let costRange = $derived(
		minCost !== Infinity && maxCost > 0
			? `${formatPrice(minCost)} - ${formatPrice(maxCost)}`
			: null
	);

	let recommendedMethod = $derived(travelData?.recommendedMethod);

	let methodConfig = $derived({
		drive: { icon: Car, label: 'Driving recommended', color: 'text-blue-600 bg-blue-100 dark:bg-blue-900/30' },
		fly: { icon: Plane, label: 'Flying recommended', color: 'text-purple-600 bg-purple-100 dark:bg-purple-900/30' },
		ship: { icon: Ship, label: 'Shipping recommended', color: 'text-ocean-600 bg-ocean-100 dark:bg-ocean-900/30' }
	}[recommendedMethod || 'drive']);

	let displayDistance = $derived(distance || travelData?.distance);

	function handleCta() {
		if (onSignupClick) {
			onSignupClick();
		} else {
			goto('/register');
		}
	}
</script>

<div class="bg-card dark:bg-neutral-800 rounded-xl border border-border dark:border-neutral-700 overflow-hidden">
	<!-- Header -->
	<div class="p-4 border-b border-neutral-100 dark:border-neutral-700">
		<div class="flex items-center justify-between">
			<div class="flex items-center gap-3">
				<div class="w-10 h-10 rounded-xl bg-gradient-to-br from-blue-500 to-indigo-500 flex items-center justify-center">
					<Route class="w-5 h-5 text-white" />
				</div>
				<div>
					<h3 class="font-semibold text-neutral-900 dark:text-white">Travel Costs</h3>
					<p class="text-sm text-neutral-500 dark:text-neutral-400">Plan your viewing trip</p>
				</div>
			</div>
			{#if displayDistance}
				<Badge variant="secondary" class="bg-blue-100 dark:bg-blue-900/30 text-blue-700 dark:text-blue-300 border-0">
					{Math.round(displayDistance)} mi away
				</Badge>
			{/if}
		</div>
	</div>

	<!-- Teaser Content -->
	<div class="p-4 space-y-3">
		<!-- Location -->
		<div class="flex items-center gap-2 text-sm text-neutral-600 dark:text-neutral-400">
			<MapPin class="w-4 h-4" />
			<span>Boat located in <span class="font-medium text-neutral-900 dark:text-white">{boatLocation}</span></span>
		</div>

		<!-- Cost range (teaser) -->
		{#if costRange}
			<div class="flex items-center justify-between py-3 px-4 bg-neutral-50 dark:bg-neutral-900/50 rounded-lg">
				<span class="text-sm text-neutral-600 dark:text-neutral-400">Estimated travel cost</span>
				<span class="text-lg font-bold text-neutral-900 dark:text-white">{costRange}</span>
			</div>
		{/if}

		<!-- Recommended method -->
		{#if methodConfig}
			<div class="flex items-center gap-2 p-3 {methodConfig.color} rounded-lg">
				<methodConfig.icon class="w-5 h-5" />
				<span class="text-sm font-medium">{methodConfig.label}</span>
			</div>
		{/if}

		<!-- Driving time hint -->
		{#if travelData?.drivingTime}
			<div class="flex items-center justify-between py-2 border-t border-neutral-100 dark:border-neutral-700">
				<span class="text-sm text-neutral-600 dark:text-neutral-400">Driving time</span>
				<span class="font-medium text-neutral-900 dark:text-white">{travelData.drivingTime}</span>
			</div>
		{/if}
	</div>

	<!-- Blurred breakdown preview -->
	<div class="relative px-4 pb-2">
		<div class="blur-sm select-none pointer-events-none">
			<div class="grid grid-cols-3 gap-2">
				<div class="text-center p-3 bg-neutral-50 dark:bg-neutral-900/50 rounded-lg">
					<Car class="w-5 h-5 mx-auto mb-1 text-neutral-400" />
					<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-12 mx-auto"></div>
				</div>
				<div class="text-center p-3 bg-neutral-50 dark:bg-neutral-900/50 rounded-lg">
					<Plane class="w-5 h-5 mx-auto mb-1 text-neutral-400" />
					<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-12 mx-auto"></div>
				</div>
				<div class="text-center p-3 bg-neutral-50 dark:bg-neutral-900/50 rounded-lg">
					<Ship class="w-5 h-5 mx-auto mb-1 text-neutral-400" />
					<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-12 mx-auto"></div>
				</div>
			</div>
		</div>
		<div class="absolute inset-0 bg-gradient-to-b from-transparent to-white dark:to-neutral-800"></div>
	</div>

	<!-- CTA -->
	<div class="p-4 bg-neutral-50 dark:bg-neutral-900/50 border-t border-neutral-100 dark:border-neutral-700">
		<button type="button"
			onclick={handleCta}
			class="w-full flex items-center justify-center gap-2 py-2.5 px-4 rounded-lg text-sm font-medium bg-gradient-to-r from-blue-500 to-indigo-500 hover:from-blue-600 hover:to-indigo-600 text-white transition-all"
		>
			<Navigation class="w-4 h-4" />
			See full travel breakdown
			<ArrowRight class="w-4 h-4" />
		</button>
	</div>
</div>
