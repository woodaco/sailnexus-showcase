<script lang="ts">
	/**
	 * Dashboard greeting header + onboarding banner + partial-load warning.
	 * Pure presentational; coordinator owns dismissOnboarding + partialLoadError state.
	 */
	import { goto } from '$app/navigation';
	import { fly } from 'svelte/transition';
	import { Calendar, TrendingUp, User, Compass, X, ArrowRight } from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';

	interface Props {
		greeting: string;
		firstName: string;
		recommendationsCount: number;
		showOnboarding: boolean;
		onDismissOnboarding: () => void;
		partialLoadError: string | null;
		onDismissPartialError: () => void;
	}

	let {
		greeting,
		firstName,
		recommendationsCount,
		showOnboarding,
		onDismissOnboarding,
		partialLoadError,
		onDismissPartialError
	}: Props = $props();
</script>

<div class="flex flex-col sm:flex-row items-start sm:items-center gap-6 mb-8 px-4">
	<div class="w-16 h-16 rounded-2xl bg-gradient-to-br from-ocean-500 to-aqua-600
		flex items-center justify-center shadow-ocean-lg flex-shrink-0">
		<User class="w-8 h-8 text-white" />
	</div>

	<div class="flex-1">
		<h1 class="text-3xl font-bold" data-testid="welcome-message">
			{greeting},
			<span
				class="bg-gradient-to-r from-ocean-600 via-aqua-500 to-ocean-600 bg-clip-text text-transparent"
				data-testid="user-name"
			>
				{firstName}
			</span>!
		</h1>
		<div class="flex flex-wrap items-center gap-4 mt-2 text-sm text-neutral-600 dark:text-neutral-400">
			<span class="flex items-center gap-2">
				<Calendar class="w-4 h-4 text-ocean-500 dark:text-ocean-400" />
				Here's what's happening with your boat search
			</span>
			{#if recommendationsCount > 0}
				<span class="flex items-center gap-2">
					<TrendingUp class="w-4 h-4 text-emerald-500" />
					<span class="font-medium text-emerald-600">{recommendationsCount}</span> new recommendations
				</span>
			{/if}
		</div>
	</div>
</div>

{#if showOnboarding}
	<div
		class="mx-4 mb-6 px-5 py-4 rounded-xl border border-ocean-300 dark:border-ocean-500/40
			bg-gradient-to-r from-ocean-100 via-aqua-100 to-ocean-100
			dark:from-ocean-950 dark:via-slate-900 dark:to-aqua-950
			flex flex-col sm:flex-row items-start sm:items-center gap-4 shadow-sm"
		role="region"
		aria-label="Onboarding"
		data-testid="onboarding-banner"
		transition:fly={{ y: -12, duration: 300 }}
	>
		<div class="w-10 h-10 rounded-xl bg-gradient-to-br from-ocean-500 to-aqua-600
			flex items-center justify-center shadow-md flex-shrink-0">
			<Compass class="w-5 h-5 text-white" />
		</div>
		<div class="flex-1 min-w-0">
			<p class="font-semibold text-ocean-950 dark:text-white">
				Welcome aboard — start by browsing boats
			</p>
			<p class="text-sm text-ocean-800 dark:text-ocean-200 mt-0.5">
				Save favorites, set alerts, and we'll keep watch on the market for you.
			</p>
		</div>
		<div class="flex items-center gap-2 flex-shrink-0">
			<Button variant="primary" onclick={() => goto('/app/boat-listings')} data-testid="onboarding-cta">
				Browse boats
				<ArrowRight class="w-4 h-4 ml-1" />
			</Button>
			<button
				type="button"
				onclick={onDismissOnboarding}
				class="p-2 rounded-lg hover:bg-ocean-200 dark:hover:bg-ocean-800/60
					text-ocean-700 dark:text-ocean-300 transition-colors"
				aria-label="Dismiss onboarding banner"
				data-testid="onboarding-dismiss"
			>
				<X class="w-4 h-4" />
			</button>
		</div>
	</div>
{/if}

{#if partialLoadError}
	<div
		class="mx-4 mb-6 px-4 py-3 rounded-lg border border-amber-300 dark:border-amber-600
			bg-amber-50 dark:bg-amber-900/20 text-amber-800 dark:text-amber-300 text-sm
			flex items-center justify-between gap-3"
		role="alert"
		data-testid="partial-load-warning"
	>
		<span>{partialLoadError}</span>
		<button
			type="button"
			onclick={onDismissPartialError}
			class="flex-shrink-0 p-1 rounded hover:bg-amber-200 dark:hover:bg-amber-800/40 transition-colors"
			aria-label="Dismiss warning"
		>
			<X class="w-4 h-4" />
		</button>
	</div>
{/if}
