<script lang="ts">
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { formatDate as formatDateUtil } from '$lib/utils/dateUtils';
	import { formatCurrency } from '$lib/utils/boat';
	import { AlertTriangle, CheckCircle, Wrench, AlertCircle, DollarSign, Clock, Calendar, ChevronDown, ChevronUp } from '@lucide/svelte';

	interface ConditionDetail {
		overallRating?: string;
		rating?: string;
		issues?: string[];
		structuralIntegrity?: number;
		cosmeticCondition?: number;
		sailsCondition?: number;
		riggingCondition?: number;
		mechanicalCondition?: number;
		hoursEstimate?: string;
		functionality?: number;
		modernization?: number;
		osmosisRisk?: string;
		electrical?: string;
		plumbing?: string;
		estimatedRepairCost?: number;
		estimatedReplacementCost?: number;
		estimatedUpgradeCost?: number;
		estimatedCost?: number;
		estimatedSystemsCost?: number;
	}

	interface MaintenanceTask {
		task: string;
		estimatedCost: number;
		urgency?: string;
		description?: string;
	}

	interface MaintenanceSchedule {
		immediate?: MaintenanceTask[];
		within6Months?: MaintenanceTask[];
		within1Year?: MaintenanceTask[];
		totalEstimatedCost?: number;
	}

	interface ConditionAnalysis {
		overallCondition: string;
		conditionScore: number;
		hullCondition?: ConditionDetail;
		sailsRigging?: ConditionDetail;
		engineCondition?: ConditionDetail;
		electronics?: ConditionDetail;
		interior?: ConditionDetail;
		systems?: ConditionDetail;
		estimatedMaintenanceCost: number;
		estimatedUpgradeCost: number;
		redFlags?: string[];
		hiddenCosts?: string[];
		negotiationPoints?: string[];
		inspectionRecommendations?: string[];
		maintenanceSchedule?: MaintenanceSchedule;
		dealQuality?: string;
		priceAdjustmentRecommendation?: number;
		confidenceScore: number;
		analysisDate: string;
	}

	interface Props {
		analysis: ConditionAnalysis | null;
		loading?: boolean;
	}

	let { analysis, loading = false }: Props = $props();

	let showMaintenanceDetails = $state(false);

	const getScoreColor = (score: number) => {
		if (score >= 80) return 'text-green-600 dark:text-green-400';
		if (score >= 60) return 'text-yellow-600 dark:text-yellow-400';
		if (score >= 40) return 'text-orange-600 dark:text-orange-400';
		return 'text-red-600 dark:text-red-400';
	};

	const getScoreBadgeVariant = (score: number): 'default' | 'secondary' | 'destructive' | 'outline' => {
		if (score >= 80) return 'default';
		if (score >= 60) return 'secondary';
		return 'destructive';
	};

	const getScoreBarColor = (score: number) => {
		if (score >= 80) return 'bg-green-500';
		if (score >= 60) return 'bg-yellow-500';
		if (score >= 40) return 'bg-orange-500';
		return 'bg-red-500';
	};

	const getRating = (detail: ConditionDetail | undefined): string | null => {
		const rating = detail?.overallRating || detail?.rating;
		if (!rating || rating.toLowerCase() === 'unknown' || rating.toLowerCase() === 'n/a') return null;
		return rating;
	};

	const getRatingColor = (rating: string): string => {
		const lower = rating.toLowerCase();
		if (lower.includes('excellent') || lower.includes('good'))
			return 'text-green-700 dark:text-green-400 bg-green-50 dark:bg-green-950/30 border-green-200 dark:border-green-800';
		if (lower.includes('fair') || lower.includes('average'))
			return 'text-yellow-700 dark:text-yellow-400 bg-yellow-50 dark:bg-yellow-950/30 border-yellow-200 dark:border-yellow-800';
		if (lower.includes('poor') || lower.includes('bad'))
			return 'text-red-700 dark:text-red-400 bg-red-50 dark:bg-red-950/30 border-red-200 dark:border-red-800';
		return 'bg-muted/50 border-border';
	};

	const getConditionBadge = (condition: string): { color: string; variant: 'default' | 'secondary' | 'destructive' | 'outline' } => {
		const lower = condition.toLowerCase();
		if (lower.includes('excellent')) return { color: 'text-green-600 dark:text-green-400', variant: 'default' };
		if (lower.includes('good')) return { color: 'text-green-600 dark:text-green-400', variant: 'default' };
		if (lower.includes('fair') || lower.includes('average')) return { color: 'text-yellow-600 dark:text-yellow-400', variant: 'secondary' };
		if (lower.includes('poor') || lower.includes('bad')) return { color: 'text-red-600 dark:text-red-400', variant: 'destructive' };
		return { color: 'text-muted-foreground', variant: 'outline' };
	};

	interface SubScore {
		label: string;
		value: number;
	}

	function getSubScores(detail: ConditionDetail | undefined): SubScore[] {
		if (!detail) return [];
		const scores: SubScore[] = [];
		if (detail.structuralIntegrity && detail.structuralIntegrity > 0) scores.push({ label: 'Structural', value: detail.structuralIntegrity });
		if (detail.cosmeticCondition && detail.cosmeticCondition > 0) scores.push({ label: 'Cosmetic', value: detail.cosmeticCondition });
		if (detail.sailsCondition && detail.sailsCondition > 0) scores.push({ label: 'Sails', value: detail.sailsCondition });
		if (detail.riggingCondition && detail.riggingCondition > 0) scores.push({ label: 'Rigging', value: detail.riggingCondition });
		if (detail.mechanicalCondition && detail.mechanicalCondition > 0) scores.push({ label: 'Mechanical', value: detail.mechanicalCondition });
		if (detail.functionality && detail.functionality > 0) scores.push({ label: 'Functionality', value: detail.functionality });
		if (detail.modernization && detail.modernization > 0) scores.push({ label: 'Modernization', value: detail.modernization });
		return scores;
	}

	function getComponentCost(detail: ConditionDetail | undefined): number {
		if (!detail) return 0;
		return (detail.estimatedRepairCost || 0) + (detail.estimatedReplacementCost || 0) +
			(detail.estimatedUpgradeCost || 0) + (detail.estimatedCost || 0) + (detail.estimatedSystemsCost || 0);
	}

	function getSubScoreBarColor(value: number): string {
		// value is 0-10
		if (value >= 8) return 'bg-green-500';
		if (value >= 6) return 'bg-yellow-500';
		if (value >= 4) return 'bg-orange-500';
		return 'bg-red-500';
	}

	interface ComponentEntry {
		label: string;
		detail: ConditionDetail | undefined;
	}

	function getComponents(a: ConditionAnalysis): ComponentEntry[] {
		return [
			{ label: 'Hull', detail: a.hullCondition },
			{ label: 'Sails & Rigging', detail: a.sailsRigging },
			{ label: 'Engine', detail: a.engineCondition },
			{ label: 'Electronics', detail: a.electronics },
			{ label: 'Interior', detail: a.interior },
			{ label: 'Systems', detail: a.systems }
		];
	}

	function hasValidComponents(a: ConditionAnalysis): boolean {
		return getComponents(a).some((c) => getRating(c.detail) !== null);
	}

	function hasMaintenanceSchedule(schedule: MaintenanceSchedule | undefined): boolean {
		if (!schedule) return false;
		return (schedule.immediate && schedule.immediate.length > 0) ||
			(schedule.within6Months && schedule.within6Months.length > 0) ||
			(schedule.within1Year && schedule.within1Year.length > 0) || false;
	}

	const formatDate = (dateStr: string | null | undefined) => {
		const result = formatDateUtil(dateStr);
		return result === 'N/A' || result === 'Invalid date' ? 'Recent' : result;
	};
</script>

{#if loading}
	<!-- Skeleton loader -->
	<div class="space-y-4 animate-pulse">
		<div class="text-center p-4">
			<div class="h-8 bg-muted rounded w-32 mx-auto"></div>
			<div class="h-3 bg-muted rounded w-24 mx-auto mt-2"></div>
		</div>
		<div class="grid grid-cols-2 gap-3">
			{#each [1, 2, 3, 4] as _}
				<div class="p-3 border rounded-lg">
					<div class="h-3 bg-muted rounded w-16 mb-2"></div>
					<div class="h-5 bg-muted rounded w-20"></div>
				</div>
			{/each}
		</div>
		<div class="grid grid-cols-2 gap-4 p-4">
			<div class="h-12 bg-muted rounded"></div>
			<div class="h-12 bg-muted rounded"></div>
		</div>
	</div>
{:else if analysis}
	{@const condBadge = getConditionBadge(analysis.overallCondition)}
	<div class="space-y-4">
		<!-- Overall Condition Header -->
		<div class="flex items-center justify-between">
			<div class="flex items-center gap-3">
				<div>
					<div class="flex items-center gap-2">
						<Badge variant={condBadge.variant} class="text-sm px-3 py-1">
							{analysis.overallCondition}
						</Badge>
						{#if analysis.dealQuality}
							<Badge variant="outline" class="text-xs">
								{analysis.dealQuality} Deal
							</Badge>
						{/if}
					</div>
					<p class="text-sm text-muted-foreground mt-1">
						Confidence: {analysis.confidenceScore}%
					</p>
				</div>
			</div>
			<div class="text-right">
				<p class="text-2xl font-bold {getScoreColor(analysis.conditionScore)}">
					{analysis.conditionScore}
				</p>
				<p class="text-xs text-muted-foreground">/100</p>
			</div>
		</div>

		<!-- Score Bar -->
		<div class="h-2 bg-muted rounded-full overflow-hidden">
			<div
				class="h-full transition-all duration-500 rounded-full {getScoreBarColor(analysis.conditionScore)}"
				style="width: {analysis.conditionScore}%"
			></div>
		</div>

		<!-- Component Ratings Grid -->
		{#if hasValidComponents(analysis)}
			<div class="grid grid-cols-2 4xl:grid-cols-3 gap-2.5">
				{#each getComponents(analysis) as component}
					{@const rating = getRating(component.detail)}
					{@const subScores = getSubScores(component.detail)}
					{@const cost = getComponentCost(component.detail)}
					{#if rating}
						<div class="p-2.5 border rounded-lg {getRatingColor(rating)}">
							<div class="flex items-center justify-between">
								<p class="text-xs font-medium opacity-70">{component.label}</p>
								{#if cost > 0}
									<span class="text-xs opacity-60">{formatCurrency(cost)}</span>
								{/if}
							</div>
							<p class="text-sm font-semibold mt-0.5">{rating}</p>
							<!-- Sub-scores as mini bars -->
							{#if subScores.length > 0}
								<div class="mt-1.5 space-y-1">
									{#each subScores as sub}
										<div class="flex items-center gap-1.5">
											<span class="text-[10px] w-16 truncate opacity-70">{sub.label}</span>
											<div class="flex-1 h-1.5 bg-black/10 dark:bg-white/10 rounded-full overflow-hidden">
												<div class="h-full rounded-full {getSubScoreBarColor(sub.value)}" style="width: {sub.value * 10}%"></div>
											</div>
											<span class="text-[10px] font-medium w-6 text-right">{sub.value}/10</span>
										</div>
									{/each}
								</div>
							{/if}
							<!-- Component issues as pills -->
							{#if component.detail?.issues && component.detail.issues.length > 0}
								<div class="flex flex-wrap gap-1 mt-1.5">
									{#each component.detail.issues.slice(0, 2) as issue}
										<span class="text-[10px] px-1.5 py-0.5 rounded-full bg-black/5 dark:bg-white/5 truncate max-w-full">{issue}</span>
									{/each}
								</div>
							{/if}
						</div>
					{/if}
				{/each}
			</div>
		{:else if loading}
			<p class="text-sm text-muted-foreground italic p-3 bg-muted/30 rounded-lg">
				Loading component details…
			</p>
		{:else}
			<p class="text-sm text-muted-foreground italic p-3 bg-muted/30 rounded-lg">
				Component breakdown could not be extracted from this analysis. Try regenerating from the section header.
			</p>
		{/if}

		<!-- Maintenance Schedule -->
		{#if hasMaintenanceSchedule(analysis.maintenanceSchedule)}
			{@const schedule = analysis.maintenanceSchedule!}
			<div class="space-y-2">
				<button type="button"
					class="w-full flex items-center justify-between font-medium text-sm"
					onclick={() => showMaintenanceDetails = !showMaintenanceDetails}
				>
					<span class="flex items-center gap-2">
						<Calendar class="h-4 w-4" />
						Maintenance Schedule
						{#if schedule.totalEstimatedCost && schedule.totalEstimatedCost > 0}
							<span class="text-xs text-muted-foreground font-normal">({formatCurrency(schedule.totalEstimatedCost)} total)</span>
						{/if}
					</span>
					{#if showMaintenanceDetails}
						<ChevronUp class="h-4 w-4" />
					{:else}
						<ChevronDown class="h-4 w-4" />
					{/if}
				</button>
				{#if showMaintenanceDetails}
					<div class="space-y-2">
						{#if schedule.immediate && schedule.immediate.length > 0}
							<div class="space-y-1">
								<p class="text-xs font-medium text-red-600 dark:text-red-400 flex items-center gap-1">
									<AlertCircle class="h-3 w-3" /> Immediate
								</p>
								{#each schedule.immediate as task}
									<div class="flex items-center justify-between text-xs p-1.5 bg-red-50 dark:bg-red-950/20 rounded border border-red-200 dark:border-red-800/50">
										<span>{task.task}</span>
										{#if task.estimatedCost > 0}
											<span class="font-medium">{formatCurrency(task.estimatedCost)}</span>
										{/if}
									</div>
								{/each}
							</div>
						{/if}
						{#if schedule.within6Months && schedule.within6Months.length > 0}
							<div class="space-y-1">
								<p class="text-xs font-medium text-yellow-600 dark:text-yellow-400 flex items-center gap-1">
									<Clock class="h-3 w-3" /> Within 6 Months
								</p>
								{#each schedule.within6Months as task}
									<div class="flex items-center justify-between text-xs p-1.5 bg-yellow-50 dark:bg-yellow-950/20 rounded border border-yellow-200 dark:border-yellow-800/50">
										<span>{task.task}</span>
										{#if task.estimatedCost > 0}
											<span class="font-medium">{formatCurrency(task.estimatedCost)}</span>
										{/if}
									</div>
								{/each}
							</div>
						{/if}
						{#if schedule.within1Year && schedule.within1Year.length > 0}
							<div class="space-y-1">
								<p class="text-xs font-medium text-green-600 dark:text-green-400 flex items-center gap-1">
									<CheckCircle class="h-3 w-3" /> Within 1 Year
								</p>
								{#each schedule.within1Year as task}
									<div class="flex items-center justify-between text-xs p-1.5 bg-green-50 dark:bg-green-950/20 rounded border border-green-200 dark:border-green-800/50">
										<span>{task.task}</span>
										{#if task.estimatedCost > 0}
											<span class="font-medium">{formatCurrency(task.estimatedCost)}</span>
										{/if}
									</div>
								{/each}
							</div>
						{/if}
					</div>
				{/if}
			</div>
		{/if}

		<!-- Estimated Costs -->
		{#if analysis.estimatedMaintenanceCost > 0 || analysis.estimatedUpgradeCost > 0}
			<div class="grid grid-cols-2 gap-4 p-3 bg-muted/30 dark:bg-muted/20 rounded-lg">
				{#if analysis.estimatedMaintenanceCost > 0}
					<div>
						<p class="text-xs text-muted-foreground">Maintenance Est.</p>
						<p class="text-lg font-bold">{formatCurrency(analysis.estimatedMaintenanceCost)}</p>
					</div>
				{/if}
				{#if analysis.estimatedUpgradeCost > 0}
					<div>
						<p class="text-xs text-muted-foreground">Upgrade Est.</p>
						<p class="text-lg font-bold">{formatCurrency(analysis.estimatedUpgradeCost)}</p>
					</div>
				{/if}
			</div>
		{/if}

		<!-- Price Adjustment Recommendation -->
		{#if analysis.priceAdjustmentRecommendation && analysis.priceAdjustmentRecommendation !== 0}
			<div class="flex items-center gap-2 p-2.5 rounded-lg border {analysis.priceAdjustmentRecommendation < 0 ? 'bg-green-50 dark:bg-green-950/20 border-green-200 dark:border-green-800' : 'bg-red-50 dark:bg-red-950/20 border-red-200 dark:border-red-800'}">
				<DollarSign class="h-4 w-4 flex-shrink-0" />
				<span class="text-sm font-medium">
					Suggested Price Adjustment: {formatCurrency(analysis.priceAdjustmentRecommendation)}
				</span>
			</div>
		{/if}

		<!-- Hidden Costs -->
		{#if analysis.hiddenCosts && analysis.hiddenCosts.length > 0}
			<div class="space-y-2">
				<p class="font-medium flex items-center gap-2 text-sm">
					<DollarSign class="h-4 w-4 text-orange-600 dark:text-orange-400" />
					Hidden Costs ({analysis.hiddenCosts.length})
				</p>
				<ul class="space-y-1">
					{#each analysis.hiddenCosts as cost}
						<li class="flex items-start gap-2 text-sm text-orange-700 dark:text-orange-400">
							<span class="mt-0.5 flex-shrink-0">$</span>
							{cost}
						</li>
					{/each}
				</ul>
			</div>
		{/if}

		<!-- Red Flags -->
		{#if analysis.redFlags && analysis.redFlags.length > 0}
			<div class="space-y-2">
				<p class="font-medium flex items-center gap-2 text-red-600 dark:text-red-400">
					<AlertTriangle class="h-4 w-4" />
					Red Flags ({analysis.redFlags.length})
				</p>
				<ul class="space-y-1">
					{#each analysis.redFlags as flag}
						<li class="flex items-start gap-2 text-sm text-red-700 dark:text-red-400">
							<AlertCircle class="h-4 w-4 mt-0.5 flex-shrink-0" />
							{flag}
						</li>
					{/each}
				</ul>
			</div>
		{/if}

		<!-- Negotiation Points -->
		{#if analysis.negotiationPoints && analysis.negotiationPoints.length > 0}
			<div class="space-y-2">
				<p class="font-medium text-sm flex items-center gap-2">
					<Wrench class="h-4 w-4 text-blue-600 dark:text-blue-400" />
					Negotiation Points
				</p>
				<ul class="space-y-1">
					{#each analysis.negotiationPoints.slice(0, 5) as point}
						<li class="flex items-start gap-2 text-sm">
							<span class="text-blue-600 dark:text-blue-400">•</span>
							{point}
						</li>
					{/each}
				</ul>
			</div>
		{/if}

		<!-- Inspection Recommendations -->
		{#if analysis.inspectionRecommendations && analysis.inspectionRecommendations.length > 0}
			<div class="space-y-2">
				<p class="font-medium flex items-center gap-2">
					<CheckCircle class="h-4 w-4 text-green-600 dark:text-green-400" />
					Inspection Recommendations
				</p>
				<ul class="space-y-1">
					{#each analysis.inspectionRecommendations.slice(0, 5) as rec}
						<li class="flex items-start gap-2 text-sm">
							<span class="text-green-600 dark:text-green-400">•</span>
							{rec}
						</li>
					{/each}
				</ul>
			</div>
		{/if}

		<p class="text-xs text-muted-foreground text-right">
			Analyzed: {formatDate(analysis.analysisDate)}
		</p>
	</div>
{:else}
	<div class="flex flex-col items-center justify-center py-8 text-muted-foreground">
		<Wrench class="h-8 w-8 mb-2 opacity-40" />
		<p class="text-sm">No condition analysis available</p>
	</div>
{/if}
