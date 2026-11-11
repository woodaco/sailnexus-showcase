<script lang="ts">
	import { BookOpen, Calculator, Lightbulb, Loader2, Sparkles } from '@lucide/svelte';
	import { marketStore } from '$lib/stores/analytics/marketStore.svelte';
	import { formatPriceCompact } from '$lib/utils/boat';
	import ChartShell from '$lib/components/analytics/ChartShell.svelte';

	const prediction = $derived(marketStore.prediction);
	const predictionState = $derived(marketStore.predictionState);
	const research = $derived(marketStore.research);
	const researchState = $derived(marketStore.researchState);

	// Fair-price form
	let fairPriceMake = $state('');
	let fairPriceModel = $state('');
	let fairPriceLength = $state<number | null>(null);
	let fairPriceYear = $state<number | null>(null);
	let fairPriceHorizon = $state<'6months' | '1year' | '3years'>('1year');

	const canPredict = $derived(
		!!fairPriceMake.trim() && (fairPriceLength != null || fairPriceYear != null)
	);

	async function runPrediction() {
		if (!canPredict) return;
		await marketStore.predictPrice({
			make: fairPriceMake.trim() || undefined,
			model: fairPriceModel.trim() || undefined,
			lengthFeet: fairPriceLength ?? undefined,
			year: fairPriceYear ?? undefined,
			timeHorizon: fairPriceHorizon
		});
	}

	async function runDeepResearch() {
		if (!fairPriceMake.trim()) return;
		await marketStore.runResearch({
			boatMake: fairPriceMake.trim(),
			boatModel: fairPriceModel.trim() || undefined,
			year: fairPriceYear ?? undefined,
			researchQuestion: `Pricing, value, condition, and ownership considerations for the ${fairPriceMake.trim()} ${fairPriceModel.trim()}${fairPriceYear ? ` (${fairPriceYear})` : ''}`,
			includeForums: true,
			includeReviews: true,
			includeHistory: true,
			includeMarket: false,
			maxIterations: 3
		});
	}
</script>

<ChartShell
	title="Fair-Price Calculator"
	subtitle="Predicted price ± IQR band, anchored to live comparables and segment trends"
	height={360}
	attribution={{
		source: 'MarketAnalysisManager.GetPricePredictionsAsync',
		methodology: 'Recency-weighted mean over comparables + IQR band, time-horizon decay',
		computedAt: new Date()
	}}
>
	<div class="space-y-4">
		<div class="grid grid-cols-2 gap-3">
			<label class="block">
				<span class="text-xs font-medium text-neutral-700 dark:text-neutral-300">Make *</span>
				<input
					type="text"
					bind:value={fairPriceMake}
					placeholder="Beneteau"
					class="mt-1 w-full px-3 py-2 text-sm border border-neutral-300 dark:border-neutral-600 rounded-md bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white focus:ring-2 focus:ring-ocean-500 focus:border-ocean-500"
				/>
			</label>
			<label class="block">
				<span class="text-xs font-medium text-neutral-700 dark:text-neutral-300">Model</span>
				<input
					type="text"
					bind:value={fairPriceModel}
					placeholder="Oceanis 40"
					class="mt-1 w-full px-3 py-2 text-sm border border-neutral-300 dark:border-neutral-600 rounded-md bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white focus:ring-2 focus:ring-ocean-500 focus:border-ocean-500"
				/>
			</label>
			<label class="block">
				<span class="text-xs font-medium text-neutral-700 dark:text-neutral-300">Length (ft)</span>
				<input
					type="number"
					bind:value={fairPriceLength}
					min="0"
					step="0.1"
					placeholder="40"
					class="mt-1 w-full px-3 py-2 text-sm border border-neutral-300 dark:border-neutral-600 rounded-md bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white focus:ring-2 focus:ring-ocean-500 focus:border-ocean-500"
				/>
			</label>
			<label class="block">
				<span class="text-xs font-medium text-neutral-700 dark:text-neutral-300">Year</span>
				<input
					type="number"
					bind:value={fairPriceYear}
					min="1900"
					max="2030"
					placeholder="2008"
					class="mt-1 w-full px-3 py-2 text-sm border border-neutral-300 dark:border-neutral-600 rounded-md bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white focus:ring-2 focus:ring-ocean-500 focus:border-ocean-500"
				/>
			</label>
		</div>

		<div class="flex items-center gap-2">
			<select
				bind:value={fairPriceHorizon}
				class="px-2.5 py-1.5 text-xs border border-neutral-300 dark:border-neutral-600 rounded-md bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white"
			>
				<option value="6months">6-month horizon</option>
				<option value="1year">1-year horizon</option>
				<option value="3years">3-year horizon</option>
			</select>
			<button
				type="button"
				onclick={runPrediction}
				disabled={!canPredict || predictionState.loading}
				class="inline-flex items-center gap-1.5 px-3 py-1.5 text-sm font-medium rounded-md bg-ocean-600 hover:bg-ocean-700 disabled:bg-neutral-300 dark:disabled:bg-neutral-700 disabled:text-neutral-500 text-white transition-colors"
			>
				<Calculator class="w-4 h-4" /> Calculate
			</button>
		</div>

		{#if predictionState.error}
			<p class="text-sm text-red-600 dark:text-red-400">{predictionState.error}</p>
		{:else if prediction?.status === 'InsufficientData'}
			<div class="p-3 rounded-md bg-amber-50 dark:bg-amber-900/20 text-sm text-amber-800 dark:text-amber-200">
				{prediction.statusReason ?? 'Not enough comparables to predict this segment.'}
			</div>
		{:else if prediction?.predictedPrice != null}
			{@const rSquaredValue = prediction.rSquared ?? prediction.modelCalibration?.rSquared ?? null}
			<div class="p-4 rounded-lg bg-ocean-50 dark:bg-ocean-900/20 border border-ocean-200 dark:border-ocean-800">
				<div class="flex items-start justify-between gap-2 mb-1">
					<div class="text-xs uppercase tracking-wide text-ocean-700 dark:text-ocean-300">
						Estimated fair price
					</div>
					<div class="flex items-center gap-1.5 flex-shrink-0">
						{#if prediction.source}
							<span
								class="inline-flex items-center px-1.5 py-0.5 rounded text-[10px] font-semibold uppercase tracking-wide {prediction.source === 'ModelPersisted'
									? 'bg-green-100 text-green-800 dark:bg-green-900/40 dark:text-green-300'
									: prediction.source === 'PythonMl'
										? 'bg-purple-100 text-purple-800 dark:bg-purple-900/40 dark:text-purple-300'
										: 'bg-neutral-100 text-neutral-700 dark:bg-neutral-700 dark:text-neutral-300'}"
								title="Prediction source"
							>
								{prediction.source === 'ModelPersisted'
									? 'Model'
									: prediction.source === 'PythonMl'
										? 'Python ML'
										: 'Heuristic'}
							</span>
						{/if}
						{#if rSquaredValue != null}
							<span
								class="inline-flex items-center px-1.5 py-0.5 rounded text-[10px] font-semibold tabular-nums bg-ocean-100 text-ocean-800 dark:bg-ocean-900/40 dark:text-ocean-300"
								title="Coefficient of determination (R²)"
							>
								R² {Number(rSquaredValue).toFixed(2)}
							</span>
						{/if}
					</div>
				</div>
				<div class="text-3xl font-bold text-ocean-900 dark:text-ocean-100 tabular-nums">
					{formatPriceCompact(prediction.predictedPrice)}
				</div>
				{#if prediction.minPrice != null && prediction.maxPrice != null}
					<div class="text-sm text-ocean-700 dark:text-ocean-300 tabular-nums mt-1">
						Range: {formatPriceCompact(prediction.minPrice)} – {formatPriceCompact(prediction.maxPrice)}
					</div>
				{/if}
				{#if prediction.confidenceScore != null}
					{@const confPct = Math.round(Number(prediction.confidenceScore) * 100)}
					<div class="mt-3">
						<div class="flex items-center justify-between text-xs text-ocean-700 dark:text-ocean-300 mb-1">
							<span>Confidence</span>
							<span class="font-semibold tabular-nums">{confPct}%</span>
						</div>
						<div class="w-full h-1.5 rounded-full bg-ocean-200 dark:bg-ocean-900/60 overflow-hidden">
							<div
								class="h-full bg-gradient-to-r from-ocean-500 to-purple-500"
								style="width: {confPct}%"
							></div>
						</div>
					</div>
				{/if}
				{#if prediction.factors?.length}
					<div class="mt-3 pt-3 border-t border-ocean-200 dark:border-ocean-800/50">
						<div class="text-[10px] uppercase tracking-wide text-ocean-700 dark:text-ocean-300 font-semibold mb-1.5 flex items-center gap-1">
							<Lightbulb class="w-3 h-3" /> Why this number
						</div>
						<ul class="space-y-1 text-xs text-ocean-800 dark:text-ocean-200">
							{#each prediction.factors as factor (factor)}
								<li class="flex gap-1.5">
									<span class="text-ocean-400 mt-0.5">•</span>
									<span>{factor}</span>
								</li>
							{/each}
						</ul>
					</div>
				{/if}
			</div>

			<!-- Deeper research button — T-0208: tooltip explains the
			     longer runtime + the Pro-tier requirement. -->
			<div class="flex items-center gap-2">
				<button
					type="button"
					onclick={runDeepResearch}
					disabled={!fairPriceMake.trim() || researchState.loading}
					title="Runs a Pro-tier multi-source dive: scans owner forums, broker history, classifieds and reviews. Typically takes 30–90 seconds — keep the tab open until results return."
					aria-label="Run deeper research — Pro tier required, takes 30 to 90 seconds"
					class="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium rounded-md border border-purple-300 dark:border-purple-700 bg-purple-50 dark:bg-purple-900/20 text-purple-700 dark:text-purple-300 hover:bg-purple-100 dark:hover:bg-purple-900/30 disabled:opacity-50 transition-colors"
				>
					{#if researchState.loading}
						<Loader2 class="w-3.5 h-3.5 animate-spin" />
						Researching across forums, reviews, history...
					{:else}
						<BookOpen class="w-3.5 h-3.5" />
						Deeper research
					{/if}
				</button>
				{#if research && !researchState.loading}
					<button
						type="button"
						onclick={() => marketStore.clearResearch()}
						class="text-xs text-neutral-500 dark:text-neutral-400 hover:text-neutral-700 dark:hover:text-neutral-200"
					>
						Clear
					</button>
				{/if}
			</div>

			{#if researchState.error}
				<p class="text-xs text-red-600 dark:text-red-400">{researchState.error}</p>
			{/if}

			{#if research?.summary}
				<div class="p-4 rounded-lg bg-purple-50 dark:bg-purple-900/20 border border-purple-200 dark:border-purple-800">
					<div class="flex items-center justify-between mb-2">
						<div class="text-xs uppercase tracking-wide text-purple-700 dark:text-purple-300 font-semibold flex items-center gap-1.5">
							<Sparkles class="w-3 h-3" /> AI Research Findings
						</div>
						{#if research.iterations}
							<span class="text-[10px] text-purple-600 dark:text-purple-400">
								{research.iterations} iteration{research.iterations === 1 ? '' : 's'} · {research.totalTokens} tokens
							</span>
						{/if}
					</div>
					<p class="text-sm text-purple-900 dark:text-purple-100 leading-relaxed whitespace-pre-wrap">
						{research.summary}
					</p>
					{#if research.sourcesSearched?.length}
						<div class="mt-3 flex flex-wrap gap-1.5">
							{#each research.sourcesSearched as source (source)}
								<span class="inline-flex px-1.5 py-0.5 rounded text-[10px] font-medium bg-purple-100 dark:bg-purple-800/40 text-purple-700 dark:text-purple-300">
									{source}
								</span>
							{/each}
						</div>
					{/if}
					{#if research.warning}
						<p class="mt-2 text-[11px] text-amber-700 dark:text-amber-300">⚠ {research.warning}</p>
					{/if}
				</div>
			{/if}
		{:else}
			<p class="text-xs text-neutral-500 dark:text-neutral-400">
				Enter at least make + length or year, then hit Calculate.
			</p>
		{/if}
	</div>
</ChartShell>
