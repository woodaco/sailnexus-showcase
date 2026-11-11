<script lang="ts">
	import * as Drawer from '$lib/components/ui/drawer';
	import { Button } from '$lib/components/ui/button';
	import { logger } from '$lib/utils/logger';
	import { featureFlagStore } from '$lib/stores/featureFlagStore.svelte';
	import type { FeatureFlagKey } from '$lib/featureFlags/keys';
	import type { FeatureFlagAuditEntryDto } from '$lib/services/featureFlagService';

	interface Props {
		open: boolean;
		flagName: FeatureFlagKey | null;
		onOpenChange: (open: boolean) => void;
	}

	let { open, flagName, onOpenChange }: Props = $props();

	let entries = $state<FeatureFlagAuditEntryDto[]>([]);
	let loading = $state(false);
	let error = $state<string | null>(null);

	$effect(() => {
		if (open && flagName) {
			void load(flagName);
		} else if (!open) {
			entries = [];
			error = null;
		}
	});

	async function load(name: FeatureFlagKey) {
		loading = true;
		error = null;
		try {
			entries = await featureFlagStore.history(name, 0, 100);
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to load history';
			logger.error('Feature flag history load failed', err);
		} finally {
			loading = false;
		}
	}

	function format(date: string): string {
		try {
			return new Date(date).toLocaleString();
		} catch {
			return date;
		}
	}
</script>

<Drawer.Root {open} {onOpenChange}>
	<Drawer.Content>
		<Drawer.Header>
			<Drawer.Title>History — {flagName ?? ''}</Drawer.Title>
			<Drawer.Description>
				Every toggle, set, and reset of this flag. Most recent first.
			</Drawer.Description>
		</Drawer.Header>

		<div class="px-6 pb-6 max-h-[60vh] overflow-y-auto">
			{#if loading}
				<p class="text-sm text-muted-foreground">Loading…</p>
			{:else if error}
				<p class="text-sm text-red-600">{error}</p>
			{:else if entries.length === 0}
				<p class="text-sm text-muted-foreground">No history yet — this flag has never been overridden.</p>
			{:else}
				<table class="w-full text-sm">
					<thead class="text-xs text-muted-foreground uppercase border-b">
						<tr>
							<th class="text-left py-2 pr-3">When</th>
							<th class="text-left py-2 pr-3">Who</th>
							<th class="text-left py-2 pr-3">Old</th>
							<th class="text-left py-2 pr-3">New</th>
							<th class="text-left py-2">Reason</th>
						</tr>
					</thead>
					<tbody>
						{#each entries as e (e.id)}
							<tr class="border-b last:border-0">
								<td class="py-2 pr-3 whitespace-nowrap">{format(e.changedAtUtc)}</td>
								<td class="py-2 pr-3">{e.changedByUserName ?? '—'}</td>
								<td class="py-2 pr-3 font-mono break-all">{e.oldValue ?? '(default)'}</td>
								<td class="py-2 pr-3 font-mono break-all">{e.newValue}</td>
								<td class="py-2">{e.reason ?? ''}</td>
							</tr>
						{/each}
					</tbody>
				</table>
			{/if}
		</div>

		<Drawer.Footer>
			<Button variant="outline" onclick={() => onOpenChange(false)}>Close</Button>
		</Drawer.Footer>
	</Drawer.Content>
</Drawer.Root>
