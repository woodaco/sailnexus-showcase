<script lang="ts">
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { formatDate as formatDateUtil } from '$lib/utils/dateUtils';
	import { Handshake, Target, Shield, MessageCircle, DollarSign, ChevronDown, ChevronUp, FileText, AlertTriangle, Zap } from '@lucide/svelte';

	interface ScenarioOutcome {
		finalPrice?: number;
		concessions?: string[];
		timeline?: string;
		conditions?: string[];
	}

	interface PhaseDetail {
		phaseName?: string;
		objectives?: string[];
		tactics?: string[];
		expectedOutcome?: string;
		duration?: string;
	}

	interface QuestionCategory {
		category?: string;
		questions?: string[];
		purpose?: string;
	}

	interface DocumentRequirement {
		document?: string;
		purpose?: string;
		urgency?: string;
	}

	interface NegotiationContingency {
		contingency?: string;
		purpose?: string;
		timeframe?: string;
	}

	interface NegotiationStrategy {
		targetPrice: number;
		strategy?: {
			approach?: string;
			approachType?: string;
			walkAwayPrice?: number;
			openingOffer?: number;
			negotiationStyle?: string;
			pricingStrategy?: { priceJustification?: string[] };
		};
		leveragePoints?: {
			strengths?: string[];
			weaknesses?: string[];
			buyerAdvantages?: string[];
			marketConditions?: string[];
		};
		tactics?: {
			keyTalkingPoints?: Array<{ point: string }>;
		};
		expectedOutcome?: {
			likelyFinalPrice?: number;
			negotiationDuration?: string;
			successProbability?: number;
			bestCaseScenario?: ScenarioOutcome;
			worstCaseScenario?: ScenarioOutcome;
			mostLikelyScenario?: ScenarioOutcome;
		};
		preparation?: {
			questionsToAsk?: QuestionCategory[];
			documentsToGather?: DocumentRequirement[];
		};
		riskMitigation?: {
			contingencies?: NegotiationContingency[];
			legalProtections?: string[];
		};
		phaseStrategy?: PhaseDetail[];
		communicationStrategy?: {
			communicationStyle?: string;
			keyMessages?: string[];
		};
		keyPoints?: string[];
		confidence: number;
		walkAwayPrice: number;
		analysisDate: string;
	}

	interface Props {
		strategy: NegotiationStrategy | null;
		loading?: boolean;
	}

	let { strategy, loading = false }: Props = $props();

	let showPreparation = $state(false);
	let showRisks = $state(false);

	const formatCurrency = (value: number | null | undefined) => {
		if (!value || value === 0) return null;
		return new Intl.NumberFormat('en-US', {
			style: 'currency',
			currency: 'USD',
			maximumFractionDigits: 0
		}).format(value);
	};

	const getConfidenceVariant = (confidence: number): 'default' | 'secondary' | 'outline' => {
		if (confidence >= 0.7) return 'default';
		if (confidence >= 0.4) return 'secondary';
		return 'outline';
	};

	function getConfidencePercent(confidence: number): number {
		if (confidence > 1) return Math.round(confidence);
		return Math.round(confidence * 100);
	}

	function getTalkingPoints(s: NegotiationStrategy): string[] {
		if (s.keyPoints && s.keyPoints.length > 0) return s.keyPoints;
		if (s.tactics?.keyTalkingPoints && s.tactics.keyTalkingPoints.length > 0) {
			return s.tactics.keyTalkingPoints.map((tp) => tp.point).filter(Boolean);
		}
		return [];
	}

	const formatDate = (dateStr: string | null | undefined) => {
		const result = formatDateUtil(dateStr);
		return result === 'N/A' || result === 'Invalid date' ? 'Recent' : result;
	};

	function hasPhaseStrategy(s: NegotiationStrategy): boolean {
		return !!s.phaseStrategy && s.phaseStrategy.length > 0;
	}

	function hasPreparation(s: NegotiationStrategy): boolean {
		const p = s.preparation;
		if (!p) return false;
		return (p.questionsToAsk && p.questionsToAsk.length > 0) ||
			(p.documentsToGather && p.documentsToGather.length > 0) || false;
	}

	function hasRiskMitigation(s: NegotiationStrategy): boolean {
		const r = s.riskMitigation;
		if (!r) return false;
		return (r.contingencies && r.contingencies.length > 0) ||
			(r.legalProtections && r.legalProtections.length > 0) || false;
	}

	function hasCommunicationStrategy(s: NegotiationStrategy): boolean {
		const c = s.communicationStrategy;
		if (!c) return false;
		return !!c.communicationStyle || (c.keyMessages && c.keyMessages.length > 0) || false;
	}

	function hasExpectedOutcome(s: NegotiationStrategy): boolean {
		const e = s.expectedOutcome;
		if (!e) return false;
		return (e.likelyFinalPrice && e.likelyFinalPrice > 0) ||
			!!e.negotiationDuration ||
			(e.bestCaseScenario?.finalPrice && e.bestCaseScenario.finalPrice > 0) || false;
	}
</script>

{#if loading}
	<!-- Skeleton loader -->
	<div class="space-y-4 animate-pulse">
		<div class="grid grid-cols-2 gap-4">
			<div class="p-4 rounded-lg border">
				<div class="h-3 bg-muted rounded w-20 mx-auto mb-2"></div>
				<div class="h-7 bg-muted rounded w-28 mx-auto"></div>
			</div>
			<div class="p-4 rounded-lg border">
				<div class="h-3 bg-muted rounded w-20 mx-auto mb-2"></div>
				<div class="h-7 bg-muted rounded w-28 mx-auto"></div>
			</div>
		</div>
		<div class="h-20 bg-muted rounded"></div>
		<div class="space-y-2">
			<div class="h-4 bg-muted rounded w-32"></div>
			<div class="h-8 bg-muted rounded"></div>
			<div class="h-8 bg-muted rounded"></div>
		</div>
	</div>
{:else if strategy}
	{@const openingFormatted = formatCurrency(strategy.strategy?.openingOffer)}
	{@const targetFormatted = formatCurrency(strategy.targetPrice)}
	{@const walkAwayFormatted = formatCurrency(strategy.walkAwayPrice)}
	{@const confidencePct = getConfidencePercent(strategy.confidence)}
	{@const talkingPoints = getTalkingPoints(strategy)}

	<div class="space-y-4">
		<!-- Confidence badge -->
		<div class="flex justify-end">
			{#if confidencePct > 0}
				<Badge variant={getConfidenceVariant(strategy.confidence)}>
					{confidencePct}% Confidence
				</Badge>
			{:else}
				<Badge variant="outline">
					Confidence: —
				</Badge>
			{/if}
		</div>

		<!-- Price Cards -->
		{#if openingFormatted || targetFormatted || walkAwayFormatted}
			<div class="grid {openingFormatted ? 'grid-cols-3' : 'grid-cols-2'} gap-2">
				{#if openingFormatted}
					<div class="p-2.5 bg-blue-50 dark:bg-blue-950/30 border border-blue-200 dark:border-blue-800 rounded-lg text-center">
						<div class="flex items-center justify-center gap-1 text-xs text-blue-700 dark:text-blue-400 mb-1">
							<DollarSign class="h-3 w-3" />
							Opening Offer
						</div>
						<p class="text-lg font-bold text-blue-700 dark:text-blue-400">{openingFormatted}</p>
					</div>
				{/if}
				{#if targetFormatted}
					<div class="p-2.5 bg-green-50 dark:bg-green-950/30 border border-green-200 dark:border-green-800 rounded-lg text-center">
						<div class="flex items-center justify-center gap-1 text-xs text-green-700 dark:text-green-400 mb-1">
							<Target class="h-3 w-3" />
							Target Price
						</div>
						<p class="text-lg font-bold text-green-700 dark:text-green-400">{targetFormatted}</p>
					</div>
				{/if}
				{#if walkAwayFormatted}
					<div class="p-2.5 bg-red-50 dark:bg-red-950/30 border border-red-200 dark:border-red-800 rounded-lg text-center">
						<div class="flex items-center justify-center gap-1 text-xs text-red-700 dark:text-red-400 mb-1">
							<Shield class="h-3 w-3" />
							Walk Away
						</div>
						<p class="text-lg font-bold text-red-700 dark:text-red-400">{walkAwayFormatted}</p>
					</div>
				{/if}
			</div>
		{:else}
			<p class="text-sm text-muted-foreground italic p-3 bg-muted/30 rounded-lg">
				Price recommendations not available for this listing
			</p>
		{/if}

		<!-- Expected Outcome -->
		{#if hasExpectedOutcome(strategy)}
			{@const outcome = strategy.expectedOutcome!}
			<div class="p-3 bg-muted/30 dark:bg-muted/20 rounded-lg space-y-2">
				<p class="font-medium text-sm">Expected Outcome</p>
				<div class="grid grid-cols-2 gap-2 text-sm">
					{#if outcome.likelyFinalPrice && outcome.likelyFinalPrice > 0}
						<div>
							<p class="text-xs text-muted-foreground">Expected Final Price</p>
							<p class="font-bold">{formatCurrency(outcome.likelyFinalPrice)}</p>
						</div>
					{/if}
					{#if outcome.negotiationDuration}
						<div>
							<p class="text-xs text-muted-foreground">Duration</p>
							<p class="font-medium">{outcome.negotiationDuration}</p>
						</div>
					{/if}
				</div>
				<!-- Scenario range -->
				{#if outcome.bestCaseScenario?.finalPrice && outcome.worstCaseScenario?.finalPrice}
					<div class="flex items-center gap-2 text-xs mt-1">
						<span class="text-green-600 dark:text-green-400">Best: {formatCurrency(outcome.bestCaseScenario.finalPrice)}</span>
						<span class="flex-1 h-px bg-border"></span>
						{#if outcome.mostLikelyScenario?.finalPrice}
							<span class="text-muted-foreground">Likely: {formatCurrency(outcome.mostLikelyScenario.finalPrice)}</span>
							<span class="flex-1 h-px bg-border"></span>
						{/if}
						<span class="text-red-600 dark:text-red-400">Worst: {formatCurrency(outcome.worstCaseScenario.finalPrice)}</span>
					</div>
				{/if}
			</div>
		{/if}

		<!-- Approach -->
		{#if strategy.strategy?.approach || strategy.strategy?.approachType}
			{@const approach = strategy.strategy?.approach || strategy.strategy?.approachType || ''}
			{#if approach && approach.length < 200}
				<div class="p-3 bg-muted/30 dark:bg-muted/20 rounded-lg">
					<p class="font-medium text-sm mb-1.5">Recommended Approach</p>
					<p class="text-sm text-muted-foreground">{approach}</p>
				</div>
			{/if}
		{/if}

		<!-- Phase Strategy Timeline -->
		{#if hasPhaseStrategy(strategy)}
			<div class="space-y-2">
				<p class="font-medium text-sm flex items-center gap-2">
					<Zap class="h-4 w-4" />
					Negotiation Phases
				</p>
				<div class="space-y-0">
					{#each strategy.phaseStrategy!.slice(0, 4) as phase, i}
						<div class="flex gap-3">
							<div class="flex flex-col items-center">
								<div class="w-6 h-6 rounded-full bg-primary text-primary-foreground flex items-center justify-center text-xs font-bold">{i + 1}</div>
								{#if i < strategy.phaseStrategy!.length - 1 && i < 3}
									<div class="w-px flex-1 bg-border min-h-4"></div>
								{/if}
							</div>
							<div class="pb-3 flex-1">
								<p class="text-sm font-medium">{phase.phaseName || `Phase ${i + 1}`}</p>
								{#if phase.duration}
									<p class="text-xs text-muted-foreground">{phase.duration}</p>
								{/if}
								{#if phase.expectedOutcome}
									<p class="text-xs mt-0.5">{phase.expectedOutcome}</p>
								{/if}
							</div>
						</div>
					{/each}
				</div>
			</div>
		{/if}

		<!-- Key Talking Points -->
		{#if talkingPoints.length > 0}
			<div class="space-y-2">
				<p class="font-medium text-sm flex items-center gap-2">
					<MessageCircle class="h-4 w-4" />
					Key Talking Points
				</p>
				<ul class="space-y-1.5">
					{#each talkingPoints.slice(0, 5) as point}
						<li class="flex items-start gap-2 p-2 bg-muted/30 dark:bg-muted/20 rounded text-sm">
							<span class="text-primary font-bold">•</span>
							{point}
						</li>
					{/each}
				</ul>
			</div>
		{/if}

		<!-- Communication Strategy -->
		{#if hasCommunicationStrategy(strategy)}
			{@const comm = strategy.communicationStrategy!}
			<div class="p-3 bg-muted/30 dark:bg-muted/20 rounded-lg space-y-1.5">
				<p class="font-medium text-sm">Communication Tips</p>
				{#if comm.communicationStyle}
					<p class="text-xs"><span class="font-medium">Style:</span> {comm.communicationStyle}</p>
				{/if}
				{#if comm.keyMessages && comm.keyMessages.length > 0}
					<ul class="space-y-0.5">
						{#each comm.keyMessages.slice(0, 3) as msg}
							<li class="text-xs flex items-start gap-1.5">
								<span class="text-primary mt-px">•</span>
								{msg}
							</li>
						{/each}
					</ul>
				{/if}
			</div>
		{/if}

		<!-- Leverage Points -->
		{#if strategy.leveragePoints}
			{@const strengths = strategy.leveragePoints.buyerAdvantages ?? strategy.leveragePoints.strengths ?? []}
			{@const weaknesses = strategy.leveragePoints.weaknesses ?? []}
			{#if strengths.length > 0 || weaknesses.length > 0}
				<div class="grid grid-cols-2 gap-3">
					{#if strengths.length > 0}
						<div class="space-y-1.5">
							<p class="text-xs font-medium text-green-700 dark:text-green-400">Your Leverage</p>
							<ul class="space-y-1">
								{#each strengths.slice(0, 3) as strength}
									<li class="text-xs flex items-start gap-1">
										<span class="text-green-600 dark:text-green-400 font-bold">+</span>
										{strength}
									</li>
								{/each}
							</ul>
						</div>
					{/if}
					{#if weaknesses.length > 0}
						<div class="space-y-1.5">
							<p class="text-xs font-medium text-red-700 dark:text-red-400">Seller's Leverage</p>
							<ul class="space-y-1">
								{#each weaknesses.slice(0, 3) as weakness}
									<li class="text-xs flex items-start gap-1">
										<span class="text-red-600 dark:text-red-400 font-bold">-</span>
										{weakness}
									</li>
								{/each}
							</ul>
						</div>
					{/if}
				</div>
			{/if}
		{/if}

		<!-- Preparation Checklist (collapsible) -->
		{#if hasPreparation(strategy)}
			{@const prep = strategy.preparation!}
			<div class="space-y-2">
				<button type="button"
					class="w-full flex items-center justify-between font-medium text-sm"
					onclick={() => showPreparation = !showPreparation}
				>
					<span class="flex items-center gap-2">
						<FileText class="h-4 w-4" />
						Preparation Checklist
					</span>
					{#if showPreparation}
						<ChevronUp class="h-4 w-4" />
					{:else}
						<ChevronDown class="h-4 w-4" />
					{/if}
				</button>
				{#if showPreparation}
					<div class="space-y-2">
						{#if prep.questionsToAsk && prep.questionsToAsk.length > 0}
							{#each prep.questionsToAsk.slice(0, 3) as cat}
								{#if cat.questions && cat.questions.length > 0}
									<div class="text-xs">
										<p class="font-medium mb-0.5">{cat.category || 'Questions'}</p>
										<ul class="space-y-0.5 ml-3">
											{#each cat.questions.slice(0, 3) as q}
												<li class="text-muted-foreground">• {q}</li>
											{/each}
										</ul>
									</div>
								{/if}
							{/each}
						{/if}
						{#if prep.documentsToGather && prep.documentsToGather.length > 0}
							<div class="text-xs">
								<p class="font-medium mb-0.5">Documents to Gather</p>
								<ul class="space-y-0.5 ml-3">
									{#each prep.documentsToGather.slice(0, 4) as doc}
										<li class="text-muted-foreground">
											• {doc.document}
											{#if doc.urgency}
												<span class="text-[10px] ml-1 px-1 py-0.5 rounded bg-muted">{doc.urgency}</span>
											{/if}
										</li>
									{/each}
								</ul>
							</div>
						{/if}
					</div>
				{/if}
			</div>
		{/if}

		<!-- Risk & Contingencies (collapsible) -->
		{#if hasRiskMitigation(strategy)}
			{@const risk = strategy.riskMitigation!}
			<div class="space-y-2">
				<button type="button"
					class="w-full flex items-center justify-between font-medium text-sm"
					onclick={() => showRisks = !showRisks}
				>
					<span class="flex items-center gap-2">
						<AlertTriangle class="h-4 w-4" />
						Risk & Contingencies
					</span>
					{#if showRisks}
						<ChevronUp class="h-4 w-4" />
					{:else}
						<ChevronDown class="h-4 w-4" />
					{/if}
				</button>
				{#if showRisks}
					<div class="space-y-2">
						{#if risk.contingencies && risk.contingencies.length > 0}
							{#each risk.contingencies.slice(0, 3) as cont}
								<div class="text-xs p-2 bg-muted/30 rounded">
									<p class="font-medium">{cont.contingency}</p>
									{#if cont.purpose}
										<p class="text-muted-foreground mt-0.5">{cont.purpose}</p>
									{/if}
								</div>
							{/each}
						{/if}
						{#if risk.legalProtections && risk.legalProtections.length > 0}
							<div class="text-xs">
								<p class="font-medium mb-0.5">Legal Protections</p>
								<ul class="space-y-0.5 ml-3">
									{#each risk.legalProtections.slice(0, 4) as protection}
										<li class="text-muted-foreground">• {protection}</li>
									{/each}
								</ul>
							</div>
						{/if}
					</div>
				{/if}
			</div>
		{/if}

		<p class="text-xs text-muted-foreground text-right pt-2 border-t">
			Generated: {formatDate(strategy.analysisDate)}
		</p>
	</div>
{:else}
	<div class="flex flex-col items-center justify-center py-8 text-muted-foreground">
		<Handshake class="h-8 w-8 mb-2 opacity-40" />
		<p class="text-sm">No negotiation strategy available</p>
	</div>
{/if}
