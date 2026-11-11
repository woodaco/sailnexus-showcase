<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount } from 'svelte';
	import { apiService, extractResponseData } from '$lib/services/apiService';
	import { onPoll } from '$lib/utils/pollingManager';

	interface ActivityItem {
		// Backend rows use numeric ids; synthetic fallback rows use a string
		// composite. The Svelte {#each} key is always stringified so both are
		// safe here.
		id: number | string;
		type: string;
		action: string;
		user: string;
		details: string;
		timestamp: string;
		entityType: string;
		ipAddress?: string;
	}

	interface ActivityStats {
		total: number;
		logins: number;
		scraperActions: number;
		configChanges: number;
		errors: number;
	}

	interface DayData {
		date: Date;
		label: string;
		activities: ActivityItem[];
		stats: ActivityStats;
	}

	// State
	let allActivities: ActivityItem[] = $state([]);
	let loading = $state(true);
	let error = $state<string | null>(null);
	let activeFilter = $state<'all' | 'logins' | 'scraper' | 'errors'>('all');
	let selectedDayIndex = $state(0); // 0 = today, 1 = yesterday, etc.
	let daysToShow = $state(7); // Show last 7 days

	// Generate day labels
	function getDayLabel(daysAgo: number): string {
		if (daysAgo === 0) return 'Today';
		if (daysAgo === 1) return 'Yesterday';
		const date = new Date();
		date.setDate(date.getDate() - daysAgo);
		return date.toLocaleDateString('en-US', { weekday: 'short', month: 'short', day: 'numeric' });
	}

	function getDateForDay(daysAgo: number): Date {
		const date = new Date();
		date.setDate(date.getDate() - daysAgo);
		date.setHours(0, 0, 0, 0);
		return date;
	}

	// Check if a timestamp falls on a specific day (handles timezone issues)
	function isOnDay(timestamp: string, daysAgo: number): boolean {
		const actDate = new Date(timestamp);
		const now = new Date();

		// For "Today" (daysAgo=0), show anything from last 24 hours
		if (daysAgo === 0) {
			const oneDayAgo = new Date(now.getTime() - 24 * 60 * 60 * 1000);
			return actDate >= oneDayAgo;
		}

		// For other days, compare the date portion only (local time)
		const actDateStr = actDate.toLocaleDateString();
		const targetDate = new Date();
		targetDate.setDate(targetDate.getDate() - daysAgo);
		const targetDateStr = targetDate.toLocaleDateString();

		return actDateStr === targetDateStr;
	}

	// Group activities by day and calculate stats
	let dayDataList = $derived.by(() => {
		const days: DayData[] = [];

		for (let i = 0; i < daysToShow; i++) {
			const dayStart = getDateForDay(i);

			const dayActivities = allActivities.filter(activity => isOnDay(activity.timestamp, i));

			// Calculate stats for this day
			let logins = 0, scraperActions = 0, configChanges = 0, errors = 0;
			for (const activity of dayActivities) {
				const action = activity.action.toLowerCase();
				if (action.includes('login')) {
					logins++;
					if (action.includes('failed')) errors++;
				} else if (action.includes('scraper') || action.includes('start') || action.includes('stop')) {
					scraperActions++;
				} else if (action.includes('create') || action.includes('update') || action.includes('delete') || action.includes('config')) {
					configChanges++;
				}
				if (action.includes('error') || action.includes('failed')) errors++;
			}

			days.push({
				date: dayStart,
				label: getDayLabel(i),
				activities: dayActivities,
				stats: {
					total: dayActivities.length,
					logins,
					scraperActions,
					configChanges,
					errors
				}
			});
		}

		return days;
	});

	// Current selected day data
	let currentDay = $derived(dayDataList[selectedDayIndex] || dayDataList[0]);

	// Filtered activities for current day
	let filteredActivities = $derived.by(() => {
		const activities = currentDay?.activities || [];
		if (activeFilter === 'all') return activities;

		return activities.filter(activity => {
			const action = activity.action.toLowerCase();
			switch (activeFilter) {
				case 'logins':
					return action.includes('login');
				case 'scraper':
					return action.includes('scraper') || action.includes('start') || action.includes('stop');
				case 'errors':
					return action.includes('error') || action.includes('failed');
				default:
					return true;
			}
		});
	});

	// Days with activity for the nav dots
	let daysWithActivity = $derived.by(() => {
		return dayDataList.map(d => d.activities.length > 0);
	});

	onMount(() => {
		loadRecentActivity();
		const unsubscribe = onPoll('medium', loadRecentActivity);
		return unsubscribe;
	});

	async function loadRecentActivity() {
		try {
			loading = allActivities.length === 0;
			error = null;

			// Load more data to cover the date range
			const response = await apiService.get('/api/admin/audit?limit=500');
			interface AuditResponse {
				items?: AuditItem[];
			}
			interface AuditItem {
				id?: number;
				action?: string;
				userEmail?: string;
				details?: string;
				timestamp?: string;
				entityType?: string;
				ipAddress?: string;
			}
			const rawData = extractResponseData<AuditResponse | AuditItem[]>(response);
			const auditData: AuditItem[] = Array.isArray(rawData)
				? rawData
				: rawData?.items || [];

			allActivities = auditData.map((item: AuditItem, idx: number) => ({
				// Backend audit rows have a stable id; fall back to a deterministic
				// composite for any synthetic entries so {#each} keying is stable.
				id: item.id || `audit-${item.timestamp ?? 'unknown'}-${idx}`,
				type: 'audit',
				action: item.action || 'Unknown',
				user: item.userEmail || 'System',
				details: item.details || '',
				timestamp: item.timestamp || new Date().toISOString(),
				entityType: item.entityType || 'Unknown',
				ipAddress: item.ipAddress || ''
			}));
		} catch (err) {
			logger.error('Error loading recent activity:', err);
			error = err instanceof Error ? err.message : 'Failed to load activity';
		} finally {
			loading = false;
		}
	}

	function setFilter(filter: 'all' | 'logins' | 'scraper' | 'errors') {
		activeFilter = activeFilter === filter ? 'all' : filter;
	}

	function navigateDay(direction: 'prev' | 'next') {
		if (direction === 'prev' && selectedDayIndex < daysToShow - 1) {
			selectedDayIndex++;
		} else if (direction === 'next' && selectedDayIndex > 0) {
			selectedDayIndex--;
		}
	}

	function selectDay(index: number) {
		selectedDayIndex = index;
	}

	function getActivityIcon(action: string): string {
		const a = action.toLowerCase();
		if (a.includes('login') && !a.includes('failed')) return 'M17.982 18.725A7.488 7.488 0 0012 15.75a7.488 7.488 0 00-5.982 2.975m11.963 0A8.966 8.966 0 0112 21a8.966 8.966 0 01-5.982-2.275M15 9.75a3 3 0 11-6 0 3 3 0 016 0z';
		if (a.includes('failed') || a.includes('error')) return 'M12 9v3.75m9-.75a9 9 0 11-18 0 9 9 0 0118 0zm-9 3.75h.008v.008H12v-.008z';
		if (a.includes('start')) return 'M5.25 5.653c0-.856.917-1.398 1.667-.986l11.54 6.348a1.125 1.125 0 010 1.971l-11.54 6.347a1.125 1.125 0 01-1.667-.986V5.653z';
		if (a.includes('stop')) return 'M5.25 7.5A2.25 2.25 0 017.5 5.25h9a2.25 2.25 0 012.25 2.25v9a2.25 2.25 0 01-2.25 2.25h-9a2.25 2.25 0 01-2.25-2.25v-9z';
		if (a.includes('create')) return 'M12 4.5v15m7.5-7.5h-15';
		if (a.includes('update') || a.includes('edit')) return 'M16.862 4.487l1.687-1.688a1.875 1.875 0 112.652 2.652L10.582 16.07a4.5 4.5 0 01-1.897 1.13L6 18l.8-2.685a4.5 4.5 0 011.13-1.897l8.932-8.931zm0 0L19.5 7.125';
		if (a.includes('delete')) return 'M14.74 9l-.346 9m-4.788 0L9.26 9m9.968-3.21c.342.052.682.107 1.022.166m-1.022-.165L18.16 19.673a2.25 2.25 0 01-2.244 2.077H8.084a2.25 2.25 0 01-2.244-2.077L4.772 5.79m14.456 0a48.108 48.108 0 00-3.478-.397m-12 .562c.34-.059.68-.114 1.022-.165m0 0a48.11 48.11 0 013.478-.397m7.5 0v-.916c0-1.18-.91-2.164-2.09-2.201a51.964 51.964 0 00-3.32 0c-1.18.037-2.09 1.022-2.09 2.201v.916m7.5 0a48.667 48.667 0 00-7.5 0';
		if (a.includes('export')) return 'M3 16.5v2.25A2.25 2.25 0 005.25 21h13.5A2.25 2.25 0 0021 18.75V16.5m-13.5-9L12 3m0 0l4.5 4.5M12 3v13.5';
		if (a.includes('import')) return 'M3 16.5v2.25A2.25 2.25 0 005.25 21h13.5A2.25 2.25 0 0021 18.75V16.5M16.5 12L12 16.5m0 0L7.5 12m4.5 4.5V3';
		return 'M12 6v6h4.5m4.5 0a9 9 0 11-18 0 9 9 0 0118 0z';
	}

	function getActivityColor(action: string): string {
		const a = action.toLowerCase();
		if (a.includes('failed') || a.includes('error') || a.includes('delete')) {
			return 'text-red-300 bg-gradient-to-br from-red-500/20 to-red-600/20 border-red-400/30';
		}
		if (a.includes('login') && !a.includes('failed')) {
			return 'text-emerald-300 bg-gradient-to-br from-emerald-500/20 to-teal-600/20 border-emerald-400/30';
		}
		if (a.includes('start')) {
			return 'text-emerald-300 bg-gradient-to-br from-emerald-500/20 to-green-600/20 border-emerald-400/30';
		}
		if (a.includes('stop')) {
			return 'text-amber-300 bg-gradient-to-br from-amber-500/20 to-orange-600/20 border-amber-400/30';
		}
		if (a.includes('create')) {
			return 'text-cyan-300 bg-gradient-to-br from-cyan-500/20 to-blue-600/20 border-cyan-400/30';
		}
		if (a.includes('update') || a.includes('edit')) {
			return 'text-blue-300 bg-gradient-to-br from-blue-500/20 to-indigo-600/20 border-blue-400/30';
		}
		return 'text-slate-300 bg-gradient-to-br from-slate-500/20 to-slate-600/20 border-slate-400/30';
	}

	function formatTime(timestamp: string): string {
		const date = new Date(timestamp);
		return date.toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit', hour12: true });
	}

	function formatFullTime(timestamp: string): string {
		const date = new Date(timestamp);
		const now = new Date();
		const diffInMinutes = Math.floor((now.getTime() - date.getTime()) / (1000 * 60));

		if (diffInMinutes < 1) return 'Just now';
		if (diffInMinutes < 60) return `${diffInMinutes}m ago`;
		if (diffInMinutes < 1440) return `${Math.floor(diffInMinutes / 60)}h ago`;
		return date.toLocaleString('en-US', { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' });
	}

	function getActionLabel(action: string): string {
		const labels: Record<string, string> = {
			'StartScraper': 'started scraper',
			'StopScraper': 'stopped scraper',
			'CreateScraper': 'created scraper',
			'UpdateScraper': 'updated scraper config',
			'DeleteScraper': 'deleted scraper',
			'SuccessfulLogin': 'logged in',
			'FailedLogin': 'failed login attempt',
			'Login': 'logged in',
			'Logout': 'logged out',
			'ExportConfigurations': 'exported configurations',
			'ImportConfigurations': 'imported configurations',
			'CreateUser': 'created user',
			'UpdateUser': 'updated user',
			'DeleteUser': 'deleted user'
		};
		return labels[action] || action.replace(/([A-Z])/g, ' $1').trim().toLowerCase();
	}

	function truncateEmail(email: string): string {
		if (!email || email.length <= 20) return email;
		const [local, domain] = email.split('@');
		if (!domain) return email.substring(0, 17) + '...';
		return local.substring(0, 8) + '...@' + domain;
	}
</script>

<div class="gaming-card p-5 data-stream relative overflow-hidden flex flex-col h-full">
	<!-- Background gradient -->
	<div class="absolute inset-0 bg-gradient-to-br from-cyan-500/5 via-purple-500/3 to-blue-500/5"></div>

	<!-- Header with Day Navigation -->
	<div class="relative flex items-center justify-between mb-3">
		<div class="flex items-center gap-2">
			<div class="w-7 h-7 bg-gradient-to-br from-cyan-500/20 to-purple-500/20 rounded-lg flex items-center justify-center border border-cyan-400/30">
				<svg class="w-3.5 h-3.5 text-cyan-300" fill="none" stroke="currentColor" viewBox="0 0 24 24">
					<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12h6m-6 4h6m2 5H7a2 2 0 01-2-2V5a2 2 0 012-2h5.586a1 1 0 01.707.293l5.414 5.414a1 1 0 01.293.707V19a2 2 0 01-2 2z" />
				</svg>
			</div>
			<div>
				<h3 class="holographic-text text-base font-semibold">Activity Log</h3>
			</div>
		</div>
		<a href="/admin/audit" class="text-xs text-cyan-400 hover:text-cyan-300 transition-colors px-2 py-1 border border-cyan-400/20 rounded hover:border-cyan-400/40">
			Full History →
		</a>
	</div>

	<!-- Day Navigation Bar -->
	<div class="relative flex items-center gap-2 mb-3 p-2 bg-slate-800/40 rounded-lg border border-cyan-400/10">
		<!-- Previous Day Button -->
		<button type="button"
			onclick={() => navigateDay('prev')}
			disabled={selectedDayIndex >= daysToShow - 1}
			class="p-1.5 rounded hover:bg-cyan-500/20 disabled:opacity-30 disabled:cursor-not-allowed transition-colors"
			title="Previous Day"
			aria-label="Previous Day"
		>
			<svg class="w-4 h-4 text-cyan-300" fill="none" stroke="currentColor" viewBox="0 0 24 24">
				<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M15 19l-7-7 7-7" />
			</svg>
		</button>

		<!-- Day Label & Date -->
		<div class="flex-1 text-center">
			<div class="text-sm font-medium text-cyan-100">{currentDay?.label || 'Today'}</div>
			<div class="text-[10px] text-cyan-300/60">
				{currentDay?.date.toLocaleDateString('en-US', { month: 'long', day: 'numeric', year: 'numeric' })}
			</div>
		</div>

		<!-- Next Day Button -->
		<button type="button"
			onclick={() => navigateDay('next')}
			disabled={selectedDayIndex <= 0}
			class="p-1.5 rounded hover:bg-cyan-500/20 disabled:opacity-30 disabled:cursor-not-allowed transition-colors"
			title="Next Day"
			aria-label="Next Day"
		>
			<svg class="w-4 h-4 text-cyan-300" fill="none" stroke="currentColor" viewBox="0 0 24 24">
				<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 5l7 7-7 7" />
			</svg>
		</button>
	</div>

	<!-- Day Dots Navigator -->
	<div class="relative flex items-center justify-center gap-1.5 mb-3">
		{#each dayDataList as day, i}
			<button type="button"
				onclick={() => selectDay(i)}
				class="group relative"
				title="{day.label}: {day.activities.length} activities"
			>
				<div class="w-2 h-2 rounded-full transition-all {
					i === selectedDayIndex
						? 'bg-cyan-400 ring-2 ring-cyan-400/30 scale-125'
						: daysWithActivity[i]
							? 'bg-cyan-500/60 hover:bg-cyan-400/80'
							: 'bg-slate-600 hover:bg-slate-500'
				}"></div>
				<!-- Tooltip -->
				<div class="absolute bottom-full left-1/2 -translate-x-1/2 mb-1 px-2 py-0.5 bg-slate-800 border border-cyan-400/30 rounded text-[10px] text-cyan-300 whitespace-nowrap opacity-0 group-hover:opacity-100 transition-opacity pointer-events-none">
					{day.label}
				</div>
			</button>
		{/each}
	</div>

	<!-- Stats Row for Selected Day (Clickable Filters) -->
	<div class="relative grid grid-cols-4 gap-1.5 mb-3 text-xs">
		<button type="button"
			onclick={() => setFilter('all')}
			class="rounded px-2 py-1.5 text-center transition-all cursor-pointer {activeFilter === 'all' ? 'bg-purple-500/30 border-purple-400/50 ring-1 ring-purple-400/30' : 'bg-purple-500/10 border-purple-400/20 hover:bg-purple-500/20'} border"
		>
			<div class="text-purple-300 font-bold">{currentDay?.stats.total || 0}</div>
			<div class="text-purple-300/60">Total</div>
		</button>
		<button type="button"
			onclick={() => setFilter('logins')}
			class="rounded px-2 py-1.5 text-center transition-all cursor-pointer {activeFilter === 'logins' ? 'bg-emerald-500/30 border-emerald-400/50 ring-1 ring-emerald-400/30' : 'bg-emerald-500/10 border-emerald-400/20 hover:bg-emerald-500/20'} border"
		>
			<div class="text-emerald-300 font-bold">{currentDay?.stats.logins || 0}</div>
			<div class="text-emerald-300/60">Logins</div>
		</button>
		<button type="button"
			onclick={() => setFilter('scraper')}
			class="rounded px-2 py-1.5 text-center transition-all cursor-pointer {activeFilter === 'scraper' ? 'bg-blue-500/30 border-blue-400/50 ring-1 ring-blue-400/30' : 'bg-blue-500/10 border-blue-400/20 hover:bg-blue-500/20'} border"
		>
			<div class="text-blue-300 font-bold">{currentDay?.stats.scraperActions || 0}</div>
			<div class="text-blue-300/60">Scraper</div>
		</button>
		<button type="button"
			onclick={() => setFilter('errors')}
			class="rounded px-2 py-1.5 text-center transition-all cursor-pointer {activeFilter === 'errors' ? 'bg-red-500/30 border-red-400/50 ring-1 ring-red-400/30' : 'bg-red-500/10 border-red-400/20 hover:bg-red-500/20'} border"
		>
			<div class="text-red-300 font-bold">{currentDay?.stats.errors || 0}</div>
			<div class="text-red-300/60">Errors</div>
		</button>
	</div>

	<!-- Active Filter Indicator -->
	{#if activeFilter !== 'all'}
		<div class="relative flex items-center justify-between mb-2 px-2 py-1 bg-amber-500/10 border border-amber-400/30 rounded text-xs">
			<span class="text-amber-300">Filtering by: <strong>{activeFilter}</strong></span>
			<button type="button"
				onclick={() => activeFilter = 'all'}
				class="text-amber-400 hover:text-amber-300 underline"
			>
				Clear
			</button>
		</div>
	{/if}

	<!-- Content Area - Flexible Height -->
	<div class="relative flex-1 min-h-0 overflow-hidden">
		{#if loading}
			<div class="flex items-center justify-center h-full">
				<div class="text-center">
					<div class="animate-spin rounded-full h-6 w-6 border-b-2 border-cyan-400 mx-auto mb-2"></div>
					<p class="text-cyan-300/70 text-xs">Loading activity...</p>
				</div>
			</div>
		{:else if error}
			<div class="flex items-center justify-center h-full">
				<div class="text-center text-red-400">
					<p class="text-sm mb-2">{error}</p>
					<button type="button" onclick={loadRecentActivity} class="text-xs text-cyan-400 hover:text-cyan-300 underline">Retry</button>
				</div>
			</div>
		{:else if filteredActivities.length === 0}
			<div class="flex items-center justify-center h-full">
				<div class="text-center py-6">
					<div class="w-12 h-12 mx-auto mb-3 bg-gradient-to-br from-cyan-500/10 to-purple-500/10 rounded-full flex items-center justify-center border border-cyan-400/20">
						<svg class="w-6 h-6 text-cyan-400/60" fill="none" stroke="currentColor" viewBox="0 0 24 24">
							<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12h6m-6 4h6m2 5H7a2 2 0 01-2-2V5a2 2 0 012-2h5.586a1 1 0 01.707.293l5.414 5.414a1 1 0 01.293.707V19a2 2 0 01-2 2z" />
						</svg>
					</div>
					<h4 class="text-cyan-100 font-medium text-sm mb-1">
						{activeFilter === 'all' ? 'No Activity' : `No ${activeFilter} activity`}
					</h4>
					<p class="text-cyan-300/60 text-xs">
						{activeFilter === 'all' ? `No activity recorded for ${currentDay?.label}` : 'Try a different filter or day'}
					</p>
				</div>
			</div>
		{:else}
			<!-- Scrollable Activity List -->
			<div class="h-full overflow-y-auto scrollbar-thin scrollbar-thumb-cyan-600/50 scrollbar-track-transparent pr-1 space-y-1.5">
				{#each filteredActivities as activity (activity.id)}
					<div class="flex items-start gap-2 p-2 rounded bg-slate-800/30 hover:bg-slate-800/50 transition-colors border border-transparent hover:border-cyan-400/10 group">
						<!-- Icon -->
						<div class="flex-shrink-0 w-7 h-7 rounded-full flex items-center justify-center border {getActivityColor(activity.action)}">
							<svg class="w-3.5 h-3.5" fill="none" stroke="currentColor" viewBox="0 0 24 24" stroke-width="2">
								<path stroke-linecap="round" stroke-linejoin="round" d="{getActivityIcon(activity.action)}" />
							</svg>
						</div>

						<!-- Content -->
						<div class="flex-1 min-w-0">
							<div class="flex items-center justify-between gap-2">
								<span class="text-xs text-cyan-100 font-medium truncate" title={activity.user}>
									{truncateEmail(activity.user)}
								</span>
								<span class="text-[10px] text-cyan-300/50 flex-shrink-0 group-hover:hidden">
									{formatTime(activity.timestamp)}
								</span>
								<span class="text-[10px] text-cyan-300/70 flex-shrink-0 hidden group-hover:inline">
									{formatFullTime(activity.timestamp)}
								</span>
							</div>
							<p class="text-[11px] text-cyan-300/70">
								{getActionLabel(activity.action)}
							</p>
							{#if activity.details}
								<p class="text-[10px] text-cyan-300/50 truncate mt-0.5" title={activity.details}>
									{activity.details}
								</p>
							{/if}
						</div>
					</div>
				{/each}
			</div>
		{/if}
	</div>

	<!-- Footer with Summary & Refresh -->
	<div class="relative mt-2 pt-2 border-t border-cyan-400/20 flex items-center justify-between gap-2">
		<div class="text-[10px] text-cyan-300/50">
			{filteredActivities.length} {activeFilter === 'all' ? 'activities' : activeFilter} • {currentDay?.label}
		</div>
		<button type="button"
			onclick={loadRecentActivity}
			class="py-1 px-3 text-xs text-cyan-300 bg-cyan-500/10 hover:bg-cyan-500/20 border border-cyan-400/20 rounded transition-colors flex items-center gap-1.5"
			disabled={loading}
		>
			<svg class="w-3 h-3 {loading ? 'animate-spin' : ''}" fill="none" stroke="currentColor" viewBox="0 0 24 24">
				<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15" />
			</svg>
			{loading ? 'Refreshing...' : 'Refresh'}
		</button>
	</div>
</div>
