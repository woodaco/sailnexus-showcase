<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import * as signalR from '@microsoft/signalr';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { Button } from '$lib/components/ui/button';
	import { AlertTriangle, RefreshCw } from '@lucide/svelte';
	import { logger } from '$lib/utils/logger';

	type Status = 'connected' | 'reconnecting' | 'disconnected';

	let status = $state<Status>('connected');
	let manualRetrying = $state(false);
	let hasBeenDisconnected = false;
	let pollHandle: ReturnType<typeof setInterval> | null = null;

	const isVisible = $derived(status !== 'connected');

	function evaluateState(): Status {
		// The analytics page consumes events from the scraper hub. Observe
		// its underlying SignalR connection state without mutating
		// signalrService internals (preserves wave 23 mobile reconnect
		// tuning + wave 25 leak fix).
		const conn = signalrService.scraperConnection;
		if (!signalrService.connectionStarted) return 'disconnected';
		if (!conn) return 'disconnected';
		switch (conn.state) {
			case signalR.HubConnectionState.Connected:
				return 'connected';
			case signalR.HubConnectionState.Reconnecting:
			case signalR.HubConnectionState.Connecting:
				return 'reconnecting';
			case signalR.HubConnectionState.Disconnected:
			case signalR.HubConnectionState.Disconnecting:
			default:
				return 'disconnected';
		}
	}

	function applyState(next: Status) {
		const prev = status;
		if (prev === next) return;
		status = next;

		if (next !== 'connected') {
			hasBeenDisconnected = true;
		} else if (next === 'connected' && hasBeenDisconnected) {
			hasBeenDisconnected = false;
			manualRetrying = false;
			notifications?.add({
				type: 'success',
				title: 'Realtime updates restored',
				message: 'Analytics is live again.',
				duration: 4000
			});
		}
	}

	async function handleRetry() {
		if (manualRetrying) return;
		manualRetrying = true;
		try {
			// signalrService.reconnect() uses already-tuned backoff/start logic.
			await signalrService.reconnect();
		} catch (err) {
			logger.error('Analytics manual reconnect failed:', err);
		} finally {
			// Re-evaluate after attempt; auto-poll will pick up final state.
			applyState(evaluateState());
			// Don't keep the spinner forever if connection is still pending.
			setTimeout(() => {
				if (status === 'connected') manualRetrying = false;
			}, 1500);
		}
	}

	onMount(() => {
		applyState(evaluateState());
		// Poll the connection state every second. SignalR's auto-reconnect
		// handles backoff internally — we just observe.
		pollHandle = setInterval(() => {
			applyState(evaluateState());
		}, 1000);
	});

	onDestroy(() => {
		if (pollHandle) clearInterval(pollHandle);
	});
</script>

{#if isVisible}
	<div
		role="status"
		aria-live="polite"
		class="flex items-center justify-between gap-3 rounded-md border border-amber-300 bg-amber-50 px-4 py-3 text-amber-900 shadow-sm"
	>
		<div class="flex items-center gap-2">
			<AlertTriangle class="h-5 w-5 text-amber-600" aria-hidden="true" />
			<span class="text-sm font-medium">
				Realtime updates disconnected — retrying
				{#if status === 'reconnecting'}
					<span class="ml-1 text-xs text-amber-700">(reconnecting…)</span>
				{/if}
			</span>
		</div>
		<Button
			variant="outline"
			size="sm"
			onclick={handleRetry}
			disabled={manualRetrying}
			class="border-amber-400 bg-white text-amber-900 hover:bg-amber-100"
		>
			<RefreshCw class="mr-2 h-3.5 w-3.5 {manualRetrying ? 'animate-spin' : ''}" />
			{manualRetrying ? 'Retrying…' : 'Retry'}
		</Button>
	</div>
{/if}
