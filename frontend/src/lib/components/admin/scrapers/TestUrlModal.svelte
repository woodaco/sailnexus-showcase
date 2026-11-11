<script lang="ts">
	import { apiService } from '$lib/services/apiService';
	import type { ScraperTestResult } from '$lib/types/scraper';
	import { logger } from '$lib/utils/logger';
	import {
		X,
		Play,
		CheckCircle,
		AlertTriangle,
		Shield,
		Clock,
		Loader2
	} from '@lucide/svelte';

	interface Props {
		open: boolean;
		scraperId: number;
		scraperName: string;
		initialUrl?: string | null;
		onClose: () => void;
	}

	let { open, scraperId, scraperName, initialUrl, onClose }: Props = $props();

	let url = $state('');
	let testing = $state(false);
	let result = $state<ScraperTestResult | null>(null);
	let errorMessage = $state<string | null>(null);
	let lastOpen = false;

	$effect(() => {
		if (open && !lastOpen) {
			url = initialUrl ?? '';
			result = null;
			errorMessage = null;
			testing = false;
		}
		lastOpen = open;
	});

	async function runTest() {
		if (!url.trim()) {
			errorMessage = 'URL is required';
			return;
		}
		testing = true;
		result = null;
		errorMessage = null;
		try {
			const response = await apiService.testScraperUrl(scraperId, url.trim());
			if (response.success && response.data) {
				result = response.data;
			} else {
				errorMessage = response.message || response.error || 'Test failed';
			}
		} catch (err) {
			logger.error('Test URL failed:', err);
			errorMessage = err instanceof Error ? err.message : 'Test failed';
		} finally {
			testing = false;
		}
	}

	function handleBackdrop(e: MouseEvent) {
		if (e.target === e.currentTarget && !testing) {
			onClose();
		}
	}

	function handleKey(e: KeyboardEvent) {
		if (e.key === 'Escape' && !testing) {
			onClose();
		}
	}

	function fieldCount(sample: Record<string, unknown> | undefined): number {
		if (!sample) return 0;
		return Object.keys(sample).length;
	}
</script>

<svelte:window onkeydown={handleKey} />

{#if open}
	<div
		role="dialog"
		aria-modal="true"
		aria-labelledby="test-url-modal-title"
		tabindex="-1"
		class="fixed inset-0 z-50 flex items-center justify-center bg-black/60 backdrop-blur-sm p-4"
		onclick={handleBackdrop}
		onkeydown={handleKey}
		data-testid="test-url-modal"
	>
		<div class="w-full max-w-2xl bg-white dark:bg-slate-800 rounded-xl border border-gray-200 dark:border-slate-700 shadow-2xl overflow-hidden">
			<!-- Header -->
			<div class="flex items-center justify-between px-6 py-4 border-b border-gray-200 dark:border-slate-700">
				<div>
					<h2 id="test-url-modal-title" class="text-lg font-semibold text-gray-900 dark:text-white">
						Test URL
					</h2>
					<p class="text-xs text-gray-500 dark:text-gray-400 mt-0.5">{scraperName}</p>
				</div>
				<button
					type="button"
					onclick={onClose}
					disabled={testing}
					class="p-1.5 rounded-md text-gray-500 hover:bg-gray-100 dark:hover:bg-slate-700 hover:text-gray-900 dark:hover:text-white disabled:opacity-50"
					aria-label="Close"
					data-testid="test-url-close"
				>
					<X class="w-5 h-5" />
				</button>
			</div>

			<!-- Body -->
			<div class="px-6 py-5 space-y-4">
				<div>
					<label for="test-url-input" class="block text-sm font-medium text-gray-700 dark:text-gray-300 mb-1.5">
						URL to test
					</label>
					<input
						id="test-url-input"
						type="url"
						bind:value={url}
						placeholder="https://example.com/listing"
						disabled={testing}
						class="w-full px-3 py-2 bg-white dark:bg-slate-900 border border-gray-300 dark:border-slate-600 rounded-md text-gray-900 dark:text-white focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent disabled:opacity-60"
						data-testid="test-url-input"
					/>
					<p class="text-xs text-gray-500 dark:text-gray-400 mt-1">
						Runs a single extraction against this URL without starting a full run.
					</p>
				</div>

				{#if errorMessage}
					<div class="flex items-start gap-2 p-3 bg-red-500/10 border border-red-500/30 rounded-md text-sm text-red-700 dark:text-red-300" data-testid="test-url-error">
						<AlertTriangle class="w-4 h-4 mt-0.5 flex-shrink-0" />
						<span>{errorMessage}</span>
					</div>
				{/if}

				{#if result}
					<div class="space-y-3" data-testid="test-url-result">
						<!-- Status -->
						<div class="flex items-center gap-2 p-3 rounded-md border {result.success ? 'bg-green-500/10 border-green-500/30 text-green-700 dark:text-green-300' : 'bg-red-500/10 border-red-500/30 text-red-700 dark:text-red-300'}">
							{#if result.success}
								<CheckCircle class="w-5 h-5" />
								<span class="font-medium">Success</span>
							{:else}
								<AlertTriangle class="w-5 h-5" />
								<span class="font-medium">Failed</span>
							{/if}
							{#if result.message}
								<span class="text-sm opacity-90">— {result.message}</span>
							{/if}
						</div>

						<!-- Metrics grid -->
						<div class="grid grid-cols-2 sm:grid-cols-4 gap-3">
							<div class="p-3 bg-gray-50 dark:bg-slate-900/50 rounded-md border border-gray-200 dark:border-slate-700">
								<div class="flex items-center gap-1.5 text-xs text-gray-500 dark:text-gray-400">
									<Clock class="w-3.5 h-3.5" /> Latency
								</div>
								<div class="text-sm font-semibold text-gray-900 dark:text-white mt-1">
									{result.responseTime ? `${Math.round(result.responseTime)} ms` : '—'}
								</div>
							</div>
							<div class="p-3 bg-gray-50 dark:bg-slate-900/50 rounded-md border border-gray-200 dark:border-slate-700">
								<div class="text-xs text-gray-500 dark:text-gray-400">HTTP Status</div>
								<div class="text-sm font-semibold text-gray-900 dark:text-white mt-1">
									{result.statusCode ?? '—'}
								</div>
							</div>
							<div class="p-3 bg-gray-50 dark:bg-slate-900/50 rounded-md border border-gray-200 dark:border-slate-700">
								<div class="text-xs text-gray-500 dark:text-gray-400">Fields</div>
								<div class="text-sm font-semibold text-gray-900 dark:text-white mt-1">
									{fieldCount(result.extractedSample)}
								</div>
							</div>
							<div class="p-3 rounded-md border {result.detectedAntiBot || result.cloudflareDetected ? 'bg-amber-500/10 border-amber-500/30' : 'bg-gray-50 dark:bg-slate-900/50 border-gray-200 dark:border-slate-700'}">
								<div class="flex items-center gap-1.5 text-xs {result.detectedAntiBot || result.cloudflareDetected ? 'text-amber-700 dark:text-amber-400' : 'text-gray-500 dark:text-gray-400'}">
									<Shield class="w-3.5 h-3.5" /> Anti-Bot
								</div>
								<div class="text-sm font-semibold mt-1 {result.detectedAntiBot || result.cloudflareDetected ? 'text-amber-700 dark:text-amber-400' : 'text-gray-900 dark:text-white'}">
									{#if result.cloudflareDetected}
										Cloudflare
									{:else if result.detectedAntiBot}
										Detected
									{:else}
										Clear
									{/if}
								</div>
							</div>
						</div>

						{#if result.warnings && result.warnings.length > 0}
							<div class="p-3 bg-amber-500/10 border border-amber-500/30 rounded-md">
								<div class="text-xs font-medium text-amber-700 dark:text-amber-400 mb-1">Warnings</div>
								<ul class="text-sm text-amber-700 dark:text-amber-300 list-disc list-inside space-y-0.5">
									{#each result.warnings as w}
										<li>{w}</li>
									{/each}
								</ul>
							</div>
						{/if}

						{#if result.extractedSample && Object.keys(result.extractedSample).length > 0}
							<div>
								<div class="text-xs font-medium text-gray-700 dark:text-gray-300 mb-1.5">Extracted fields</div>
								<pre class="text-xs bg-gray-900 text-gray-100 p-3 rounded-md overflow-auto max-h-64 font-mono">{JSON.stringify(result.extractedSample, null, 2)}</pre>
							</div>
						{/if}

						{#if result.error}
							<div class="p-3 bg-red-500/10 border border-red-500/30 rounded-md text-sm text-red-700 dark:text-red-300">
								{result.error}
							</div>
						{/if}
					</div>
				{/if}
			</div>

			<!-- Footer -->
			<div class="flex items-center justify-end gap-2 px-6 py-4 bg-gray-50 dark:bg-slate-900/50 border-t border-gray-200 dark:border-slate-700">
				<button
					type="button"
					onclick={onClose}
					disabled={testing}
					class="px-4 py-2 text-sm rounded-md text-gray-700 dark:text-gray-300 hover:bg-gray-200 dark:hover:bg-slate-700 disabled:opacity-50"
				>
					Close
				</button>
				<button
					type="button"
					onclick={runTest}
					disabled={testing || !url.trim()}
					class="flex items-center gap-2 px-4 py-2 text-sm rounded-md bg-blue-600 hover:bg-blue-700 text-white disabled:opacity-50 disabled:cursor-not-allowed"
					data-testid="test-url-submit"
				>
					{#if testing}
						<Loader2 class="w-4 h-4 animate-spin" />
						Testing...
					{:else}
						<Play class="w-4 h-4" />
						Run Test
					{/if}
				</button>
			</div>
		</div>
	</div>
{/if}
