<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { apiService, extractResponseData } from '$lib/services/apiService';
	import { focusTrap } from '$lib/actions/focusTrap';

	interface Props {
		isOpen: boolean;
		isHealthy: boolean;
		modelName?: string;
		onClose: () => void;
	}

	interface AIAssistantResponse {
		success: boolean;
		response: string;
		message?: string;
		inferenceTimeMs?: number | null;
		queueDepth?: number | null;
		successRate?: number | null;
		memoryPercent?: number | null;
		activeWorkers?: number | null;
		totalWorkers?: number | null;
		asOfUtc?: string | null;
	}

	interface DiagnosticSystem {
		state: string;
		vitality: string;
		message: string;
	}

	interface DiagnosticStatus {
		state?: string;
		healthPercentage?: number;
		message?: string;
	}

	interface DiagnosticData {
		success: boolean;
		diagnostic: {
			system?: DiagnosticSystem;
			status?: DiagnosticStatus;
			overallHealth?: string;
			health?: string;
			responseTime: number;
			message?: string;
		};
	}

	interface LiveMetrics {
		inferenceTimeMs?: number | null;
		queueDepth?: number | null;
		successRate?: number | null;
		memoryPercent?: number | null;
		activeWorkers?: number | null;
		totalWorkers?: number | null;
		asOfUtc?: string | null;
	}

	let { isOpen = $bindable(), isHealthy, modelName = 'Not configured', onClose }: Props = $props();

	let query = $state('');
	let response = $state('');
	let processing = $state(false);
	let diagnosticRunning = $state(false);
	let lastDiagnostic = $state<DiagnosticData['diagnostic'] | null>(null);
	let lastMetrics = $state<LiveMetrics | null>(null);

	const fmt = (v: number | null | undefined, suffix = '') =>
		v === null || v === undefined ? '—' : `${v}${suffix}`;
	const fmtPct = (v: number | null | undefined) =>
		v === null || v === undefined ? '—' : `${Math.round(v)}%`;
	const fmtRate = (v: number | null | undefined) =>
		v === null || v === undefined ? '—' : `${Math.round(v * 100)}%`;
	const queueColor = (q: number | null | undefined) => {
		if (q === null || q === undefined) return 'text-slate-400';
		if (q < 5) return 'text-emerald-400';
		if (q <= 20) return 'text-amber-400';
		return 'text-red-400';
	};

	async function sendQuery() {
		if (!query.trim()) return;

		processing = true;

		try {
			const apiResponse = await apiService.post('/api/health/llm/test', {
				query: query,
				temperature: 0.7
			});

			const data = extractResponseData<AIAssistantResponse & { error?: string; status?: { state?: string; message?: string } }>(apiResponse);

			if (data) {
				lastMetrics = {
					inferenceTimeMs: data.inferenceTimeMs ?? null,
					queueDepth: data.queueDepth ?? null,
					successRate: data.successRate ?? null,
					memoryPercent: data.memoryPercent ?? null,
					activeWorkers: data.activeWorkers ?? null,
					totalWorkers: data.totalWorkers ?? null,
					asOfUtc: data.asOfUtc ?? null,
				};
			}

			if (data?.success && data?.response) {
				response = data.response;
			} else {
				// Use the actual backend message when present. Otherwise surface a
				// deterministic message — never invent a "maybe the model is
				// loading" plausible-sounding fallback, which misleads operators
				// into thinking the system is in a recoverable state when it's
				// actually unresponsive.
				const errorMessage = data?.error || data?.response || data?.status?.message;
				response = errorMessage
					? `⚠️ ${errorMessage}`
					: '⚠️ No response from the LLM service. Run a diagnostic to inspect connectivity.';
			}
		} catch (error) {
			logger.error('AI query failed:', error);
			const errorMsg = error instanceof Error ? error.message : String(error);
			response = `⚠️ Could not reach the LLM service: ${errorMsg}`;
		} finally {
			processing = false;
		}
	}

	async function runDiagnostic() {
		diagnosticRunning = true;

		try {
			const apiResponse = await apiService.post('/api/health/llm/diagnostic');
			const diagnosticData = extractResponseData<DiagnosticData>(apiResponse);

			if (diagnosticData?.success) {
				lastDiagnostic = diagnosticData.diagnostic;
			}
		} catch (error) {
			logger.error('Diagnostic failed:', error);
			lastDiagnostic = {
				status: { state: 'Error', message: 'Diagnostic failed - unable to connect to AI service' },
				overallHealth: 'Unknown',
				responseTime: 0,
				message: 'Diagnostic failed - unable to connect to AI service'
			};
		} finally {
			diagnosticRunning = false;
		}
	}

	function handleKeypress(event: KeyboardEvent) {
		if (event.key === 'Enter' && !event.shiftKey) {
			event.preventDefault();
			sendQuery();
		}
	}

	function closeModal() {
		query = '';
		response = '';
		lastDiagnostic = null;
		lastMetrics = null;
		onClose();
	}

	$effect(() => {
		if (!isOpen) return;
		const handleWindowKey = (e: KeyboardEvent) => {
			if (e.key === 'Escape') closeModal();
		};
		window.addEventListener('keydown', handleWindowKey);
		return () => window.removeEventListener('keydown', handleWindowKey);
	});
</script>

<style>
	.terminal-input {
		font-family: 'JetBrains Mono', 'Fira Code', 'Consolas', monospace;
	}

	.terminal-output {
		font-family: 'JetBrains Mono', 'Fira Code', 'Consolas', monospace;
		line-height: 1.6;
	}
</style>

{#if isOpen}
	<div class="fixed inset-0 z-50 flex items-center justify-center bg-black/60 backdrop-blur-sm" role="dialog" tabindex="-1" onclick={closeModal} onkeydown={(e) => e.key === 'Escape' && closeModal()}>
		<div role="button" tabindex="0" class="relative max-w-4xl w-full mx-4 max-h-[90vh] overflow-hidden" onclick={(e) => e.stopPropagation()} onkeydown={(e) => e.stopPropagation()} use:focusTrap={isOpen}>

			<!-- Modal Container -->
			<div class="bg-slate-800 rounded-xl border border-slate-600 shadow-2xl relative overflow-hidden">

				<!-- Header -->
				<div class="relative p-6 border-b border-slate-600 bg-slate-700/50">
					<div class="flex items-center justify-between">
						<div class="flex items-center gap-4">
							<!-- Status Indicator -->
							<div class="w-12 h-12 rounded-full border-2 {isHealthy ? 'border-emerald-500 bg-emerald-500/20' : 'border-red-500 bg-red-500/20'} flex items-center justify-center">
								<svg class="w-6 h-6 {isHealthy ? 'text-emerald-400' : 'text-red-400'}" fill="none" stroke="currentColor" viewBox="0 0 24 24">
									{#if isHealthy}
										<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12l2 2 4-4m6 2a9 9 0 11-18 0 9 9 0 0118 0z" />
									{:else}
										<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-2.5L13.732 4c-.77-.833-1.732-.833-2.464 0L4.35 16.5c-.77.833.192 2.5 1.732 2.5z" />
									{/if}
								</svg>
							</div>

							<div>
								<h2 class="text-2xl font-bold text-white">AI System Diagnostics</h2>
								<p class="text-sm text-slate-400">
									Status: <span class="{isHealthy ? 'text-emerald-400' : 'text-red-400'} font-medium">{isHealthy ? 'Online' : 'Offline'}</span>
									<span class="text-slate-500 mx-2">|</span>
									Model: <span class="text-blue-400">{modelName}</span>
								</p>
							</div>
						</div>

						<!-- Close Button -->
						<button type="button"
							onclick={closeModal}
							aria-label="Close Diagnostic Panel"
							class="w-10 h-10 rounded-lg bg-slate-700/50 border border-slate-600/50 text-slate-300 hover:bg-red-500/20 hover:border-red-400/50 hover:text-red-300 transition-all duration-200 flex items-center justify-center"
						>
							<svg class="w-5 h-5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
								<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M6 18L18 6M6 6l12 12" />
							</svg>
						</button>
					</div>
				</div>

				<!-- Content -->
				<div class="p-6 space-y-6 max-h-[60vh] overflow-y-auto bg-slate-800">

					<!-- Query Input -->
					<div>
						<label for="ai-query" class="block text-sm font-medium text-slate-300 mb-2 flex items-center gap-2">
							<svg class="w-4 h-4 text-blue-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
								<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M8 12h.01M12 12h.01M16 12h.01M21 12c0 4.418-4.03 8-9 8a9.863 9.863 0 01-4.255-.949L3 20l1.395-3.72C3.512 15.042 3 13.574 3 12c0-4.418 4.03-8 9-8s9 3.582 9 8z" />
							</svg>
							Query AI Assistant
						</label>
						<div class="relative">
							<textarea
								id="ai-query"
								bind:value={query}
								onkeydown={handleKeypress}
								placeholder="Ask about system status, run diagnostics, or test the AI connection..."
								class="w-full h-28 bg-slate-900 border border-slate-600 rounded-lg p-4 text-slate-100 text-sm placeholder-slate-500 focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 focus:outline-none resize-none terminal-input transition-all duration-200"
								disabled={processing}
							></textarea>
						</div>
					</div>

					<!-- Action Buttons -->
					<div class="flex flex-wrap gap-3">
						<button type="button"
							onclick={sendQuery}
							disabled={processing || !query.trim()}
							class="px-6 py-3 bg-blue-600 hover:bg-blue-500 disabled:bg-slate-600 disabled:cursor-not-allowed border border-blue-500 hover:border-blue-400 disabled:border-slate-500 rounded-lg text-white font-medium transition-all duration-200 flex items-center gap-2"
						>
							{#if processing}
								<div class="w-4 h-4 border-2 border-white/60 border-t-transparent rounded-full animate-spin"></div>
								<span>Processing...</span>
							{:else}
								<svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
									<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 19l9 2-9-18-9 18 9-2zm0 0v-8" />
								</svg>
								<span>Send Query</span>
							{/if}
						</button>

						<button type="button"
							onclick={runDiagnostic}
							disabled={diagnosticRunning}
							class="px-6 py-3 bg-purple-600 hover:bg-purple-500 disabled:bg-slate-600 disabled:cursor-not-allowed border border-purple-500 hover:border-purple-400 disabled:border-slate-500 rounded-lg text-white font-medium transition-all duration-200 flex items-center gap-2"
						>
							{#if diagnosticRunning}
								<div class="w-4 h-4 border-2 border-white/60 border-t-transparent rounded-full animate-spin"></div>
								<span>Running...</span>
							{:else}
								<svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
									<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12l2 2 4-4M7.835 4.697a3.42 3.42 0 001.946-.806 3.42 3.42 0 014.438 0 3.42 3.42 0 001.946.806 3.42 3.42 0 013.138 3.138 3.42 3.42 0 00.806 1.946 3.42 3.42 0 010 4.438 3.42 3.42 0 00-.806 1.946 3.42 3.42 0 01-3.138 3.138 3.42 3.42 0 00-1.946.806 3.42 3.42 0 01-4.438 0 3.42 3.42 0 00-1.946-.806 3.42 3.42 0 01-3.138-3.138 3.42 3.42 0 00-.806-1.946 3.42 3.42 0 010-4.438 3.42 3.42 0 00.806-1.946 3.42 3.42 0 013.138-3.138z" />
								</svg>
								<span>Run Diagnostic</span>
							{/if}
						</button>

						<div class="flex-1"></div>

						<div class="text-xs text-slate-400 self-center">
							<kbd class="bg-slate-700 px-2 py-1 rounded text-xs">Enter</kbd> to send
							<span class="mx-1">|</span>
							<kbd class="bg-slate-700 px-2 py-1 rounded text-xs">Shift+Enter</kbd> new line
						</div>
					</div>

					<!-- Live LLM Router Metrics (real data from /api/health/llm/test) -->
					{#if lastMetrics}
						<div>
							<h3 class="text-sm font-medium text-slate-300 mb-2 flex items-center gap-2">
								<svg class="w-4 h-4 text-blue-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
									<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M13 10V3L4 14h7v7l9-11h-7z" />
								</svg>
								Live Router Metrics
								{#if lastMetrics.asOfUtc}
									<span class="text-xs text-slate-500 ml-2">as of {new Date(lastMetrics.asOfUtc).toLocaleTimeString()}</span>
								{:else}
									<span class="text-xs text-amber-400 ml-2">metrics unavailable</span>
								{/if}
							</h3>
							<div class="bg-slate-900 border border-slate-600 rounded-lg p-4">
								<div class="grid grid-cols-2 md:grid-cols-3 gap-4 text-sm">
									<div class="bg-slate-800 rounded-lg p-3">
										<p class="text-slate-400 text-xs mb-1">Inference Time</p>
										<p class="text-blue-400 font-medium">{fmt(lastMetrics.inferenceTimeMs, ' ms')}</p>
									</div>
									<div class="bg-slate-800 rounded-lg p-3">
										<p class="text-slate-400 text-xs mb-1">Queue Depth</p>
										<p class="font-medium {queueColor(lastMetrics.queueDepth)}">{fmt(lastMetrics.queueDepth)}</p>
									</div>
									<div class="bg-slate-800 rounded-lg p-3">
										<p class="text-slate-400 text-xs mb-1">Success Rate</p>
										<p class="text-emerald-400 font-medium">{fmtRate(lastMetrics.successRate)}</p>
									</div>
									<div class="bg-slate-800 rounded-lg p-3">
										<p class="text-slate-400 text-xs mb-1">Workers</p>
										<p class="text-purple-400 font-medium">
											{fmt(lastMetrics.activeWorkers)} / {fmt(lastMetrics.totalWorkers)}
										</p>
									</div>
									<div class="bg-slate-800 rounded-lg p-3">
										<p class="text-slate-400 text-xs mb-1">Memory</p>
										<p class="text-teal-400 font-medium">{fmtPct(lastMetrics.memoryPercent)}</p>
									</div>
								</div>
							</div>
						</div>
					{/if}

					<!-- Response Output -->
					{#if response || lastDiagnostic}
						<div class="space-y-4">
							{#if response}
								<div>
									<h3 class="text-sm font-medium text-slate-300 mb-2 flex items-center gap-2">
										<svg class="w-4 h-4 text-emerald-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
											<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12h6m-6 4h6m2 5H7a2 2 0 01-2-2V5a2 2 0 012-2h5.586a1 1 0 01.707.293l5.414 5.414a1 1 0 01.293.707V19a2 2 0 01-2 2z" />
										</svg>
										AI Response
									</h3>
									<div class="bg-slate-900 border border-slate-600 rounded-lg p-4">
										<p class="text-slate-100 text-sm terminal-output whitespace-pre-wrap">{response}</p>
									</div>
								</div>
							{/if}

							{#if lastDiagnostic}
								<div>
									<h3 class="text-sm font-medium text-slate-300 mb-2 flex items-center gap-2">
										<svg class="w-4 h-4 text-purple-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
											<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 19v-6a2 2 0 00-2-2H5a2 2 0 00-2 2v6a2 2 0 002 2h2a2 2 0 002-2zm0 0V9a2 2 0 012-2h2a2 2 0 012 2v10m-6 0a2 2 0 002 2h2a2 2 0 002-2m0 0V5a2 2 0 012-2h2a2 2 0 012 2v14a2 2 0 01-2 2h-2a2 2 0 01-2-2z" />
										</svg>
										Diagnostic Results
									</h3>
									<div class="bg-slate-900 border border-slate-600 rounded-lg p-4">
										<div class="grid grid-cols-2 md:grid-cols-3 gap-4 text-sm">
											<div class="bg-slate-800 rounded-lg p-3">
												<p class="text-slate-400 text-xs mb-1">Status</p>
												<p class="{lastDiagnostic.system?.state === 'Online' || lastDiagnostic.status?.state === 'Online' ? 'text-emerald-400' : 'text-red-400'} font-medium">
													{lastDiagnostic.system?.state || lastDiagnostic.status?.state || 'Unknown'}
												</p>
											</div>
											<div class="bg-slate-800 rounded-lg p-3">
												<p class="text-slate-400 text-xs mb-1">Health</p>
												<p class="text-purple-400 font-medium">
													{lastDiagnostic.system?.vitality || lastDiagnostic.overallHealth || lastDiagnostic.health || 'Good'}
												</p>
											</div>
											<div class="bg-slate-800 rounded-lg p-3">
												<p class="text-slate-400 text-xs mb-1">Response Time</p>
												<p class="text-blue-400 font-medium">{lastDiagnostic.responseTime}ms</p>
											</div>
										</div>
										{#if lastDiagnostic.system?.message || lastDiagnostic.status?.message || lastDiagnostic.message}
											<div class="mt-3 p-3 bg-slate-800 rounded-lg">
												<p class="text-sm text-slate-300">
													{lastDiagnostic.system?.message || lastDiagnostic.status?.message || lastDiagnostic.message}
												</p>
											</div>
										{/if}
									</div>
								</div>
							{/if}
						</div>
					{/if}
				</div>

				<!-- Footer -->
				<div class="px-6 py-4 bg-slate-700/50 border-t border-slate-600">
					<div class="flex items-center justify-between text-xs text-slate-400">
						<span>AI Diagnostic Terminal v1.0</span>
						<span>Connected to LLM API</span>
					</div>
				</div>
			</div>
		</div>
	</div>
{/if}
