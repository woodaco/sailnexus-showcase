<script lang="ts">
	import { Shield, RefreshCw, Users, Database } from '@lucide/svelte';

	interface Props {
		totalListings?: number;
		sourcesCount?: number;
		activeUsers?: number;
		lastUpdated?: string;
		variant?: 'footer' | 'inline' | 'compact';
	}

	let {
		totalListings,
		sourcesCount = 12,
		activeUsers,
		lastUpdated = 'daily',
		variant = 'footer'
	}: Props = $props();

	const stats = $derived(
		[
			totalListings != null ? {
				icon: Database,
				value: totalListings.toLocaleString(),
				label: 'Active Listings',
				color: 'text-ocean-600 dark:text-ocean-400'
			} : null,
			{
				icon: RefreshCw,
				value: `Updated ${lastUpdated}`,
				label: `from ${sourcesCount} sources`,
				color: 'text-aqua-600 dark:text-aqua-400'
			},
			activeUsers != null ? {
				icon: Users,
				value: activeUsers.toLocaleString(),
				label: 'Sailors Trust Us',
				color: 'text-coral-600 dark:text-coral-400'
			} : null,
			{
				icon: Shield,
				value: '100%',
				label: 'Verified Listings',
				color: 'text-seafoam-600 dark:text-seafoam-400'
			}
		].filter((s): s is NonNullable<typeof s> => s !== null)
	);
</script>

{#if variant === 'footer'}
	<div class="bg-neutral-50 dark:bg-neutral-900 border-t border-border dark:border-neutral-800 py-6">
		<div class="container-wide">
			<div class="grid grid-cols-2 md:grid-cols-4 gap-6">
				{#each stats as stat}
					<div class="flex items-center gap-3">
						<div class="w-10 h-10 rounded-xl bg-card dark:bg-neutral-800 shadow-sm flex items-center justify-center">
							<stat.icon class="w-5 h-5 {stat.color}" />
						</div>
						<div>
							<div class="font-semibold text-neutral-900 dark:text-white text-sm">{stat.value}</div>
							<div class="text-xs text-neutral-500 dark:text-neutral-400">{stat.label}</div>
						</div>
					</div>
				{/each}
			</div>
		</div>
	</div>
{:else if variant === 'inline'}
	<div class="flex flex-wrap items-center justify-center gap-6 py-4 text-sm">
		{#each stats as stat}
			<div class="flex items-center gap-2 text-neutral-600 dark:text-neutral-400">
				<stat.icon class="w-4 h-4 {stat.color}" />
				<span class="font-medium">{stat.value}</span>
				<span class="hidden sm:inline">{stat.label}</span>
			</div>
		{/each}
	</div>
{:else if variant === 'compact'}
	<div class="flex items-center gap-4 text-xs text-neutral-500 dark:text-neutral-400">
		{#if totalListings != null}
		<span class="flex items-center gap-1">
			<Database class="w-3 h-3" />
			{totalListings.toLocaleString()} listings
		</span>
		{/if}
		<span class="flex items-center gap-1">
			<RefreshCw class="w-3 h-3" />
			Updated {lastUpdated}
		</span>
		{#if activeUsers != null}
		<span class="flex items-center gap-1">
			<Users class="w-3 h-3" />
			{activeUsers.toLocaleString()} users
		</span>
		{/if}
	</div>
{/if}
