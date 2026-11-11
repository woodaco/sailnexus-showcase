<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { apiService } from '$lib/services/apiService';
	import { RefreshCw, Shield } from '@lucide/svelte';
	import * as AlertDialog from '$lib/components/ui/alert-dialog';
	import BreakerCard from '$lib/components/admin/anti-bot/BreakerCard.svelte';
	import ConfigGrid from '$lib/components/admin/anti-bot/ConfigGrid.svelte';
	import DomainPolicyDialog from '$lib/components/admin/anti-bot/DomainPolicyDialog.svelte';
	import JsonSection from '$lib/components/admin/anti-bot/JsonSection.svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError,
		AdminEmpty
	} from '$lib/components/admin/shell';

	interface AntiBotStatus {
		config: {
			defaultFetchStrategy: string;
			enableSessionWarmup: boolean;
			sessionTtlSeconds: number;
			rateLimitMinDelayMs: number;
			rateLimitMaxDelayMs: number;
			rateLimitMaxConcurrentPerDomain: number;
			protectedDomains: string[];
		};
		learner: Record<string, unknown>;
		circuitBreakers: Record<
			string,
			{
				status: string;
				failureCount: number;
				lastFailure?: string;
			}
		>;
		sessionPool: Record<string, unknown>;
		rateLimiter: Record<string, unknown>;
	}

	let status: AntiBotStatus | null = $state(null);
	let loading = $state(false);
	let refreshing = $state(false);
	let error = $state<string | null>(null);
	let operationInProgress = $state<string | null>(null);

	let showConfirmDialog = $state(false);
	let pendingOperation = $state<{ domain?: string; type: 'domain' | 'all' } | null>(null);

	let showPolicyDialog = $state(false);
	let policyDialogDomain = $state('');

	let autoRefreshInterval: ReturnType<typeof setInterval> | null = null;

	onMount(async () => {
		// Auth + role check is handled centrally by /admin/+layout.ts.
		await loadStatus();
		autoRefreshInterval = setInterval(() => {
			loadStatus(true);
		}, 10000);
	});

	onDestroy(() => {
		if (autoRefreshInterval) clearInterval(autoRefreshInterval);
	});

	async function loadStatus(silent = false) {
		try {
			if (!silent) loading = true;
			refreshing = true;
			error = null;

			const response = await apiService.getAntiBotStatus<AntiBotStatus>();
			if (!response.success || !response.data) {
				throw new Error(response.error ?? `HTTP ${response.statusCode ?? 'error'}`);
			}

			status = response.data;
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to load anti-bot status';
			if (!silent) {
				notifications.add({
					type: 'error',
					title: 'Loading Error',
					message: error,
					duration: 5000
				});
			}
		} finally {
			loading = false;
			refreshing = false;
		}
	}

	function resetDomain(domain: string) {
		pendingOperation = { domain, type: 'domain' };
		showConfirmDialog = true;
	}

	function editDomain(domain: string) {
		policyDialogDomain = domain;
		showPolicyDialog = true;
	}

	function resetAll() {
		pendingOperation = { type: 'all' };
		showConfirmDialog = true;
	}

	async function confirmOperation() {
		if (!pendingOperation) return;

		try {
			operationInProgress =
				pendingOperation.type === 'all' ? 'reset-all' : `reset-${pendingOperation.domain}`;

			const response =
				pendingOperation.type === 'all'
					? await apiService.resetAllAntiBot()
					: await apiService.resetAntiBotDomain(pendingOperation.domain!);
			if (!response.success) {
				throw new Error(response.error ?? `HTTP ${response.statusCode ?? 'error'}`);
			}

			notifications.add({
				type: 'success',
				title: 'Reset Complete',
				message:
					pendingOperation.type === 'all'
						? 'All anti-bot state cleared successfully'
						: `Anti-bot state reset for ${pendingOperation.domain}`,
				duration: 3000
			});

			await loadStatus();
		} catch (err) {
			notifications.add({
				type: 'error',
				title: 'Reset Failed',
				message: err instanceof Error ? err.message : 'Failed to reset anti-bot state',
				duration: 5000
			});
		} finally {
			operationInProgress = null;
			showConfirmDialog = false;
			pendingOperation = null;
		}
	}
</script>

<svelte:head>
	<title>Anti-bot — SailNexus</title>
</svelte:head>

<AdminPage
	title="Anti-bot administration"
	description="Manage anti-bot pipeline state, circuit breakers, and domain-specific strategies"
>
	{#snippet actions()}
		<button
			type="button"
			onclick={() => loadStatus()}
			disabled={refreshing}
			class="inline-flex items-center gap-1.5 rounded-md border border-cyan-400/30 bg-cyan-400/5 px-2.5 py-1.5 text-sm text-cyan-100 hover:bg-cyan-400/15 disabled:opacity-50"
		>
			<RefreshCw class="h-4 w-4 {refreshing ? 'animate-spin' : ''}" />
			<span class="hidden sm:inline">{refreshing ? 'Refreshing…' : 'Refresh'}</span>
		</button>
		<button
			type="button"
			onclick={() => resetAll()}
			disabled={operationInProgress !== null}
			class="inline-flex items-center gap-1.5 rounded-md bg-rose-600 px-2.5 py-1.5 text-sm font-semibold text-white hover:bg-rose-500 disabled:opacity-50"
		>
			Reset all
		</button>
	{/snippet}

	{#if loading}
		<AdminLoading label="Loading anti-bot status…" />
	{:else if error}
		<AdminError
			title="Unable to load anti-bot status"
			message={error}
			onRetry={() => loadStatus()}
		/>
	{:else if status}
		<div class="space-y-4">
			<p class="text-xs text-cyan-300/60">Auto-refreshing every 10s</p>

			<ConfigGrid config={status.config} />

			<AdminSection title="Circuit breakers">
				{#if Object.keys(status.circuitBreakers).length > 0}
					<div class="grid grid-cols-1 gap-3 md:grid-cols-2 xl:grid-cols-3">
						{#each Object.entries(status.circuitBreakers) as [domain, breaker] (domain)}
							<BreakerCard
								{domain}
								{breaker}
								isResetting={operationInProgress === `reset-${domain}`}
								onReset={resetDomain}
								onEdit={editDomain}
							/>
						{/each}
					</div>
				{:else}
					<AdminEmpty title="No circuit breakers" description="Nothing has tripped recently." />
				{/if}
			</AdminSection>

			<JsonSection title="Strategy learner cache" data={status.learner} />
			<JsonSection title="Session pool" data={status.sessionPool} />
			<JsonSection title="Rate limiter" data={status.rateLimiter} />
		</div>
	{:else}
		<AdminEmpty
			icon={Shield}
			title="No anti-bot status data loaded"
			description="The anti-bot pipeline did not return any state."
		/>
	{/if}
</AdminPage>

<DomainPolicyDialog
	bind:open={showPolicyDialog}
	domain={policyDialogDomain}
	onClose={() => {
		policyDialogDomain = '';
	}}
	onSaved={() => loadStatus()}
/>

<AlertDialog.Root bind:open={showConfirmDialog}>
	<AlertDialog.Content>
		<AlertDialog.Header>
			<AlertDialog.Title>Confirm Reset Operation</AlertDialog.Title>
		</AlertDialog.Header>
		<AlertDialog.Description>
			{#if pendingOperation?.type === 'domain'}
				This will clear the learned strategy and reset the circuit breaker for
				<strong>{pendingOperation.domain}</strong>. The learner will re-probe this domain on the
				next fetch.
			{:else}
				This will clear ALL learned strategies and reset ALL circuit breakers. This is useful after
				major configuration changes (proxy rotation, FlareSolverr upgrades, etc.).
			{/if}
		</AlertDialog.Description>
		<AlertDialog.Footer>
			<AlertDialog.Cancel
				onclick={() => {
					showConfirmDialog = false;
					pendingOperation = null;
				}}>Cancel</AlertDialog.Cancel
			>
			<AlertDialog.Action onclick={confirmOperation} class="bg-red-600 hover:bg-red-700">
				Reset
			</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>

