<script lang="ts">
	import { onMount } from 'svelte';
	import { Button } from '$lib/components/ui/button';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { ShieldCheck, RefreshCw, ExternalLink } from '@lucide/svelte';
	import { featureFlagStore } from '$lib/stores/featureFlagStore.svelte';

	onMount(() => {
		if (featureFlagStore.list.length === 0) {
			void featureFlagStore.load();
		}
	});
</script>

<ConfigSection
	id="feature-flags"
	title="Feature Flags"
	description="Live values from the canonical feature-flag endpoint that gates app behavior"
	number={9}
	color="aqua"
	icon={ShieldCheck}
>
	{#snippet headerActions()}
		<Button
			variant="outline"
			onclick={() => featureFlagStore.load()}
			disabled={featureFlagStore.loading}
			size="sm"
		>
			<RefreshCw class="w-4 h-4 mr-1 {featureFlagStore.loading ? 'animate-spin' : ''}" />
			Refresh
		</Button>
		<Button variant="default" href="/admin/config/features" size="sm">
			Edit Flags
			<ExternalLink class="w-3 h-3 ml-1" />
		</Button>
	{/snippet}

	<div class="space-y-3" data-testid="feature-flags-section">
		<p class="text-xs text-muted-foreground">
			Read-only view sourced from <code class="text-xs">/api/admin/feature-flags</code> — the
			same endpoint that gates feature behavior across the app. To change values, use the
			<a href="/admin/config/features" class="text-primary hover:underline">Feature Flags editor</a>.
		</p>

		{#if featureFlagStore.loading && featureFlagStore.list.length === 0}
			<div class="flex items-center justify-center py-6 gap-3">
				<RefreshCw class="w-5 h-5 text-aqua-600 animate-spin" />
				<span class="text-muted-foreground">Loading feature flags...</span>
			</div>
		{:else if featureFlagStore.error}
			<div class="p-3 bg-red-50 dark:bg-red-900/20 border border-red-200 dark:border-red-800 rounded-lg text-sm text-red-700 dark:text-red-300">
				{featureFlagStore.error}
			</div>
		{:else if featureFlagStore.list.length === 0}
			<div class="text-sm text-muted-foreground">No feature flags returned.</div>
		{:else}
			<div class="grid gap-2">
				{#each featureFlagStore.list as flag (flag.name)}
					<div
						class="flex items-center justify-between p-3 bg-muted/30 rounded-lg"
						data-testid="feature-flag-row"
					>
						<div class="flex flex-col">
							<span class="text-sm font-medium font-mono">{flag.name}</span>
							<span class="text-xs text-muted-foreground">{flag.category}</span>
						</div>
						{#if flag.kind === 'Bool'}
							<Badge
								variant={flag.currentValue === true ? 'default' : 'secondary'}
								class={flag.currentValue === true ? 'bg-green-50 border-green-200 text-green-700' : ''}
							>
								{flag.currentValue === true ? 'Enabled' : 'Disabled'}
							</Badge>
						{:else if typeof flag.currentValue === 'string'}
							<span
								class="text-xs font-mono text-muted-foreground truncate max-w-md"
								title={flag.currentValue}
							>
								{flag.currentValue || '(empty)'}
							</span>
						{:else}
							<span class="text-xs text-muted-foreground italic">(empty)</span>
						{/if}
					</div>
				{/each}
			</div>
		{/if}
	</div>
</ConfigSection>
