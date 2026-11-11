<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import { goto } from '$app/navigation';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { adminAnalyticsStore } from '$lib/stores/adminAnalyticsStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { onPoll } from '$lib/utils/pollingManager';
	
	// Shadcn components
	import { Button } from '$lib/components/ui/button';
	import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as Tabs from '$lib/components/ui/tabs';
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import { Progress } from '$lib/components/ui/progress';
	import * as Select from '$lib/components/ui/select';
	import { Input } from '$lib/components/ui/input';
	import { Switch } from '$lib/components/ui/switch';
	
	// Icons
	import {
		ArrowLeft,
		Database,
		Shield,
		AlertTriangle,
		CheckCircle,
		RefreshCw,
		Search,
		Download
	} from '@lucide/svelte';
	
	// Custom components
	import { AdminPage, AdminLoading, AdminError } from '$lib/components/admin/shell';
	import { tabsForParent } from '$lib/components/admin/sidebar/adminMenuConfig';

	const analyticsTabs = tabsForParent('Analytics');

	// Remove local interfaces - use types from adminAnalyticsStore

	let user = $derived(authStore.user);
	
	let activeTab = $state('overview');
	let autoRefresh = $state(true);
	let searchTerm = $state('');
	let filterSeverity = $state('all');
	let unsubscribePoll: (() => void) | null = null;
	
	// Use adminAnalyticsStore for all data
	const loading = $derived(adminAnalyticsStore.loading.quality);
	const error = $derived(adminAnalyticsStore.errors.quality);
	const qualityMetrics = $derived(adminAnalyticsStore.qualityAnalytics);

	let filteredIssues = $derived.by(() => {
		if (!qualityMetrics?.issues) return [];

		let filtered = qualityMetrics.issues;

		if (searchTerm) {
			filtered = filtered.filter(issue =>
				issue.type.toLowerCase().includes(searchTerm.toLowerCase())
			);
		}

		if (filterSeverity !== 'all') {
			filtered = filtered.filter(issue => issue.severity === filterSeverity);
		}

		return filtered;
	});

	const handleScrapingCompleted = () => {
		// Refresh quality metrics after scraping completion
		setTimeout(() => adminAnalyticsStore.loadQualityAnalytics(), 2000);
	};

	onMount(async () => {
		if (!user?.roles.includes('Admin') && !user?.roles.includes('SuperAdmin')) {
			goto('/admin/scrapers');
			return;
		}

		await adminAnalyticsStore.loadQualityAnalytics();
		startAutoRefresh();

		// Set up SignalR listeners for real-time updates
		signalrService.on('ScrapingCompleted', handleScrapingCompleted);
	});

	onDestroy(() => {
		if (unsubscribePoll) {
			unsubscribePoll();
			unsubscribePoll = null;
		}
		signalrService.off('ScrapingCompleted', handleScrapingCompleted);
	});

	async function loadDataQualityMetrics() {
		await adminAnalyticsStore.loadQualityAnalytics();

		if (adminAnalyticsStore.errors.quality && notifications) {
			notifications.add({
				type: 'error',
				title: 'Quality Analytics Error',
				message: adminAnalyticsStore.errors.quality,
				duration: 5000
			});
		}
	}

	function startAutoRefresh() {
		if (unsubscribePoll) {
			unsubscribePoll();
			unsubscribePoll = null;
		}

		if (autoRefresh) {
			unsubscribePoll = onPoll('medium', () => {
				adminAnalyticsStore.loadQualityAnalytics();
			});
		}
	}

	function getSeverityColor(severity: string): string {
		switch (severity?.toLowerCase()) {
			case 'high': return 'text-red-600 bg-red-100';
			case 'medium': return 'text-yellow-600 bg-yellow-100';
			case 'low': return 'text-blue-600 bg-blue-100';
			default: return 'text-gray-600 bg-gray-100';
		}
	}

	function getScoreColor(score: number): string {
		if (score >= 90) return 'text-green-600';
		if (score >= 75) return 'text-yellow-600';
		return 'text-red-600';
	}

	function exportQualityReport() {
		if (!qualityMetrics) return;
		
		const report = {
			timestamp: new Date().toISOString(),
			metrics: qualityMetrics,
			filteredIssues: filteredIssues,
			lastUpdated: adminAnalyticsStore.lastUpdated.quality
		};
		
		const blob = new Blob([JSON.stringify(report, null, 2)], { type: 'application/json' });
		const url = URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = `data-quality-report-${new Date().toISOString().split('T')[0]}.json`;
		document.body.appendChild(a);
		a.click();
		document.body.removeChild(a);
		URL.revokeObjectURL(url);
		
		if (notifications) {
			notifications.add({ title: 'Success', message: 'Quality report exported', type: 'success' });
		}
	}

	// Update auto-refresh when setting changes
	$effect(() => {
		startAutoRefresh();
	});
</script>

<svelte:head>
	<title>Data Quality Monitoring — SailNexus</title>
</svelte:head>

<AdminPage
	title="Data quality"
	description="Monitor and maintain data integrity across all scrapers"
	tabs={analyticsTabs}
>
	{#snippet actions()}
		<label class="hidden items-center gap-2 text-sm text-cyan-300/70 sm:inline-flex">
			Auto
			<Switch bind:checked={autoRefresh} />
		</label>
		<Button variant="outline" size="sm" onclick={loadDataQualityMetrics} disabled={loading}>
			<RefreshCw class="h-4 w-4 sm:mr-2" />
			<span class="hidden sm:inline">Refresh</span>
		</Button>
		<Button variant="outline" size="sm" onclick={exportQualityReport}>
			<Download class="h-4 w-4 sm:mr-2" />
			<span class="hidden sm:inline">Export</span>
		</Button>
	{/snippet}

{#if loading}
	<AdminLoading label="Loading quality metrics…" />
{:else if error}
	<AdminError message={error} onRetry={loadDataQualityMetrics} />
{:else if qualityMetrics}
	<div class="space-y-6">

		<!-- Quality Overview Cards -->
		<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-6">
			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Quality Score</CardTitle>
					<Shield class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold {getScoreColor(qualityMetrics?.overallScore || 0)}">
						{qualityMetrics?.overallScore?.toFixed(1) || '0.0'}%
					</div>
					<p class="text-xs text-muted-foreground">
						Overall data quality
					</p>
				</CardContent>
			</Card>

			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Total Records</CardTitle>
					<Database class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold">
						{(qualityMetrics?.totalRecords || 0).toLocaleString()}
					</div>
					<p class="text-xs text-muted-foreground">
						All listings in database
					</p>
				</CardContent>
			</Card>

			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Valid Records</CardTitle>
					<CheckCircle class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold text-green-600">
						{(qualityMetrics?.validRecords || 0).toLocaleString()}
					</div>
					<p class="text-xs text-muted-foreground">
						{qualityMetrics && qualityMetrics.totalRecords > 0 ? ((qualityMetrics.validRecords / qualityMetrics.totalRecords) * 100).toFixed(1) : 0}% of total
					</p>
				</CardContent>
			</Card>

			<Card>
				<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
					<CardTitle class="text-sm font-medium">Active Issues</CardTitle>
					<AlertTriangle class="h-4 w-4 text-muted-foreground" />
				</CardHeader>
				<CardContent>
					<div class="text-2xl font-bold text-red-600">
						{qualityMetrics.issues.length}
					</div>
					<p class="text-xs text-muted-foreground">
						Issues found
					</p>
				</CardContent>
			</Card>
		</div>

		<!-- Main Content -->
		<Tabs.Root bind:value={activeTab} class="space-y-4">
			<Tabs.List class="grid w-full grid-cols-2">
				<Tabs.Trigger value="overview">Overview</Tabs.Trigger>
				<Tabs.Trigger value="issues">Issues</Tabs.Trigger>
			</Tabs.List>

			<!-- Overview Tab -->
			<Tabs.Content value="overview" class="space-y-6">
				<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
					<!-- Data Summary -->
					<Card>
						<CardHeader>
							<CardTitle>Data Summary</CardTitle>
							<CardDescription>Record statistics and quality breakdown</CardDescription>
						</CardHeader>
						<CardContent>
							<div class="grid grid-cols-2 gap-4">
								<div class="text-center p-4 border rounded-lg">
									<div class="text-2xl font-bold text-green-600">
										{(qualityMetrics?.validRecords || 0).toLocaleString()}
									</div>
									<p class="text-sm text-muted-foreground">Valid Records</p>
								</div>
								<div class="text-center p-4 border rounded-lg">
									<div class="text-2xl font-bold text-red-600">
										{(qualityMetrics?.incompleteRecords || 0).toLocaleString()}
									</div>
									<p class="text-sm text-muted-foreground">Incomplete Records</p>
								</div>
								<div class="text-center p-4 border rounded-lg">
									<div class="text-2xl font-bold text-yellow-600">
										{(qualityMetrics?.duplicateRecords || 0).toLocaleString()}
									</div>
									<p class="text-sm text-muted-foreground">Duplicates</p>
								</div>
								<div class="text-center p-4 border rounded-lg">
									<div class="text-2xl font-bold">
										{(qualityMetrics?.totalRecords || 0).toLocaleString()}
									</div>
									<p class="text-sm text-muted-foreground">Total Records</p>
								</div>
							</div>
						</CardContent>
					</Card>

					<!-- Quality Score Breakdown -->
					<Card>
						<CardHeader>
							<CardTitle>Quality Metrics</CardTitle>
							<CardDescription>Data quality indicators</CardDescription>
						</CardHeader>
						<CardContent class="space-y-4">
							<div>
								<div class="flex justify-between text-sm mb-1">
									<span>Overall Quality Score</span>
									<span class="{getScoreColor(qualityMetrics?.overallScore || 0)}">{qualityMetrics?.overallScore?.toFixed(1) || '0.0'}%</span>
								</div>
								<Progress value={qualityMetrics?.overallScore || 0} class="h-2" />
							</div>
							
							<div>
								<div class="flex justify-between text-sm mb-1">
									<span>Data Completeness</span>
									<span>{qualityMetrics?.dataCompleteness?.toFixed(1) || '0.0'}%</span>
								</div>
								<Progress value={qualityMetrics?.dataCompleteness || 0} class="h-2" />
							</div>

							<div>
								<div class="flex justify-between text-sm mb-1">
									<span>Data Accuracy</span>
									<span>{qualityMetrics?.dataAccuracy?.toFixed(1) || '0.0'}%</span>
								</div>
								<Progress value={qualityMetrics?.dataAccuracy || 0} class="h-2" />
							</div>

							<div>
								<div class="flex justify-between text-sm mb-1">
									<span>Data Consistency</span>
									<span>{qualityMetrics?.dataConsistency?.toFixed(1) || '0.0'}%</span>
								</div>
								<Progress value={qualityMetrics?.dataConsistency || 0} class="h-2" />
							</div>
						</CardContent>
					</Card>
				</div>
			</Tabs.Content>

			<!-- Issues Tab -->
			<Tabs.Content value="issues" class="space-y-6">
				<div class="flex items-center justify-between">
					<h3 class="text-lg font-medium">Data Quality Issues</h3>
					<div class="flex items-center space-x-4">
						<div class="relative">
							<Search class="absolute left-3 top-1/2 transform -translate-y-1/2 h-4 w-4 text-muted-foreground" />
							<Input
								bind:value={searchTerm}
								placeholder="Search issues..."
								class="pl-10 w-64"
							/>
						</div>
						<Select.Root bind:value={filterSeverity} type="single">
							<Select.Trigger class="w-32">
								<span>Select...</span>
							</Select.Trigger>
							<Select.Content>
								<Select.Item value="all">All Severities</Select.Item>
								<Select.Item value="high">High</Select.Item>
								<Select.Item value="medium">Medium</Select.Item>
								<Select.Item value="low">Low</Select.Item>
							</Select.Content>
						</Select.Root>
					</div>
				</div>

				<div class="space-y-4">
					{#each filteredIssues as issue}
						<Card>
							<CardHeader class="pb-3">
								<div class="flex items-center justify-between">
									<div class="flex items-center space-x-3">
										<Badge class={getSeverityColor(issue.severity)}>
											{issue.severity}
										</Badge>
										<CardTitle class="text-base">{issue.type}</CardTitle>
									</div>
									<div class="text-right">
										<div class="text-lg font-bold text-red-600">
											{issue.count.toLocaleString()}
										</div>
										<p class="text-xs text-muted-foreground">records affected</p>
									</div>
								</div>
							</CardHeader>
							<CardContent class="pt-0">
								{#if issue.description}
									<p class="text-sm text-muted-foreground mb-3">
										{issue.description}
									</p>
								{/if}
							</CardContent>
						</Card>
					{/each}
					
					{#if filteredIssues.length === 0}
						<Card>
							<CardContent class="py-8 text-center">
								<CheckCircle class="h-12 w-12 text-green-600 mx-auto mb-4" />
								<h3 class="text-lg font-medium mb-2">No Issues Found</h3>
								<p class="text-muted-foreground">
									{#if searchTerm || filterSeverity !== 'all'}
										No issues match your current filters.
									{:else}
										All data quality checks are passing!
									{/if}
								</p>
							</CardContent>
						</Card>
					{/if}
				</div>
			</Tabs.Content>
		</Tabs.Root>
	</div>
{:else}
	<div class="flex items-center justify-center h-64">
		<p class="text-cyan-300/60">No data available</p>
	</div>
{/if}
</AdminPage>