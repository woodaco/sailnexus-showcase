<script lang="ts">
	import { onMount } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { showConfirm } from '$lib/stores/confirmDialog.svelte';
	import { logger } from '$lib/utils/logger';
	import { Link2, Unlink, Loader2, CheckCircle2, AlertCircle } from '@lucide/svelte';

	const log = logger.scoped('ConnectedAccountsPanel');

	type OAuthProvider = { name: string; displayName: string };
	type ConnectedAccount = { provider: string; isConnected: boolean; email?: string | null };

	let providers = $state<OAuthProvider[]>([]);
	let connected = $state<ConnectedAccount[]>([]);
	let loading = $state(true);
	let unlinkingProvider = $state<string | null>(null);

	async function refresh() {
		loading = true;
		try {
			const [providersRes, connectedRes] = await Promise.all([
				apiService.get<OAuthProvider[]>('/api/auth/oauth/providers'),
				apiService.get<ConnectedAccount[]>('/api/auth/connected-accounts')
			]);
			providers = Array.isArray(providersRes?.data) ? providersRes.data : [];
			connected = Array.isArray(connectedRes?.data) ? connectedRes.data : [];
		} catch (err) {
			log.error('Failed to load connected accounts', err);
			toastStore.error('Load failed', 'Failed to load connected accounts');
		} finally {
			loading = false;
		}
	}

	function isConnected(providerName: string): boolean {
		return connected.some((c) => c.provider.toLowerCase() === providerName.toLowerCase());
	}

	function linkHref(providerName: string): string {
		const slug = providerName.toLowerCase();
		return `/api/auth/oauth/${slug}/link-challenge?returnTo=/app/settings?section=security`;
	}

	async function unlink(providerName: string) {
		const ok = await showConfirm({
			title: `Unlink ${providerName}?`,
			message: `Unlink your ${providerName} account? You'll need a password or another provider to sign in next time.`,
			confirmLabel: 'Unlink',
			variant: 'destructive'
		});
		if (!ok) {
			return;
		}
		unlinkingProvider = providerName;
		try {
			await apiService.delete(`/api/auth/oauth/${providerName.toLowerCase()}/unlink`);
			toastStore.success('Unlinked', `${providerName} account unlinked`);
			await refresh();
		} catch (err) {
			log.error('Unlink failed', err);
			toastStore.error('Unlink failed', `Failed to unlink ${providerName}`);
		} finally {
			unlinkingProvider = null;
		}
	}

	onMount(refresh);
</script>

<div class="rounded-lg border border-neutral-200 dark:border-neutral-700 p-5 bg-white dark:bg-neutral-900">
	<div class="flex items-center gap-3 mb-4">
		<Link2 class="w-5 h-5 text-ocean-600" />
		<h3 class="text-lg font-semibold text-neutral-900 dark:text-white">Connected Accounts</h3>
	</div>

	{#if loading}
		<div class="flex items-center gap-2 text-sm text-neutral-600 dark:text-neutral-400">
			<Loader2 class="w-4 h-4 animate-spin" /> Loading…
		</div>
	{:else if providers.length === 0}
		<p class="text-sm text-neutral-600 dark:text-neutral-400 flex items-center gap-2">
			<AlertCircle class="w-4 h-4" />
			No OAuth providers are configured for this deployment.
		</p>
	{:else}
		<div class="space-y-3">
			{#each providers as provider (provider.name)}
				{@const linked = isConnected(provider.name)}
				<div class="flex items-center justify-between rounded border border-neutral-200 dark:border-neutral-700 p-3">
					<div class="flex items-center gap-3">
						<span class="font-medium text-neutral-900 dark:text-white">{provider.displayName}</span>
						{#if linked}
							<span class="inline-flex items-center gap-1 text-xs text-emerald-600">
								<CheckCircle2 class="w-4 h-4" /> connected
							</span>
						{:else}
							<span class="text-xs text-neutral-500">not connected</span>
						{/if}
					</div>
					{#if linked}
						<button
							type="button"
							onclick={() => unlink(provider.name)}
							disabled={unlinkingProvider === provider.name}
							class="inline-flex items-center gap-2 px-3 py-1.5 text-sm rounded border border-red-300 text-red-600 hover:bg-red-50 dark:hover:bg-red-950/20 disabled:opacity-50"
						>
							{#if unlinkingProvider === provider.name}
								<Loader2 class="w-4 h-4 animate-spin" />
							{:else}
								<Unlink class="w-4 h-4" />
							{/if}
							Unlink
						</button>
					{:else}
						<a
							href={linkHref(provider.name)}
							class="inline-flex items-center gap-2 px-3 py-1.5 text-sm rounded bg-ocean-600 hover:bg-ocean-700 text-white"
						>
							<Link2 class="w-4 h-4" /> Connect
						</a>
					{/if}
				</div>
			{/each}
		</div>
	{/if}
</div>
