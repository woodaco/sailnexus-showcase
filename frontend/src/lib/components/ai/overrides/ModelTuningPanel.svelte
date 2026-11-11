<script lang="ts">
	/**
	 * Per-model tuning editor. Renders inline under a model row on
	 * LocalServersTab. Six override controls (context window, num_predict,
	 * max_tokens, temperature, top_k, top_p), each with a reset button
	 * to clear the override back to the global default.
	 *
	 * This panel is provider-aware: fields behave differently depending
	 * on the server type, and the panel warns (or blocks) when an override
	 * would not actually be applied — or worse, would cause runtime errors.
	 *
	 * Context window semantics:
	 *   - Ollama: accepts num_ctx per request and reloads the model to
	 *     match. Override is fully applied end-to-end.
	 *   - llama-server / vLLM / LM Studio / OpenAICompatible: context is
	 *     FIXED at launch (--ctx-size). The override only affects OUR
	 *     prompt-budget math on the client. Setting it higher than the
	 *     launch size will overflow the server and cause errors; setting
	 *     it lower wastes capacity. Both are flagged.
	 *
	 * Sampling (temperature, top_k, top_p) and output caps (num_predict,
	 * max_tokens) are supported per-request on every local server type
	 * we ship. They're always editable.
	 */
	import { Button } from '$lib/components/ui/button';
	import { Save, X, RotateCcw, Loader2, AlertTriangle, Info } from '@lucide/svelte';
	import OverrideNumber from './OverrideNumber.svelte';
	import OverrideSlider from './OverrideSlider.svelte';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import type {
		LlmServer,
		LlmServerModelConfig,
		UpdateModelConfigTuningRequest,
	} from '$lib/types/llmServer';
	import type { LlmConfiguration } from '$lib/types/llmConfiguration';

	let {
		server,
		modelConfig,
		llmConfig,
		onSaved,
		onClose,
	}: {
		server: LlmServer;
		modelConfig: LlmServerModelConfig;
		llmConfig: LlmConfiguration | null;
		onSaved: (updated: LlmServerModelConfig) => void;
		onClose: () => void;
	} = $props();

	// Draft state — local copy of the six override fields so the user
	// can cancel without clobbering the parent row. Seeded with nulls
	// and hydrated from the incoming modelConfig prop in a $effect, so
	// the reactive graph drives re-sync when a save elsewhere updates
	// the source row.
	let draft = $state<UpdateModelConfigTuningRequest>({
		contextWindowOverride: null,
		numPredictOverride: null,
		maxTokensOverride: null,
		temperatureOverride: null,
		topKOverride: null,
		topPOverride: null,
	});

	$effect(() => {
		draft = {
			contextWindowOverride: modelConfig.contextWindowOverride ?? null,
			numPredictOverride: modelConfig.numPredictOverride ?? null,
			maxTokensOverride: modelConfig.maxTokensOverride ?? null,
			temperatureOverride: modelConfig.temperatureOverride ?? null,
			topKOverride: modelConfig.topKOverride ?? null,
			topPOverride: modelConfig.topPOverride ?? null,
		};
	});

	let saving = $state(false);
	let isOllama = $derived(server.serverType === 'Ollama');
	let launchCtx = $derived(server.detectedContextWindow ?? null);

	// "Effective" context this server/model pair will actually use when no
	// override is set — mirrors the Python resolver:
	//   - Ollama: uses whatever we send per-request, falls back to the
	//     global LlmConfiguration.ContextWindowSize.
	//   - Fixed-context (llama-server, vLLM, LM Studio): uses the launch
	//     --ctx-size (= server.detectedContextWindow). That's the real
	//     ceiling; the global config is irrelevant here.
	//
	// We pass THIS value as the OverrideNumber's globalDefault so operators
	// see the correct inherited number next to each control instead of the
	// generic system-wide fallback.
	let effectiveCtxDefault = $derived(
		isOllama
			? (llmConfig?.contextWindowSize ?? null)
			: (launchCtx ?? llmConfig?.contextWindowSize ?? null)
	);

	// The native API shape per server type. Mirrors
	// scraper_service/transport/payload_builder.py. Controls the hints we
	// show next to num_predict vs max_tokens so operators know which knob
	// reaches which backend.
	let usesOllamaNativeApi = $derived(isOllama);

	// Maximum reasonable slider range for Ollama: use the server's
	// detected ceiling (queried from /api/show) when available, else
	// 131K. Ollama will reload the model at whatever we request up to
	// its trained cap.
	let ctxSliderMax = $derived(isOllama ? Math.max(launchCtx ?? 131072, 131072) : launchCtx ?? 131072);

	// Context-window validation for non-Ollama servers. The override is
	// still useful (it caps OUR client-side prompt budget) but it has to
	// stay at or below the launch size or the server rejects the request.
	type CtxValidation =
		| { kind: 'ok' }
		| { kind: 'over_launch'; over: number }
		| { kind: 'under_launch'; under: number }
		| { kind: 'ollama_above_trained'; trained: number };

	let ctxValidation = $derived.by<CtxValidation>(() => {
		const override = draft.contextWindowOverride;
		if (override == null) return { kind: 'ok' };

		if (isOllama) {
			// Ollama will reload up to the model's trained ceiling.
			// detected is the currently-loaded value, which may be lower
			// than trained capacity — can't reliably detect ceiling from
			// the runtime, so we only flag if the slider's hard max is
			// clearly exceeded.
			return { kind: 'ok' };
		}

		if (launchCtx != null) {
			if (override > launchCtx) {
				return { kind: 'over_launch', over: override - launchCtx };
			}
			if (override < launchCtx) {
				return { kind: 'under_launch', under: launchCtx - override };
			}
		}
		return { kind: 'ok' };
	});

	let saveBlocked = $derived(ctxValidation.kind === 'over_launch');

	let dirty = $derived(
		draft.contextWindowOverride !== (modelConfig.contextWindowOverride ?? null) ||
		draft.numPredictOverride !== (modelConfig.numPredictOverride ?? null) ||
		draft.maxTokensOverride !== (modelConfig.maxTokensOverride ?? null) ||
		draft.temperatureOverride !== (modelConfig.temperatureOverride ?? null) ||
		draft.topKOverride !== (modelConfig.topKOverride ?? null) ||
		draft.topPOverride !== (modelConfig.topPOverride ?? null)
	);

	async function save() {
		saving = true;
		try {
			const response = await apiService.put<LlmServerModelConfig>(
				`/api/llmserver/${server.id}/models/${modelConfig.id}/tuning`,
				draft,
			);
			if (response.success && response.data) {
				onSaved(response.data);
				notifications.add({
					title: 'Saved',
					message: `Tuning updated for ${modelConfig.modelName}`,
					type: 'success',
				});
			} else {
				notifications.add({
					title: 'Save failed',
					message: response.message || 'Could not update tuning',
					type: 'error',
				});
			}
		} finally {
			saving = false;
		}
	}

	async function resetAll() {
		saving = true;
		try {
			const response = await apiService.put<LlmServerModelConfig>(
				`/api/llmserver/${server.id}/models/${modelConfig.id}/tuning`,
				{ clearOverrides: true },
			);
			if (response.success && response.data) {
				onSaved(response.data);
				notifications.add({
					title: 'Reset',
					message: `All overrides cleared for ${modelConfig.modelName}`,
					type: 'success',
				});
			}
		} finally {
			saving = false;
		}
	}

	let hasAnyOverride = $derived(
		modelConfig.contextWindowOverride != null ||
		modelConfig.numPredictOverride != null ||
		modelConfig.maxTokensOverride != null ||
		modelConfig.temperatureOverride != null ||
		modelConfig.topKOverride != null ||
		modelConfig.topPOverride != null
	);

	function fmt(n: number | null | undefined): string {
		return n == null ? '—' : n.toLocaleString();
	}
</script>

<div class="rounded-lg border border-border/50 bg-muted/20 p-3 space-y-3">
	<div class="flex items-start justify-between gap-2">
		<div class="min-w-0">
			<div class="text-xs font-semibold truncate">
				Tuning · <span class="text-muted-foreground font-normal">{modelConfig.modelName}</span>
				<span class="ml-1 text-[10px] uppercase tracking-wide text-muted-foreground/80 border border-border/40 rounded px-1 py-0.5">
					{server.serverType ?? 'OpenAICompatible'}
				</span>
			</div>
			<p class="text-[11px] text-muted-foreground">
				Overrides apply to this model on this server only. Empty fields
				inherit from LLM Settings.
			</p>
		</div>
		<Button variant="ghost" size="sm" class="h-6 w-6 p-0" onclick={onClose} title="Close" aria-label="Close model tuning panel">
			<X class="h-3 w-3" />
		</Button>
	</div>

	<!-- Context Window — provider-aware. -->
	<section class="space-y-1.5">
		<div class="flex items-center gap-2">
			<span class="text-[11px] font-medium">Context Window</span>
			{#if isOllama}
				<span class="text-[10px] text-emerald-500 border border-emerald-500/40 rounded px-1">
					per-request · reloads model
				</span>
			{:else}
				<span class="text-[10px] text-amber-500 border border-amber-500/40 rounded px-1">
					launch-fixed · budget only
				</span>
			{/if}
		</div>

		{#if isOllama}
			<OverrideSlider
				label="num_ctx"
				min={1024}
				max={ctxSliderMax}
				step={1024}
				globalDefault={effectiveCtxDefault}
				bind:value={draft.contextWindowOverride}
			/>
			<p class="text-[10px] text-muted-foreground">
				Ollama reloads the model at this size on the next request.
				Currently detected: <span class="tabular-nums">{fmt(launchCtx)}</span>.
			</p>
		{:else}
			<div class="rounded-md border border-border/40 bg-background/60 p-2 space-y-2">
				<div class="flex items-start gap-2 text-[11px] text-muted-foreground">
					<Info class="h-3.5 w-3.5 mt-0.5 flex-shrink-0 text-sky-400" />
					<div>
						<span class="font-medium text-foreground">{server.serverType}</span>
						fixes context at launch
						(<span class="tabular-nums text-foreground">{fmt(launchCtx)}</span> tokens).
						The override below caps OUR client-side prompt budget —
						it does not change the server. To lift the true ceiling,
						restart with a larger <code class="text-[10px]">--ctx-size</code>.
					</div>
				</div>
				<OverrideNumber
					label="Budget cap (client-side)"
					min={1024}
					max={2_000_000}
					globalDefault={effectiveCtxDefault}
					bind:value={draft.contextWindowOverride}
				/>
				{#if ctxValidation.kind === 'over_launch'}
					<div class="flex items-start gap-2 text-[11px] text-red-400 border border-red-500/40 rounded bg-red-500/5 p-2">
						<AlertTriangle class="h-3.5 w-3.5 mt-0.5 flex-shrink-0" />
						<div>
							<strong>Will overflow the server.</strong> Override is
							{fmt(ctxValidation.over)} tokens above the launch size.
							Requests that use the full budget will be rejected.
							Reduce to at most {fmt(launchCtx)}, or restart the
							server with a larger <code class="text-[10px]">--ctx-size</code>.
						</div>
					</div>
				{:else if ctxValidation.kind === 'under_launch'}
					<div class="flex items-start gap-2 text-[11px] text-amber-500 border border-amber-500/40 rounded bg-amber-500/5 p-2">
						<AlertTriangle class="h-3.5 w-3.5 mt-0.5 flex-shrink-0" />
						<div>
							<strong>Wasting {fmt(ctxValidation.under)} tokens of server capacity.</strong>
							The server was launched with room for {fmt(launchCtx)}
							but our budget caps prompts below that. Clear the
							override to use the full launch size.
						</div>
					</div>
				{/if}
			</div>
		{/if}
	</section>

	<!-- Sampling — supported everywhere. -->
	<section class="space-y-1.5">
		<div class="flex items-center gap-2">
			<span class="text-[11px] font-medium">Sampling</span>
			<span class="text-[10px] text-emerald-500 border border-emerald-500/40 rounded px-1">
				per-request · all server types
			</span>
		</div>
		<div class="grid grid-cols-1 md:grid-cols-3 gap-x-3 gap-y-2">
			<OverrideSlider
				label="Temperature"
				min={0}
				max={2}
				step={0.1}
				globalDefault={llmConfig?.temperature ?? null}
				bind:value={draft.temperatureOverride}
			/>
			<OverrideSlider
				label="Top K"
				min={0}
				max={100}
				step={1}
				globalDefault={llmConfig?.topK ?? null}
				bind:value={draft.topKOverride}
			/>
			<OverrideSlider
				label="Top P"
				min={0}
				max={1}
				step={0.05}
				globalDefault={llmConfig?.topP ?? null}
				bind:value={draft.topPOverride}
			/>
		</div>
	</section>

	<!-- Output caps — different backends read different keys. -->
	<section class="space-y-1.5">
		<div class="flex items-center gap-2">
			<span class="text-[11px] font-medium">Output Limits</span>
			<span class="text-[10px] text-sky-400 border border-sky-400/40 rounded px-1">
				{usesOllamaNativeApi ? 'uses num_predict' : 'uses max_tokens'}
			</span>
		</div>
		<div class="grid grid-cols-1 md:grid-cols-2 gap-x-3 gap-y-2">
			<OverrideNumber
				label="Num Predict"
				min={1}
				globalDefault={llmConfig?.numPredict ?? null}
				bind:value={draft.numPredictOverride}
			/>
			<OverrideNumber
				label="Max Tokens"
				min={1}
				globalDefault={llmConfig?.maxTokens ?? null}
				bind:value={draft.maxTokensOverride}
			/>
		</div>
		<p class="text-[10px] text-muted-foreground">
			{#if usesOllamaNativeApi}
				Ollama native API reads <code class="text-[10px]">num_predict</code>
				from the request options. <code class="text-[10px]">max_tokens</code>
				is forwarded too, but is ignored unless the request falls back to
				the OpenAI-compatible endpoint.
			{:else}
				OpenAI-compatible backends (llama-server, vLLM, LM Studio) read
				<code class="text-[10px]">max_tokens</code>.
				<code class="text-[10px]">num_predict</code> is stored but only
				takes effect if this server is later switched to Ollama.
			{/if}
		</p>
	</section>

	<div class="flex items-center justify-end gap-2 pt-1 border-t border-border/40">
		<Button
			variant="ghost"
			size="sm"
			class="h-7 gap-1 text-xs"
			onclick={resetAll}
			disabled={!hasAnyOverride || saving}
			title="Clear every override on this model row"
		>
			<RotateCcw class="h-3 w-3" />
			Reset all
		</Button>
		<Button
			variant="default"
			size="sm"
			class="h-7 gap-1 text-xs"
			onclick={save}
			disabled={!dirty || saving || saveBlocked}
			title={saveBlocked
				? 'Fix the context-window override before saving'
				: !dirty
				? 'No changes'
				: 'Save tuning'}
		>
			{#if saving}
				<Loader2 class="h-3 w-3 animate-spin" />
			{:else}
				<Save class="h-3 w-3" />
			{/if}
			Save
		</Button>
	</div>
</div>
