<script lang="ts">
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { formatDate as formatDateUtil } from '$lib/utils/dateUtils';
	import { ShieldCheck, ShieldAlert, AlertTriangle, CheckCircle2, Info, ChevronDown, ChevronUp, XCircle, Clock, Search } from '@lucide/svelte';

	interface RedFlag {
		type?: string;
		category?: string;
		description?: string;
		severity?: string;
	}

	interface Recommendation {
		action?: string;
		priority?: string;
		description?: string;
	}

	interface FraudIndicator {
		type?: string;
		description?: string;
		severity?: string;
		confidence?: number;
		recommendedAction?: string;
		evidence?: string[];
	}

	interface ComponentScore {
		score: number;
		issues?: string[];
	}

	interface CompletedVerification {
		verificationType?: string;
		result?: string;
		confidence?: number;
		details?: string;
	}

	interface PendingVerification {
		verificationType?: string;
		reason?: string;
		expectedCompletion?: string;
	}

	interface FailedVerification {
		verificationType?: string;
		reason?: string;
		impact?: string;
	}

	interface VerificationResults {
		completedVerifications?: CompletedVerification[];
		pendingVerifications?: PendingVerification[];
		failedVerifications?: FailedVerification[];
		overallVerificationScore?: number;
	}

	interface MarketContext {
		marketConditions?: string;
		regionalConsiderations?: string[];
		seasonalFactors?: string[];
		competitiveContext?: string;
	}

	interface AuthenticityScore {
		authenticityScore: number;
		overallAssessment: string;
		redFlags?: RedFlag[];
		riskLevel: string;
		recommendations?: Recommendation[];
		confidence: number;
		analysisDate: string;
		fraudIndicators?: FraudIndicator[];
		authenticityBreakdown?: Record<string, ComponentScore>;
		verificationResults?: VerificationResults;
		marketContextAnalysis?: MarketContext;
		marketContext?: MarketContext;
	}

	interface Props {
		authenticity: AuthenticityScore | null;
		loading?: boolean;
	}

	let { authenticity, loading = false }: Props = $props();

	let expandedFlags = $state<Set<number>>(new Set());
	let showMarketContext = $state(false);

	const FLAG_TRUNCATE_LENGTH = 200;

	function stripMarkdown(text: string): string {
		return text
			.replace(/\*\*(.+?)\*\*/g, '$1')
			.replace(/\*(.+?)\*/g, '$1')
			.replace(/^[-*]\s+/gm, '')
			.replace(/`(.+?)`/g, '$1')
			.replace(/#{1,6}\s+/g, '')
			.trim();
	}

	function toggleFlag(index: number) {
		const next = new Set(expandedFlags);
		if (next.has(index)) {
			next.delete(index);
		} else {
			next.add(index);
		}
		expandedFlags = next;
	}

	function getFlagLabel(flag: RedFlag): string {
		return flag.type || flag.category || 'Warning';
	}

	function truncateText(text: string, maxLen: number): { text: string; truncated: boolean } {
		if (text.length <= maxLen) return { text, truncated: false };
		return { text: text.slice(0, maxLen).trimEnd() + '...', truncated: true };
	}

	const formatDate = (dateStr: string | null | undefined) => {
		const result = formatDateUtil(dateStr);
		return result === 'N/A' || result === 'Invalid date' ? 'Recent' : result;
	};

	const getScoreColor = (score: number) => {
		if (score >= 80) return 'text-green-600 dark:text-green-400';
		if (score >= 60) return 'text-yellow-600 dark:text-yellow-400';
		if (score >= 40) return 'text-orange-600 dark:text-orange-400';
		return 'text-red-600 dark:text-red-400';
	};

	const getScoreTrackColor = (score: number) => {
		if (score >= 80) return 'stroke-green-500';
		if (score >= 60) return 'stroke-yellow-500';
		if (score >= 40) return 'stroke-orange-500';
		return 'stroke-red-500';
	};

	const getScoreBarColor = (score: number) => {
		if (score >= 80) return 'bg-green-500';
		if (score >= 60) return 'bg-yellow-500';
		if (score >= 40) return 'bg-orange-500';
		return 'bg-red-500';
	};

	const getRiskBadgeVariant = (risk: string): 'default' | 'secondary' | 'destructive' | 'outline' => {
		switch (risk?.toLowerCase()) {
			case 'low':
				return 'default';
			case 'medium':
			case 'moderate':
				return 'secondary';
			case 'high':
			case 'critical':
				return 'destructive';
			default:
				return 'outline';
		}
	};

	const getSeverityColor = (severity: string | undefined) => {
		switch (severity?.toLowerCase()) {
			case 'high':
			case 'critical':
				return 'text-red-700 dark:text-red-300 bg-red-50 dark:bg-red-950/40 border-red-200 dark:border-red-800';
			case 'medium':
			case 'moderate':
				return 'text-yellow-700 dark:text-yellow-300 bg-yellow-50 dark:bg-yellow-950/40 border-yellow-200 dark:border-yellow-800';
			case 'low':
				return 'text-blue-700 dark:text-blue-300 bg-blue-50 dark:bg-blue-950/40 border-blue-200 dark:border-blue-800';
			default:
				return 'text-muted-foreground bg-muted/50 border-border';
		}
	};

	function hasBreakdownData(authenticity: AuthenticityScore): boolean {
		const bd = authenticity.authenticityBreakdown;
		return !!bd && Object.keys(bd).length > 0;
	}

	function hasFraudIndicators(authenticity: AuthenticityScore): boolean {
		return !!authenticity.fraudIndicators && authenticity.fraudIndicators.length > 0;
	}

	function hasVerificationData(v: VerificationResults | undefined): boolean {
		if (!v) return false;
		return (v.completedVerifications && v.completedVerifications.length > 0) ||
			(v.pendingVerifications && v.pendingVerifications.length > 0) ||
			(v.failedVerifications && v.failedVerifications.length > 0) || false;
	}

	function hasMarketContext(authenticity: AuthenticityScore): boolean {
		const mc = authenticity.marketContextAnalysis || authenticity.marketContext;
		if (!mc) return false;
		return !!mc.marketConditions || (mc.regionalConsiderations && mc.regionalConsiderations.length > 0) ||
			(mc.seasonalFactors && mc.seasonalFactors.length > 0) || false;
	}

	function capitalize(text: string): string {
		return text.charAt(0).toUpperCase() + text.slice(1);
	}
</script>

{#if loading}
	<!-- Skeleton loader -->
	<div class="space-y-4 animate-pulse">
		<div class="flex justify-center">
			<div class="w-24 h-24 rounded-full bg-muted"></div>
		</div>
		<div class="h-4 bg-muted rounded w-3/4 mx-auto"></div>
		<div class="h-3 bg-muted rounded w-1/2 mx-auto"></div>
		<div class="space-y-2 mt-4">
			<div class="h-12 bg-muted rounded"></div>
			<div class="h-12 bg-muted rounded"></div>
		</div>
	</div>
{:else if authenticity}
	<div class="space-y-4">
		<!-- Score Circle + Risk Badge -->
		<div class="flex items-start justify-between">
			<div class="flex items-center gap-4">
				<!-- Circular score indicator -->
				<div class="relative w-20 h-20 flex-shrink-0">
					<svg class="w-20 h-20 -rotate-90" viewBox="0 0 72 72">
						<circle cx="36" cy="36" r="30" fill="none" stroke-width="6" class="stroke-muted" />
						<circle
							cx="36" cy="36" r="30" fill="none" stroke-width="6"
							stroke-linecap="round"
							class={getScoreTrackColor(authenticity.authenticityScore)}
							stroke-dasharray={`${(authenticity.authenticityScore / 100) * 188.5} 188.5`}
						/>
					</svg>
					<div class="absolute inset-0 flex items-center justify-center">
						<span class="text-lg font-bold {getScoreColor(authenticity.authenticityScore)}">{authenticity.authenticityScore}</span>
					</div>
				</div>
				<div>
					<p class="font-medium">{stripMarkdown(authenticity.overallAssessment || 'Assessment complete')}</p>
					<p class="text-sm text-muted-foreground">Authenticity Score</p>
				</div>
			</div>
			<Badge variant={getRiskBadgeVariant(authenticity.riskLevel)}>
				{authenticity.riskLevel} Risk
			</Badge>
		</div>

		<!-- Risk Meter Bar -->
		<div class="space-y-1.5">
			<div class="flex justify-between text-sm">
				<span class="text-muted-foreground">Risk Level</span>
				<span class="font-medium">{authenticity.riskLevel}</span>
			</div>
			<div class="h-2 bg-muted rounded-full overflow-hidden">
				<div
					class="h-full transition-all duration-500 rounded-full {authenticity.authenticityScore >= 80 ? 'bg-green-500' : authenticity.authenticityScore >= 60 ? 'bg-yellow-500' : authenticity.authenticityScore >= 40 ? 'bg-orange-500' : 'bg-red-500'}"
					style="width: {authenticity.authenticityScore}%"
				></div>
			</div>
		</div>

		<!-- Authenticity Breakdown -->
		{#if hasBreakdownData(authenticity)}
			{@const breakdown = authenticity.authenticityBreakdown!}
			<div class="space-y-2">
				<p class="font-medium text-sm flex items-center gap-2">
					<Search class="h-4 w-4" />
					Authenticity Breakdown
				</p>
				<div class="grid grid-cols-2 gap-2">
					{#each Object.entries(breakdown) as [key, comp]}
						<div class="p-2 rounded-lg border bg-muted/20">
							<div class="flex items-center justify-between mb-1">
								<span class="text-xs font-medium">{capitalize(key)}</span>
								<span class="text-xs font-bold {getScoreColor(comp.score)}">{comp.score}</span>
							</div>
							<div class="h-1.5 bg-muted rounded-full overflow-hidden">
								<div class="h-full rounded-full {getScoreBarColor(comp.score)}" style="width: {comp.score}%"></div>
							</div>
							{#if comp.issues && comp.issues.length > 0}
								<p class="text-[10px] text-muted-foreground mt-1 truncate">{comp.issues[0]}</p>
							{/if}
						</div>
					{/each}
				</div>
			</div>
		{/if}

		<!-- Fraud Indicators -->
		{#if hasFraudIndicators(authenticity)}
			<div class="space-y-2">
				<p class="font-medium flex items-center gap-2 text-sm">
					<ShieldAlert class="h-4 w-4 text-red-600 dark:text-red-400" />
					Fraud Indicators ({authenticity.fraudIndicators!.length})
				</p>
				<div class="space-y-2">
					{#each authenticity.fraudIndicators!.slice(0, 4) as indicator}
						<div class="p-2.5 rounded-lg border {getSeverityColor(indicator.severity)}">
							<div class="flex items-start justify-between gap-2">
								<span class="text-sm font-medium">{indicator.type || 'Indicator'}</span>
								<div class="flex items-center gap-1.5 flex-shrink-0">
									{#if indicator.severity}
										<Badge variant="outline" class="text-xs">{indicator.severity}</Badge>
									{/if}
									{#if indicator.confidence && indicator.confidence > 0}
										<span class="text-xs opacity-70">{indicator.confidence}%</span>
									{/if}
								</div>
							</div>
							{#if indicator.description}
								<p class="text-xs mt-1 leading-relaxed">{stripMarkdown(indicator.description)}</p>
							{/if}
							{#if indicator.evidence && indicator.evidence.length > 0}
								<div class="mt-1.5 flex flex-wrap gap-1">
									{#each indicator.evidence.slice(0, 3) as ev}
										<span class="text-[10px] px-1.5 py-0.5 rounded-full bg-black/5 dark:bg-white/5">{stripMarkdown(ev)}</span>
									{/each}
								</div>
							{/if}
						</div>
					{/each}
				</div>
			</div>
		{/if}

		<!-- Red Flags -->
		{#if authenticity.redFlags && authenticity.redFlags.length > 0}
			<div class="space-y-2">
				<p class="font-medium flex items-center gap-2 text-red-600 dark:text-red-400">
					<AlertTriangle class="h-4 w-4" />
					Red Flags ({authenticity.redFlags.length})
				</p>
				<div class="space-y-2">
					{#each authenticity.redFlags.slice(0, 4) as flag, i}
						{@const label = getFlagLabel(flag)}
						{@const desc = stripMarkdown(flag.description || '')}
						{@const { text: displayText, truncated } = truncateText(desc, FLAG_TRUNCATE_LENGTH)}
						{@const isExpanded = expandedFlags.has(i)}
						<div class="p-2.5 rounded-lg border {getSeverityColor(flag.severity)}">
							<div class="flex items-start justify-between gap-2">
								<span class="text-sm font-medium">{label}</span>
								{#if flag.severity}
									<Badge variant="outline" class="text-xs flex-shrink-0">{flag.severity}</Badge>
								{/if}
							</div>
							{#if desc}
								<p class="text-xs mt-1.5 leading-relaxed">
									{isExpanded ? desc : displayText}
								</p>
								{#if truncated}
									<button type="button"
										class="text-xs mt-1 flex items-center gap-0.5 font-medium text-primary hover:underline"
										onclick={() => toggleFlag(i)}
									>
										{#if isExpanded}
											<ChevronUp class="h-3 w-3" /> Show less
										{:else}
											<ChevronDown class="h-3 w-3" /> Show more
										{/if}
									</button>
								{/if}
							{/if}
						</div>
					{/each}
				</div>
			</div>
		{:else}
			<div class="flex items-center gap-2 p-3 bg-green-50 dark:bg-green-950/30 text-green-700 dark:text-green-400 rounded-lg border border-green-200 dark:border-green-800">
				<CheckCircle2 class="h-5 w-5" />
				<span class="text-sm font-medium">No red flags detected</span>
			</div>
		{/if}

		<!-- Verification Results -->
		{#if hasVerificationData(authenticity.verificationResults)}
			{@const vr = authenticity.verificationResults!}
			<div class="space-y-2">
				<p class="font-medium text-sm flex items-center gap-2">
					<CheckCircle2 class="h-4 w-4" />
					Verification Results
				</p>
				<div class="space-y-1">
					{#if vr.completedVerifications}
						{#each vr.completedVerifications as v}
							<div class="flex items-center gap-2 text-xs p-1.5 rounded bg-green-50 dark:bg-green-950/20">
								<CheckCircle2 class="h-3.5 w-3.5 text-green-600 dark:text-green-400 flex-shrink-0" />
								<span class="font-medium">{v.verificationType}</span>
								{#if v.result}
									<span class="text-muted-foreground">— {stripMarkdown(v.result)}</span>
								{/if}
							</div>
						{/each}
					{/if}
					{#if vr.pendingVerifications}
						{#each vr.pendingVerifications as v}
							<div class="flex items-center gap-2 text-xs p-1.5 rounded bg-yellow-50 dark:bg-yellow-950/20">
								<Clock class="h-3.5 w-3.5 text-yellow-600 dark:text-yellow-400 flex-shrink-0" />
								<span class="font-medium">{v.verificationType}</span>
								{#if v.reason}
									<span class="text-muted-foreground">— {stripMarkdown(v.reason)}</span>
								{/if}
							</div>
						{/each}
					{/if}
					{#if vr.failedVerifications}
						{#each vr.failedVerifications as v}
							<div class="flex items-center gap-2 text-xs p-1.5 rounded bg-red-50 dark:bg-red-950/20">
								<XCircle class="h-3.5 w-3.5 text-red-600 dark:text-red-400 flex-shrink-0" />
								<span class="font-medium">{v.verificationType}</span>
								{#if v.reason}
									<span class="text-muted-foreground">— {stripMarkdown(v.reason)}</span>
								{/if}
							</div>
						{/each}
					{/if}
				</div>
			</div>
		{/if}

		<!-- Recommendations -->
		{#if authenticity.recommendations && authenticity.recommendations.length > 0}
			<div class="space-y-2">
				<p class="font-medium flex items-center gap-2">
					<Info class="h-4 w-4" />
					Recommendations
				</p>
				<ul class="space-y-1">
					{#each authenticity.recommendations.slice(0, 4) as rec}
						<li class="flex items-start gap-2 text-sm p-2 bg-muted/50 rounded">
							<CheckCircle2 class="h-4 w-4 text-blue-600 dark:text-blue-400 mt-0.5 flex-shrink-0" />
							<span>{stripMarkdown(rec.action || rec.description || JSON.stringify(rec))}</span>
						</li>
					{/each}
				</ul>
			</div>
		{/if}

		<!-- Market Context -->
		{#if hasMarketContext(authenticity)}
			{@const mc = authenticity.marketContextAnalysis || authenticity.marketContext}
			<div class="space-y-2">
				<button type="button"
					class="w-full flex items-center justify-between font-medium text-sm"
					onclick={() => showMarketContext = !showMarketContext}
				>
					<span class="flex items-center gap-2">Market Context</span>
					{#if showMarketContext}
						<ChevronUp class="h-4 w-4" />
					{:else}
						<ChevronDown class="h-4 w-4" />
					{/if}
				</button>
				{#if showMarketContext && mc}
					<div class="space-y-1.5 text-xs p-2.5 bg-muted/30 rounded-lg">
						{#if mc.marketConditions}
							<p><span class="font-medium">Conditions:</span> {stripMarkdown(mc.marketConditions)}</p>
						{/if}
						{#if mc.regionalConsiderations && mc.regionalConsiderations.length > 0}
							<p><span class="font-medium">Regional:</span> {mc.regionalConsiderations.map(r => stripMarkdown(r)).join(', ')}</p>
						{/if}
						{#if mc.seasonalFactors && mc.seasonalFactors.length > 0}
							<p><span class="font-medium">Seasonal:</span> {mc.seasonalFactors.map(s => stripMarkdown(s)).join(', ')}</p>
						{/if}
						{#if mc.competitiveContext}
							<p><span class="font-medium">Competition:</span> {stripMarkdown(mc.competitiveContext)}</p>
						{/if}
					</div>
				{/if}
			</div>
		{/if}

		<div class="flex items-center justify-between text-xs text-muted-foreground pt-2 border-t">
			<span>Confidence: {authenticity.confidence}%</span>
			<span>{formatDate(authenticity.analysisDate)}</span>
		</div>
	</div>
{:else}
	<div class="flex flex-col items-center justify-center py-8 text-muted-foreground">
		<ShieldCheck class="h-8 w-8 mb-2 opacity-40" />
		<p class="text-sm">No authenticity data available</p>
	</div>
{/if}
