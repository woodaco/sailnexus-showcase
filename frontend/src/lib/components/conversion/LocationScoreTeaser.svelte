<script lang="ts">
	import { goto } from '$app/navigation';
	import { MapPin, Star, CheckCircle, ArrowRight, Compass } from '@lucide/svelte';

	interface LocationScoreData {
		overallScore?: number;
		marinasNearby?: number;
		cruisingGrounds?: string;
		marketDemand?: 'low' | 'medium' | 'high';
		strengths?: string[];
		considerations?: string[];
	}

	interface Props {
		location: string;
		locationData?: LocationScoreData;
		onSignupClick?: () => void;
	}

	let {
		location,
		locationData,
		onSignupClick
	}: Props = $props();

	let score = $derived(locationData?.overallScore ?? 0);
	let topStrength = $derived(locationData?.strengths?.[0]);
	let demandLevel = $derived(locationData?.marketDemand ?? 'medium');

	let scoreColor = $derived(
		score >= 80 ? 'text-seafoam-600 bg-seafoam-100 dark:bg-seafoam-900/30' :
		score >= 60 ? 'text-ocean-600 bg-ocean-100 dark:bg-ocean-900/30' :
		score >= 40 ? 'text-amber-600 bg-amber-100 dark:bg-amber-900/30' :
		'text-red-600 bg-red-100 dark:bg-red-900/30'
	);

	let demandConfig = $derived({
		low: { label: 'Lower demand', color: 'text-amber-600', icon: '!' },
		medium: { label: 'Average demand', color: 'text-ocean-600', icon: '' },
		high: { label: 'High demand', color: 'text-seafoam-600', icon: '' }
	}[demandLevel]);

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
				<div class="w-10 h-10 rounded-xl bg-gradient-to-br from-emerald-500 to-teal-500 flex items-center justify-center">
					<MapPin class="w-5 h-5 text-white" />
				</div>
				<div>
					<h3 class="font-semibold text-neutral-900 dark:text-white">Location Intelligence</h3>
					<p class="text-sm text-neutral-500 dark:text-neutral-400">{location}</p>
				</div>
			</div>
			{#if score > 0}
				<div class="text-center">
					<div class="text-2xl font-bold {score >= 70 ? 'text-seafoam-600' : score >= 50 ? 'text-ocean-600' : 'text-amber-600'}">
						{score}
					</div>
					<div class="text-xs text-neutral-500">/ 100</div>
				</div>
			{/if}
		</div>
	</div>

	<!-- Teaser Content -->
	<div class="p-4 space-y-3">
		<!-- Score breakdown hint -->
		{#if score > 0}
			<div class="flex items-center gap-2 p-3 {scoreColor} rounded-lg">
				<Star class="w-5 h-5" />
				<span class="text-sm font-medium">
					{score >= 80 ? 'Excellent' : score >= 60 ? 'Good' : score >= 40 ? 'Fair' : 'Limited'} sailing location
				</span>
			</div>
		{/if}

		<!-- Top strength shown -->
		{#if topStrength}
			<div class="flex items-start gap-2 py-2">
				<CheckCircle class="w-4 h-4 text-seafoam-500 mt-0.5 flex-shrink-0" />
				<span class="text-sm text-neutral-700 dark:text-neutral-300">{topStrength}</span>
			</div>
		{/if}

		<!-- Market demand -->
		<div class="flex items-center justify-between py-2 border-t border-neutral-100 dark:border-neutral-700">
			<span class="text-sm text-neutral-600 dark:text-neutral-400">Market demand</span>
			<span class="text-sm font-medium {demandConfig.color}">{demandConfig.label}</span>
		</div>

		<!-- Marinas nearby -->
		{#if locationData?.marinasNearby}
			<div class="flex items-center justify-between py-2 border-t border-neutral-100 dark:border-neutral-700">
				<span class="text-sm text-neutral-600 dark:text-neutral-400">Marinas nearby</span>
				<span class="font-medium text-neutral-900 dark:text-white">{locationData.marinasNearby}+</span>
			</div>
		{/if}
	</div>

	<!-- Blurred preview of more details -->
	<div class="relative px-4 pb-2">
		<div class="blur-sm select-none pointer-events-none space-y-2">
			<div class="flex items-center justify-between py-2 border-t border-neutral-100 dark:border-neutral-700">
				<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-28"></div>
				<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-16"></div>
			</div>
			<div class="flex items-center justify-between py-2 border-t border-neutral-100 dark:border-neutral-700">
				<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-32"></div>
				<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-20"></div>
			</div>
		</div>
		<div class="absolute inset-0 bg-gradient-to-b from-transparent to-white dark:to-neutral-800"></div>
	</div>

	<!-- CTA -->
	<div class="p-4 bg-neutral-50 dark:bg-neutral-900/50 border-t border-neutral-100 dark:border-neutral-700">
		<button type="button"
			onclick={handleCta}
			class="w-full flex items-center justify-center gap-2 py-2.5 px-4 rounded-lg text-sm font-medium bg-gradient-to-r from-emerald-500 to-teal-500 hover:from-emerald-600 hover:to-teal-600 text-white transition-all"
		>
			<Compass class="w-4 h-4" />
			See full location analysis
			<ArrowRight class="w-4 h-4" />
		</button>
	</div>
</div>
