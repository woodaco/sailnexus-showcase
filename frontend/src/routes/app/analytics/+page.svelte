<script lang="ts">
	import { onDestroy, onMount } from 'svelte';
	import { pageEntrance } from '$lib/actions/pageEntrance';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { kpiStore } from '$lib/stores/analytics/kpiStore.svelte';
	import { pulseStore } from '$lib/stores/analytics/pulseStore.svelte';
	import { dealsStore } from '$lib/stores/analytics/dealsStore.svelte';
	import { marketStore } from '$lib/stores/analytics/marketStore.svelte';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import {
		NotificationHubMethods,
		RecommendationHubMethods,
		SemanticIntelligenceHubMethods
	} from '$lib/constants/signalr';
	import { Activity, BarChart3, Sparkles, MapPin, Flame, Loader2 } from '@lucide/svelte';
	import KpiBand from './KpiBand.svelte';
	import PulseTab from './tabs/PulseTab.svelte';
	import MarketTab from './tabs/MarketTab.svelte';
	import DealsTab from './tabs/DealsTab.svelte';
	import NearMeTab from './tabs/NearMeTab.svelte';

	type TabId = 'pulse' | 'market' | 'deals' | 'near-me';

	interface TabDef {
		id: TabId;
		label: string;
		hint: string;
		icon: typeof Activity;
	}

	const tabs: TabDef[] = [
		{ id: 'pulse', label: 'Pulse', hint: "Today's movement on what you watch", icon: Activity },
		{ id: 'market', label: 'Market', hint: 'Where prices are heading', icon: BarChart3 },
		{ id: 'deals', label: 'Deals', hint: 'Where the value is right now', icon: Sparkles },
		{ id: 'near-me', label: 'Near Me', hint: "What's in your cruising radius", icon: MapPin }
	];

	let activeTab = $state<TabId>('pulse');
	let warmingUp = $state(false);

	// Timeframe selector — drives KPI / chart aggregation windows for downstream stores.
	type Timeframe = '7d' | '30d' | '90d' | '1y';
	const timeframes: Timeframe[] = ['7d', '30d', '90d', '1y'];
	let selectedTimeframe = $state<Timeframe>('30d');

	// Auto-refresh — when ON, periodically reloads KPI band + active tab.
	let autoRefreshOn = $state(false);
	let autoRefreshHandle: ReturnType<typeof setInterval> | null = null;
	const AUTO_REFRESH_INTERVAL_MS = 60_000;

	function selectTab(id: TabId) {
		activeTab = id;
	}

	function selectTimeframe(tf: Timeframe) {
		selectedTimeframe = tf;
		// Re-pull data for the new window.
		void kpiStore.load();
		reloadActiveTab();
	}

	function manualRefresh() {
		void kpiStore.load();
		reloadActiveTab();
	}

	function toggleAutoRefresh() {
		autoRefreshOn = !autoRefreshOn;
		if (autoRefreshOn) {
			autoRefreshHandle = setInterval(() => {
				try {
					void kpiStore.load();
					reloadActiveTab();
				} catch {
					// Auto-refresh tick errors are non-fatal — keep the timer alive.
				}
			}, AUTO_REFRESH_INTERVAL_MS);
		} else if (autoRefreshHandle !== null) {
			clearInterval(autoRefreshHandle);
			autoRefreshHandle = null;
		}
	}

	const isAdmin = $derived(authStore.isAdmin?.() ?? false);

	// Warm-up is an async Hangfire fan-out (daily metrics → market trends →
	// deal scores → price-model retrain). POST returns 202 + a jobId; we poll
	// the status endpoint until it reaches a terminal state. The price-model
	// retrain alone budgets 5 minutes, so the overall wait is generous.
	const WARMUP_POLL_INTERVAL_MS = 2000;
	const WARMUP_MAX_WAIT_MS = 6 * 60 * 1000;

	interface WarmupAccepted {
		jobId: string;
		statusUrl: string;
	}

	interface WarmupProgress {
		startedAt: string;
		elapsedMs: number;
		dailyMetricsCompleted: boolean;
		marketTrendsCompleted: boolean;
		dealScoresCompleted: boolean;
		priceModelRetrainCompleted: boolean;
		errors: string[];
	}

	type WarmupState = 'Queued' | 'Running' | 'Succeeded' | 'CompletedWithErrors' | 'Failed';

	interface WarmupStatus {
		jobId: string;
		state: WarmupState;
		startedAt?: string;
		completedAt?: string;
		progress: WarmupProgress;
	}

	async function runWarmup() {
		warmingUp = true;
		try {
			const accepted = await apiService.post<WarmupAccepted>('/api/admin/analytics/warmup', {});
			const jobId = accepted.data?.jobId;
			if (!accepted.success || !jobId) {
				notifications.add({
					type: 'error',
					title: 'Warm-up failed',
					message: accepted.error ?? 'Could not enqueue the warm-up job.'
				});
				return;
			}

			const statusEndpoint = `/api/admin/analytics/warmup/${encodeURIComponent(jobId)}/status`;
			const deadline = Date.now() + WARMUP_MAX_WAIT_MS;
			let final: WarmupStatus | null = null;

			while (Date.now() < deadline) {
				await new Promise((resolve) => setTimeout(resolve, WARMUP_POLL_INTERVAL_MS));
				// A fresh AbortSignal bypasses apiService's GET dedupe cache so each
				// poll hits the server (otherwise we'd re-read the first snapshot).
				const poll = await apiService.get<WarmupStatus>(statusEndpoint, {
					signal: new AbortController().signal,
					silent: true
				});
				if (poll.success && poll.data) {
					const state = poll.data.state;
					if (state === 'Succeeded' || state === 'CompletedWithErrors' || state === 'Failed') {
						final = poll.data;
						break;
					}
				}
				// 404 (snapshot expired) or a transient error → keep polling until the deadline.
			}

			if (!final) {
				notifications.add({
					type: 'warning',
					title: 'Warm-up still running',
					message: 'The warm-up is taking longer than expected — the numbers will refresh once it finishes.'
				});
				return;
			}

			if (final.state === 'Failed') {
				notifications.add({
					type: 'error',
					title: 'Warm-up failed',
					message: final.progress.errors[0] ?? 'The warm-up job failed.'
				});
				return;
			}

			const p = final.progress;
			const parts: string[] = [];
			if (p.dailyMetricsCompleted) parts.push('daily metrics');
			if (p.marketTrendsCompleted) parts.push('market trends');
			if (p.dealScoresCompleted) parts.push('deal scores');
			if (p.priceModelRetrainCompleted) parts.push('price model');
			notifications.add({
				type: p.errors.length === 0 ? 'success' : 'warning',
				title: 'Analytics warm-up complete',
				message: `${parts.join(', ') || 'no steps'} in ${(p.elapsedMs / 1000).toFixed(1)}s${
					p.errors.length > 0 ? ` • ${p.errors.length} error${p.errors.length === 1 ? '' : 's'}` : ''
				}`
			});
			// Reload the KPI band so the latest numbers show up.
			void kpiStore.load();
		} catch (e) {
			notifications.add({
				type: 'error',
				title: 'Warm-up failed',
				message: e instanceof Error ? e.message : 'Unknown error'
			});
		} finally {
			warmingUp = false;
		}
	}

	// Live connection indicator — green when any of the analytics-relevant
	// hubs is connected. `signalrService.isConnected` is the service-wide flag.
	let signalrConnected = $state(false);
	let signalrPollHandle: ReturnType<typeof setInterval> | null = null;

	// Disconnect detection: retry loop state. Plain vars (not $state) to
	// avoid triggering reactive cycles inside the $effect.
	const DISCONNECT_TOAST_TITLE = 'Real-time updates disconnected';
	let hasEverConnected = false;
	let disconnectRetryHandle: ReturnType<typeof setInterval> | null = null;
	let disconnectRetryCount = 0;

	function clearDisconnectToast() {
		const toast = notifications.all.find((n) => n.title === DISCONNECT_TOAST_TITLE);
		if (toast) notifications.remove(toast.id);
	}

	function clearRetryLoop() {
		if (disconnectRetryHandle !== null) {
			clearInterval(disconnectRetryHandle);
			disconnectRetryHandle = null;
		}
		disconnectRetryCount = 0;
	}

	function reloadActiveTab() {
		if (activeTab === 'pulse') void pulseStore.loadAll();
		else if (activeTab === 'market') void marketStore.loadAll();
		else if (activeTab === 'deals') void dealsStore.loadAll();
	}

	$effect(() => {
		if (signalrConnected) {
			if (disconnectRetryHandle !== null) {
				// Reconnected after a disconnect — clear retry loop and stale toast.
				clearRetryLoop();
				clearDisconnectToast();
				reloadActiveTab();
			}
			hasEverConnected = true;
		} else if (hasEverConnected && disconnectRetryHandle === null) {
			// Connection dropped after having been up — show toast and start retries.
			notifications.add({
				type: 'warning',
				title: DISCONNECT_TOAST_TITLE,
				message: 'Real-time updates disconnected — retrying…',
				duration: 0
			});
			disconnectRetryHandle = setInterval(async () => {
				disconnectRetryCount++;
				if (disconnectRetryCount > 5) {
					clearRetryLoop();
					return;
				}
				try {
					await signalrService.reconnect();
				} catch {
					// will retry on next tick
				}
			}, 15000);
		}
	});

	// SignalR subscription handles so we can cleanly detach on unmount.
	type Unsubscribe = () => void;
	const signalrUnsubscribers: Unsubscribe[] = [];

	function wireSignalr() {
		const rec = signalrService.recommendationConnection;
		const notif = signalrService.notificationConnection;
		// The semantic-intelligence connection is private on the service;
		// AnalysisComplete is also broadcast via the scraper hub's method
		// registry. We attach where we have a handle.
		if (rec) {
			const onHotDeals = (payload: unknown) => dealsStore.applyHotDealsUpdate(payload);
			rec.on(RecommendationHubMethods.HotDealsUpdate, onHotDeals);
			signalrUnsubscribers.push(() =>
				rec.off(RecommendationHubMethods.HotDealsUpdate, onHotDeals)
			);
		}
		if (notif) {
			const onPriceDrop = (payload: unknown) => pulseStore.applyPriceDrop(payload);
			const onHotDealAlert = (payload: unknown) => dealsStore.applyHotDealAlert(payload);
			const onWatched = (payload: unknown) => pulseStore.applyWatchedUpdate(payload);
			notif.on(NotificationHubMethods.PriceDropAlert, onPriceDrop);
			notif.on(NotificationHubMethods.HotDealAlert, onHotDealAlert);
			notif.on(NotificationHubMethods.WatchedBoatDealUpdate, onWatched);
			signalrUnsubscribers.push(() =>
				notif.off(NotificationHubMethods.PriceDropAlert, onPriceDrop)
			);
			signalrUnsubscribers.push(() =>
				notif.off(NotificationHubMethods.HotDealAlert, onHotDealAlert)
			);
			signalrUnsubscribers.push(() =>
				notif.off(NotificationHubMethods.WatchedBoatDealUpdate, onWatched)
			);
		}
		// AnalysisComplete — semantic insights became stale. The event
		// travels on the notification hub in the current wiring.
		if (notif) {
			const onAnalysisComplete = () => marketStore.invalidateInsights();
			notif.on(SemanticIntelligenceHubMethods.AnalysisCompleted, onAnalysisComplete);
			signalrUnsubscribers.push(() =>
				notif.off(SemanticIntelligenceHubMethods.AnalysisCompleted, onAnalysisComplete)
			);
		}
	}

	onMount(async () => {
		// Wait for auth before letting children fire requests.
		let attempts = 0;
		while (!authStore.isReady && attempts < 50) {
			await new Promise((r) => setTimeout(r, 100));
			attempts++;
		}

		wireSignalr();

		// Poll the service-wide connection flag. SignalRService exposes
		// `isConnected`/`connectionStarted` as plain getters (not runes),
		// so we mirror them into a reactive `$state` for the indicator.
		const refreshState = () => {
			try {
				signalrConnected = signalrService.isConnected === true;
			} catch {
				signalrConnected = false;
			}
		};
		refreshState();
		signalrPollHandle = setInterval(refreshState, 2000);
	});

	onDestroy(() => {
		for (const off of signalrUnsubscribers) {
			try {
				off();
			} catch {
				// Ignore detach errors — hub may already be torn down.
			}
		}
		signalrUnsubscribers.length = 0;
		if (signalrPollHandle) {
			clearInterval(signalrPollHandle);
			signalrPollHandle = null;
		}
		clearRetryLoop();
		if (autoRefreshHandle !== null) {
			clearInterval(autoRefreshHandle);
			autoRefreshHandle = null;
		}
	});
</script>

<svelte:head>
	<title>Analytics — SailNexus</title>
</svelte:head>

<div data-testid="analytics-page" class="container-wide py-8 flex-1 space-y-8" use:pageEntrance>
	<!-- Header -->
	<header class="flex items-start justify-between gap-4">
		<div class="space-y-1">
			<div class="flex items-center gap-3">
				<h1 class="text-3xl font-bold text-neutral-900 dark:text-white">Real-Time Market Analytics</h1>
				<span
					class="inline-flex items-center gap-1.5 px-2 py-0.5 rounded-full text-[11px] font-medium border {signalrConnected
						? 'border-green-300 dark:border-green-700 bg-green-50 dark:bg-green-900/20 text-green-800 dark:text-green-300'
						: 'border-neutral-300 dark:border-neutral-600 bg-neutral-50 dark:bg-neutral-800 text-neutral-500 dark:text-neutral-400'}"
					title={signalrConnected
						? 'Real-time updates active'
						: 'Real-time updates disconnected'}
					aria-live="polite"
				>
					<span
						class="w-1.5 h-1.5 rounded-full {signalrConnected
							? 'bg-green-500 animate-pulse'
							: 'bg-neutral-400'}"
					></span>
					{signalrConnected ? 'Live' : 'Offline'}
				</span>
			</div>
			<p class="text-neutral-600 dark:text-neutral-400">
				Live market signal, your watchlist, the best deals — all attributed to source data.
			</p>
		</div>
		{#if isAdmin}
			<button
				type="button"
				onclick={runWarmup}
				disabled={warmingUp}
				class="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium rounded-md border border-amber-300 dark:border-amber-700/60 bg-amber-50 dark:bg-amber-900/20 text-amber-700 dark:text-amber-300 hover:bg-amber-100 dark:hover:bg-amber-900/30 disabled:opacity-50 transition-colors"
				title="Run DailyMetrics + MarketTrends + DealScores jobs now. Admin-only."
			>
				{#if warmingUp}
					<Loader2 class="w-3.5 h-3.5 animate-spin" />
					Warming…
				{:else}
					<Flame class="w-3.5 h-3.5" />
					Warm up analytics
				{/if}
			</button>
		{/if}
	</header>

	<!-- Analytics toolbar: timeframe + auto-refresh + manual refresh -->
	<div class="flex flex-wrap items-center justify-between gap-3">
		<div
			data-testid="analytics-timeframe"
			class="inline-flex items-center gap-1 rounded-md border border-neutral-200 dark:border-neutral-700 bg-white dark:bg-neutral-900 p-1"
			role="group"
			aria-label="Timeframe"
		>
			{#each timeframes as tf (tf)}
				<button
					type="button"
					data-testid="analytics-timeframe-{tf}"
					onclick={() => selectTimeframe(tf)}
					class="px-3 py-1 text-xs font-medium rounded transition-colors {selectedTimeframe === tf
						? 'bg-ocean-600 text-white'
						: 'text-neutral-600 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
					aria-pressed={selectedTimeframe === tf}
				>
					{tf}
				</button>
			{/each}
		</div>

		<div class="inline-flex items-center gap-2">
			<button
				type="button"
				data-testid="analytics-auto-refresh"
				onclick={toggleAutoRefresh}
				class="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium rounded-md border transition-colors {autoRefreshOn
					? 'border-green-300 dark:border-green-700 bg-green-600/20 text-green-800 dark:text-green-300'
					: 'border-neutral-300 dark:border-neutral-600 bg-gray-200/50 text-neutral-600 dark:text-neutral-300'}"
				aria-pressed={autoRefreshOn}
				title={autoRefreshOn ? 'Auto-refresh is on (every 60s)' : 'Auto-refresh is off'}
			>
				<span
					class="w-1.5 h-1.5 rounded-full {autoRefreshOn
						? 'bg-green-500 animate-pulse'
						: 'bg-neutral-400'}"
				></span>
				{autoRefreshOn ? 'Live' : 'Manual'}
			</button>
			<button
				type="button"
				data-testid="analytics-refresh"
				onclick={manualRefresh}
				class="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium rounded-md border border-neutral-300 dark:border-neutral-600 bg-white dark:bg-neutral-900 text-neutral-700 dark:text-neutral-200 hover:bg-neutral-50 dark:hover:bg-neutral-800 transition-colors"
				title="Refresh analytics now"
			>
				Refresh
			</button>
		</div>
	</div>

	<!-- Persistent KPI band -->
	<KpiBand onSelectTab={selectTab} />

	<!-- Tab nav -->
	<nav
		class="flex flex-wrap gap-1 border-b border-neutral-200 dark:border-neutral-700"
		data-testid="analytics-tabs"
		aria-label="Analytics sections"
	>
		{#each tabs as tab (tab.id)}
			<button
				type="button"
				onclick={() => selectTab(tab.id)}
				class="group relative px-4 py-2.5 -mb-px border-b-2 text-sm font-medium transition-colors focus:outline-none focus-visible:ring-2 focus-visible:ring-ocean-500 rounded-t {activeTab === tab.id
					? 'border-ocean-600 text-ocean-700 dark:text-ocean-300 dark:border-ocean-400'
					: 'border-transparent text-neutral-600 dark:text-neutral-400 hover:text-neutral-900 dark:hover:text-white hover:border-neutral-300 dark:hover:border-neutral-600'}"
				data-testid="analytics-tab-{tab.id}"
				aria-current={activeTab === tab.id ? 'page' : undefined}
			>
				<span class="inline-flex items-center gap-2">
					<tab.icon class="w-4 h-4" />
					{tab.label}
				</span>
				<span class="hidden md:block absolute left-1/2 -translate-x-1/2 mt-0.5 whitespace-nowrap text-[10px] uppercase tracking-wide text-neutral-500 dark:text-neutral-400 opacity-0 group-hover:opacity-100 transition-opacity pointer-events-none">
					{tab.hint}
				</span>
			</button>
		{/each}
	</nav>

	<!-- Tab content -->
	<div class="min-h-[40vh]">
		{#if activeTab === 'pulse'}
			<PulseTab />
		{:else if activeTab === 'market'}
			<MarketTab />
		{:else if activeTab === 'deals'}
			<DealsTab />
		{:else if activeTab === 'near-me'}
			<NearMeTab />
		{/if}
	</div>
</div>
