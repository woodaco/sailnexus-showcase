<script lang="ts">
	import { onMount } from 'svelte';
	import { Bell, BellOff, Loader2, AlertTriangle, Send } from '@lucide/svelte';
	import { pushService, type PushStatus } from '$lib/services/pushService.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import { logger } from '$lib/utils/logger';

	let status = $state<PushStatus>({
		supported: false,
		permission: 'unsupported',
		subscribed: false,
		enabledOnServer: false
	});
	let busy = $state(false);
	let error = $state<string | null>(null);

	async function refresh() {
		try {
			status = await pushService.getStatus();
		} catch (err) {
			// Surface only on explicit actions; status refresh is best-effort.
			logger.warn('pushService.getStatus failed', { error: err instanceof Error ? err.message : String(err) });
		}
	}

	onMount(() => {
		refresh();
	});

	async function handleSubscribe() {
		busy = true;
		error = null;
		try {
			await pushService.subscribe();
			await refresh();
			notifications.add({
				type: 'success',
				title: 'Push enabled',
				message: 'This browser will receive SailNexus push notifications.',
				duration: 3500
			});
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to enable push notifications.';
		} finally {
			busy = false;
		}
	}

	async function handleUnsubscribe() {
		busy = true;
		error = null;
		try {
			await pushService.unsubscribe();
			await refresh();
			notifications.add({
				type: 'info',
				title: 'Push disabled',
				message: 'This browser will no longer receive push notifications.',
				duration: 3500
			});
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to disable push notifications.';
		} finally {
			busy = false;
		}
	}

	async function handleTest() {
		busy = true;
		error = null;
		try {
			await pushService.sendTest();
			notifications.add({
				type: 'success',
				title: 'Test push sent',
				message: 'Check your browser notifications.',
				duration: 4000
			});
		} catch (err) {
			error = err instanceof Error ? err.message : 'Test push failed.';
		} finally {
			busy = false;
		}
	}
</script>

<div class="space-y-3" data-testid="webpush-subscriber">
	<div class="flex items-start justify-between gap-4">
		<div class="flex-1">
			<div class="flex items-center gap-2">
				{#if status.subscribed}
					<Bell class="w-4 h-4 text-primary" />
				{:else}
					<BellOff class="w-4 h-4 text-neutral-400" />
				{/if}
				<h4 class="font-medium text-neutral-900 dark:text-white">Browser push notifications</h4>
			</div>
			<p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
				Real-time push notifications from your browser, even when SailNexus is not open.
			</p>

			{#if !status.supported}
				<p class="text-xs text-amber-700 dark:text-amber-400 mt-2 inline-flex items-center gap-1">
					<AlertTriangle class="w-3 h-3" /> Your browser does not support Web Push.
				</p>
			{:else if !status.enabledOnServer}
				<p class="text-xs text-amber-700 dark:text-amber-400 mt-2 inline-flex items-center gap-1">
					<AlertTriangle class="w-3 h-3" /> Push is not yet configured on the server.
				</p>
			{:else if status.permission === 'denied'}
				<p class="text-xs text-rose-700 dark:text-rose-400 mt-2 inline-flex items-center gap-1">
					<AlertTriangle class="w-3 h-3" /> Notifications are blocked in browser settings.
				</p>
			{/if}

			{#if error}
				<p class="text-xs text-rose-700 dark:text-rose-400 mt-2" data-testid="webpush-error">{error}</p>
			{/if}
		</div>

		<div class="flex flex-col gap-2 shrink-0">
			{#if status.subscribed}
				<Button
					variant="outline"
					size="sm"
					disabled={busy}
					onclick={handleUnsubscribe}
					data-testid="webpush-unsubscribe-btn"
				>
					{#if busy}<Loader2 class="w-4 h-4 animate-spin" />{/if}
					Disable
				</Button>
				<Button
					variant="ghost"
					size="sm"
					disabled={busy}
					onclick={handleTest}
					data-testid="webpush-test-btn"
				>
					<Send class="w-4 h-4" />
					Send test
				</Button>
			{:else}
				<Button
					variant="primary"
					size="sm"
					disabled={busy || !status.supported || !status.enabledOnServer || status.permission === 'denied'}
					onclick={handleSubscribe}
					data-testid="webpush-subscribe-btn"
				>
					{#if busy}<Loader2 class="w-4 h-4 animate-spin" />{/if}
					Enable
				</Button>
			{/if}
		</div>
	</div>
</div>
