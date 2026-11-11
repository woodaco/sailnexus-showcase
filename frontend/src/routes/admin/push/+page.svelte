<script lang="ts">
	import { onMount } from 'svelte';
	import { Bell, KeyRound, RefreshCw, Send, Loader2, Copy, Check } from '@lucide/svelte';
	import apiService from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import Card from '$lib/components/ui/Card.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import Input from '$lib/components/ui/Input.svelte';
	import * as AlertDialog from '$lib/components/ui/alert-dialog';
	import { AdminPage } from '$lib/components/admin/shell';

	interface VapidKeyPair {
		publicKey: string;
		subject: string;
		enabled: boolean;
		generatedAt?: string | null;
		// The private signing key is server-only and never sent to the client;
		// the API reports only whether one is configured.
		hasPrivateKey: boolean;
	}

	interface WebPushSendResult {
		sentCount: number;
		failedCount: number;
		disabledCount: number;
		skipped: boolean;
		skipReason?: string | null;
		details: Array<{
			subscriptionId: number;
			endpoint: string;
			success: boolean;
			statusCode?: number | null;
			error?: string | null;
			disabled: boolean;
		}>;
	}

	let keys = $state<VapidKeyPair | null>(null);
	let loading = $state(true);
	let busy = $state(false);
	let testUserId = $state<number | null>(null);
	let testResult = $state<WebPushSendResult | null>(null);
	let copiedPublic = $state(false);
	let showRotateConfirm = $state(false);

	async function loadKeys() {
		loading = true;
		try {
			const resp = await apiService.get<VapidKeyPair>('/api/admin/push/keys');
			keys = resp.data ?? null;
		} catch (err) {
			notifications.add({
				type: 'error',
				title: 'Failed to load VAPID keys',
				message: err instanceof Error ? err.message : 'Unknown error'
			});
		} finally {
			loading = false;
		}
	}

	async function generateKeys() {
		busy = true;
		try {
			const resp = await apiService.post<VapidKeyPair>('/api/admin/push/generate-keys', {});
			keys = resp.data ?? null;
			notifications.add({
				type: 'success',
				title: 'VAPID keypair ready',
				message: 'Push notifications are now enabled server-side.'
			});
		} catch (err) {
			notifications.add({
				type: 'error',
				title: 'Generate keys failed',
				message: err instanceof Error ? err.message : 'Unknown error'
			});
		} finally {
			busy = false;
		}
	}

	function requestRotateKeys() {
		showRotateConfirm = true;
	}

	async function regenerateKeys() {
		showRotateConfirm = false;
		busy = true;
		try {
			const resp = await apiService.post<VapidKeyPair>('/api/admin/push/regenerate-keys', {});
			keys = resp.data ?? null;
			notifications.add({
				type: 'warning',
				title: 'VAPID keypair rotated',
				message: 'All existing browser subscriptions have been retired.'
			});
		} catch (err) {
			notifications.add({
				type: 'error',
				title: 'Regenerate keys failed',
				message: err instanceof Error ? err.message : 'Unknown error'
			});
		} finally {
			busy = false;
		}
	}

	async function sendTest() {
		if (!testUserId) {
			notifications.add({ type: 'warning', title: 'User id required', message: 'Enter a numeric user id to test.' });
			return;
		}
		busy = true;
		testResult = null;
		try {
			const resp = await apiService.post<WebPushSendResult>(`/api/admin/push/test/${testUserId}`, {});
			testResult = resp.data ?? null;
		} catch (err) {
			notifications.add({
				type: 'error',
				title: 'Test push failed',
				message: err instanceof Error ? err.message : 'Unknown error'
			});
		} finally {
			busy = false;
		}
	}

	async function copyPublic() {
		if (!keys?.publicKey) return;
		try {
			await navigator.clipboard.writeText(keys.publicKey);
			copiedPublic = true;
			setTimeout(() => (copiedPublic = false), 1500);
		} catch {
			/* clipboard not available */
		}
	}

	onMount(() => {
		loadKeys();
	});
</script>

<svelte:head>
	<title>Web push — SailNexus</title>
</svelte:head>

<AdminPage
	title="Web push"
	description="Manage the server-side VAPID keypair that authorizes every Web Push delivery. Rotate keys rarely — rotation retires every active browser subscription."
>
<div class="space-y-6 max-w-4xl">
	<Card>
		<div class="flex items-center justify-between mb-4">
			<h2 class="text-lg font-semibold text-neutral-900 dark:text-white flex items-center gap-2">
				<KeyRound class="w-5 h-5" /> VAPID Keypair
			</h2>
			<Button variant="ghost" size="sm" onclick={loadKeys} disabled={loading}>
				<RefreshCw class="w-4 h-4 {loading ? 'animate-spin' : ''}" /> Refresh
			</Button>
		</div>

		{#if loading}
			<p class="text-sm text-neutral-500">Loading…</p>
		{:else if !keys || !keys.publicKey}
			<div class="space-y-4">
				<p class="text-sm text-neutral-700 dark:text-neutral-300">
					No VAPID keypair has been generated yet. Push notifications are currently disabled.
				</p>
				<Button variant="primary" onclick={generateKeys} disabled={busy}>
					{#if busy}<Loader2 class="w-4 h-4 animate-spin" />{/if}
					Generate keypair
				</Button>
			</div>
		{:else}
			<div class="space-y-3">
				<div class="flex items-center gap-2">
					<span class="inline-flex items-center gap-1 text-sm font-medium px-2 py-0.5 rounded-full {keys.enabled ? 'bg-emerald-100 text-emerald-700 dark:bg-emerald-900/30 dark:text-emerald-300' : 'bg-neutral-100 text-neutral-600 dark:bg-neutral-800 dark:text-neutral-300'}">
						{keys.enabled ? 'Enabled' : 'Disabled'}
					</span>
					{#if keys.generatedAt}
						<span class="text-xs text-neutral-500">Generated {new Date(keys.generatedAt).toLocaleString()}</span>
					{/if}
				</div>

				<div>
					<label for="vapid-public" class="text-xs font-medium text-neutral-600 dark:text-neutral-400 block mb-1">Public key (safe to share)</label>
					<div class="flex gap-2">
						<input id="vapid-public" type="text" readonly value={keys.publicKey}
							class="flex-1 font-mono text-xs px-2 py-1 rounded border border-neutral-200 dark:border-neutral-700 bg-neutral-50 dark:bg-neutral-900 text-neutral-800 dark:text-neutral-200" />
						<Button variant="outline" size="sm" onclick={copyPublic}>
							{#if copiedPublic}<Check class="w-4 h-4" />{:else}<Copy class="w-4 h-4" />{/if}
						</Button>
					</div>
				</div>

				<div>
					<label for="vapid-subject" class="text-xs font-medium text-neutral-600 dark:text-neutral-400 block mb-1">Subject (VAPID sub claim)</label>
					<input id="vapid-subject" type="text" readonly value={keys.subject}
						class="w-full font-mono text-xs px-2 py-1 rounded border border-neutral-200 dark:border-neutral-700 bg-neutral-50 dark:bg-neutral-900 text-neutral-800 dark:text-neutral-200" />
				</div>

				<div>
					<span class="text-xs font-medium text-neutral-600 dark:text-neutral-400 block mb-1">Private key (server-only)</span>
					<p class="text-xs text-neutral-800 dark:text-neutral-200">
						{keys.hasPrivateKey ? 'Configured — held server-side and never exposed to the browser.' : 'Not configured.'}
					</p>
				</div>

				<div class="pt-3 border-t border-neutral-200 dark:border-neutral-700">
					<Button variant="outline" onclick={requestRotateKeys} disabled={busy}>
						{#if busy}<Loader2 class="w-4 h-4 animate-spin" />{/if}
						Rotate keypair (retires all subscriptions)
					</Button>
				</div>
			</div>
		{/if}
	</Card>

	<Card>
		<h2 class="text-lg font-semibold text-neutral-900 dark:text-white flex items-center gap-2 mb-4">
			<Send class="w-5 h-5" /> Send test push
		</h2>
		<p class="text-sm text-neutral-600 dark:text-neutral-400 mb-4">
			Fan a test payload out to every active subscription of a given business user id.
		</p>

		<div class="flex items-end gap-3">
			<div class="flex-1 max-w-xs">
				<Input
					label="User id"
					type="number"
					bind:value={testUserId as unknown as string}
					placeholder="123"
				/>
			</div>
			<Button variant="primary" onclick={sendTest} disabled={busy || !testUserId}>
				{#if busy}<Loader2 class="w-4 h-4 animate-spin" />{/if}
				Send
			</Button>
		</div>

		{#if testResult}
			<div class="mt-4 p-3 rounded border border-neutral-200 dark:border-neutral-700 bg-neutral-50 dark:bg-neutral-900/50">
				{#if testResult.skipped}
					<p class="text-sm text-amber-700 dark:text-amber-400">Skipped: {testResult.skipReason}</p>
				{:else}
					<p class="text-sm text-neutral-800 dark:text-neutral-200">
						Sent: <strong>{testResult.sentCount}</strong> &nbsp;
						Failed: <strong>{testResult.failedCount}</strong> &nbsp;
						Retired: <strong>{testResult.disabledCount}</strong>
					</p>
					{#if testResult.details.length}
						<ul class="mt-2 text-xs space-y-1">
							{#each testResult.details as d (d.subscriptionId)}
								<li class="font-mono">
									#{d.subscriptionId} · HTTP {d.statusCode ?? '—'} ·
									{d.success ? 'ok' : d.disabled ? 'retired' : 'failed'}
									{#if d.error}<span class="text-rose-600 dark:text-rose-400"> — {d.error}</span>{/if}
								</li>
							{/each}
						</ul>
					{/if}
				{/if}
			</div>
		{/if}
	</Card>
</div>
</AdminPage>

<AlertDialog.Root bind:open={showRotateConfirm}>
	<AlertDialog.Content>
		<AlertDialog.Header>
			<AlertDialog.Title>Rotate VAPID keypair?</AlertDialog.Title>
			<AlertDialog.Description>
				Rotating the VAPID keypair will retire every existing push subscription. Users will need to re-enable push notifications in their browser. This cannot be undone.
			</AlertDialog.Description>
		</AlertDialog.Header>
		<AlertDialog.Footer>
			<AlertDialog.Cancel onclick={() => (showRotateConfirm = false)}>Cancel</AlertDialog.Cancel>
			<AlertDialog.Action class="bg-destructive text-destructive-foreground hover:bg-destructive/90" onclick={regenerateKeys}>Rotate keypair</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
