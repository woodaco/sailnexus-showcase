<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import ModelTypeRoutingPanel from './ModelTypeRoutingPanel.svelte';
	import LlmOperationTimeoutsSection from './llm-settings/LlmOperationTimeoutsSection.svelte';
	import LlmUrlRankingSection from './llm-settings/LlmUrlRankingSection.svelte';
	import LlmExtractionSection from './llm-settings/LlmExtractionSection.svelte';
	import LlmFeaturesSection from './llm-settings/LlmFeaturesSection.svelte';
	import LlmModelParamsSection from './llm-settings/LlmModelParamsSection.svelte';
	import { Button } from '$lib/components/ui/button';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import type { LlmConfiguration } from '$lib/types/llmConfiguration';

	const log = logger.scoped('LlmSettingsTab');
	import type { LlmServer, LlmServerHealthStatus } from '$lib/types/llmServer';
	import type { ModelTypeRouteDto } from '$lib/types/modelTypeRoute';
	import {
		Server,
		CheckCircle,
		XCircle,
		AlertTriangle,
		Activity,
		Wrench,
		RotateCcw,
		Save,
		ArrowRight
	} from '@lucide/svelte';

	// LLM Configuration state — all values populated from backend API on mount
	let llmConfig = $state<LlmConfiguration>({
		id: 0,
		modelName: '',
		visionModelName: '',
		visionEnabled: true,
		embeddingModelName: '',
		embeddingEnabled: true,
		embeddingDimension: 0,
		embeddingTimeoutSeconds: 0,
		maxTokens: 0,
		temperature: 0.0,
		contextWindowSize: 0,
		numPredict: 0,
		// Nullable override — null means "Python derives the value from context - output - overhead - margin".
		maxContentTokens: null,
		timeoutSeconds: 0,
		conditionAnalysisTimeoutSeconds: 0,
		marketPredictionTimeoutSeconds: 0,
		negotiationStrategyTimeoutSeconds: 0,
		authenticityCheckTimeoutSeconds: 0,
		naturalLanguageSearchTimeoutSeconds: 0,
		dataExtractionTimeoutSeconds: 0,
		sailboatDataExtractionTimeoutSeconds: 0,
		enrichmentTotalTimeoutSeconds: 0,
		boatResearchTimeoutSeconds: 0,
		textGenerationTimeoutSeconds: 0,
		semanticRecommendationsTimeoutSeconds: 0,
		semanticSearchTimeoutSeconds: 0,
		semanticInvestmentAnalysisTimeoutSeconds: 0,
		semanticTrackingTimeoutSeconds: 0,
		topK: 0,
		topP: 0,
		isEnabled: true,
		autoDownloadModels: true,
		defaultProviderId: null,
		enableCloudFallback: false,
		enableCostTracking: true,
		serverSelectionStrategy: '',
		enableLlmUrlRanking: true,
		maxLlmUrlRankingCallsPerRun: 0,
		maxLlmUrlRankingCallsPerDomain: 0,
		llmUrlRankingBatchSize: 0,
		urlPatternCacheMinConfidence: 0.8,
		urlPatternCacheMinSupport: 5,
		urlPatternStalenessDays: 30,
		enableUrlEmbeddingFastPath: false,
		extractionMaxRetries: 0,
		extractionRetryDelaySeconds: 0,
		extractionCircuitBreakerFailureThreshold: 0,
		extractionCircuitBreakerRecoverySeconds: 0,
		extractionCircuitBreakerSuccessThreshold: 0,
		extractionPatternCacheTtlSeconds: 0,
		extractionPatternCacheMaxEntries: 0,
		extractionPatternMinSimilarity: 0,
		extractionBaseConfidence: 0,
		sailboatDataQualityThreshold: 0
	});

	// LLM Servers state
	let llmServers = $state<LlmServer[]>([]);
	// Model-type routes — fetched so the Token Budget panel can show ONLY
	// the (server, model) pairs that actually receive traffic, not every
	// row that exists in modelConfigs.
	let modelTypeRoutes = $state<ModelTypeRouteDto[]>([]);
	let loadingServers = $state(false);
	let refreshingServers = $state(false);
	let testingServerId = $state<number | null>(null);
	let togglingServerId = $state<number | null>(null);

	let savingLlm = $state(false);

	// Effective context window for the "Conservative default" budget and the
	// Context Window Size info banner. Derived from tokenBudgetActiveModels
	// (defined below) so the banner, the per-model breakdown, and the
	// conservative-default math all agree on the same set of (server, model)
	// pairs — i.e. only enabled text-generation routes, with Ollama mapped to
	// the global config and per-model overrides honored. Embedding and vision
	// servers (often launched at 8192 ctx) MUST NOT contaminate this value;
	// the previous naive Math.min across every healthy server collapsed the
	// effective ctx to 8192 the moment a small embedding server flipped
	// Healthy, producing a negative content budget.

	// Per-model chain view for the Token Budget panel. Only shows models
	// that ACTUALLY serve traffic:
	//
	//   - Models pinned by enabled LocalServer routes (modelId → modelName)
	//   - Plus the "first enabled text-gen" fallback for servers that are
	//     enabled + healthy but have no pinned route (the resolver picks
	//     that row when no route directs traffic to a specific model).
	//
	// Each row carries its own resolved context (per-model override →
	// server's detected window → null). Sorted ascending so the smallest
	// row (the conservative default) renders first.
	let tokenBudgetActiveModels = $derived.by(() => {
		const rows: {
			serverId: number;
			serverName: string;
			modelName: string;
			contextWindow: number | null;
			isOverride: boolean;
			source: 'override' | 'launch' | 'global';
		}[] = [];

		// Build lookup of pinned (serverId, modelName) pairs from enabled
		// LocalServer routes. Both sides lowercased because model naming
		// drifts between backends (Ollama "qwen3.5:9b" vs llama-server
		// "Qwen3.5-9B-Q4_K_M").
		const pinned = new Set<string>();
		const serversWithPinnedRoutes = new Set<number>();
		for (const r of modelTypeRoutes) {
			if (!r.isEnabled) continue;
			if (r.targetType !== 'LocalServer') continue;
			if (r.serverId == null || !r.modelId) continue;
			pinned.add(`${r.serverId}:${r.modelId.toLowerCase()}`);
			serversWithPinnedRoutes.add(r.serverId);
		}

		const pushRow = (s: LlmServer, modelName: string, overrideCtx: number | null) => {
			// Resolve effective context the SAME way the Python resolver does:
			//   1. per-model override (highest precedence)
			//   2. Ollama: skip detection (meaningless — it's training cap
			//      or a stale runtime value), go to global config since
			//      Ollama reloads to whatever num_ctx we send
			//   3. fixed-context (llama-server/vLLM/LM Studio): trust
			//      the server's detected launch size
			//   4. global fallback
			let ctx: number | null;
			let source: 'override' | 'launch' | 'global';
			if (overrideCtx != null) {
				ctx = overrideCtx;
				source = 'override';
			} else if (s.serverType === 'Ollama') {
				ctx = llmConfig.contextWindowSize || null;
				source = 'global';
			} else if (s.detectedContextWindow && s.detectedContextWindow > 0) {
				ctx = s.detectedContextWindow;
				source = 'launch';
			} else {
				ctx = llmConfig.contextWindowSize || null;
				source = 'global';
			}
			rows.push({
				serverId: s.id,
				serverName: s.name,
				modelName,
				contextWindow: ctx,
				isOverride: overrideCtx != null,
				source,
			});
		};

		for (const s of llmServers) {
			if (!s.isEnabled) continue;
			if (s.healthStatus !== 'Healthy' && s.healthStatus !== 'Degraded') continue;
			const mcs = (s.modelConfigs ?? []).filter(
				m => m.isEnabled && (m.modelType ?? '').includes('TextGeneration')
			);
			if (mcs.length === 0) continue;

			if (serversWithPinnedRoutes.has(s.id)) {
				// Only include the exact model rows pinned by routes.
				for (const m of mcs) {
					if (pinned.has(`${s.id}:${m.modelName.toLowerCase()}`)) {
						pushRow(s, m.modelName, m.contextWindowOverride ?? null);
					}
				}
			} else {
				// No pinned route → the resolver picks the first-enabled
				// text-gen model sorted by priority. Match that behavior.
				const first = [...mcs].sort((a, b) => (a.priority ?? 10) - (b.priority ?? 10))[0];
				if (first) {
					pushRow(s, first.modelName, first.contextWindowOverride ?? null);
				}
			}
		}

		rows.sort((a, b) =>
			(a.contextWindow ?? Number.MAX_SAFE_INTEGER) -
			(b.contextWindow ?? Number.MAX_SAFE_INTEGER)
		);
		return rows;
	});

	let serverDetectedContextWindow = $derived.by<number | null>(() => {
		const vals = tokenBudgetActiveModels
			.map(m => m.contextWindow)
			.filter((v): v is number => v != null && v > 0);
		return vals.length > 0 ? Math.min(...vals) : null;
	});

	// Per-field override counts for the System Defaults labels. Tuning
	// overrides live on each server's model-config rows now (not on the
	// server itself), so we flatten across every server × modelConfig pair
	// and count models whose override is set. Timeout is still server-scoped.
	let overrideCounts = $derived.by(() => {
		const allModels = llmServers.flatMap(s => s.modelConfigs ?? []);
		return {
			maxTokens: allModels.filter(m => m.maxTokensOverride != null).length,
			numPredict: allModels.filter(m => m.numPredictOverride != null).length,
			temperature: allModels.filter(m => m.temperatureOverride != null).length,
			topK: allModels.filter(m => m.topKOverride != null).length,
			topP: allModels.filter(m => m.topPOverride != null).length,
			contextWindow: allModels.filter(m => m.contextWindowOverride != null).length,
			timeout: llmServers.filter(s => s.timeoutSecondsOverride != null).length,
		};
	});

	// Derived server stats
	let serverStats = $derived.by(() => {
		const total = llmServers.length;
		const healthy = llmServers.filter(s => s.healthStatus === 'Healthy').length;
		const degraded = llmServers.filter(s => s.healthStatus === 'Degraded').length;
		const unhealthy = llmServers.filter(s => s.healthStatus === 'Unhealthy' || s.healthStatus === 'Offline').length;
		const maintenance = llmServers.filter(s => s.healthStatus === 'Maintenance').length;
		const enabled = llmServers.filter(s => s.isEnabled).length;
		const totalRequests = llmServers.reduce((sum, s) => sum + s.totalRequestsProcessed, 0);
		const avgResponseTime = llmServers.length > 0
			? Math.round(llmServers.reduce((sum, s) => sum + (s.averageResponseTimeMs || 0), 0) / llmServers.length)
			: 0;
		return { total, healthy, degraded, unhealthy, maintenance, enabled, totalRequests, avgResponseTime };
	});

	// SignalR event handlers for real-time server health updates
	let refreshInterval: ReturnType<typeof setInterval> | null = null;

	function handleMetricsUpdate(event: CustomEvent) {
		const data = event.detail;
		if (data?.serverId && data?.metrics) {
			queueMicrotask(() => {
				const index = llmServers.findIndex(s => s.id === data.serverId);
				if (index !== -1) {
					llmServers = llmServers.map((s, i) =>
						i === index ? { ...s, ...data.metrics } : s
					);
				}
			});
		}
	}

	function handleConfigChanged(event: CustomEvent) {
		const data = event.detail;
		queueMicrotask(() => {
			if (data?.servers) {
				llmServers = data.servers;
			} else {
				softRefreshServers();
			}
		});
	}

	async function softRefreshServers() {
		try {
			const response = await apiService.get<LlmServer[]>('/api/llmserver');
			if (response.success && response.data) {
				llmServers = Array.isArray(response.data) ? response.data : [];
			}
		} catch (err) {
			log.warn('Soft server refresh failed', { error: String(err) });
		}
	}

	onMount(async () => {
		await Promise.all([
			loadLlmConfiguration(),
			loadLlmServers(),
			loadModelTypeRoutes()
		]);

		if (typeof window !== 'undefined') {
			window.addEventListener('llmServerMetricsUpdate', handleMetricsUpdate as EventListener);
			window.addEventListener('llmServersConfigChanged', handleConfigChanged as EventListener);
		}

		// Auto-refresh server status every 30 seconds
		refreshInterval = setInterval(() => softRefreshServers(), 30000);
	});

	onDestroy(() => {
		if (refreshInterval) clearInterval(refreshInterval);
		if (typeof window !== 'undefined') {
			window.removeEventListener('llmServerMetricsUpdate', handleMetricsUpdate as EventListener);
			window.removeEventListener('llmServersConfigChanged', handleConfigChanged as EventListener);
		}
	});

	async function loadLlmConfiguration() {
		try {
			const response = await apiService.getLlmConfiguration();
			if (response.success && response.data) {
				llmConfig = { ...llmConfig, ...response.data };
			}
		} catch (error) {
			notifications.add({ title: 'Error', message: 'Error loading LLM configuration', type: 'error' });
		}
	}

	async function saveLlmConfiguration() {
		try {
			savingLlm = true;
			const response = await apiService.updateLlmConfiguration({
				visionEnabled: llmConfig.visionEnabled,
				embeddingEnabled: llmConfig.embeddingEnabled,
				embeddingDimension: Number(llmConfig.embeddingDimension),
				embeddingTimeoutSeconds: Number(llmConfig.embeddingTimeoutSeconds),
				maxTokens: Number(llmConfig.maxTokens),
				temperature: Number(llmConfig.temperature),
				contextWindowSize: Number(llmConfig.contextWindowSize),
				numPredict: Number(llmConfig.numPredict),
				// Preserve null (derived); otherwise send the override as a number.
				maxContentTokens:
					llmConfig.maxContentTokens == null ? null : Number(llmConfig.maxContentTokens),
				timeoutSeconds: Number(llmConfig.timeoutSeconds),
				conditionAnalysisTimeoutSeconds: Number(llmConfig.conditionAnalysisTimeoutSeconds),
				marketPredictionTimeoutSeconds: Number(llmConfig.marketPredictionTimeoutSeconds),
				negotiationStrategyTimeoutSeconds: Number(llmConfig.negotiationStrategyTimeoutSeconds),
				authenticityCheckTimeoutSeconds: Number(llmConfig.authenticityCheckTimeoutSeconds),
				naturalLanguageSearchTimeoutSeconds: Number(llmConfig.naturalLanguageSearchTimeoutSeconds),
				dataExtractionTimeoutSeconds: Number(llmConfig.dataExtractionTimeoutSeconds),
				sailboatDataExtractionTimeoutSeconds: Number(llmConfig.sailboatDataExtractionTimeoutSeconds),
				enrichmentTotalTimeoutSeconds: Number(llmConfig.enrichmentTotalTimeoutSeconds),
				boatResearchTimeoutSeconds: Number(llmConfig.boatResearchTimeoutSeconds),
				textGenerationTimeoutSeconds: Number(llmConfig.textGenerationTimeoutSeconds),
				semanticRecommendationsTimeoutSeconds: Number(llmConfig.semanticRecommendationsTimeoutSeconds),
				semanticSearchTimeoutSeconds: Number(llmConfig.semanticSearchTimeoutSeconds),
				semanticInvestmentAnalysisTimeoutSeconds: Number(llmConfig.semanticInvestmentAnalysisTimeoutSeconds),
				semanticTrackingTimeoutSeconds: Number(llmConfig.semanticTrackingTimeoutSeconds),
				topK: Number(llmConfig.topK),
				topP: Number(llmConfig.topP),
				isEnabled: llmConfig.isEnabled,
				autoDownloadModels: llmConfig.autoDownloadModels,
				enableCloudFallback: llmConfig.enableCloudFallback,
				enableCostTracking: llmConfig.enableCostTracking,
				serverSelectionStrategy: llmConfig.serverSelectionStrategy,
				enableLlmUrlRanking: llmConfig.enableLlmUrlRanking,
				maxLlmUrlRankingCallsPerRun: Number(llmConfig.maxLlmUrlRankingCallsPerRun),
				maxLlmUrlRankingCallsPerDomain: Number(llmConfig.maxLlmUrlRankingCallsPerDomain),
				llmUrlRankingBatchSize: Number(llmConfig.llmUrlRankingBatchSize),
				urlPatternCacheMinConfidence: Number(llmConfig.urlPatternCacheMinConfidence),
				urlPatternCacheMinSupport: Number(llmConfig.urlPatternCacheMinSupport),
				urlPatternStalenessDays: Number(llmConfig.urlPatternStalenessDays),
				enableUrlEmbeddingFastPath: llmConfig.enableUrlEmbeddingFastPath,
				extractionMaxRetries: Number(llmConfig.extractionMaxRetries),
				extractionRetryDelaySeconds: Number(llmConfig.extractionRetryDelaySeconds),
				extractionCircuitBreakerFailureThreshold: Number(llmConfig.extractionCircuitBreakerFailureThreshold),
				extractionCircuitBreakerRecoverySeconds: Number(llmConfig.extractionCircuitBreakerRecoverySeconds),
				extractionCircuitBreakerSuccessThreshold: Number(llmConfig.extractionCircuitBreakerSuccessThreshold),
				extractionPatternCacheTtlSeconds: Number(llmConfig.extractionPatternCacheTtlSeconds),
				extractionPatternCacheMaxEntries: Number(llmConfig.extractionPatternCacheMaxEntries),
				extractionPatternMinSimilarity: Number(llmConfig.extractionPatternMinSimilarity),
				extractionBaseConfidence: Number(llmConfig.extractionBaseConfidence),
				sailboatDataQualityThreshold: Number(llmConfig.sailboatDataQualityThreshold)
			});

			if (response.success && response.data) {
				llmConfig = { ...llmConfig, ...response.data };
				notifications.add({ title: 'Success', message: 'LLM configuration saved successfully', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to save LLM configuration', type: 'error' });
			}
		} catch (error) {
			notifications.add({ title: 'Error', message: 'Error saving LLM configuration', type: 'error' });
		} finally {
			savingLlm = false;
		}
	}

	async function resetLlmToDefaults() {
		try {
			savingLlm = true;
			const response = await apiService.resetLlmConfiguration();
			if (response.success && response.data) {
				llmConfig = response.data;
				notifications.add({ title: 'Success', message: 'LLM configuration reset to defaults', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to reset LLM configuration', type: 'error' });
			}
		} catch (error) {
			notifications.add({ title: 'Error', message: 'Error resetting LLM configuration', type: 'error' });
		} finally {
			savingLlm = false;
		}
	}

	async function loadModelTypeRoutes() {
		try {
			const response = await apiService.get<ModelTypeRouteDto[]>('/api/modeltyperoute');
			if (response.success && response.data) {
				modelTypeRoutes = Array.isArray(response.data) ? response.data : [];
			}
		} catch (err) {
			log.warn('Model type route load failed (non-fatal)', { error: String(err) });
			modelTypeRoutes = [];
		}
	}

	async function loadLlmServers() {
		try {
			loadingServers = true;
			// Use refresh-health on initial load to get real-time server status
			// instead of potentially stale stored data
			const response = await apiService.post<LlmServer[]>('/api/llmserver/refresh-health');
			if (response.success && response.data) {
				llmServers = response.data;
			} else {
				// Fall back to stored data if refresh fails
				const fallback = await apiService.get<LlmServer[]>('/api/llmserver');
				if (fallback.success && fallback.data) {
					llmServers = fallback.data;
				}
			}
		} catch (error) {
			// Fall back to stored data on error
			try {
				const fallback = await apiService.get<LlmServer[]>('/api/llmserver');
				if (fallback.success && fallback.data) {
					llmServers = fallback.data;
				}
			} catch (err) {
				log.error('Failed to load LLM servers (fallback path)', err);
				notifications.add({ title: 'Error', message: 'Failed to load LLM servers', type: 'error' });
			}
		} finally {
			loadingServers = false;
		}
	}

	async function refreshLlmServers() {
		try {
			refreshingServers = true;
			// Actually test all server connections, not just re-fetch stored state
			const response = await apiService.post<LlmServer[]>('/api/llmserver/refresh-health');
			if (response.success && response.data) {
				llmServers = response.data;
			} else {
				// Fall back to plain fetch if refresh-health fails
				const fallback = await apiService.get<LlmServer[]>('/api/llmserver');
				if (fallback.success && fallback.data) {
					llmServers = fallback.data;
				}
			}
		} finally {
			refreshingServers = false;
		}
	}

	async function testServerConnection(server: LlmServer) {
		try {
			testingServerId = server.id;
			const response = await apiService.post<{ isHealthy: boolean; responseTimeMs: number; errorMessage?: string }>(
				`/api/llmserver/${server.id}/test`
			);
			if (response.success && response.data) {
				if (response.data.isHealthy) {
					notifications.add({
						title: 'Connection Successful',
						message: `${server.name} responded in ${response.data.responseTimeMs}ms`,
						type: 'success'
					});
				} else {
					notifications.add({
						title: 'Connection Failed',
						message: response.data.errorMessage || 'Server is not responding',
						type: 'error'
					});
				}
				await refreshLlmServers();
			}
		} catch (error) {
			notifications.add({ title: 'Error', message: 'Failed to test server connection', type: 'error' });
		} finally {
			testingServerId = null;
		}
	}

	async function toggleServerEnabled(server: LlmServer) {
		try {
			togglingServerId = server.id;
			const response = await apiService.put<LlmServer>(`/api/llmserver/${server.id}`, {
				isEnabled: !server.isEnabled
			});
			if (response.success && response.data) {
				const index = llmServers.findIndex(s => s.id === server.id);
				if (index !== -1) {
					llmServers[index] = response.data;
					llmServers = [...llmServers];
				}
				notifications.add({
					title: 'Success',
					message: `${server.name} ${response.data.isEnabled ? 'enabled' : 'disabled'}`,
					type: 'success'
				});
			}
		} catch (error) {
			notifications.add({ title: 'Error', message: 'Failed to toggle server', type: 'error' });
		} finally {
			togglingServerId = null;
		}
	}

	function getHealthStatusColor(status: LlmServerHealthStatus): 'default' | 'secondary' | 'destructive' | 'outline' {
		switch (status) {
			case 'Healthy': return 'default';
			case 'Degraded': return 'secondary';
			case 'Unhealthy':
			case 'Offline': return 'destructive';
			case 'Maintenance': return 'outline';
			default: return 'secondary';
		}
	}

	function getHealthStatusIcon(status: LlmServerHealthStatus) {
		switch (status) {
			case 'Healthy': return CheckCircle;
			case 'Degraded': return AlertTriangle;
			case 'Unhealthy':
			case 'Offline': return XCircle;
			case 'Maintenance': return Wrench;
			default: return Activity;
		}
	}
</script>

<div class="space-y-6">
	<!-- Top Save/Reset toolbar -->
	<div class="flex items-center justify-between">
		<div>
			<h2 class="text-lg font-semibold">LLM Settings</h2>
			<p class="text-sm text-muted-foreground">Model routing, parameters, timeouts, and behavior configuration</p>
		</div>
		<div class="flex items-center gap-2">
			<Button variant="outline" onclick={resetLlmToDefaults} disabled={savingLlm} size="sm" class="gap-2">
				<RotateCcw class="h-4 w-4" />
				Reset to Defaults
			</Button>
			<Button onclick={saveLlmConfiguration} disabled={savingLlm} size="sm" class="gap-2">
				<Save class="h-4 w-4" />
				{savingLlm ? 'Saving...' : 'Save Settings'}
			</Button>
		</div>
	</div>

	<LlmFeaturesSection bind:llmConfig />

	<!-- Section 2: Model Routing -->
	<ConfigSection
		id="llm-model-routing"
		title="Model Routing"
		description="Configure which servers and providers handle each model type"
		number={2}
		color="aqua"
		icon={ArrowRight}
	>
		<ModelTypeRoutingPanel
			servers={llmServers}
			embeddingEnabled={llmConfig.embeddingEnabled}
			embeddingDimension={llmConfig.embeddingDimension}
			embeddingTimeoutSeconds={llmConfig.embeddingTimeoutSeconds}
			visionEnabled={llmConfig.visionEnabled}
			onTypeSettingsChange={(field, value) => {
				(llmConfig as unknown as Record<string, boolean | number>)[field] = value;
			}}
		/>
	</ConfigSection>

	<LlmModelParamsSection
		bind:llmConfig
		serverCount={llmServers.length}
		{overrideCounts}
		{serverDetectedContextWindow}
		{tokenBudgetActiveModels}
	/>

	<LlmOperationTimeoutsSection bind:llmConfig />
	<LlmUrlRankingSection bind:llmConfig />
	<LlmExtractionSection bind:llmConfig />

	<!-- Last updated timestamp -->
	{#if llmConfig.updatedAt}
		<div class="text-xs text-muted-foreground text-right">
			Last updated: {new Date(llmConfig.updatedAt).toLocaleString()}
		</div>
	{/if}
</div>
