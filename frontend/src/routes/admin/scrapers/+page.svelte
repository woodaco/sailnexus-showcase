<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount, onDestroy } from 'svelte';
	import { scraperStore, type ScraperConfiguration } from '$lib/stores/scraperStore.svelte';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { ScraperHubMethods } from '$lib/constants/signalr';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import TestUrlModal from '$lib/components/admin/scrapers/TestUrlModal.svelte';
	import ScraperRunHistoryDrawer from '$lib/components/admin/scrapers/ScraperRunHistoryDrawer.svelte';
	import {
		AdminPage,
		AdminSection,
		DataTable,
		useAdminPolling,
		type DataTableColumn
	} from '$lib/components/admin/shell';
	import {
		Server,
		Play,
		Square,
		Search,
		Plus,
		RefreshCw,
		ExternalLink,
		AlertTriangle,
		CheckCircle,
		Clock,
		FlaskConical,
		History,
		X
	} from '@lucide/svelte';

	const scrapers = $derived(scraperStore.scrapers);
	const safeScrapers = $derived(Array.isArray(scrapers) ? scrapers : []);

	let loading = $state(true);
	let error = $state<string | null>(null);
	let autoRefresh = $state(true);
	let lastRefresh = $state(new Date());

	let searchTerm = $state('');
	let statusFilter = $state<'all' | 'running' | 'idle' | 'error'>('all');

	const filteredScrapers = $derived.by(() => {
		let result = safeScrapers;
		if (searchTerm.trim()) {
			const term = searchTerm.toLowerCase();
			result = result.filter(
				(s) =>
					s.name.toLowerCase().includes(term) || s.targetUrl?.toLowerCase().includes(term)
			);
		}
		if (statusFilter !== 'all') {
			result = result.filter((s) => s.status?.toLowerCase() === statusFilter);
		}
		return result;
	});

	const activeScrapers = $derived(
		safeScrapers.filter((s) => s.status === 'Running' || s.status === 'running')
	);
	const errorScrapers = $derived(
		safeScrapers.filter((s) => s.status === 'Error' || s.status === 'error')
	);
	const idleScrapers = $derived(
		safeScrapers.filter((s) => s.status === 'Idle' || s.status === 'idle')
	);

	async function loadData() {
		try {
			loading = safeScrapers.length === 0;
			await scraperStore.loadScrapers();
			lastRefresh = new Date();
			error = null;
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to load scrapers';
		} finally {
			loading = false;
		}
	}

	const polling = useAdminPolling('medium', () => {
		if (autoRefresh) return loadData();
	});

	function clearFilters() {
		searchTerm = '';
		statusFilter = 'all';
	}

	function formatDomain(url: string | null | undefined): string {
		if (!url) return '—';
		try {
			return new URL(url).hostname;
		} catch {
			return url;
		}
	}

	function getStatusClasses(status: string): string {
		switch (status?.toLowerCase()) {
			case 'running':
				return 'bg-emerald-500/15 border-emerald-500/40 text-emerald-200';
			case 'idle':
				return 'bg-sky-500/15 border-sky-500/40 text-sky-200';
			case 'error':
				return 'bg-rose-500/15 border-rose-500/40 text-rose-200';
			default:
				return 'bg-slate-500/15 border-slate-500/40 text-slate-200';
		}
	}

	const handleScraperStatusUpdated = () => {
		scraperStore.loadScrapers();
		lastRefresh = new Date();
	};
	const handleRefreshScraperStatus = () => {
		scraperStore.loadScrapers();
		lastRefresh = new Date();
	};
	const handleStaleRunsCleanedUp = () => {
		scraperStore.loadScrapers();
		lastRefresh = new Date();
	};

	onMount(() => {
		signalrService.on(ScraperHubMethods.ReceiveScraperStatusUpdate, handleScraperStatusUpdated);
		signalrService.on('RefreshScraperStatus', handleRefreshScraperStatus);
		signalrService.on('StaleRunsCleanedUp', handleStaleRunsCleanedUp);
	});

	onDestroy(() => {
		signalrService.off(ScraperHubMethods.ReceiveScraperStatusUpdate, handleScraperStatusUpdated);
		signalrService.off('RefreshScraperStatus', handleRefreshScraperStatus);
		signalrService.off('StaleRunsCleanedUp', handleStaleRunsCleanedUp);
	});

	async function handleRunScraper(scraperId: number) {
		try {
			await apiService.post(`/api/scrapers/${scraperId}/run`);
			await scraperStore.loadScrapers();
			notifications.add({ title: 'Success', message: 'Scraper started successfully', type: 'success' });
		} catch (err) {
			logger.error('Failed to run scraper:', err);
			notifications.add({ title: 'Error', message: 'Failed to start scraper', type: 'error' });
		}
	}

	async function handleRetryScraper(scraperId: number) {
		try {
			await apiService.post(`/api/scrapers/${scraperId}/run`);
			await scraperStore.loadScrapers();
			notifications.add({ title: 'Retrying', message: 'Scraper retry kicked off', type: 'success' });
		} catch (err) {
			logger.error('Failed to retry scraper:', err);
			notifications.add({ title: 'Error', message: 'Failed to retry scraper', type: 'error' });
		}
	}

	async function handleStopScraper(scraperId: number) {
		try {
			await apiService.post(`/api/scrapers/${scraperId}/stop`);
			await scraperStore.loadScrapers();
			notifications.add({ title: 'Success', message: 'Scraper stopped', type: 'success' });
		} catch (err) {
			logger.error('Failed to stop scraper:', err);
			notifications.add({ title: 'Error', message: 'Failed to stop scraper', type: 'error' });
		}
	}

	// Modal state
	let testModalOpen = $state(false);
	let testModalScraperId = $state<number>(0);
	let testModalScraperName = $state('');
	let testModalUrl = $state<string | null>(null);

	function openTestModal(scraper: ScraperConfiguration) {
		testModalScraperId = scraper.id;
		testModalScraperName = scraper.name;
		testModalUrl = scraper.targetUrl ?? null;
		testModalOpen = true;
	}

	let runHistoryOpen = $state(false);
	let runHistoryScraperId = $state<number | null>(null);
	let runHistoryScraperName = $state('');

	function openRunHistory(scraper: ScraperConfiguration) {
		runHistoryScraperId = scraper.id;
		runHistoryScraperName = scraper.name;
		runHistoryOpen = true;
	}

	const columns: DataTableColumn<ScraperConfiguration>[] = [
		{ key: 'name', header: 'Scraper', priority: 'always' },
		{ key: 'domain', header: 'Domain', priority: 'md' },
		{ key: 'status', header: 'Status', priority: 'always', align: 'center' },
		{
			key: 'lastRun',
			header: 'Last run',
			priority: 'lg',
			align: 'center',
			accessor: (s) => (s.lastRun ? new Date(s.lastRun).toLocaleString() : 'Never')
		},
		{
			key: 'listings',
			header: 'Listings',
			priority: 'lg',
			align: 'center',
			accessor: (s) => s.totalItemsScraped ?? '—'
		}
	];
</script>

<svelte:head>
	<title>Scrapers — SailNexus</title>
</svelte:head>

<div data-testid="scraper-management-page">
	<AdminPage
		title="Scrapers"
		description={`Showing ${filteredScrapers.length} of ${safeScrapers.length}${searchTerm || statusFilter !== 'all' ? ' (filtered)' : ''} · last updated ${lastRefresh.toLocaleTimeString()}`}
	>
		{#snippet actions()}
			<button
				type="button"
				onclick={() => {
					autoRefresh = !autoRefresh;
				}}
				data-testid="auto-refresh-toggle"
				class="inline-flex items-center gap-1.5 rounded-md border px-2.5 py-1.5 text-sm
				{autoRefresh
					? 'border-emerald-400/40 bg-emerald-400/10 text-emerald-100'
					: 'border-cyan-400/30 bg-cyan-400/5 text-cyan-200'}"
				aria-pressed={autoRefresh}
			>
				Auto {autoRefresh ? 'ON' : 'OFF'}
			</button>
			<button
				type="button"
				onclick={() => polling.refresh()}
				data-testid="refresh-scrapers-btn"
				class="inline-flex items-center gap-1.5 rounded-md border border-cyan-400/30 bg-cyan-400/5 px-2.5 py-1.5 text-sm text-cyan-100 hover:bg-cyan-400/15"
			>
				<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
				<span class="hidden sm:inline">Refresh</span>
			</button>
			<a
				href="/admin/scrapers/new"
				data-testid="new-scraper-btn"
				class="inline-flex items-center gap-1.5 rounded-md bg-cyan-500 px-2.5 py-1.5 text-sm font-semibold text-slate-950 hover:bg-cyan-400"
			>
				<Plus class="h-4 w-4" />
				<span class="hidden sm:inline">New scraper</span>
			</a>
		{/snippet}

		<div class="flex flex-col gap-4">
			<!-- KPI strip -->
			<div class="grid grid-cols-2 gap-3 sm:grid-cols-4" data-testid="scraper-stats">
				<button
					type="button"
					onclick={() => (statusFilter = 'all')}
					class="rounded-lg border border-cyan-400/20 bg-cyan-400/5 p-4 text-center transition-colors hover:bg-cyan-400/15 {statusFilter ===
					'all'
						? 'ring-2 ring-cyan-400'
						: ''}"
				>
					<div class="flex items-center justify-center gap-1.5 text-cyan-300/70">
						<Server class="h-4 w-4" />
						<span class="text-xs uppercase tracking-wide">Total</span>
					</div>
					<p class="mt-1 text-2xl font-bold text-cyan-50">{safeScrapers.length}</p>
				</button>
				<button
					type="button"
					onclick={() => (statusFilter = 'running')}
					class="rounded-lg border border-emerald-400/30 bg-emerald-400/5 p-4 text-center transition-colors hover:bg-emerald-400/15 {statusFilter ===
					'running'
						? 'ring-2 ring-emerald-400'
						: ''}"
				>
					<div class="flex items-center justify-center gap-1.5 text-emerald-300/80">
						<Play class="h-4 w-4" />
						<span class="text-xs uppercase tracking-wide">Running</span>
					</div>
					<p class="mt-1 text-2xl font-bold text-emerald-100">{activeScrapers.length}</p>
				</button>
				<button
					type="button"
					onclick={() => (statusFilter = 'idle')}
					class="rounded-lg border border-sky-400/30 bg-sky-400/5 p-4 text-center transition-colors hover:bg-sky-400/15 {statusFilter ===
					'idle'
						? 'ring-2 ring-sky-400'
						: ''}"
				>
					<div class="flex items-center justify-center gap-1.5 text-sky-300/80">
						<Clock class="h-4 w-4" />
						<span class="text-xs uppercase tracking-wide">Idle</span>
					</div>
					<p class="mt-1 text-2xl font-bold text-sky-100">{idleScrapers.length}</p>
				</button>
				<button
					type="button"
					onclick={() => (statusFilter = 'error')}
					class="rounded-lg border border-rose-400/30 bg-rose-400/5 p-4 text-center transition-colors hover:bg-rose-400/15 {statusFilter ===
					'error'
						? 'ring-2 ring-rose-400'
						: ''}"
				>
					<div class="flex items-center justify-center gap-1.5 text-rose-300/80">
						<AlertTriangle class="h-4 w-4" />
						<span class="text-xs uppercase tracking-wide">Errors</span>
					</div>
					<p class="mt-1 text-2xl font-bold text-rose-100">{errorScrapers.length}</p>
				</button>
			</div>

			<!-- Search + cross-links -->
			<div class="flex flex-col gap-2 sm:flex-row sm:items-center">
				<div class="relative flex-1">
					<Search class="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-cyan-300/50" />
					<input
						type="search"
						bind:value={searchTerm}
						placeholder="Search scrapers by name or URL…"
						data-testid="scraper-search"
						class="w-full rounded-md border border-cyan-400/20 bg-slate-900/60 py-2 pl-9 pr-3 text-sm text-cyan-100 placeholder-cyan-300/40 focus:border-cyan-400/60 focus:outline-none focus:ring-1 focus:ring-cyan-400/60"
					/>
				</div>
				{#if searchTerm || statusFilter !== 'all'}
					<button
						type="button"
						onclick={clearFilters}
						data-testid="clear-filters-btn"
						class="inline-flex items-center gap-1.5 rounded-md border border-cyan-400/20 bg-cyan-400/5 px-3 py-2 text-sm text-cyan-100 hover:bg-cyan-400/15"
					>
						<X class="h-4 w-4" />
						Clear
					</button>
				{/if}
				<div class="flex flex-wrap items-center gap-3 text-sm text-cyan-300/70 sm:ml-auto">
					<a class="hover:text-cyan-100" href="/admin/scrapers/bulk">Bulk actions</a>
					<a class="hover:text-cyan-100" href="/admin/scrapers/compare">Compare</a>
					<a class="hover:text-cyan-100" href="/admin/scrapers/extractions">Extraction</a>
				</div>
			</div>

			{#if error}
				<div
					role="alert"
					class="rounded-md border border-rose-500/40 bg-rose-500/10 p-3 text-sm text-rose-100"
				>
					{error}
				</div>
			{/if}

			<AdminSection flush testid="scraper-list">
				<DataTable
					label="Scrapers"
					rows={filteredScrapers}
					{columns}
					rowId={(s) => String(s.id)}
					rowTestId="scraper-item"
					loading={loading && safeScrapers.length === 0}
					emptyTitle={searchTerm || statusFilter !== 'all'
						? 'No scrapers match your filters'
						: 'No scrapers configured yet'}
					emptyDescription={searchTerm || statusFilter !== 'all'
						? 'Try clearing filters to see the full list.'
						: 'Deploy your first scraper to start harvesting listings.'}
				>
					{#snippet emptyAction()}
						{#if searchTerm || statusFilter !== 'all'}
							<button
								type="button"
								onclick={clearFilters}
								class="text-sm font-medium text-cyan-300 hover:text-cyan-100"
							>
								Clear filters
							</button>
						{:else}
							<a
								href="/admin/scrapers/new"
								class="inline-flex items-center gap-1.5 rounded-md bg-cyan-500 px-3 py-1.5 text-sm font-semibold text-slate-950 hover:bg-cyan-400"
							>
								<Plus class="h-4 w-4" />
								Create scraper
							</a>
						{/if}
					{/snippet}

					{#snippet rowActions(scraper: ScraperConfiguration)}
						<div class="flex flex-wrap items-center justify-end gap-1.5" data-testid="scraper-item-actions">
							{#if scraper.status?.toLowerCase() === 'running'}
								<button
									type="button"
									onclick={() => handleStopScraper(scraper.id)}
									data-testid="stop-scraper"
									class="inline-flex items-center gap-1 rounded-md bg-rose-600 px-2.5 py-1 text-xs font-medium text-white hover:bg-rose-500"
								>
									<Square class="h-3 w-3" /> Stop
								</button>
							{:else if scraper.status?.toLowerCase() === 'error'}
								<button
									type="button"
									onclick={() => handleRetryScraper(scraper.id)}
									data-testid="retry-scraper"
									class="inline-flex items-center gap-1 rounded-md bg-amber-600 px-2.5 py-1 text-xs font-medium text-white hover:bg-amber-500"
								>
									<RefreshCw class="h-3 w-3" /> Retry
								</button>
							{:else}
								<button
									type="button"
									onclick={() => handleRunScraper(scraper.id)}
									data-testid="start-scraper"
									class="inline-flex items-center gap-1 rounded-md bg-emerald-600 px-2.5 py-1 text-xs font-medium text-white hover:bg-emerald-500"
								>
									<Play class="h-3 w-3" /> Run
								</button>
							{/if}
							<button
								type="button"
								onclick={() => openTestModal(scraper)}
								data-testid="test-url-scraper"
								class="inline-flex items-center gap-1 rounded-md bg-violet-600 px-2.5 py-1 text-xs font-medium text-white hover:bg-violet-500"
								title="Test a single URL"
							>
								<FlaskConical class="h-3 w-3" /> Test
							</button>
							<button
								type="button"
								onclick={() => openRunHistory(scraper)}
								data-testid="view-runs-scraper"
								class="inline-flex items-center gap-1 rounded-md bg-indigo-600 px-2.5 py-1 text-xs font-medium text-white hover:bg-indigo-500"
							>
								<History class="h-3 w-3" /> Runs
							</button>
							<a
								href={`/admin/scrapers/${scraper.id}`}
								data-testid="view-scraper"
								class="inline-flex items-center rounded-md border border-cyan-400/30 bg-cyan-400/5 px-2.5 py-1 text-xs font-medium text-cyan-100 hover:bg-cyan-400/15"
							>
								View
							</a>
							<a
								href={`/admin/scrapers/${scraper.id}/edit`}
								data-testid="edit-scraper"
								class="inline-flex items-center rounded-md border border-cyan-400/30 bg-cyan-400/5 px-2.5 py-1 text-xs font-medium text-cyan-100 hover:bg-cyan-400/15"
							>
								Edit
							</a>
						</div>
					{/snippet}

					{#snippet mobileCard(scraper: ScraperConfiguration)}
						<!-- Test ids live on the desktop cells above; this card is the sm:hidden twin of the same row. -->
						<div class="flex min-w-0 flex-col gap-1.5">
							<div class="flex items-start justify-between gap-2">
								<a
									href={`/admin/scrapers/${scraper.id}`}
									class="min-w-0 truncate text-sm font-semibold text-cyan-50 hover:text-cyan-200"
								>
									<span class="inline-flex items-center gap-1.5">
										{scraper.name}
										{#if scraper.isActive}
											<CheckCircle class="h-3.5 w-3.5 flex-shrink-0 text-emerald-400" />
										{/if}
									</span>
								</a>
								<span
									class="inline-flex flex-shrink-0 items-center gap-1 rounded-full border px-2 py-0.5 text-[10px] font-medium uppercase tracking-wide
									{getStatusClasses(scraper.status ?? '')}"
								>
									{#if scraper.status?.toLowerCase() === 'running'}
										<span class="h-1.5 w-1.5 animate-pulse rounded-full bg-emerald-400"></span>
									{/if}
									{scraper.status ?? 'unknown'}
								</span>
							</div>
							<div class="flex items-center gap-1 text-xs text-cyan-300/70">
								<span class="truncate">{formatDomain(scraper.targetUrl)}</span>
								{#if scraper.targetUrl}
									<a
										href={scraper.targetUrl}
										target="_blank"
										rel="noreferrer noopener"
										class="text-cyan-300/60 hover:text-cyan-100"
										aria-label="Open target URL"
									>
										<ExternalLink class="h-3 w-3" />
									</a>
								{/if}
							</div>
							<div class="flex items-center justify-between text-[11px] text-cyan-300/60">
								<span>
									{scraper.lastRun
										? new Date(scraper.lastRun).toLocaleString()
										: 'Never run'}
								</span>
								<button
									type="button"
									onclick={() => openRunHistory(scraper)}
									class="inline-flex items-center gap-1 rounded-md px-1.5 py-0.5 text-cyan-100 hover:bg-cyan-400/10"
								>
									<History class="h-3 w-3" />
									{scraper.totalItemsScraped ?? '—'}
								</button>
							</div>
							{#if scraper.status?.toLowerCase() === 'error' && scraper.lastError}
								<p
									class="rounded-md border border-rose-500/30 bg-rose-500/10 p-1.5 text-[11px] leading-snug text-rose-200"
									title={scraper.lastError}
								>
									{scraper.lastError}
								</p>
							{/if}
						</div>
					{/snippet}

					{#snippet cell(scraper: ScraperConfiguration, col: DataTableColumn<ScraperConfiguration>)}
						{#if col.key === 'name'}
							<div class="min-w-0">
								<a
									href={`/admin/scrapers/${scraper.id}`}
									data-testid="scraper-name"
									class="inline-flex items-center gap-1.5 font-medium text-cyan-50 hover:text-cyan-200"
								>
									{scraper.name}
									{#if scraper.isActive}
										<CheckCircle class="h-3.5 w-3.5 text-emerald-400" />
									{/if}
								</a>
								{#if scraper.description}
									<p class="truncate text-xs text-cyan-300/60">{scraper.description}</p>
								{/if}
							</div>
						{:else if col.key === 'domain'}
							<div class="flex items-center gap-1.5">
								<span class="text-cyan-200/80">{formatDomain(scraper.targetUrl)}</span>
								{#if scraper.targetUrl}
									<a
										href={scraper.targetUrl}
										target="_blank"
										rel="noreferrer noopener"
										class="text-cyan-300/60 hover:text-cyan-100"
										aria-label="Open target URL"
									>
										<ExternalLink class="h-3.5 w-3.5" />
									</a>
								{/if}
							</div>
						{:else if col.key === 'status'}
							<span
								data-testid="scraper-status"
								class="inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-xs font-medium {getStatusClasses(
									scraper.status ?? ''
								)}"
							>
								{#if scraper.status?.toLowerCase() === 'running'}
									<span class="h-1.5 w-1.5 animate-pulse rounded-full bg-emerald-400"></span>
								{/if}
								{scraper.status ?? 'Unknown'}
							</span>
							{#if scraper.status?.toLowerCase() === 'error' && scraper.lastError}
								<p
									data-testid="scraper-last-error"
									class="mx-auto mt-1 max-w-xs break-words text-[11px] leading-snug text-rose-300"
									title={scraper.lastError}
								>
									{scraper.lastError}
								</p>
							{/if}
						{:else if col.key === 'lastRun'}
							<span class="text-sm text-cyan-300/80">
								{scraper.lastRun ? new Date(scraper.lastRun).toLocaleString() : 'Never'}
							</span>
						{:else if col.key === 'listings'}
							<button
								type="button"
								onclick={() => openRunHistory(scraper)}
								data-testid="open-run-history-badge"
								class="inline-flex items-center gap-1 rounded-md px-1.5 py-0.5 text-sm text-cyan-100 hover:bg-cyan-400/10"
								title="View run history"
							>
								<History class="h-3.5 w-3.5" />
								{scraper.totalItemsScraped ?? '—'}
							</button>
						{/if}
					{/snippet}
				</DataTable>
			</AdminSection>
		</div>
	</AdminPage>
</div>

<TestUrlModal
	open={testModalOpen}
	scraperId={testModalScraperId}
	scraperName={testModalScraperName}
	initialUrl={testModalUrl}
	onClose={() => (testModalOpen = false)}
/>

<ScraperRunHistoryDrawer
	open={runHistoryOpen}
	scraperId={runHistoryScraperId}
	scraperName={runHistoryScraperName}
	onClose={() => (runHistoryOpen = false)}
/>
