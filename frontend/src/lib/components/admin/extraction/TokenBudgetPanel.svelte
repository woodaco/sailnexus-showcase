<script lang="ts">
	/**
	 * Live breakdown of how the configured LLM token budget spends the context window.
	 * Renders:
	 *
	 *     Context window:           65,536
	 *     − Reserved output:        -8,192
	 *     − Prompt overhead:        -2,000
	 *     − Safety margin:            -256
	 *     ─────────────────────────────────
	 *     = Available for content:  55,088
	 *
	 * Pulls the same invariants the .NET `LlmConfigurationValidator` enforces at write time
	 * and the Python `TokenBudget.derive()` enforces at load time. The panel is the single
	 * place an operator can see *why* a configuration works or doesn't — no more silently
	 * clamped values, no more invisible math.
	 *
	 * If the admin sets `maxContentTokens` as an override, the panel shows both the derived
	 * ceiling and the override, and flags violations in red before they'd be rejected by
	 * the backend PUT validator.
	 */

	// These must stay in sync with:
	// - Services/Configuration/LlmConfigurationValidator.cs  (PromptOverheadTokens, SafetyMarginTokens, MinUsefulContentTokens)
	// - scraper_service/transport/token_budget.py  (DEFAULT_SAFETY_MARGIN, MIN_USEFUL_CONTENT_TOKENS)
	const PROMPT_OVERHEAD_TOKENS = 2000;
	const SAFETY_MARGIN_TOKENS = 256;
	const MIN_USEFUL_CONTENT_TOKENS = 4096;

	let {
		contextWindowSize,
		numPredict,
		maxContentTokens = $bindable(),
		serverDetectedContextWindow = null,
		activeModels = []
	}: {
		contextWindowSize: number;
		numPredict: number;
		maxContentTokens: number | null;
		serverDetectedContextWindow?: number | null;
		/** Per-model context chain used to derive the effective value.
		 *  Each row is a specific (server, model) pair with that pair's
		 *  own resolved context window (per-model override → server's
		 *  detected window → global default). The smallest is the
		 *  conservative default used when no route is pinned. */
		activeModels?: {
			serverId: number;
			serverName: string;
			modelName: string;
			contextWindow: number | null;
			isOverride: boolean;
			/** Where the context number came from so the UI can label it.
			 *   - override: LlmServerModelConfig.ContextWindowOverride
			 *   - launch:   server.detectedContextWindow (llama-server /props etc.)
			 *   - global:   falling back to LlmConfiguration.ContextWindowSize
			 *               (Ollama default — detection is meaningless for it) */
			source?: 'override' | 'launch' | 'global';
		}[];
	} = $props();

	// The actual context window used at runtime: server-detected value wins over config.
	const activeContextWindow = $derived(serverDetectedContextWindow ?? contextWindowSize);

	// Derive the content budget the Python TokenBudget module would compute at runtime.
	const derivedContentTokens = $derived(
		activeContextWindow - numPredict - PROMPT_OVERHEAD_TOKENS - SAFETY_MARGIN_TOKENS
	);

	// The override (if set) vs the derived ceiling.
	const effectiveContentTokens = $derived(
		maxContentTokens != null && maxContentTokens > 0 ? maxContentTokens : derivedContentTokens
	);

	const isDerived = $derived(maxContentTokens == null || maxContentTokens <= 0);

	// Validation state — mirrors LlmConfigurationValidator.ValidateCore exactly.
	type ValidationState =
		| { kind: 'ok' }
		| { kind: 'too_small'; message: string }
		| { kind: 'override_too_large'; message: string; cap: number }
		| { kind: 'invalid_input'; message: string };

	const validation = $derived.by<ValidationState>(() => {
		if (activeContextWindow <= 0) {
			return { kind: 'invalid_input', message: 'Context Window Size must be positive.' };
		}
		if (numPredict <= 0) {
			return { kind: 'invalid_input', message: 'Num Predict must be positive.' };
		}
		if (derivedContentTokens < MIN_USEFUL_CONTENT_TOKENS) {
			return {
				kind: 'too_small',
				message: `Derived content budget (${derivedContentTokens.toLocaleString()}) is below the minimum ${MIN_USEFUL_CONTENT_TOKENS.toLocaleString()}. Reduce Num Predict or increase Context Window Size.`
			};
		}
		if (!isDerived && maxContentTokens != null) {
			const total = maxContentTokens + numPredict + PROMPT_OVERHEAD_TOKENS + SAFETY_MARGIN_TOKENS;
			if (total > activeContextWindow) {
				return {
					kind: 'override_too_large',
					cap: derivedContentTokens,
					message: `Max Content Tokens override (${maxContentTokens.toLocaleString()}) + Num Predict (${numPredict.toLocaleString()}) + Prompt Overhead (${PROMPT_OVERHEAD_TOKENS.toLocaleString()}) + Safety Margin (${SAFETY_MARGIN_TOKENS.toLocaleString()}) = ${total.toLocaleString()} > Context Window (${activeContextWindow.toLocaleString()}). Reduce the override to at most ${derivedContentTokens.toLocaleString()}.`
				};
			}
		}
		return { kind: 'ok' };
	});

	const hasError = $derived(validation.kind !== 'ok');

	function fmt(n: number): string {
		return n.toLocaleString();
	}

	function clearOverride() {
		maxContentTokens = null;
	}
</script>

<div
	class="rounded-lg border p-4 font-mono text-sm {hasError
		? 'border-red-500/50 bg-red-500/5'
		: 'border-indigo-500/40 bg-indigo-500/5'}"
>
	<div class="mb-3 flex items-baseline justify-between">
		<h4 class="font-sans text-sm font-semibold {hasError ? 'text-red-400' : 'text-indigo-400'}">
			Token Budget Breakdown
		</h4>
		<span class="font-sans text-xs {hasError ? 'text-red-400' : 'text-slate-400'}">
			{isDerived ? 'derived' : 'override'}
		</span>
	</div>

	<div class="space-y-2 tabular-nums">
		{#if activeModels.length > 0}
			<!-- Per-model view: each (server, model) pair's resolved context
			     window and its own content budget. Requests routed to a
			     specific model use THAT model's context — two models on the
			     same Ollama instance can differ by an order of magnitude. -->
			<div class="text-[11px] text-slate-400 mb-1">
				Each model uses its own context window on the requests routed to it:
			</div>
			<div class="rounded border border-slate-700 bg-slate-900/40 divide-y divide-slate-700/60">
				{#each activeModels as m}
					{@const ctx = m.contextWindow ?? contextWindowSize}
					{@const avail =
						Math.max(0, ctx - numPredict - PROMPT_OVERHEAD_TOKENS - SAFETY_MARGIN_TOKENS)}
					{@const badge =
						m.source === 'override'
							? { label: 'override', color: 'amber' }
							: m.source === 'launch'
							? { label: 'launch', color: 'sky' }
							: { label: 'global', color: 'slate' }}
					<div class="flex items-baseline justify-between gap-3 px-2 py-1.5 text-[11px]">
						<span class="truncate flex-1 text-slate-300" title={`${m.serverName} · ${m.modelName}`}>
							<span class="text-slate-500">{m.serverName}</span>
							<span class="text-slate-500"> · </span>
							<span>{m.modelName}</span>
							<span
								class="ml-1 text-[9px] rounded px-1 border
									{badge.color === 'amber'
										? 'text-amber-400/90 border-amber-400/30'
										: badge.color === 'sky'
										? 'text-sky-400/90 border-sky-400/30'
										: 'text-slate-400 border-slate-600/50'}"
							>
								{badge.label}
							</span>
						</span>
						<span class="text-slate-400">
							ctx <span class="tabular-nums text-slate-200">{fmt(ctx)}</span>
						</span>
						<span class="text-slate-400">
							→ content <span class="tabular-nums {avail < MIN_USEFUL_CONTENT_TOKENS ? 'text-red-400' : 'text-emerald-400'}">{fmt(avail)}</span>
						</span>
					</div>
				{/each}
				{#if !activeModels.some(m => m.contextWindow)}
					<div class="px-2 py-1.5 text-[11px] text-slate-500">
						(no models have a resolved context yet — falling back to global default {fmt(contextWindowSize)})
					</div>
				{/if}
			</div>
		{/if}

		<div class="pt-1">
			<div class="text-[11px] text-slate-400 mb-1">
				Conservative default (used when routing isn't pinned to a specific model):
			</div>
			<div class="flex justify-between">
				<span class="text-slate-300">Context Window {activeModels.length > 1 ? '(min across chain)' : ''}:</span>
				<span class="text-right">{fmt(activeContextWindow)}</span>
			</div>
			<div class="flex justify-between text-slate-400">
				<span>− Reserved output (Num Predict):</span>
				<span class="text-right">−{fmt(numPredict)}</span>
			</div>
			<div class="flex justify-between text-slate-400">
				<span>− Prompt overhead:</span>
				<span class="text-right">−{fmt(PROMPT_OVERHEAD_TOKENS)}</span>
			</div>
			<div class="flex justify-between text-slate-400">
				<span>− Safety margin:</span>
				<span class="text-right">−{fmt(SAFETY_MARGIN_TOKENS)}</span>
			</div>

			<div class="my-2 border-t border-slate-700"></div>

			<div class="flex justify-between font-semibold">
				<span class="text-slate-200">= Conservative content budget:</span>
				<span class="text-right {hasError ? 'text-red-400' : 'text-emerald-400'}"
					>{fmt(derivedContentTokens)}</span
				>
			</div>
		</div>

		{#if !isDerived}
			<div class="flex justify-between pt-1">
				<span class="text-slate-300">Override in effect:</span>
				<span
					class="text-right font-semibold {validation.kind === 'override_too_large'
						? 'text-red-400'
						: 'text-amber-400'}"
				>
					{fmt(effectiveContentTokens)}
				</span>
			</div>
		{/if}
	</div>

	{#if validation.kind === 'too_small'}
		<div class="mt-3 text-xs text-red-400">
			<strong>Invalid:</strong>
			{validation.message}
		</div>
	{:else if validation.kind === 'override_too_large'}
		<div class="mt-3 space-y-2 text-xs text-red-400">
			<div><strong>Override exceeds window:</strong> {validation.message}</div>
			<button
				type="button"
				class="rounded bg-red-500/20 px-2 py-1 text-xs text-red-300 hover:bg-red-500/30"
				onclick={clearOverride}
			>
				Clear override (use derived value)
			</button>
		</div>
	{:else if validation.kind === 'invalid_input'}
		<div class="mt-3 text-xs text-red-400">
			<strong>Invalid input:</strong>
			{validation.message}
		</div>
	{:else if !isDerived}
		<div class="mt-3 text-xs text-slate-400">
			The override is currently tighter than the derived maximum. Clear it to let the Python
			TokenBudget module derive the value automatically.
			<button
				type="button"
				class="ml-1 text-indigo-400 underline-offset-2 hover:underline"
				onclick={clearOverride}
			>
				Clear override
			</button>
		</div>
	{:else}
		<div class="mt-3 text-xs text-slate-500">
			Max Content Tokens is derived automatically. Set an override below only if you need to cap
			content tighter than the default (e.g. to leave headroom for tool-call iterations).
		</div>
	{/if}
</div>
