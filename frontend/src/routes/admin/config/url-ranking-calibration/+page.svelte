<script lang="ts">
	import { onMount } from 'svelte';
	import { AdminPage } from '$lib/components/admin/shell';
	import * as Card from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import type { UrlClassificationPatternDto } from '$lib/api/urlClassification';
	import { RefreshCw, Target } from '@lucide/svelte';

	let patterns = $state<UrlClassificationPatternDto[]>([]);
	let loading = $state(false);

	const scoreBuckets = $derived.by(() => {
		const buckets: Record<string, { count: number; approvals: number; rejections: number }> = {};
		const bucketNames = ['0.9-1.0', '0.7-0.9', '0.5-0.7', '0.3-0.5', '0.1-0.3', '0.0-0.1'];
		bucketNames.forEach((b) => (buckets[b] = { count: 0, approvals: 0, rejections: 0 }));
		for (const p of patterns) {
			let bucket = '0.0-0.1';
			if (p.scoreEma >= 0.9) bucket = '0.9-1.0';
			else if (p.scoreEma >= 0.7) bucket = '0.7-0.9';
			else if (p.scoreEma >= 0.5) bucket = '0.5-0.7';
			else if (p.scoreEma >= 0.3) bucket = '0.3-0.5';
			else if (p.scoreEma >= 0.1) bucket = '0.1-0.3';
			buckets[bucket].count++;
			buckets[bucket].approvals += p.positiveOutcomes;
			buckets[bucket].rejections += p.negativeOutcomes;
		}
		return Object.entries(buckets).map(([range, data]) => ({
			range,
			count: data.count,
			approvals: data.approvals,
			rejections: data.rejections,
			approvalRate:
				data.approvals + data.rejections > 0
					? data.approvals / (data.approvals + data.rejections)
					: null
		}));
	});

	const stats = $derived.by(() => {
		const total = patterns.length;
		const blacklisted = patterns.filter((p) => p.isBlacklisted).length;
		const userOverrides = patterns.filter((p) => p.isUserOverride).length;
		const totalObs = patterns.reduce((s, p) => s + p.supportCount, 0);
		const categories = patterns.reduce(
			(acc, p) => {
				acc[p.category] = (acc[p.category] || 0) + 1;
				return acc;
			},
			{} as Record<string, number>
		);
		const domains = new Set(patterns.map((p) => p.domain)).size;
		return { total, blacklisted, userOverrides, totalObs, categories, domains };
	});

	const topTemplates = $derived.by(() => {
		return [...patterns]
			.sort((a, b) => b.supportCount - a.supportCount)
			.slice(0, 20)
			.map((p) => ({
				domain: p.domain,
				template: p.template,
				category: p.category,
				scoreEma: p.scoreEma,
				confidence: p.confidence,
				support: p.supportCount,
				positiveRate:
					p.supportCount > 0 ? p.positiveOutcomes / p.supportCount : null,
				isBlacklisted: p.isBlacklisted
			}));
	});

	onMount(() => {
		loadPatterns();
	});

	async function loadPatterns() {
		loading = true;
		try {
			const response = await apiService.get<UrlClassificationPatternDto[] | { items: UrlClassificationPatternDto[] }>(
				'/api/url-classification/patterns'
			);
			if (response.success && response.data) {
				const raw = response.data as unknown;
				patterns = Array.isArray(raw)
					? (raw as UrlClassificationPatternDto[])
					: ((raw as { items?: UrlClassificationPatternDto[] })?.items ?? []);
			}
		} catch (err) {
			notifications.add({
				title: 'Load failed',
				message: 'Could not load URL classification patterns',
				type: 'error'
			});
		} finally {
			loading = false;
		}
	}

	function fmtPct(value: number | null): string {
		if (value === null) return '-';
		return (value * 100).toFixed(1) + '%';
	}

	function categoryColor(category: string): string {
		switch (category) {
			case 'detail':
				return 'text-green-600';
			case 'listing':
				return 'text-blue-600';
			case 'pagination':
				return 'text-yellow-600';
			case 'navigation':
				return 'text-gray-500';
			case 'excluded':
				return 'text-red-600';
			default:
				return 'text-gray-400';
		}
	}
</script>

<svelte:head>
	<title>URL ranking calibration — SailNexus</title>
</svelte:head>

<AdminPage
	title="URL ranking calibration"
	description="Approval rate by score bucket — should be monotonically increasing if scoring is well-calibrated."
>
	{#snippet actions()}
		<Button variant="outline" size="sm" onclick={loadPatterns} disabled={loading}>
			<RefreshCw class="h-4 w-4 sm:mr-2 {loading ? 'animate-spin' : ''}" />
			<span class="hidden sm:inline">Refresh</span>
		</Button>
	{/snippet}
<div class="space-y-6">

	<!-- Stats cards -->
	<div class="grid grid-cols-5 gap-4">
		<Card.Root>
			<Card.Content class="pt-6">
				<div class="text-sm text-muted-foreground">Patterns</div>
				<div class="text-2xl font-bold">{stats.total}</div>
			</Card.Content>
		</Card.Root>
		<Card.Root>
			<Card.Content class="pt-6">
				<div class="text-sm text-muted-foreground">Domains</div>
				<div class="text-2xl font-bold">{stats.domains}</div>
			</Card.Content>
		</Card.Root>
		<Card.Root>
			<Card.Content class="pt-6">
				<div class="text-sm text-muted-foreground">Observations</div>
				<div class="text-2xl font-bold">{stats.totalObs.toLocaleString()}</div>
			</Card.Content>
		</Card.Root>
		<Card.Root>
			<Card.Content class="pt-6">
				<div class="text-sm text-muted-foreground">Blacklisted</div>
				<div class="text-2xl font-bold text-red-600">{stats.blacklisted}</div>
			</Card.Content>
		</Card.Root>
		<Card.Root>
			<Card.Content class="pt-6">
				<div class="text-sm text-muted-foreground">Admin Overrides</div>
				<div class="text-2xl font-bold text-indigo-600">{stats.userOverrides}</div>
			</Card.Content>
		</Card.Root>
	</div>

	<!-- Score-bucket calibration table -->
	<Card.Root>
		<Card.Header>
			<Card.Title>Approval Rate by Score Bucket</Card.Title>
			<Card.Description>
				If scoring is calibrated, the approval rate should increase monotonically from left to
				right. Non-monotonic buckets indicate scoring drift.
			</Card.Description>
		</Card.Header>
		<Card.Content>
			<div class="overflow-x-auto">
				<table class="w-full text-sm">
					<thead class="border-b">
						<tr>
							<th class="text-left py-2 px-4">Score Range</th>
							<th class="text-right py-2 px-4">Templates</th>
							<th class="text-right py-2 px-4">Approvals</th>
							<th class="text-right py-2 px-4">Rejections</th>
							<th class="text-right py-2 px-4">Approval Rate</th>
						</tr>
					</thead>
					<tbody>
						{#each scoreBuckets as bucket (bucket.range)}
							<tr class="border-b hover:bg-muted/50">
								<td class="py-2 px-4 font-mono">{bucket.range}</td>
								<td class="text-right py-2 px-4">{bucket.count}</td>
								<td class="text-right py-2 px-4 text-green-600">{bucket.approvals}</td>
								<td class="text-right py-2 px-4 text-red-600">{bucket.rejections}</td>
								<td class="text-right py-2 px-4 font-bold">
									{fmtPct(bucket.approvalRate)}
								</td>
							</tr>
						{/each}
					</tbody>
				</table>
			</div>
		</Card.Content>
	</Card.Root>

	<!-- Category breakdown -->
	<Card.Root>
		<Card.Header>
			<Card.Title>Category Distribution</Card.Title>
		</Card.Header>
		<Card.Content>
			<div class="flex gap-4 flex-wrap">
				{#each Object.entries(stats.categories) as [category, count] (category)}
					<div class="flex items-center gap-2 px-3 py-1.5 border rounded-lg">
						<span class="text-sm font-medium {categoryColor(category)}">{category}</span>
						<Badge variant="secondary">{count}</Badge>
					</div>
				{/each}
			</div>
		</Card.Content>
	</Card.Root>

	<!-- Top 20 most-visited templates -->
	<Card.Root>
		<Card.Header>
			<Card.Title>Top 20 Templates by Observations</Card.Title>
			<Card.Description>
				Templates with the most URL observations. High-traffic templates should have stable
				categories and high confidence.
			</Card.Description>
		</Card.Header>
		<Card.Content>
			{#if loading}
				<div class="text-center text-muted-foreground py-4">Loading...</div>
			{:else if topTemplates.length === 0}
				<div class="text-center text-muted-foreground py-4">No patterns yet.</div>
			{:else}
				<div class="space-y-2">
					{#each topTemplates as t, i (t.template)}
						<div
							class="flex items-center justify-between rounded-lg border p-3 hover:bg-muted/50"
						>
							<div class="flex items-center gap-3 flex-1 min-w-0">
								<span class="text-xs text-muted-foreground w-6">{i + 1}.</span>
								<Badge variant="outline" class={categoryColor(t.category)}
									>{t.category}</Badge
								>
								{#if t.isBlacklisted}
									<Badge variant="destructive">Blacklisted</Badge>
								{/if}
								<code class="text-xs font-mono truncate flex-1">{t.template}</code>
							</div>
							<div class="flex items-center gap-4 text-sm">
								<div class="text-right">
									<span class="text-muted-foreground">Score:</span>
									<span class="font-mono ml-1">{t.scoreEma.toFixed(2)}</span>
								</div>
								<div class="text-right">
									<span class="text-muted-foreground">Conf:</span>
									<span class="font-mono ml-1">{t.confidence.toFixed(2)}</span>
								</div>
								<div class="text-right">
									<span class="text-muted-foreground">Obs:</span>
									<span class="font-mono ml-1">{t.support}</span>
								</div>
								<div class="text-right">
									<span class="text-muted-foreground">+Rate:</span>
									<span class="font-mono ml-1">{fmtPct(t.positiveRate)}</span>
								</div>
							</div>
						</div>
					{/each}
				</div>
			{/if}
		</Card.Content>
	</Card.Root>
</div>
</AdminPage>
