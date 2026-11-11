<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { scraperStore } from '$lib/stores/scraperStore.svelte';
	import { RefreshCw, Plus } from '@lucide/svelte';
	import { AdminPage, AdminSection, AdminLoading, useAdminPolling } from '$lib/components/admin/shell';
	import DashboardMetrics from '$lib/components/admin/DashboardMetrics.svelte';
	import RecentActivity from '$lib/components/admin/RecentActivity.svelte';
	import SystemResources from '$lib/components/admin/SystemMetrics.svelte';
	import LlmHealthCard from '$lib/components/admin/LlmHealthCard.svelte';
	import AdminHealthHud from '$lib/components/admin/AdminHealthHud.svelte';
	import AlertsPanel from '$lib/components/admin/AlertsPanel.svelte';
	import QuickActions from '$lib/components/admin/QuickActions.svelte';
	import DatabaseStatus from '$lib/components/admin/DatabaseStatus.svelte';
	import RecentListings from '$lib/components/admin/RecentListings.svelte';
	import FleetPerformanceChart from '$lib/components/admin/FleetPerformanceChart.svelte';
	import CargoVolumeChart from '$lib/components/admin/CargoVolumeChart.svelte';
	import RecentScraperRunsTable from '$lib/components/admin/RecentScraperRunsTable.svelte';
	import SchedulingConfigPanel from '$lib/components/admin/SchedulingConfigPanel.svelte';

	let loading = $state(true);
	let fleetTimeRange = $state<'24h' | '7d' | '30d'>('7d');
	let cargoDataType = $state<'processed' | 'loaded' | 'updated'>('processed');

	const user = $derived(authStore.user);
	const scrapers = $derived(scraperStore.scrapers);

	async function loadDashboardData() {
		try {
			await scraperStore.loadScrapers();
		} catch (error) {
			logger.error('Error loading dashboard data:', error);
		} finally {
			loading = false;
		}
	}

	const polling = useAdminPolling('medium', loadDashboardData);

	async function handleRefresh() {
		loading = true;
		await polling.refresh();
	}
</script>

<svelte:head>
	<title>Dashboard — SailNexus</title>
</svelte:head>

<AdminPage
	title="Dashboard"
	description={user
		? `Welcome back, ${user.firstName ?? user.email ?? 'Admin'} — extraction operations at a glance.`
		: 'Extraction operations at a glance.'}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20"
			onclick={handleRefresh}
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
		<a
			href="/admin/scrapers/new"
			class="inline-flex items-center gap-2 rounded-md bg-cyan-500 px-3 py-1.5 text-sm font-semibold text-slate-950 hover:bg-cyan-400"
		>
			<Plus class="h-4 w-4" />
			Deploy scraper
		</a>
	{/snippet}

	{#if loading && scrapers.length === 0}
		<AdminLoading label="Loading dashboard…" />
	{:else}
		<div class="space-y-6" data-testid="admin-dashboard">
			<!-- Health HUD (plan §8.1 band 1) — first thing operators see. -->
			<AdminHealthHud />

			<!-- KPI strip -->
			<div data-testid="admin-stats">
				<DashboardMetrics {scrapers} />
			</div>

			<!-- Main grid: scraper status + recent activity, plus right rail -->
			<div class="grid grid-cols-1 gap-6 lg:grid-cols-3">
				<div class="flex flex-col gap-6 lg:col-span-2">
					<AdminSection title="Scraper status" data-testid="scraper-management">
						{#snippet actions()}
							<a
								href="/admin/scrapers"
								class="text-sm font-medium text-cyan-300 hover:text-cyan-100"
							>
								View all →
							</a>
						{/snippet}
						<div class="grid grid-cols-3 gap-3 sm:gap-4">
							<div class="rounded-lg border border-cyan-400/20 bg-cyan-400/5 p-3 text-center">
								<p class="text-2xl font-bold text-cyan-100">{scrapers.length}</p>
								<p class="text-xs text-cyan-300/70">Total</p>
							</div>
							<div class="rounded-lg border border-emerald-400/20 bg-emerald-400/5 p-3 text-center">
								<p class="text-2xl font-bold text-emerald-200">
									{scrapers.filter((s) => s.status === 'Running' || s.status === 'running').length}
								</p>
								<p class="text-xs text-emerald-300/70">Running</p>
							</div>
							<div class="rounded-lg border border-rose-400/20 bg-rose-400/5 p-3 text-center">
								<p class="text-2xl font-bold text-rose-200">
									{scrapers.filter(
										(s) =>
											s.status === 'Error' ||
											s.status === 'error' ||
											s.status === 'failed'
									).length}
								</p>
								<p class="text-xs text-rose-300/70">Errors</p>
							</div>
						</div>
						<div class="mt-4 grid grid-cols-1 gap-2 sm:grid-cols-2">
							<a
								href="/admin/scrapers"
								class="inline-flex items-center justify-center rounded-md bg-cyan-500 px-3 py-2 text-sm font-medium text-slate-950 hover:bg-cyan-400"
							>
								Manage scrapers
							</a>
							<a
								href="/admin/system"
								class="inline-flex items-center justify-center rounded-md border border-cyan-400/30 bg-cyan-400/5 px-3 py-2 text-sm font-medium text-cyan-100 hover:bg-cyan-400/15"
							>
								System status
							</a>
						</div>
					</AdminSection>

					<RecentActivity />
				</div>

				<div class="flex flex-col gap-6">
					<SchedulingConfigPanel />
					<DatabaseStatus />
					<RecentListings />
					<div data-testid="monitoring"><SystemResources /></div>
					<LlmHealthCard />
					<QuickActions />
					<AlertsPanel />
				</div>
			</div>

			<!-- Analytics charts -->
			<div class="grid grid-cols-1 gap-6 xl:grid-cols-2">
				<AdminSection
					title="Fleet performance"
					description="Scraper success rates & throughput"
				>
					{#snippet actions()}
						<select
							class="rounded-md border border-cyan-400/20 bg-slate-900/60 px-2 py-1 text-sm text-cyan-100 focus:outline-none focus:ring-1 focus:ring-cyan-400/60"
							bind:value={fleetTimeRange}
						>
							<option value="24h">Last 24 hours</option>
							<option value="7d">Last 7 days</option>
							<option value="30d">Last 30 days</option>
						</select>
					{/snippet}
					<div class="h-72 sm:h-80">
						<FleetPerformanceChart timeRange={fleetTimeRange} />
					</div>
				</AdminSection>

				<AdminSection title="Cargo volume" description="Listing inventory & distribution">
					{#snippet actions()}
						<select
							class="rounded-md border border-cyan-400/20 bg-slate-900/60 px-2 py-1 text-sm text-cyan-100 focus:outline-none focus:ring-1 focus:ring-cyan-400/60"
							bind:value={cargoDataType}
						>
							<option value="processed">By source</option>
							<option value="loaded">Price distribution</option>
							<option value="updated">Daily trend</option>
						</select>
					{/snippet}
					<div class="h-72 sm:h-80">
						<CargoVolumeChart dataType={cargoDataType} />
					</div>
				</AdminSection>
			</div>

			<RecentScraperRunsTable />
		</div>
	{/if}
</AdminPage>
