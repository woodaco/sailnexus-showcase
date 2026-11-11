<script lang="ts">
	import { scraperStore } from '$lib/stores/scraperStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { apiService } from '$lib/services/apiService';
	import { toastStore } from '$lib/stores/toastStore.svelte';

	import type { ScraperConfiguration } from '$lib/types/scraper';
	import type { User } from '$lib/stores/authStore.svelte';

	let user = $derived<User | null>(authStore.user);
	let scrapers = $derived(scraperStore.scrapers);
	let safeScrapers = $derived(Array.isArray(scrapers) ? scrapers : []);
	let activeScrapers = $derived(safeScrapers.filter((s: ScraperConfiguration) => s.status === 'Running' || s.status === 'running'));
	let canCreate = $derived(user?.roles.includes('Admin') || user?.roles.includes('SuperAdmin'));

	// Command Functions
	async function startAllScrapers() {
		const idleScrapers = safeScrapers.filter((s: ScraperConfiguration) => s.status === 'Idle' || s.status === 'idle');
		await Promise.allSettled(idleScrapers.map((scraper) => scraperStore.startScraper(scraper.id)));
	}

	async function executeEmergencyShutdown() {
		await Promise.allSettled(activeScrapers.map((scraper) => scraperStore.stopScraper(scraper.id)));
	}

	function triggerBlobDownload(blob: Blob, filename: string) {
		const url = URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = filename;
		document.body.appendChild(a);
		a.click();
		a.remove();
		URL.revokeObjectURL(url);
	}

	async function exportConfigurations() {
		const resp = await apiService.downloadFile('/api/scrapers/data/export/configurations');
		if (!resp.success || !resp.data) {
			toastStore.error('Export failed', resp.error ?? 'Could not export scraper configurations.');
			return;
		}
		triggerBlobDownload(resp.data, 'scraper-configurations.json');
	}

	async function generatePerformanceReport() {
		const resp = await apiService.downloadFile('/api/scrapers/data/export/performance/pdf');
		if (!resp.success || !resp.data) {
			toastStore.error('Report failed', resp.error ?? 'Could not generate the performance report.');
			return;
		}
		triggerBlobDownload(resp.data, 'scraper-performance-report.pdf');
	}
</script>

<!-- Quick Actions Panel - Fleet Controls -->
<div class="cyber-card p-6 data-stream relative overflow-hidden group">
	<div class="absolute inset-0 bg-gradient-to-br from-cyan-500/8 via-purple-500/5 to-blue-500/8 group-hover:from-cyan-500/15 group-hover:via-purple-500/10 group-hover:to-blue-500/15 transition-all duration-500"></div>
	
	<!-- Panel Decorations -->
	<div class="absolute top-2 left-2 w-6 h-6 opacity-20">
		<div class="w-full h-full border border-cyan-400/40 rotate-45">
			<div class="absolute inset-1 border border-cyan-400/20 -rotate-90"></div>
		</div>
	</div>
	<div class="absolute bottom-2 right-2 w-4 h-4 opacity-15">
		<div class="w-full h-full border border-purple-400/40 -rotate-45">
			<div class="absolute inset-1 border border-purple-400/20 rotate-90"></div>
		</div>
	</div>

	<div class="relative">
		<h3 class="holographic-text text-lg font-semibold mb-6 flex items-center">
			<svg class="w-5 h-5 mr-2 text-cyan-400 animate-pulse" fill="none" stroke="currentColor" viewBox="0 0 24 24">
				<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M19 21V5a2 2 0 00-2-2H7a2 2 0 00-2 2v16m14 0h2m-2 0h-4m-5 0H9m0 0H5m0 0h2M7 8h1m4 0h1m-1 4h1m-4-4v4m6-4v4" />
			</svg>
			Quick Actions Panel
		</h3>

		<div class="space-y-4">
			<!-- Start All Scrapers -->
			<button type="button"
				onclick={startAllScrapers}
				disabled={safeScrapers.filter((s: ScraperConfiguration) => s.status === 'Idle' || s.status === 'idle').length === 0}
				class="w-full flex items-center justify-center px-4 py-3 bg-gradient-to-r from-emerald-600/80 to-green-600/80 hover:from-emerald-500/80 hover:to-green-500/80 disabled:from-gray-600/50 disabled:to-gray-700/50 border border-emerald-400/30 rounded-lg text-emerald-100 font-medium transition-all duration-300 relative overflow-hidden group command-button"
			>
				<div class="absolute inset-0 bg-gradient-to-r from-transparent via-white/10 to-transparent -translate-x-full group-hover:translate-x-full transition-transform duration-700"></div>
				<svg class="w-5 h-5 mr-2 relative z-10" fill="none" stroke="currentColor" viewBox="0 0 24 24">
					<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M13 10V3L4 14h7v7l9-11h-7z" />
				</svg>
				<span class="relative z-10">Start All Scrapers</span>
				<span class="ml-2 text-xs text-emerald-300/70 relative z-10">
					({safeScrapers.filter((s: ScraperConfiguration) => s.status === 'Idle' || s.status === 'idle').length} dormant)
				</span>
			</button>

			<!-- Emergency Shutdown Command -->
			<button type="button"
				onclick={executeEmergencyShutdown}
				disabled={activeScrapers.length === 0}
				class="w-full flex items-center justify-center px-4 py-3 bg-gradient-to-r from-red-600/80 to-orange-600/80 hover:from-red-500/80 hover:to-orange-500/80 disabled:from-gray-600/50 disabled:to-gray-700/50 border border-red-400/30 rounded-lg text-red-100 font-medium transition-all duration-300 relative overflow-hidden group command-button"
			>
				<div class="absolute inset-0 bg-gradient-to-r from-transparent via-white/10 to-transparent -translate-x-full group-hover:translate-x-full transition-transform duration-700"></div>
				<svg class="w-5 h-5 mr-2 relative z-10" fill="none" stroke="currentColor" viewBox="0 0 24 24">
					<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-2.5L13.732 4c-.77-.833-1.732-.833-2.464 0L4.35 16.5c-.77.833.192 2.5 1.732 2.5z" />
				</svg>
				<span class="relative z-10">Execute Emergency Shutdown</span>
				<span class="ml-2 text-xs text-red-300/70 relative z-10">
					({activeScrapers.length} active)
				</span>
			</button>

			<!-- Create New Scraper -->
			{#if canCreate}
				<a
					href="/admin/scrapers/new"
					class="w-full flex items-center justify-center px-4 py-3 bg-gradient-to-r from-blue-600/80 to-purple-600/80 hover:from-blue-500/80 hover:to-purple-500/80 border border-blue-400/30 rounded-lg text-blue-100 font-medium transition-all duration-300 relative overflow-hidden group command-button"
				>
					<div class="absolute inset-0 bg-gradient-to-r from-transparent via-white/10 to-transparent -translate-x-full group-hover:translate-x-full transition-transform duration-700"></div>
					<svg class="w-5 h-5 mr-2 relative z-10" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 6v6m0 0v6m0-6h6m-6 0H6" />
					</svg>
					<span class="relative z-10">Create New Scraper</span>
				</a>
			{/if}

			<!-- Divider -->
			<div class="flex items-center my-6">
				<div class="flex-1 h-px bg-gradient-to-r from-transparent via-cyan-400/40 to-transparent"></div>
				<div class="px-3 text-xs text-cyan-300/60 font-mono">DATA OPERATIONS</div>
				<div class="flex-1 h-px bg-gradient-to-r from-transparent via-cyan-400/40 to-transparent"></div>
			</div>

			<!-- Export Configurations -->
			<button type="button"
				onclick={exportConfigurations}
				class="w-full flex items-center justify-center px-4 py-3 bg-gradient-to-r from-slate-700/80 to-slate-600/80 hover:from-slate-600/80 hover:to-slate-500/80 border border-cyan-400/30 rounded-lg text-cyan-100 font-medium transition-all duration-300 relative overflow-hidden group command-button"
			>
				<div class="absolute inset-0 bg-gradient-to-r from-transparent via-cyan-400/10 to-transparent -translate-x-full group-hover:translate-x-full transition-transform duration-700"></div>
				<svg class="w-5 h-5 mr-2 relative z-10" fill="none" stroke="currentColor" viewBox="0 0 24 24">
					<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 10v6m0 0l-3-3m3 3l3-3m2 8H7a2 2 0 01-2-2V5a2 2 0 012-2h5.586a1 1 0 01.707.293l5.414 5.414a1 1 0 01.293.707V19a2 2 0 01-2 2z" />
				</svg>
				<span class="relative z-10">Export Configurations</span>
			</button>

			<!-- Import Configuration -->
			{#if canCreate}
				<a
					href="/admin/scrapers/import"
					class="w-full flex items-center justify-center px-4 py-3 bg-gradient-to-r from-slate-700/80 to-slate-600/80 hover:from-slate-600/80 hover:to-slate-500/80 border border-purple-400/30 rounded-lg text-purple-100 font-medium transition-all duration-300 relative overflow-hidden group command-button"
				>
					<div class="absolute inset-0 bg-gradient-to-r from-transparent via-purple-400/10 to-transparent -translate-x-full group-hover:translate-x-full transition-transform duration-700"></div>
					<svg class="w-5 h-5 mr-2 relative z-10" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M7 16a4 4 0 01-.88-7.903A5 5 0 1115.9 6L16 6a5 5 0 011 9.9M9 19l3-3m0 0l3 3m-3-3v12" />
					</svg>
					<span class="relative z-10">Import Configuration</span>
				</a>
			{/if}

			<!-- Generate Performance Report -->
			<button type="button"
				onclick={generatePerformanceReport}
				class="w-full flex items-center justify-center px-4 py-3 bg-gradient-to-r from-slate-700/80 to-slate-600/80 hover:from-slate-600/80 hover:to-slate-500/80 border border-amber-400/30 rounded-lg text-amber-100 font-medium transition-all duration-300 relative overflow-hidden group command-button"
			>
				<div class="absolute inset-0 bg-gradient-to-r from-transparent via-amber-400/10 to-transparent -translate-x-full group-hover:translate-x-full transition-transform duration-700"></div>
				<svg class="w-5 h-5 mr-2 relative z-10" fill="none" stroke="currentColor" viewBox="0 0 24 24">
					<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12h6m-6 4h6m2 5H7a2 2 0 01-2-2V5a2 2 0 012-2h5.586a1 1 0 01.707.293l5.414 5.414a1 1 0 01.293.707V19a2 2 0 01-2 2z" />
				</svg>
				<span class="relative z-10">Generate Performance Report</span>
			</button>

			<!-- Supreme Command Access -->
			{#if user?.roles.includes('SuperAdmin')}
				<div class="pt-4 border-t border-red-400/20">
					<a
						href="/admin/config/system"
						class="w-full flex items-center justify-center px-4 py-3 bg-gradient-to-r from-red-800/80 to-orange-800/80 hover:from-red-700/80 hover:to-orange-700/80 border-2 border-red-400/40 rounded-lg text-red-100 font-bold transition-all duration-300 relative overflow-hidden group supreme-command"
					>
						<div class="absolute inset-0 bg-gradient-to-r from-transparent via-white/20 to-transparent -translate-x-full group-hover:translate-x-full transition-transform duration-700"></div>
						<svg class="w-5 h-5 mr-2 relative z-10" fill="none" stroke="currentColor" viewBox="0 0 24 24">
							<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M10.325 4.317c.426-1.756 2.924-1.756 3.35 0a1.724 1.724 0 002.573 1.066c1.543-.94 3.31.826 2.37 2.37a1.724 1.724 0 001.065 2.572c1.756.426 1.756 2.924 0 3.35a1.724 1.724 0 00-1.066 2.573c.94 1.543-.826 3.31-2.37 2.37a1.724 1.724 0 00-2.572 1.065c-.426 1.756-2.924 1.756-3.35 0a1.724 1.724 0 00-2.573-1.066c-1.543.94-3.31-.826-2.37-2.37a1.724 1.724 0 00-1.065-2.572c-1.756-.426-1.756-2.924 0-3.35a1.724 1.724 0 001.066-2.573c-.94-1.543.826-3.31 2.37-2.37.996.608 2.296.07 2.572-1.065z" />
							<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M15 12a3 3 0 11-6 0 3 3 0 016 0z" />
						</svg>
						<span class="relative z-10">System Settings</span>
					</a>
				</div>
			{/if}
		</div>

		<!-- Status Display -->
		<div class="mt-6 pt-4 border-t border-cyan-400/20">
			<div class="grid grid-cols-3 gap-4 text-center text-xs">
				<div class="text-emerald-300/80">
					<div class="font-medium">{safeScrapers.filter((s: ScraperConfiguration) => s.status === 'Running' || s.status === 'running').length}</div>
					<div class="text-emerald-300/60">Active</div>
				</div>
				<div class="text-cyan-300/80">
					<div class="font-medium">{safeScrapers.filter((s: ScraperConfiguration) => s.status === 'Idle' || s.status === 'idle').length}</div>
					<div class="text-cyan-300/60">Idle</div>
				</div>
				<div class="text-purple-300/80">
					<div class="font-medium">{safeScrapers.length}</div>
					<div class="text-purple-300/60">Total Fleet</div>
				</div>
			</div>
			<div class="mt-2 text-xs text-cyan-300/60 text-center font-mono">
				Administrator: {user?.firstName || 'Unknown'} • Status: Command Active
			</div>
		</div>
	</div>
</div>

<style>
	.command-button {
		box-shadow: 0 0 20px rgba(6, 182, 212, 0.1);
	}
	
	.command-button:hover {
		box-shadow: 0 0 30px rgba(6, 182, 212, 0.3);
		transform: translateY(-1px);
	}
	
	.supreme-command:hover {
		box-shadow: 0 0 30px rgba(239, 68, 68, 0.4);
		transform: translateY(-1px);
	}
</style>
