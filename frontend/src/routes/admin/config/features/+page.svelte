<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import { AdminPage } from '$lib/components/admin/shell';
	import { Button } from '$lib/components/ui/button';
	import FeatureFlagCard from '$lib/components/admin/feature-flags/FeatureFlagCard.svelte';
	import FeatureFlagHistoryDrawer from '$lib/components/admin/feature-flags/FeatureFlagHistoryDrawer.svelte';
	import { featureFlagStore } from '$lib/stores/featureFlagStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import type { FeatureFlagKey, FeatureFlagValue } from '$lib/featureFlags/keys';
	import type { FeatureFlagSnapshot } from '$lib/services/featureFlagService';

	let historyOpen = $state(false);
	let historyFlag = $state<FeatureFlagKey | null>(null);

	const grouped = $derived(() => {
		const out = new Map<string, FeatureFlagSnapshot[]>();
		for (const snap of featureFlagStore.list) {
			const arr = out.get(snap.category) ?? [];
			arr.push(snap);
			out.set(snap.category, arr);
		}
		return Array.from(out.entries()).sort(([a], [b]) => a.localeCompare(b));
	});

	function isParentDisabled(snap: FeatureFlagSnapshot): boolean {
		if (!snap.requiresFlag) return false;
		const parent = featureFlagStore.byKey(snap.requiresFlag);
		return parent ? parent.currentValue !== true : false;
	}

	async function handleSave(
		name: FeatureFlagKey,
		value: FeatureFlagValue,
		reason: string | null
	) {
		try {
			await featureFlagStore.set(name, value, reason);
			notifications.add({
				title: 'Saved',
				message: `${name} updated`,
				type: 'success'
			});
		} catch (err) {
			logger.error('Feature flag save failed', err);
			const msg = err instanceof Error ? err.message : 'Save failed';
			notifications.add({ title: 'Save failed', message: msg, type: 'error' });
			throw err;
		}
	}

	async function handleReset(name: FeatureFlagKey, reason: string | null) {
		try {
			await featureFlagStore.reset(name, reason);
			notifications.add({
				title: 'Reset',
				message: `${name} reset to default`,
				type: 'success'
			});
		} catch (err) {
			logger.error('Feature flag reset failed', err);
			const msg = err instanceof Error ? err.message : 'Reset failed';
			notifications.add({ title: 'Reset failed', message: msg, type: 'error' });
			throw err;
		}
	}

	function showHistory(name: FeatureFlagKey) {
		historyFlag = name;
		historyOpen = true;
	}

	onMount(() => {
		void featureFlagStore.load();
	});

	onDestroy(() => {
		featureFlagStore.dispose();
	});
</script>

<svelte:head>
	<title>Feature Flags — SailNexus</title>
</svelte:head>

<AdminPage
	title="Feature flags"
	description="Persistent, audited control over experimental + sensitive subsystems."
>
	{#snippet actions()}
		<Button variant="outline" onclick={() => featureFlagStore.load()} disabled={featureFlagStore.loading}>
			Refresh
		</Button>
	{/snippet}

	{#if featureFlagStore.loading && featureFlagStore.list.length === 0}
		<div class="flex items-center justify-center py-12">
			<div class="text-center">
				<div class="animate-spin rounded-full h-8 w-8 border-b-2 border-primary mx-auto mb-4"></div>
				<p class="text-muted-foreground">Loading feature flags…</p>
			</div>
		</div>
	{:else if featureFlagStore.error}
		<div class="border border-red-200 bg-red-50 text-red-700 p-4 rounded-md">
			Failed to load feature flags: {featureFlagStore.error}
		</div>
	{:else if featureFlagStore.list.length === 0}
		<p class="text-muted-foreground">No feature flags registered.</p>
	{:else}
		<div class="space-y-8">
			{#each grouped() as [category, items] (category)}
				<section>
					<h2 class="text-sm font-semibold uppercase tracking-wide text-muted-foreground mb-3">
						{category}
					</h2>
					<div class="grid gap-3">
						{#each items as flag (flag.name)}
							<FeatureFlagCard
								{flag}
								parentDisabled={isParentDisabled(flag)}
								onSave={handleSave}
								onReset={handleReset}
								onShowHistory={showHistory}
							/>
						{/each}
					</div>
				</section>
			{/each}
		</div>
	{/if}

	<FeatureFlagHistoryDrawer
		open={historyOpen}
		flagName={historyFlag}
		onOpenChange={(o) => (historyOpen = o)}
	/>
</AdminPage>
