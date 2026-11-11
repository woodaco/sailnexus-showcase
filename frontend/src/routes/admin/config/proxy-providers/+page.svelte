<script lang="ts">
	import { onMount } from 'svelte';
	import { AdminPage } from '$lib/components/admin/shell';
	import { Button } from '$lib/components/ui/button';
	import { buttonVariants } from '$lib/components/ui/button';
	import * as Card from '$lib/components/ui/card';
	import * as AlertDialog from '$lib/components/ui/alert-dialog';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import type {
		ProxyProviderConfiguration,
		CreateProxyProviderConfigurationRequest,
		UpdateProxyProviderConfigurationRequest
	} from '$lib/types/proxyProviderConfiguration';
	import {
		PROXY_PROVIDER_TYPES,
		DEFAULT_PROXY_HOSTS
	} from '$lib/types/proxyProviderConfiguration';
	import { Shield, Plus, RefreshCw } from '@lucide/svelte';
	import ProxyProviderStatsCards from './_components/ProxyProviderStatsCards.svelte';
	import ProxyProviderCard from './_components/ProxyProviderCard.svelte';
	import ProxyProviderDialog from './_components/ProxyProviderDialog.svelte';

	let providers = $state<ProxyProviderConfiguration[]>([]);
	let loading = $state(false);
	let saving = $state(false);
	let deleting = $state<number | null>(null);
	let toggling = $state<number | null>(null);
	let creatingDefaults = $state(false);
	let showDeleteConfirmDialog = $state(false);
	let pendingDeleteProvider = $state<ProxyProviderConfiguration | null>(null);

	// Dialog state
	let showDialog = $state(false);
	let dialogMode = $state<'create' | 'edit'>('create');
	let editingProvider = $state<ProxyProviderConfiguration | null>(null);

	// Form state
	let formData = $state<CreateProxyProviderConfigurationRequest>(buildEmptyForm());

	function buildEmptyForm(): CreateProxyProviderConfigurationRequest {
		return {
			providerType: 'IPRoyal',
			name: '',
			isEnabled: false,
			credentialsConfigKey: '',
			proxyHost: '',
			proxyPort: 32101,
			protocol: 'http',
			country: '',
			city: '',
			state: '',
			sessionType: 'rotating',
			sessionDurationMinutes: 10,
			useResidential: true,
			useDatacenter: false,
			useMobile: false,
			maxRequestsPerMinute: 0,
			maxConcurrentConnections: 10,
			connectionTimeoutSeconds: 30
		};
	}

	// Stats
	let stats = $derived.by(() => {
		const total = providers.length;
		const enabled = providers.filter((p) => p.isEnabled).length;
		const totalRequests = providers.reduce((sum, p) => sum + p.totalRequests, 0);
		const avgSuccessRate =
			providers.length > 0
				? providers.reduce((sum, p) => sum + p.successRate, 0) / providers.length
				: 0;
		return { total, enabled, totalRequests, avgSuccessRate };
	});

	onMount(async () => {
		await loadProviders();
	});

	async function loadProviders() {
		try {
			loading = true;
			const response = await apiService.get<ProxyProviderConfiguration[]>('/api/proxyproviderconfiguration');
			if (response.success && response.data) {
				providers = response.data;
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Failed to load proxy providers', type: 'error' });
		} finally {
			loading = false;
		}
	}

	function openCreateDialog() {
		dialogMode = 'create';
		editingProvider = null;
		formData = buildEmptyForm();
		showDialog = true;
	}

	function openEditDialog(provider: ProxyProviderConfiguration) {
		dialogMode = 'edit';
		editingProvider = provider;
		formData = {
			providerType: provider.providerType,
			name: provider.name,
			isEnabled: provider.isEnabled,
			credentialsConfigKey: provider.credentialsConfigKey || '',
			proxyHost: provider.proxyHost || '',
			proxyPort: provider.proxyPort,
			protocol: provider.protocol,
			country: provider.country || '',
			city: provider.city || '',
			state: provider.state || '',
			sessionType: provider.sessionType,
			sessionDurationMinutes: provider.sessionDurationMinutes,
			useResidential: provider.useResidential,
			useDatacenter: provider.useDatacenter,
			useMobile: provider.useMobile,
			maxRequestsPerMinute: provider.maxRequestsPerMinute,
			maxConcurrentConnections: provider.maxConcurrentConnections,
			connectionTimeoutSeconds: provider.connectionTimeoutSeconds
		};
		showDialog = true;
	}

	function onProviderTypeChange(providerType: string) {
		formData.providerType = providerType;
		const defaults = DEFAULT_PROXY_HOSTS[providerType as keyof typeof DEFAULT_PROXY_HOSTS];
		if (defaults && !formData.proxyHost) {
			formData.proxyHost = defaults.host;
			formData.proxyPort = defaults.port;
		}
		if (!formData.name) {
			const providerLabel = PROXY_PROVIDER_TYPES.find((p) => p.value === providerType)?.label;
			formData.name = `${providerLabel} Residential`;
		}
	}

	async function saveProvider() {
		try {
			saving = true;
			if (dialogMode === 'create') {
				const response = await apiService.post<ProxyProviderConfiguration>('/api/proxyproviderconfiguration', formData);
				if (response.success && response.data) {
					providers = [...providers, response.data];
					notifications.add({ title: 'Success', message: 'Proxy provider created successfully', type: 'success' });
					showDialog = false;
				} else {
					notifications.add({ title: 'Error', message: response.error || 'Failed to create proxy provider', type: 'error' });
				}
			} else if (editingProvider) {
				const response = await apiService.put<ProxyProviderConfiguration>(
					`/api/proxyproviderconfiguration/${editingProvider.id}`,
					formData as UpdateProxyProviderConfigurationRequest
				);
				if (response.success && response.data) {
					const index = providers.findIndex((p) => p.id === editingProvider!.id);
					if (index !== -1) {
						providers[index] = response.data;
						providers = [...providers];
					}
					notifications.add({ title: 'Success', message: 'Proxy provider updated successfully', type: 'success' });
					showDialog = false;
				} else {
					notifications.add({ title: 'Error', message: response.error || 'Failed to update proxy provider', type: 'error' });
				}
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Failed to save proxy provider', type: 'error' });
		} finally {
			saving = false;
		}
	}

	function requestDeleteProvider(provider: ProxyProviderConfiguration) {
		pendingDeleteProvider = provider;
		showDeleteConfirmDialog = true;
	}

	async function confirmDeleteProvider() {
		if (!pendingDeleteProvider) return;
		const provider = pendingDeleteProvider;
		showDeleteConfirmDialog = false;
		pendingDeleteProvider = null;

		try {
			deleting = provider.id;
			const response = await apiService.delete(`/api/proxyproviderconfiguration/${provider.id}`);
			if (response.success) {
				providers = providers.filter((p) => p.id !== provider.id);
				notifications.add({ title: 'Success', message: 'Proxy provider deleted successfully', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to delete proxy provider', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Failed to delete proxy provider', type: 'error' });
		} finally {
			deleting = null;
		}
	}

	async function toggleProvider(provider: ProxyProviderConfiguration) {
		try {
			toggling = provider.id;
			const response = await apiService.post<ProxyProviderConfiguration>(`/api/proxyproviderconfiguration/${provider.id}/toggle`);
			if (response.success && response.data) {
				const index = providers.findIndex((p) => p.id === provider.id);
				if (index !== -1) {
					providers[index] = response.data;
					providers = [...providers];
				}
				notifications.add({
					title: 'Success',
					message: `${provider.name} ${response.data.isEnabled ? 'enabled' : 'disabled'}`,
					type: 'success'
				});
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Failed to toggle proxy provider', type: 'error' });
		} finally {
			toggling = null;
		}
	}

	async function resetMetrics(provider: ProxyProviderConfiguration) {
		try {
			const response = await apiService.post<ProxyProviderConfiguration>(`/api/proxyproviderconfiguration/${provider.id}/reset-metrics`);
			if (response.success && response.data) {
				const index = providers.findIndex((p) => p.id === provider.id);
				if (index !== -1) {
					providers[index] = response.data;
					providers = [...providers];
				}
				notifications.add({ title: 'Success', message: 'Metrics reset successfully', type: 'success' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Failed to reset metrics', type: 'error' });
		}
	}

	async function createDefaults() {
		try {
			creatingDefaults = true;
			const response = await apiService.post<ProxyProviderConfiguration[]>('/api/proxyproviderconfiguration/create-defaults');
			if (response.success && response.data) {
				providers = response.data;
				notifications.add({
					title: 'Success',
					message: 'Default providers created. Configure credentials to enable.',
					type: 'success'
				});
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Failed to create default providers', type: 'error' });
		} finally {
			creatingDefaults = false;
		}
	}
</script>

<svelte:head>
	<title>Proxy providers — SailNexus</title>
</svelte:head>

<AdminPage
	title="Proxy providers"
	description="Manage proxy providers for web scraping with IP rotation and geo-targeting"
>
	{#snippet actions()}
		<Button variant="outline" size="sm" onclick={loadProviders} disabled={loading}>
			<RefreshCw class="w-4 h-4 sm:mr-2 {loading ? 'animate-spin' : ''}" />
			<span class="hidden sm:inline">Refresh</span>
		</Button>
		{#if providers.length === 0}
			<Button variant="outline" size="sm" onclick={createDefaults} disabled={creatingDefaults}>
				<Plus class="w-4 h-4 sm:mr-2" />
				<span class="hidden sm:inline">Defaults</span>
			</Button>
		{/if}
		<Button size="sm" onclick={openCreateDialog}>
			<Plus class="w-4 h-4 sm:mr-2" />
			<span class="hidden sm:inline">Add</span>
		</Button>
	{/snippet}

	<ProxyProviderStatsCards {...stats} />

	<!-- Providers List -->
	{#if loading}
		<div class="text-center py-12 text-muted-foreground">Loading proxy providers...</div>
	{:else if providers.length === 0}
		<Card.Root>
			<Card.Content class="py-12 text-center">
				<Shield class="w-12 h-12 mx-auto text-muted-foreground mb-4" />
				<h3 class="text-lg font-semibold mb-2">No Proxy Providers Configured</h3>
				<p class="text-muted-foreground mb-4">
					Add proxy providers to enable IP rotation during web scraping.
				</p>
				<div class="flex justify-center gap-2">
					<Button variant="outline" onclick={createDefaults} disabled={creatingDefaults}>
						Create Default Providers
					</Button>
					<Button onclick={openCreateDialog}>Add Provider Manually</Button>
				</div>
			</Card.Content>
		</Card.Root>
	{:else}
		<div class="grid gap-4">
			{#each providers as provider (provider.id)}
				<ProxyProviderCard
					{provider}
					{toggling}
					{deleting}
					onToggle={toggleProvider}
					onEdit={openEditDialog}
					onDelete={requestDeleteProvider}
					onResetMetrics={resetMetrics}
				/>
			{/each}
		</div>
	{/if}
</AdminPage>

<ProxyProviderDialog
	bind:open={showDialog}
	mode={dialogMode}
	bind:formData
	{saving}
	{onProviderTypeChange}
	onSave={saveProvider}
/>

<!-- Delete Provider Confirmation Dialog -->
<AlertDialog.Root bind:open={showDeleteConfirmDialog}>
	<AlertDialog.Content>
		<AlertDialog.Header>
			<AlertDialog.Title>Delete Proxy Provider</AlertDialog.Title>
			<AlertDialog.Description>
				Are you sure you want to delete "{pendingDeleteProvider?.name}"? This action cannot be undone.
			</AlertDialog.Description>
		</AlertDialog.Header>
		<AlertDialog.Footer>
			<AlertDialog.Cancel onclick={() => { pendingDeleteProvider = null; }}>Cancel</AlertDialog.Cancel>
			<AlertDialog.Action class={buttonVariants({ variant: 'destructive' })} onclick={confirmDeleteProvider}>
				Delete
			</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
