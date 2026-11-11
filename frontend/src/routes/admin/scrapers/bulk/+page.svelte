<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { AdminPage, AdminLoading, AdminError } from '$lib/components/admin/shell';
	import { scraperStore, type ScraperConfiguration } from '$lib/stores/scraperStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';

	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Tabs, TabsContent, TabsList, TabsTrigger } from '$lib/components/ui/tabs';
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import { ArrowLeft, AlertTriangle, Plus } from '@lucide/svelte';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';

	import ManageTab from './tabs/ManageTab.svelte';
	import ExportTab from './tabs/ExportTab.svelte';
	import ImportTab from './tabs/ImportTab.svelte';
	import ResultsTab from './tabs/ResultsTab.svelte';
	import type { BulkActionType, BulkOperationResult } from './tabs/types';

	let user = $derived(authStore.user);
	let scrapers = $derived(scraperStore.scrapers);
	let safeScrapers = $derived.by(() => {
		const data = scrapers;
		return Array.isArray(data) ? data : [];
	});
	let loading = $state(true);
	let error = $state<string | null>(null);

	let selectedScrapers = $state<Set<number>>(new Set());
	let bulkAction = $state<BulkActionType>('');
	let isProcessing = $state(false);
	let processProgress = $state(0);
	let filterStatus = $state('all');
	let searchTerm = $state('');
	let activeTab = $state('manage');

	let bulkOperationResults = $state<BulkOperationResult[]>([]);

	let importData = $state('');

	let filteredScrapers = $derived.by(() => {
		const safe = safeScrapers;
		let filtered = safe;

		if (filterStatus !== 'all') {
			filtered = filtered.filter((s: ScraperConfiguration) => s.status?.toLowerCase() === filterStatus.toLowerCase());
		}

		if (searchTerm) {
			filtered = filtered.filter((s: ScraperConfiguration) =>
				s.name.toLowerCase().includes(searchTerm.toLowerCase()) ||
				(s.description ?? '').toLowerCase().includes(searchTerm.toLowerCase())
			);
		}

		return filtered;
	});

	let allSelected = $derived.by(() => {
		const filtered = filteredScrapers;
		return filtered.length > 0 && filtered.every((s: ScraperConfiguration) => selectedScrapers.has(s.id));
	});

	let isSuperAdmin = $derived(!!user?.roles?.includes('SuperAdmin'));

	onMount(async () => {
		const maxWait = 50;
		for (let i = 0; i < maxWait; i++) {
			if (authStore.isReady) break;
			await new Promise((r) => setTimeout(r, 100));
		}

		if (!user?.roles?.includes('Admin') && !user?.roles?.includes('SuperAdmin')) {
			goto('/admin/scrapers');
			return;
		}
		await loadData();
	});

	async function loadData() {
		loading = true;
		try {
			await scraperStore.loadScrapers();
			error = null;
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to load scrapers';
		} finally {
			loading = false;
		}
	}

	function toggleSelectAll() {
		if (allSelected) {
			selectedScrapers = new Set();
		} else {
			const filtered = filteredScrapers;
			selectedScrapers = new Set(filtered.map((s: ScraperConfiguration) => s.id));
		}
	}

	function toggleSelectScraper(scraperId: number) {
		const newSelected = new Set(selectedScrapers);
		if (newSelected.has(scraperId)) {
			newSelected.delete(scraperId);
		} else {
			newSelected.add(scraperId);
		}
		selectedScrapers = newSelected;
	}

	async function executeBulkAction() {
		if (!bulkAction || selectedScrapers.size === 0) return;

		isProcessing = true;
		processProgress = 0;
		bulkOperationResults = [];

		const selectedIds = Array.from(selectedScrapers);

		try {
			const result = await scraperStore.bulkOperation(selectedIds, bulkAction as 'start' | 'stop' | 'enable' | 'disable' | 'delete');

			if (result) {
				const successCount = result.affectedCount - result.failedCount;
				bulkOperationResults = selectedIds.map((scraperId) => {
					const scraper = scrapers.find((s) => s.id === scraperId);
					const failure = result.details?.find((d) => d.scraperId === scraperId && !d.success);

					return {
						scraperId,
						scraperName: scraper?.name || 'Unknown',
						action: bulkAction,
						success: !failure,
						message: failure ? failure.message || 'Operation failed' : `${bulkAction} operation completed successfully`
					};
				});

				processProgress = 100;

				if (result.failedCount > 0) {
					notifications.add({ title: 'Bulk Operation', message: `Bulk operation completed: ${successCount} succeeded, ${result.failedCount} failed`, type: 'warning' });
				} else {
					notifications.add({ title: 'Bulk Operation', message: `Bulk operation completed successfully for ${successCount} scrapers`, type: 'success' });
				}
			} else {
				await executeBulkActionFallback(selectedIds);
			}
		} catch (bulkError) {
			logger.error('Bulk operation error:', bulkError);
			await executeBulkActionFallback(selectedIds);
		} finally {
			isProcessing = false;
			processProgress = 0;
			selectedScrapers = new Set();
			bulkAction = '';
		}
	}

	async function executeBulkActionFallback(selectedIds: number[]) {
		const total = selectedIds.length;

		for (let i = 0; i < selectedIds.length; i++) {
			const scraperId = selectedIds[i];
			const scraper = scrapers.find((s) => s.id === scraperId);
			if (!scraper) continue;

			let success = false;
			let message = '';

			try {
				switch (bulkAction) {
					case 'start':
						success = await scraperStore.startScraper(scraperId);
						message = success ? 'Started successfully' : 'Failed to start';
						break;
					case 'stop':
						success = await scraperStore.stopScraper(scraperId);
						message = success ? 'Stopped successfully' : 'Failed to stop';
						break;
					case 'restart':
						await scraperStore.stopScraper(scraperId);
						await new Promise((resolve) => setTimeout(resolve, 1000));
						success = await scraperStore.startScraper(scraperId);
						message = success ? 'Restarted successfully' : 'Failed to restart';
						break;
					case 'enable':
						success = await scraperStore.updateScraper(scraperId, { ...scraper, isActive: true });
						message = success ? 'Enabled successfully' : 'Failed to enable';
						break;
					case 'disable':
						success = await scraperStore.updateScraper(scraperId, { ...scraper, isActive: false });
						message = success ? 'Disabled successfully' : 'Failed to disable';
						break;
					case 'delete':
						if (user?.roles.includes('SuperAdmin')) {
							success = await scraperStore.deleteScraper(scraperId);
							message = success ? 'Deleted successfully' : 'Failed to delete';
						} else {
							message = 'Insufficient permissions';
						}
						break;
					default:
						message = 'Unknown action';
				}
			} catch (err) {
				success = false;
				message = err instanceof Error ? err.message : 'Operation failed';
			}

			bulkOperationResults.push({
				scraperId,
				scraperName: scraper.name,
				action: bulkAction,
				success,
				message
			});

			processProgress = Math.round(((i + 1) / total) * 100);
			await new Promise((resolve) => setTimeout(resolve, 200));
		}

		await scraperStore.loadScrapers();

		const successCount = bulkOperationResults.filter((r) => r.success).length;
		const failCount = bulkOperationResults.length - successCount;

		if (failCount === 0) {
			notifications.add({ title: 'Bulk Operation', message: `Bulk operation completed successfully for ${successCount} scrapers`, type: 'success' });
		} else {
			notifications.add({ title: 'Bulk Operation', message: `Bulk operation completed: ${successCount} succeeded, ${failCount} failed`, type: 'warning' });
		}
	}

	function exportScrapers() {
		const selectedData = scrapers
			.filter((s) => selectedScrapers.has(s.id))
			.map((s) => ({
				name: s.name,
				description: s.description,
				targetUrl: s.targetUrl,
				isActive: s.isActive,
				scheduleCron: s.scheduleCron,
				intervalMinutes: s.intervalMinutes,
				browserConfig: s.browserConfig,
				config: s.config,
				discoveryConfig: s.discoveryConfig,
				domainConfig: s.domainConfig,
				extractionConfig: s.extractionConfig,
				boatSpecsSchema: s.boatSpecsSchema
			}));

		const exportData = JSON.stringify(selectedData, null, 2);

		const blob = new Blob([exportData], { type: 'application/json' });
		const url = URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = `scrapers-export-${new Date().toISOString().split('T')[0]}.json`;
		document.body.appendChild(a);
		a.click();
		document.body.removeChild(a);
		URL.revokeObjectURL(url);

		notifications.add({ title: 'Export', message: `Exported ${selectedData.length} scrapers`, type: 'success' });
	}

	async function importScrapers() {
		if (!importData.trim()) return;

		try {
			const data = JSON.parse(importData);
			if (!Array.isArray(data)) {
				throw new Error('Import data must be an array');
			}

			isProcessing = true;
			processProgress = 0;
			bulkOperationResults = [];

			for (let i = 0; i < data.length; i++) {
				const scraperData = data[i];

				try {
					const success = await scraperStore.createScraper(scraperData);
					bulkOperationResults.push({
						scraperId: 0,
						scraperName: scraperData.name || 'Unknown',
						action: 'import',
						success,
						message: success ? 'Imported successfully' : 'Failed to import'
					});
				} catch (err) {
					bulkOperationResults.push({
						scraperId: 0,
						scraperName: scraperData.name || 'Unknown',
						action: 'import',
						success: false,
						message: err instanceof Error ? err.message : 'Import failed'
					});
				}

				processProgress = Math.round(((i + 1) / data.length) * 100);
				await new Promise((resolve) => setTimeout(resolve, 200));
			}

			await scraperStore.loadScrapers();

			const successCount = bulkOperationResults.filter((r) => r.success).length;
			notifications.add({ title: 'Import', message: `Imported ${successCount} of ${data.length} scrapers`, type: 'success' });
		} catch {
			notifications.add({ title: 'Import Error', message: 'Failed to parse import data', type: 'error' });
		} finally {
			isProcessing = false;
			processProgress = 0;
			importData = '';
		}
	}

	function duplicateScrapers() {
		if (selectedScrapers.size === 0) return;

		const safe = safeScrapers;
		const selectedScrapersData = safe.filter((s: ScraperConfiguration) => selectedScrapers.has(s.id));
		const duplicateData = selectedScrapersData.map((s) => ({
			...s,
			name: `${s.name} (Copy)`,
			isActive: false
		}));

		importData = JSON.stringify(duplicateData, null, 2);
		activeTab = 'import';
	}
</script>

<svelte:head>
	<title>Bulk Scraper Management — SailNexus</title>
</svelte:head>

{#if loading}
	<AdminLoading label="Loading scrapers…" />
{:else}
	<div data-testid="bulk-scraper-management">
	<AdminPage
		title="Bulk scraper management"
		description="Manage multiple scrapers at once"
		breadcrumbs={[{ label: 'Scrapers', href: '/admin/scrapers' }, { label: 'Bulk' }]}
	>
		{#snippet actions()}
			<Badge variant="outline">{selectedScrapers.size} selected</Badge>
			<Button variant="outline" size="sm" onclick={() => goto('/admin/scrapers/new')}>
				<Plus class="h-4 w-4 sm:mr-2" />
				<span class="hidden sm:inline">New</span>
			</Button>
		{/snippet}

	<div class="space-y-6">
		{#if error}
			<AdminError message={error} />
		{/if}

		<Tabs bind:value={activeTab} class="space-y-4">
			<TabsList class="grid w-full grid-cols-4">
				<TabsTrigger value="manage">Bulk Actions</TabsTrigger>
				<TabsTrigger value="export">Export</TabsTrigger>
				<TabsTrigger value="import">Import</TabsTrigger>
				<TabsTrigger value="results">Results</TabsTrigger>
			</TabsList>

			<TabsContent value="manage" class="space-y-6">
				<ManageTab
					{filteredScrapers}
					{selectedScrapers}
					{allSelected}
					{bulkAction}
					{isProcessing}
					{processProgress}
					{isSuperAdmin}
					{searchTerm}
					{filterStatus}
					onSearchChange={(v) => (searchTerm = v)}
					onStatusChange={(v) => (filterStatus = v)}
					onToggleSelectAll={toggleSelectAll}
					onToggleSelectScraper={toggleSelectScraper}
					onBulkActionChange={(a) => (bulkAction = a)}
					onExecute={executeBulkAction}
					onDuplicate={duplicateScrapers}
					onExport={exportScrapers}
				/>
			</TabsContent>

			<TabsContent value="export">
				<ExportTab selectedCount={selectedScrapers.size} onExport={exportScrapers} />
			</TabsContent>

			<TabsContent value="import">
				<ImportTab bind:importData {isProcessing} {processProgress} onImport={importScrapers} />
			</TabsContent>

			<TabsContent value="results">
				<ResultsTab results={bulkOperationResults} onClear={() => (bulkOperationResults = [])} />
			</TabsContent>
		</Tabs>
	</div>
	</AdminPage>
	</div>
{/if}
