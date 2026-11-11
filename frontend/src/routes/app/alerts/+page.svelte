<script lang="ts">
	import { pageEntrance } from '$lib/actions/pageEntrance';
	import { logger } from '$lib/utils/logger';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import {
		apiService,
		AlertSubscriptionKind,
		parseCriteria,
		type AlertSubscription,
		type UpdateAlertSubscriptionRequest,
		type SimilarBoatWatchCriteria,
		type SavedSearchDto
	} from '$lib/services/apiService';
	import type { PriceAlertTriggeredEvent } from '$lib/types/notifications';
	import { notificationManagementStore } from '$lib/stores/notificationManagementStore.svelte';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { onMount, onDestroy } from 'svelte';
	import { fade } from 'svelte/transition';

	// Section components
	import AlertsPageHeader from '$lib/components/alerts/AlertsPageHeader.svelte';
	import WatchedBoatsSection from '$lib/components/alerts/WatchedBoatsSection.svelte';
	import TrackedModelsSection from '$lib/components/alerts/TrackedModelsSection.svelte';
	import SavedSearchesSection from '$lib/components/alerts/SavedSearchesSection.svelte';
	import SmartDiscoveriesSection from '$lib/components/alerts/SmartDiscoveriesSection.svelte';
	import MarketWatchSection from '$lib/components/alerts/MarketWatchSection.svelte';
	import AlertsTabNav from '$lib/components/alerts/page/AlertsTabNav.svelte';
	import BulkProgressStrip from '$lib/components/alerts/page/BulkProgressStrip.svelte';
	import BulkResultStrip from '$lib/components/alerts/page/BulkResultStrip.svelte';
	import BulkActionBar from '$lib/components/alerts/page/BulkActionBar.svelte';
	import EmptyAlertsState from '$lib/components/alerts/page/EmptyAlertsState.svelte';
	import AlertHistoryPanel from '$lib/components/alerts/page/AlertHistoryPanel.svelte';
	import DeleteAlertModal from '$lib/components/alerts/page/DeleteAlertModal.svelte';
	import BulkDeleteModal from '$lib/components/alerts/page/BulkDeleteModal.svelte';
	import { exportAlertSubscriptionsCsv } from '$lib/components/alerts/page/csvExport';

	// State
	let loading = $state(true);
	let activeTab = $state<'alerts' | 'history'>('alerts');

	// Alert history — the old alert-history endpoint has no replacement yet
	// in the new alert system, so the History tab is a no-op until the
	// NotificationEvents feed gets a corresponding list endpoint.
	let historyUnread = $state(0);

	// Bulk selection
	let selectedAlertIds = $state<Set<number>>(new Set());
	let bulkOperationInProgress = $state(false);
	let showBulkDeleteModal = $state(false);

	// Saved searches (from SavedSearch entity)
	let savedSearches = $state<SavedSearchDto[]>([]);
	// Epoch ms of the last successful loadSavedSearches(). Used to short-circuit
	// duplicate fetches when loadAllData is re-entered within the TTL window
	// (e.g. when the page-level $effect re-fires on a transient authStore
	// reference change). Cleared whenever the user explicitly refreshes.
	let savedSearchesLastLoadedAt = $state<number | null>(null);

	// Inline editor
	let expandedEditId = $state<number | null>(null);

	// Delete confirmation
	let showDeleteModal = $state(false);
	let alertToDelete = $state<AlertSubscription | null>(null);

	// Derived
	const user = $derived(authStore.user);
	const watchedBoats = $derived(notificationManagementStore.watchedBoats);
	const savedSearchAlerts = $derived(notificationManagementStore.savedSearchAlerts);
	const trackedModelAlerts = $derived(notificationManagementStore.trackedModelAlerts);
	const smartDiscoveryAlerts = $derived(notificationManagementStore.smartDiscoveryAlerts);
	const marketWatchAlerts = $derived(notificationManagementStore.marketWatchAlerts);
	const allAlerts = $derived(notificationManagementStore.priceAlerts);
	const summary = $derived(notificationManagementStore.monitoringSummary);
	const bulkProgress = $derived(notificationManagementStore.bulkProgress);
	// Holds the most recent finished bulk-op result so the page can show a
	// per-item success/failure summary after the in-flight strip clears.
	let lastBulkResult = $state<{
		kind: 'delete' | 'toggle';
		total: number;
		succeeded: number;
		failed: number;
	} | null>(null);
	// Failed-ids capture for the Retry-failed toast action. Cleared whenever
	// a fresh bulk run starts, the result strip is dismissed, or a retry
	// fully succeeds.
	let lastFailedIds = $state<number[]>([]);
	let lastToggleIsActive = $state<boolean | null>(null);

	// TTL window for short-circuiting redundant fetches when navigating
	// back to /app/alerts within 30s (T-0417).
	const LOAD_TTL_MS = 30_000;

	// Data Loading
	$effect(() => {
		if (user) {
			loadAllData();
		}
	});

	async function loadAllData(options?: { force?: boolean }) {
		const force = options?.force === true;
		const now = Date.now();
		const alertsFresh =
			notificationManagementStore.lastLoadedAt !== null &&
			now - notificationManagementStore.lastLoadedAt < LOAD_TTL_MS;
		const summaryFresh =
			notificationManagementStore.lastSummaryLoadedAt !== null &&
			now - notificationManagementStore.lastSummaryLoadedAt < LOAD_TTL_MS;
		const savedSearchesFresh =
			savedSearchesLastLoadedAt !== null &&
			now - savedSearchesLastLoadedAt < LOAD_TTL_MS;

		if (!force && alertsFresh && summaryFresh && savedSearchesFresh) {
			loading = false;
			return;
		}

		loading = true;
		try {
			await Promise.all([
				force || !alertsFresh
					? notificationManagementStore.loadPriceAlerts()
					: Promise.resolve(),
				force || !summaryFresh
					? notificationManagementStore.loadMonitoringSummary()
					: Promise.resolve(),
				force || !savedSearchesFresh ? loadSavedSearches() : Promise.resolve()
			]);
		} catch (error) {
			logger.error('Failed to load alerts data:', error);
			notifications.add({
				type: 'error',
				title: 'Load Failed',
				message: 'Unable to load alerts',
				duration: 5000
			});
		} finally {
			loading = false;
		}
	}

	async function loadSavedSearches() {
		try {
			const response = await apiService.getSavedSearches();
			if (response.success && response.data) {
				savedSearches = response.data.items ?? [];
				savedSearchesLastLoadedAt = Date.now();
			}
		} catch {
			// Saved searches are supplementary
		}
	}

	// Tab Navigation
	function handleTabChange(tab: 'alerts' | 'history') {
		activeTab = tab;
		if (tab === 'history') {
			historyUnread = 0;
		}
	}

	// Alert CRUD
	function editAlert(alert: AlertSubscription) {
		expandedEditId = expandedEditId === alert.id ? null : alert.id;
	}

	async function handleSaveEdit(alertId: number, updates: UpdateAlertSubscriptionRequest) {
		const response = await apiService.updateAlertSubscription(alertId, updates);
		if (!response.success) {
			throw new Error(response.error || 'Update failed');
		}
		notifications.add({
			type: 'success',
			title: 'Alert Updated',
			message: 'Your alert has been updated',
			duration: 3000
		});
		expandedEditId = null;
		await notificationManagementStore.loadPriceAlerts();
	}

	function cancelEdit() {
		expandedEditId = null;
	}

	function confirmDelete(alert: AlertSubscription) {
		alertToDelete = alert;
		showDeleteModal = true;
	}

	async function deletePriceAlert() {
		if (!alertToDelete) return;
		try {
			const response = await apiService.deleteAlertSubscription(alertToDelete.id);
			if (response.success) {
				notifications.add({
					type: 'success',
					title: 'Alert Deleted',
					message: 'Alert has been removed',
					duration: 3000
				});
				showDeleteModal = false;
				alertToDelete = null;
				await notificationManagementStore.loadPriceAlerts();
			} else {
				throw new Error(response.error || 'Failed to delete alert');
			}
		} catch (error) {
			logger.error('Failed to delete alert:', error);
			notifications.add({
				type: 'error',
				title: 'Delete Failed',
				message: 'Unable to delete alert',
				duration: 5000
			});
		}
	}

	function handleUpdateAlert(_alert: AlertSubscription) {
		notificationManagementStore.loadPriceAlerts();
	}

	// Saved Search Handlers
	async function handleToggleSavedSearchAlert(search: SavedSearchDto) {
		const newEnabled = !search.alertEnabled;
		try {
			const response = await apiService.toggleSavedSearchAlert(search.id, newEnabled);
			if (response.success) {
				savedSearches = savedSearches.map((s) =>
					s.id === search.id ? { ...s, alertEnabled: newEnabled } : s
				);
				notifications.add({
					type: 'success',
					title: newEnabled ? 'Alerts Enabled' : 'Alerts Disabled',
					message: `Alerts ${newEnabled ? 'enabled' : 'disabled'} for "${search.name}"`,
					duration: 3000
				});
			}
		} catch {
			notifications.add({
				type: 'error',
				title: 'Error',
				message: 'Failed to update alert',
				duration: 5000
			});
		}
	}

	async function handleRunSavedSearch(search: SavedSearchDto) {
		try {
			const response = await apiService.runSavedSearch(search.id);
			if (response.success) {
				notifications.add({
					type: 'success',
					title: 'Search Complete',
					message: `Found ${response.data?.totalCount ?? 0} results`,
					duration: 5000
				});
			}
		} catch {
			notifications.add({
				type: 'error',
				title: 'Error',
				message: 'Failed to run search',
				duration: 5000
			});
		}
	}

	async function handleUpdateFrequency(search: SavedSearchDto, frequency: string) {
		try {
			await apiService.updateSavedSearchAlertFrequency(search.id, frequency);
			savedSearches = savedSearches.map((s) =>
				s.id === search.id ? { ...s, alertFrequency: parseInt(frequency, 10) } : s
			);
		} catch {
			notifications.add({
				type: 'error',
				title: 'Update Failed',
				message: 'Could not update alert frequency',
				duration: 5000
			});
		}
	}

	// Smart Discovery Handlers
	async function handleToggleDealFinder() {
		const existing = smartDiscoveryAlerts.find(
			(a) => a.kind === AlertSubscriptionKind.DealWatch
		);
		if (existing) {
			await apiService.deleteAlertSubscription(existing.id);
			notifications.add({
				type: 'info',
				title: 'Deal Finder Off',
				message: 'AI deal scanning disabled',
				duration: 3000
			});
		} else {
			await apiService.createAlertSubscription({
				kind: AlertSubscriptionKind.DealWatch,
				name: 'Deal Finder',
				criteria: { minDealScore: 70 }
			});
			notifications.add({
				type: 'success',
				title: 'Deal Finder On',
				message: 'AI is now scanning for undervalued boats',
				duration: 3000
			});
		}
		await notificationManagementStore.loadPriceAlerts();
	}

	async function handleToggleTasteMatcher() {
		const existing = smartDiscoveryAlerts.find((a) => {
			if (a.kind !== AlertSubscriptionKind.SimilarBoatWatch) return false;
			const c = parseCriteria<SimilarBoatWatchCriteria>(a);
			return c?.seed?.$type === 'favorites';
		});
		if (existing) {
			await apiService.deleteAlertSubscription(existing.id);
			notifications.add({
				type: 'info',
				title: 'Taste Matcher Off',
				message: 'AI taste matching disabled',
				duration: 3000
			});
		} else {
			await apiService.createAlertSubscription({
				kind: AlertSubscriptionKind.SimilarBoatWatch,
				name: 'Taste Matcher',
				criteria: {
					seed: { $type: 'favorites' },
					similarityThreshold: 0.7
				}
			});
			notifications.add({
				type: 'success',
				title: 'Taste Matcher On',
				message: 'AI is now matching boats to your favorites',
				duration: 3000
			});
		}
		await notificationManagementStore.loadPriceAlerts();
	}

	// Bulk Operations
	function toggleAlertSelection(alertId: number) {
		const newSet = new Set(selectedAlertIds);
		if (newSet.has(alertId)) {
			newSet.delete(alertId);
		} else {
			newSet.add(alertId);
		}
		selectedAlertIds = newSet;
	}

	function clearSelection() {
		selectedAlertIds = new Set();
	}

	async function bulkDeleteSelected(idsOverride?: number[]) {
		const ids = idsOverride ?? Array.from(selectedAlertIds);
		if (ids.length === 0) return;
		bulkOperationInProgress = true;
		const totalRequested = ids.length;
		const isRetry = idsOverride !== undefined;
		if (!isRetry) {
			lastBulkResult = null;
			lastFailedIds = [];
			lastToggleIsActive = null;
		}
		try {
			const result = await notificationManagementStore.bulkDeleteAlerts(ids);
			const successCount = result.result?.successCount ?? 0;
			const failedIds = (result.result?.failedIds ?? []) as number[];
			const failedCount = totalRequested - successCount;
			lastBulkResult = {
				kind: 'delete',
				total: totalRequested,
				succeeded: successCount,
				failed: failedCount
			};
			lastFailedIds = failedIds;
			lastToggleIsActive = null;
			if (failedCount === 0) {
				notifications.add({
					type: 'success',
					title: 'Alerts Deleted',
					message: `Deleted ${successCount} of ${totalRequested} alert${totalRequested === 1 ? '' : 's'}`,
					duration: 3000
				});
				if (!isRetry) {
					clearSelection();
					showBulkDeleteModal = false;
				}
			} else {
				notifications.add({
					type: 'error',
					title: 'Delete Partially Failed',
					message: `Deleted ${successCount} of ${totalRequested} — ${failedCount} failed`,
					duration: 0,
					action: {
						label: 'Retry failed',
						handler: () => {
							void bulkDeleteSelected(failedIds);
						}
					}
				});
				if (!isRetry) {
					showBulkDeleteModal = false;
				}
			}
		} catch (error) {
			logger.error('Bulk delete failed:', error);
			notifications.add({
				type: 'error',
				title: 'Delete Failed',
				message: 'Unable to delete selected alerts',
				duration: 5000
			});
		} finally {
			bulkOperationInProgress = false;
			notificationManagementStore.resetBulkProgress();
		}
	}

	async function bulkToggleStatus(isActive: boolean, idsOverride?: number[]) {
		const ids = idsOverride ?? Array.from(selectedAlertIds);
		if (ids.length === 0) return;
		bulkOperationInProgress = true;
		const totalRequested = ids.length;
		const isRetry = idsOverride !== undefined;
		if (!isRetry) {
			lastBulkResult = null;
			lastFailedIds = [];
			lastToggleIsActive = isActive;
		}
		try {
			const result = await notificationManagementStore.bulkToggleAlertStatus(isActive, ids);
			const successCount = result.result?.successCount ?? 0;
			const failedIds = (result.result?.failedIds ?? []) as number[];
			const failedCount = totalRequested - successCount;
			lastBulkResult = {
				kind: 'toggle',
				total: totalRequested,
				succeeded: successCount,
				failed: failedCount
			};
			lastFailedIds = failedIds;
			lastToggleIsActive = isActive;
			if (failedCount === 0) {
				notifications.add({
					type: 'success',
					title: 'Alerts Updated',
					message: `${isActive ? 'Enabled' : 'Disabled'} ${successCount} of ${totalRequested} alert${totalRequested === 1 ? '' : 's'}`,
					duration: 3000
				});
				if (!isRetry) clearSelection();
			} else {
				notifications.add({
					type: 'error',
					title: 'Update Partially Failed',
					message: `${isActive ? 'Enabled' : 'Disabled'} ${successCount} of ${totalRequested} — ${failedCount} failed`,
					duration: 0,
					action: {
						label: 'Retry failed',
						handler: () => {
							void bulkToggleStatus(isActive, failedIds);
						}
					}
				});
			}
		} catch (error) {
			logger.error('Bulk toggle failed:', error);
			notifications.add({
				type: 'error',
				title: 'Update Failed',
				message: 'Unable to update selected alerts',
				duration: 5000
			});
		} finally {
			bulkOperationInProgress = false;
			notificationManagementStore.resetBulkProgress();
		}
	}

	function dismissBulkResult() {
		lastBulkResult = null;
		lastFailedIds = [];
		lastToggleIsActive = null;
	}

	function retryFailedFromStrip() {
		if (lastFailedIds.length === 0 || !lastBulkResult) return;
		const ids = [...lastFailedIds];
		if (lastBulkResult.kind === 'delete') {
			void bulkDeleteSelected(ids);
		} else if (lastToggleIsActive !== null) {
			void bulkToggleStatus(lastToggleIsActive, ids);
		}
	}

	async function exportAlertHistory() {
		// Pull the latest match history so the CSV's "Match History" section is
		// populated rather than empty (the store only holds it after a load).
		await notificationManagementStore.loadAlertHistory();
		const result = exportAlertSubscriptionsCsv(allAlerts);
		if (result === null) {
			notifications.add({
				type: 'info',
				title: 'Nothing to Export',
				message: 'You have no alert subscriptions yet.',
				duration: 5000
			});
			return;
		}
		notifications.add({
			type: 'success',
			title: 'Export Complete',
			message: `Exported ${result.subscriptionRowCount} subscription${result.subscriptionRowCount === 1 ? '' : 's'} and ${result.historyRowCount} match history row${result.historyRowCount === 1 ? '' : 's'} to CSV`,
			duration: 3000
		});
	}

	// SignalR
	let signalRCleanup: (() => void) | null = null;

	function setupSignalRSubscription() {
		const connection = signalrService.notificationConnection;
		if (!connection) return;

		const handlePriceAlertTriggered = (event: PriceAlertTriggeredEvent) => {
			notifications.add({
				type: 'info',
				title: `Alert: ${event.alertName}`,
				message:
					event.priceDropCount > 0
						? `${event.priceDropCount} boats dropped in price!`
						: `${event.matchCount} boats match your criteria`,
				duration: 8000
			});
			notificationManagementStore.loadPriceAlerts();
			if (activeTab !== 'history') {
				historyUnread += 1;
			}
		};

		connection.on('PriceAlertTriggered', handlePriceAlertTriggered);
		signalRCleanup = () => connection.off('PriceAlertTriggered', handlePriceAlertTriggered);
	}

	onMount(() => {
		setupSignalRSubscription();
	});

	onDestroy(() => {
		signalRCleanup?.();
	});
</script>

<svelte:head>
	<title>Your Market Monitor — SailNexus</title>
</svelte:head>

<AlertsPageHeader
	watchedBoatsCount={watchedBoats.length}
	trackedModelsCount={trackedModelAlerts.length}
	savedSearchesCount={summary?.savedSearches ?? savedSearchAlerts.length}
	smartDiscoveriesCount={smartDiscoveryAlerts.length}
	matchesThisWeek={summary?.matchesThisWeek ?? 0}
	tierLimits={summary?.tierLimits ?? null}
	onRefresh={() => loadAllData({ force: true })}
	onExport={exportAlertHistory}
/>

<div class="container-wide py-8" use:pageEntrance>
	<AlertsTabNav {activeTab} {historyUnread} onTabChange={handleTabChange} />

	{#if bulkProgress.kind && activeTab === 'alerts'}
		<BulkProgressStrip {bulkProgress} />
	{:else if lastBulkResult && activeTab === 'alerts'}
		<BulkResultStrip
			result={lastBulkResult}
			canRetry={lastFailedIds.length > 0}
			{bulkOperationInProgress}
			onRetry={retryFailedFromStrip}
			onDismiss={dismissBulkResult}
		/>
	{/if}

	{#if selectedAlertIds.size > 0 && activeTab === 'alerts'}
		<BulkActionBar
			selectedCount={selectedAlertIds.size}
			{bulkOperationInProgress}
			onClearSelection={clearSelection}
			onEnableAll={() => bulkToggleStatus(true)}
			onDisableAll={() => bulkToggleStatus(false)}
			onDeleteSelected={() => (showBulkDeleteModal = true)}
		/>
	{/if}

	{#if activeTab === 'alerts'}
		<div role="tabpanel" id="alerts-tabpanel" aria-labelledby="alerts-tab">
			{#if loading}
				<div data-testid="loading" class="flex justify-center py-16" in:fade aria-busy="true">
					<div class="text-center">
						<div class="w-8 h-8 border-4 border-ocean-200 border-t-ocean-600 rounded-full animate-spin mx-auto mb-4"></div>
						<p class="text-neutral-500 dark:text-neutral-400">Loading your market monitor...</p>
					</div>
				</div>
			{:else if allAlerts.length === 0 && savedSearches.length === 0}
				<EmptyAlertsState />
			{:else}
				<div data-testid="alerts-list" class="space-y-12" aria-live="polite">
					<WatchedBoatsSection
						alerts={watchedBoats}
						selectedIds={selectedAlertIds}
						{expandedEditId}
						onToggleSelect={toggleAlertSelection}
						onEdit={editAlert}
						onDelete={confirmDelete}
						onUpdate={handleUpdateAlert}
						onSaveEdit={handleSaveEdit}
						onCancelEdit={cancelEdit}
					/>

					{#if trackedModelAlerts.length > 0}
						<TrackedModelsSection
							alerts={trackedModelAlerts}
							selectedIds={selectedAlertIds}
							{expandedEditId}
							onToggleSelect={toggleAlertSelection}
							onEdit={editAlert}
							onDelete={confirmDelete}
							onUpdate={handleUpdateAlert}
							onSaveEdit={handleSaveEdit}
							onCancelEdit={cancelEdit}
						/>
					{/if}

					<SavedSearchesSection
						alerts={savedSearchAlerts}
						{savedSearches}
						selectedIds={selectedAlertIds}
						{expandedEditId}
						onToggleSelect={toggleAlertSelection}
						onEdit={editAlert}
						onDelete={confirmDelete}
						onUpdate={handleUpdateAlert}
						onSaveEdit={handleSaveEdit}
						onCancelEdit={cancelEdit}
						onToggleSavedSearchAlert={handleToggleSavedSearchAlert}
						onRunSavedSearch={handleRunSavedSearch}
						onUpdateFrequency={handleUpdateFrequency}
					/>

					<SmartDiscoveriesSection
						alerts={smartDiscoveryAlerts}
						smartDiscoveriesEnabled={summary?.tierLimits?.smartDiscoveriesEnabled ?? false}
						onToggleDealFinder={handleToggleDealFinder}
						onToggleTasteMatcher={handleToggleTasteMatcher}
						onUpdate={handleUpdateAlert}
					/>

					<MarketWatchSection
						alerts={marketWatchAlerts}
						canUseProFeatures={summary?.tierLimits?.smartDiscoveriesEnabled ?? false}
						onDelete={confirmDelete}
						onCreated={() => loadAllData({ force: true })}
					/>
				</div>
			{/if}
		</div>
	{:else}
		<AlertHistoryPanel />
	{/if}
</div>

{#if showDeleteModal}
	<DeleteAlertModal
		alert={alertToDelete}
		onCancel={() => {
			showDeleteModal = false;
			alertToDelete = null;
		}}
		onConfirm={deletePriceAlert}
	/>
{/if}

{#if showBulkDeleteModal}
	<BulkDeleteModal
		count={selectedAlertIds.size}
		{bulkOperationInProgress}
		onCancel={() => (showBulkDeleteModal = false)}
		onConfirm={() => bulkDeleteSelected()}
	/>
{/if}

<style>
	:global(.shadow-ocean) {
		box-shadow: 0 4px 14px 0 hsl(var(--primary) / 0.25);
	}
</style>
