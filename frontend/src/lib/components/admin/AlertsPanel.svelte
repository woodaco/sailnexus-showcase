<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount } from 'svelte';
	import { apiService, extractResponseData } from '$lib/services/apiService';
	import { scraperStore } from '$lib/stores/scraperStore.svelte';
	import { onPoll } from '$lib/utils/pollingManager';
	import type { ActiveAlert, SystemHealth, ScraperHealthIssue } from './alerts/alertTypes';
	import AlertsTab from './alerts/AlertsTab.svelte';
	import SystemHealthTab from './alerts/SystemHealthTab.svelte';
	import ScraperHealthTab from './alerts/ScraperHealthTab.svelte';

	let backendAlerts: ActiveAlert[] = $state([]);
	let systemHealth: SystemHealth | null = $state(null);
	let loading = $state(true);
	let dismissing = $state<Record<number, boolean>>({});
	let activeTab = $state<'alerts' | 'health' | 'scrapers'>('alerts');
	let showOnlyCritical = $state(false);

	let scraperHealthIssues = $derived.by(() => {
		const issues: ScraperHealthIssue[] = [];
		const scrapers = scraperStore.scrapers || [];

		for (const scraper of scrapers) {
			if (
				scraper.status === 'Error' ||
				scraper.status === 'error' ||
				scraper.status === 'failed' ||
				scraper.status === 'Failed'
			) {
				issues.push({
					scraperId: scraper.id,
					scraperName: scraper.name,
					issue: 'Scraper Failed',
					severity: 'High',
					details: scraper.lastError || 'Scraper encountered an error during execution'
				});
			}

			if (scraper.isActive && scraper.lastRun) {
				const lastRunDate = new Date(scraper.lastRun);
				const hoursSinceRun = (Date.now() - lastRunDate.getTime()) / (1000 * 60 * 60);

				if (hoursSinceRun > 48) {
					issues.push({
						scraperId: scraper.id,
						scraperName: scraper.name,
						issue: 'Stale Data',
						severity: 'Medium',
						details: `Last run was ${Math.round(hoursSinceRun)} hours ago`
					});
				}
			}

			const totalRuns = scraper.successfulRuns + scraper.failedRuns;
			if (totalRuns >= 5 && scraper.failedRuns >= 3) {
				const failureRate = scraper.failedRuns / totalRuns;
				if (failureRate >= 0.5) {
					issues.push({
						scraperId: scraper.id,
						scraperName: scraper.name,
						issue: 'Repeated Failures',
						severity: 'Critical',
						details: `${scraper.failedRuns} failed runs out of ${totalRuns} total`
					});
				}
			}

			if (totalRuns >= 5) {
				const failureRate = scraper.failedRuns / totalRuns;

				if (failureRate >= 0.6) {
					issues.push({
						scraperId: scraper.id,
						scraperName: scraper.name,
						issue: 'High Failure Rate',
						severity: 'High',
						details: `${scraper.failedRuns} of ${totalRuns} runs failed (${(failureRate * 100).toFixed(0)}% failure rate)`
					});
				}
			}

			if (totalRuns > 0 && scraper.totalItemsScraped === 0) {
				issues.push({
					scraperId: scraper.id,
					scraperName: scraper.name,
					issue: 'No Data Retrieved',
					severity: 'Medium',
					details: 'Scraper has not retrieved any data yet'
				});
			}
		}

		return issues;
	});

	let systemHealthAlerts = $derived.by(() => {
		const alerts: ActiveAlert[] = [];

		if (systemHealth) {
			for (const component of systemHealth.components) {
				if (component.status === 'Unhealthy') {
					alerts.push({
						alertId: -1 * (alerts.length + 1000),
						alertName: `${component.name} Unhealthy`,
						scraperName: 'System',
						alertType: 'SystemHealth',
						message: component.message || `${component.name} is not responding properly`,
						severity: 'Critical',
						triggeredAt: systemHealth.timestamp,
						source: 'system'
					});
				} else if (component.status === 'Warning') {
					alerts.push({
						alertId: -1 * (alerts.length + 2000),
						alertName: `${component.name} Warning`,
						scraperName: 'System',
						alertType: 'SystemHealth',
						message: component.message || `${component.name} is degraded`,
						severity: 'Medium',
						triggeredAt: systemHealth.timestamp,
						source: 'system'
					});
				}
			}
		}

		return alerts;
	});

	let scraperAlerts = $derived.by(() => {
		return scraperHealthIssues.map<ActiveAlert>((issue, idx) => ({
			alertId: -1 * (idx + 3000),
			alertName: issue.issue,
			scraperName: issue.scraperName,
			alertType: 'ScraperHealth',
			message: issue.details,
			severity: issue.severity,
			triggeredAt: new Date().toISOString(),
			source: 'scraper'
		}));
	});

	let allAlerts = $derived.by(() => {
		const combined = [...backendAlerts, ...systemHealthAlerts, ...scraperAlerts];

		const severityOrder = { Critical: 0, High: 1, Medium: 2, Low: 3, Info: 4 };
		return combined.sort((a, b) => {
			const sevDiff = (severityOrder[a.severity] || 4) - (severityOrder[b.severity] || 4);
			if (sevDiff !== 0) return sevDiff;
			return new Date(b.triggeredAt).getTime() - new Date(a.triggeredAt).getTime();
		});
	});

	let displayAlerts = $derived.by(() => {
		const alerts = allAlerts;
		if (showOnlyCritical) {
			return alerts.filter((a) => a.severity === 'Critical' || a.severity === 'High');
		}
		return alerts;
	});

	let criticalCount = $derived(allAlerts.filter((a) => a.severity === 'Critical').length);
	let highCount = $derived(allAlerts.filter((a) => a.severity === 'High').length);
	let warningCount = $derived(allAlerts.filter((a) => a.severity === 'Medium').length);

	let overallStatus = $derived.by(() => {
		if (criticalCount > 0) return 'CRITICAL';
		if (highCount > 0) return 'WARNING';
		if (warningCount > 0) return 'CAUTION';
		return 'NOMINAL';
	});

	onMount(() => {
		loadData();
		const unsubscribe = onPoll('medium', loadData);
		return unsubscribe;
	});

	async function loadData() {
		loading = backendAlerts.length === 0 && !systemHealth;

		await Promise.all([loadActiveAlerts(), loadSystemHealth()]);

		loading = false;
	}

	async function loadActiveAlerts() {
		try {
			const response = await apiService.get('/api/admin/alerts/active');
			if (response.success) {
				const data = extractResponseData<Omit<ActiveAlert, 'source'>[]>(response) || [];
				backendAlerts = data.map((a) => ({
					...a,
					source: 'backend' as const
				}));
			}
		} catch (error) {
			logger.error('Error loading alerts:', error);
		}
	}

	async function loadSystemHealth() {
		try {
			const response = await apiService.get('/api/admin/alerts/system/health');
			if (response.success) {
				systemHealth = extractResponseData<SystemHealth>(response);
			}
		} catch (error) {
			logger.error('Error loading system health:', error);
		}
	}

	async function dismissAlert(alertId: number) {
		if (alertId < 0) return;

		dismissing[alertId] = true;
		try {
			const response = await apiService.post(`/api/admin/alerts/${alertId}/dismiss`);
			if (response.success) {
				backendAlerts = backendAlerts.filter((a) => a.alertId !== alertId);
			}
		} catch (error) {
			logger.error('Error dismissing alert:', error);
		} finally {
			dismissing[alertId] = false;
		}
	}
</script>

<div class="cyber-card data-stream relative overflow-hidden">
	<div
		class="relative p-4 border-b border-red-400/20 bg-gradient-to-r {overallStatus === 'CRITICAL'
			? 'from-red-600/20 to-red-500/10'
			: overallStatus === 'WARNING'
				? 'from-orange-600/20 to-orange-500/10'
				: overallStatus === 'CAUTION'
					? 'from-yellow-600/20 to-yellow-500/10'
					: 'from-emerald-600/20 to-emerald-500/10'}"
	>
		<div class="flex items-center justify-between">
			<div class="flex items-center gap-3">
				<div
					class="w-10 h-10 rounded-lg flex items-center justify-center border {overallStatus ===
					'CRITICAL'
						? 'bg-red-500/20 border-red-400/50'
						: overallStatus === 'WARNING'
							? 'bg-orange-500/20 border-orange-400/50'
							: overallStatus === 'CAUTION'
								? 'bg-yellow-500/20 border-yellow-400/50'
								: 'bg-emerald-500/20 border-emerald-400/50'}"
				>
					<svg
						class="w-5 h-5 {overallStatus === 'CRITICAL'
							? 'text-red-400 animate-pulse'
							: overallStatus === 'WARNING'
								? 'text-orange-400 animate-pulse'
								: overallStatus === 'CAUTION'
									? 'text-yellow-400'
									: 'text-emerald-400'}"
						fill="none"
						stroke="currentColor"
						viewBox="0 0 24 24"
					>
						{#if overallStatus === 'NOMINAL'}
							<path
								stroke-linecap="round"
								stroke-linejoin="round"
								stroke-width="2"
								d="M9 12l2 2 4-4m6 2a9 9 0 11-18 0 9 9 0 0118 0z"
							/>
						{:else}
							<path
								stroke-linecap="round"
								stroke-linejoin="round"
								stroke-width="2"
								d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-2.5L13.732 4c-.77-.833-1.964-.833-2.464 0L4.35 16.5c-.77.833.192 2.5 1.732 2.5z"
							/>
						{/if}
					</svg>
				</div>
				<div>
					<h3
						class="text-lg font-bold {overallStatus === 'CRITICAL'
							? 'text-red-300'
							: overallStatus === 'WARNING'
								? 'text-orange-300'
								: overallStatus === 'CAUTION'
									? 'text-yellow-300'
									: 'text-emerald-300'}"
					>
						System Alert Panel
					</h3>
					<div
						class="text-xs font-mono {overallStatus === 'CRITICAL'
							? 'text-red-400'
							: overallStatus === 'WARNING'
								? 'text-orange-400'
								: overallStatus === 'CAUTION'
									? 'text-yellow-400'
									: 'text-emerald-400'}"
					>
						STATUS: {overallStatus}
					</div>
				</div>
			</div>

			<div class="flex items-center gap-2">
				{#if criticalCount > 0}
					<span
						class="px-2 py-1 bg-red-600/80 text-red-100 text-xs font-bold rounded animate-pulse"
					>
						{criticalCount} CRITICAL
					</span>
				{/if}
				{#if highCount > 0}
					<span class="px-2 py-1 bg-orange-600/80 text-orange-100 text-xs font-bold rounded">
						{highCount} HIGH
					</span>
				{/if}
				{#if warningCount > 0}
					<span class="px-2 py-1 bg-yellow-600/80 text-yellow-100 text-xs font-bold rounded">
						{warningCount} WARN
					</span>
				{/if}
				{#if criticalCount === 0 && highCount === 0 && warningCount === 0}
					<span class="px-2 py-1 bg-emerald-600/80 text-emerald-100 text-xs font-bold rounded">
						ALL CLEAR
					</span>
				{/if}
			</div>
		</div>
	</div>

	<div class="relative flex border-b border-cyan-400/20">
		<button
			type="button"
			onclick={() => (activeTab = 'alerts')}
			class="flex-1 px-4 py-2 text-sm font-medium transition-colors {activeTab === 'alerts'
				? 'text-cyan-300 bg-cyan-500/10 border-b-2 border-cyan-400'
				: 'text-cyan-300/60 hover:text-cyan-300 hover:bg-cyan-500/5'}"
		>
			Alerts ({displayAlerts.length})
		</button>
		<button
			type="button"
			onclick={() => (activeTab = 'health')}
			class="flex-1 px-4 py-2 text-sm font-medium transition-colors {activeTab === 'health'
				? 'text-cyan-300 bg-cyan-500/10 border-b-2 border-cyan-400'
				: 'text-cyan-300/60 hover:text-cyan-300 hover:bg-cyan-500/5'}"
		>
			System Health
		</button>
		<button
			type="button"
			onclick={() => (activeTab = 'scrapers')}
			class="flex-1 px-4 py-2 text-sm font-medium transition-colors {activeTab === 'scrapers'
				? 'text-cyan-300 bg-cyan-500/10 border-b-2 border-cyan-400'
				: 'text-cyan-300/60 hover:text-cyan-300 hover:bg-cyan-500/5'}"
		>
			Scraper Health ({scraperHealthIssues.length})
		</button>
	</div>

	<div
		class="relative p-4 max-h-[400px] overflow-y-auto scrollbar-thin scrollbar-thumb-cyan-600/50 scrollbar-track-transparent"
	>
		{#if loading}
			<div class="flex items-center justify-center py-8">
				<div class="animate-spin rounded-full h-8 w-8 border-b-2 border-cyan-400"></div>
				<span class="ml-3 text-cyan-300/70">Loading alerts...</span>
			</div>
		{:else if activeTab === 'alerts'}
			<AlertsTab
				{allAlerts}
				{displayAlerts}
				{showOnlyCritical}
				{dismissing}
				onToggleCritical={() => (showOnlyCritical = !showOnlyCritical)}
				onDismiss={dismissAlert}
			/>
		{:else if activeTab === 'health'}
			<SystemHealthTab {systemHealth} onRetry={loadSystemHealth} />
		{:else if activeTab === 'scrapers'}
			<ScraperHealthTab {scraperHealthIssues} />
		{/if}
	</div>

	<div class="relative p-3 border-t border-cyan-400/20 flex items-center justify-between">
		<button
			type="button"
			onclick={loadData}
			class="text-xs text-cyan-400 hover:text-cyan-300 flex items-center gap-1 transition-colors"
		>
			<svg class="w-3 h-3" fill="none" stroke="currentColor" viewBox="0 0 24 24">
				<path
					stroke-linecap="round"
					stroke-linejoin="round"
					stroke-width="2"
					d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15"
				/>
			</svg>
			Refresh
		</button>
		<a
			href="/admin/system?tab=alerts"
			class="text-xs text-cyan-400 hover:text-cyan-300 transition-colors"
		>
			Alert Settings →
		</a>
	</div>
</div>
