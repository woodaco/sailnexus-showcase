<script lang="ts">
	import type { ScraperRun } from '$lib/stores/scraperStore.svelte';
	import { formatDateTime } from '$lib/utils/dateUtils';
	import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '$lib/components/ui/table';
	import { Input } from '$lib/components/ui/input';
	import * as Select from '$lib/components/ui/select';
	import * as Dialog from '$lib/components/ui/dialog';
	import {
		RefreshCw,
		Download,
		Eye,
		CheckCircle,
		XCircle,
		Clock,
		Search,
		Filter,
		Activity,
		AlertTriangle,
		Server,
		FileText
	} from '@lucide/svelte';
	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';

	let { runs, loading, onRefresh } = $props<{
		runs: ScraperRun[];
		loading: boolean;
		onRefresh: () => void;
	}>();

	let searchTerm = $state('');
	let statusFilter = $state('all');
	let pageSize = $state(25);
	let pageSizeString = $state('25');

	let selectedRun = $state<ScraperRun | null>(null);
	let dialogOpen = $state(false);

	function viewRunDetails(run: ScraperRun) {
		selectedRun = run;
		dialogOpen = true;
	}

	function formatBytes(bytes: number): string {
		if (bytes === 0) return '0 B';
		const k = 1024;
		const sizes = ['B', 'KB', 'MB', 'GB'];
		const i = Math.floor(Math.log(bytes) / Math.log(k));
		return parseFloat((bytes / Math.pow(k, i)).toFixed(2)) + ' ' + sizes[i];
	}
	
	// Sync pageSize with pageSizeString
	$effect(() => {
		pageSize = parseInt(pageSizeString);
		currentPage = 1; // Reset to first page when page size changes
	});
	let currentPage = $state(1);
	
	let filteredRuns = $derived.by(() => {
		let filtered = runs || [];

		if (searchTerm) {
			filtered = filtered.filter((run: ScraperRun) =>
				run.errorMessage?.toLowerCase().includes(searchTerm.toLowerCase()) ||
				run.id.toString().includes(searchTerm)
			);
		}

		if (statusFilter !== 'all') {
			filtered = filtered.filter((run: ScraperRun) => run.status.toLowerCase() === statusFilter.toLowerCase());
		}

		return filtered;
	});

	let paginatedRuns = $derived.by(() => {
		const start = (currentPage - 1) * pageSize;
		const end = start + pageSize;
		return (filteredRuns || []).slice(start, end);
	});

	let totalPages = $derived(Math.ceil((filteredRuns || []).length / pageSize));

	function formatDuration(duration: unknown): string {
		// Handle null, undefined, or primitive types
		if (duration == null) return 'N/A';
		if (typeof duration === 'number') {
			const seconds = duration;
			if (seconds < 60) return `${Math.round(seconds)}s`;
			const minutes = seconds / 60;
			if (minutes < 60) return `${Math.floor(minutes)}m ${Math.round(seconds % 60)}s`;
			const hours = Math.floor(minutes / 60);
			return `${hours}h ${Math.floor(minutes % 60)}m`;
		}
		if (typeof duration === 'string') return duration || 'N/A';
		if (typeof duration !== 'object') return 'N/A';

		// Support both PascalCase (C# default) and camelCase (JSON serialization) property names
		const d = duration as Record<string, unknown>;
		const totalSeconds = d.TotalSeconds ?? d.totalSeconds;
		const totalMinutes = d.TotalMinutes ?? d.totalMinutes;

		// Handle case where neither property exists or values are invalid
		if (totalSeconds === undefined && totalMinutes === undefined) return 'N/A';
		if (typeof totalSeconds !== 'number' && typeof totalMinutes !== 'number') return 'N/A';

		// Use totalSeconds if available, otherwise calculate from totalMinutes
		const seconds = typeof totalSeconds === 'number' ? totalSeconds : (Number(totalMinutes) ?? 0) * 60;
		const minutes = typeof totalMinutes === 'number' ? totalMinutes : seconds / 60;

		// Handle NaN values
		if (isNaN(seconds) || isNaN(minutes)) return 'N/A';

		if (seconds < 60) return `${Math.round(seconds)}s`;
		if (minutes < 60) return `${Math.floor(minutes)}m ${Math.round(seconds % 60)}s`;
		const hours = Math.floor(minutes / 60);
		const remainingMinutes = Math.floor(minutes % 60);
		return `${hours}h ${remainingMinutes}m`;
	}

	const formatDate = (dateString: string) => formatDateTime(dateString);

	function getStatusIcon(status: string) {
		switch (status.toLowerCase()) {
			case 'completed': return CheckCircle;
			case 'failed': return XCircle;
			case 'running': return Clock;
			default: return Clock;
		}
	}

	function getStatusVariant(status: string): 'default' | 'secondary' | 'destructive' | 'outline' {
		switch (status.toLowerCase()) {
			case 'completed': return 'default';
			case 'failed': return 'destructive';
			case 'running': return 'secondary';
			default: return 'outline';
		}
	}

	function exportRuns() {
		// Create CSV content
		const headers = ['ID', 'Start Time', 'End Time', 'Status', 'Items Found', 'Items Processed', 'Items Added', 'Items Updated', 'Duration', 'Error Message'];
		const csvContent = [
			headers.join(','),
			...filteredRuns.map((run: ScraperRun) => [
				run.id,
				run.startTime,
				run.endTime || '',
				run.status,
				run.itemsFound,
				run.itemsProcessed,
				run.itemsAdded,
				run.itemsUpdated,
				formatDuration(run.duration),
				`"${run.errorMessage || ''}"`
			].join(','))
		].join('\n');

		// Download CSV
		const blob = new Blob([csvContent], { type: 'text/csv' });
		const url = URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = `scraper-runs-${new Date().toISOString().split('T')[0]}.csv`;
		document.body.appendChild(a);
		a.click();
		document.body.removeChild(a);
		URL.revokeObjectURL(url);
	}
</script>

<Card>
	<CardHeader>
		<div class="flex items-center justify-between">
			<div>
				<CardTitle class="flex items-center space-x-2">
					<Clock class="h-5 w-5" />
					<span>Run History</span>
				</CardTitle>
				<CardDescription>
					Complete history of scraper execution runs
				</CardDescription>
			</div>
			<div class="flex items-center space-x-2">
				<Button onclick={exportRuns} variant="outline" size="sm" disabled={filteredRuns.length === 0}>
					<Download class="h-4 w-4 mr-1" />
					Export
				</Button>
				<Button onclick={onRefresh} variant="outline" size="sm" disabled={loading}>
					<RefreshCw class="h-4 w-4 mr-1 {loading ? 'animate-spin' : ''}" />
					Refresh
				</Button>
			</div>
		</div>
	</CardHeader>
	
	<CardContent class="space-y-4">
		<!-- Filters -->
		<div class="flex flex-col sm:flex-row gap-4">
			<div class="relative flex-1">
				<Search class="absolute left-3 top-1/2 transform -translate-y-1/2 h-4 w-4 text-muted-foreground" />
				<Input
					bind:value={searchTerm}
					placeholder="Search runs by ID or error message..."
					class="pl-10"
				/>
			</div>
			
			<Select.Root bind:value={statusFilter} type="single">
				<Select.Trigger class="w-full sm:w-48">
					<Filter class="h-4 w-4 mr-2" />
					<span>{statusFilter === 'all' ? 'All Status' : statusFilter.charAt(0).toUpperCase() + statusFilter.slice(1)}</span>
				</Select.Trigger>
				<Select.Content>
					<Select.Item value="all">All Status</Select.Item>
					<Select.Item value="completed">Completed</Select.Item>
					<Select.Item value="failed">Failed</Select.Item>
					<Select.Item value="running">Running</Select.Item>
					<Select.Item value="cancelled">Cancelled</Select.Item>
				</Select.Content>
			</Select.Root>
			
			<Select.Root bind:value={pageSizeString} type="single">
				<Select.Trigger class="w-full sm:w-32">
					<span>{pageSizeString} per page</span>
				</Select.Trigger>
				<Select.Content>
					<Select.Item value="10">10 per page</Select.Item>
					<Select.Item value="25">25 per page</Select.Item>
					<Select.Item value="50">50 per page</Select.Item>
					<Select.Item value="100">100 per page</Select.Item>
				</Select.Content>
			</Select.Root>
		</div>

		<!-- Results Summary -->
		<div class="text-sm text-muted-foreground">
			Showing {paginatedRuns.length} of {filteredRuns.length} runs
			{#if searchTerm || statusFilter !== 'all'}
				(filtered from {runs.length} total)
			{/if}
		</div>

		<!-- Table -->
		{#if loading}
			<div class="flex items-center justify-center h-64">
				<LoadingSpinner size="lg" />
			</div>
		{:else if paginatedRuns.length === 0}
			<div class="text-center py-12">
				<Clock class="h-12 w-12 text-muted-foreground mx-auto mb-4" />
				<p class="text-lg font-medium text-muted-foreground">No runs found</p>
				<p class="text-sm text-muted-foreground">
					{searchTerm || statusFilter !== 'all' 
						? 'Try adjusting your filters'
						: 'This scraper hasn\'t run yet'
					}
				</p>
			</div>
		{:else}
			<div class="border rounded-lg overflow-hidden">
				<Table>
					<TableHeader>
						<TableRow>
							<TableHead class="w-16">ID</TableHead>
							<TableHead>Status</TableHead>
							<TableHead>Start Time</TableHead>
							<TableHead>Duration</TableHead>
							<TableHead class="text-right">Found</TableHead>
							<TableHead class="text-right">Processed</TableHead>
							<TableHead class="text-right">Added</TableHead>
							<TableHead class="text-right">Updated</TableHead>
							<TableHead class="text-right">Errors</TableHead>
							<TableHead class="w-20">Actions</TableHead>
						</TableRow>
					</TableHeader>
					<TableBody>
						{#each paginatedRuns as run}
							<TableRow>
								<TableCell class="font-mono text-sm">#{run.id}</TableCell>
								<TableCell>
									<Badge variant={getStatusVariant(run.status)} class="flex items-center space-x-1 w-fit">
										{@const StatusIcon = getStatusIcon(run.status)}
										<StatusIcon class="h-3 w-3" />
										<span>{run.status}</span>
									</Badge>
								</TableCell>
								<TableCell class="text-sm">
									{formatDate(run.startTime)}
								</TableCell>
								<TableCell class="text-sm">
									{formatDuration(run.duration)}
								</TableCell>
								<TableCell class="text-right font-mono text-sm">
									{run.itemsFound.toLocaleString()}
								</TableCell>
								<TableCell class="text-right font-mono text-sm">
									{run.itemsProcessed.toLocaleString()}
								</TableCell>
								<TableCell class="text-right font-mono text-sm text-green-600">
									{run.itemsAdded.toLocaleString()}
								</TableCell>
								<TableCell class="text-right font-mono text-sm text-blue-600">
									{run.itemsUpdated.toLocaleString()}
								</TableCell>
								<TableCell class="text-right font-mono text-sm text-red-600">
									{run.itemsErrored.toLocaleString()}
								</TableCell>
								<TableCell>
									<Button variant="ghost" size="sm" onclick={() => viewRunDetails(run)} title="View run details">
										<Eye class="h-4 w-4" />
									</Button>
								</TableCell>
							</TableRow>
							{#if run.errorMessage}
								<TableRow class="bg-red-50 dark:bg-red-950/20">
									<TableCell colspan={10} class="text-sm text-red-700 dark:text-red-300">
										<strong>Error:</strong> {run.errorMessage}
									</TableCell>
								</TableRow>
							{/if}
						{/each}
					</TableBody>
				</Table>
			</div>

			<!-- Pagination -->
			{#if totalPages > 1}
				<div class="flex items-center justify-between">
					<div class="text-sm text-muted-foreground">
						Page {currentPage} of {totalPages}
					</div>
					<div class="flex items-center space-x-2">
						<Button 
							variant="outline" 
							size="sm" 
							disabled={currentPage === 1}
							onclick={() => currentPage = Math.max(1, currentPage - 1)}
						>
							Previous
						</Button>
						<Button 
							variant="outline" 
							size="sm" 
							disabled={currentPage === totalPages}
							onclick={() => currentPage = Math.min(totalPages, currentPage + 1)}
						>
							Next
						</Button>
					</div>
				</div>
			{/if}
		{/if}
	</CardContent>
</Card>

<!-- Run Details Dialog -->
<Dialog.Root bind:open={dialogOpen}>
	<Dialog.Content class="max-w-4xl max-h-[90vh] overflow-y-auto">
		<Dialog.Header>
			<Dialog.Title class="flex items-center gap-2">
				<Activity class="h-5 w-5" />
				Run Details #{selectedRun?.id}
			</Dialog.Title>
			<Dialog.Description>
				Detailed information about scraper run execution
			</Dialog.Description>
		</Dialog.Header>

		{#if selectedRun}
			<div class="space-y-6">
				<!-- Status and Timing -->
				<div class="grid grid-cols-2 md:grid-cols-4 gap-4">
					<div class="space-y-1">
						<p class="text-sm text-muted-foreground">Status</p>
						<Badge variant={getStatusVariant(selectedRun.status)} class="flex items-center gap-1 w-fit">
							{@const StatusIcon = getStatusIcon(selectedRun.status)}
							<StatusIcon class="h-3 w-3" />
							<span>{selectedRun.status}</span>
						</Badge>
					</div>
					<div class="space-y-1">
						<p class="text-sm text-muted-foreground">Start Time</p>
						<p class="text-sm font-medium">{formatDate(selectedRun.startTime)}</p>
					</div>
					<div class="space-y-1">
						<p class="text-sm text-muted-foreground">End Time</p>
						<p class="text-sm font-medium">{selectedRun.endTime ? formatDate(selectedRun.endTime) : 'Running...'}</p>
					</div>
					<div class="space-y-1">
						<p class="text-sm text-muted-foreground">Duration</p>
						<p class="text-sm font-medium">{formatDuration(selectedRun.duration)}</p>
					</div>
				</div>

				<!-- Items Statistics -->
				<div class="border rounded-lg p-4">
					<h4 class="font-medium mb-3 flex items-center gap-2">
						<Server class="h-4 w-4" />
						Items Statistics
					</h4>
					<div class="grid grid-cols-3 md:grid-cols-6 gap-4 text-center">
						<div>
							<p class="text-2xl font-bold">{selectedRun.itemsFound.toLocaleString()}</p>
							<p class="text-xs text-muted-foreground">Found</p>
						</div>
						<div>
							<p class="text-2xl font-bold">{selectedRun.itemsProcessed.toLocaleString()}</p>
							<p class="text-xs text-muted-foreground">Processed</p>
						</div>
						<div>
							<p class="text-2xl font-bold text-green-600">{selectedRun.itemsAdded.toLocaleString()}</p>
							<p class="text-xs text-muted-foreground">Added</p>
						</div>
						<div>
							<p class="text-2xl font-bold text-blue-600">{selectedRun.itemsUpdated.toLocaleString()}</p>
							<p class="text-xs text-muted-foreground">Updated</p>
						</div>
						<div>
							<p class="text-2xl font-bold text-yellow-600">{selectedRun.itemsSkipped.toLocaleString()}</p>
							<p class="text-xs text-muted-foreground">Skipped</p>
						</div>
						<div>
							<p class="text-2xl font-bold text-red-600">{selectedRun.itemsErrored.toLocaleString()}</p>
							<p class="text-xs text-muted-foreground">Errors</p>
						</div>
					</div>
				</div>

				<!-- Performance Metrics -->
				<div class="border rounded-lg p-4">
					<h4 class="font-medium mb-3 flex items-center gap-2">
						<Activity class="h-4 w-4" />
						Performance Metrics
					</h4>
					<div class="grid grid-cols-2 md:grid-cols-4 gap-4 text-center">
						<div>
							<p class="text-xl font-bold">{selectedRun.httpRequests.toLocaleString()}</p>
							<p class="text-xs text-muted-foreground">HTTP Requests</p>
						</div>
						<div>
							<p class="text-xl font-bold text-red-600">{selectedRun.httpErrors.toLocaleString()}</p>
							<p class="text-xs text-muted-foreground">HTTP Errors</p>
						</div>
						<div>
							<p class="text-xl font-bold">{formatBytes(selectedRun.bytesDownloaded)}</p>
							<p class="text-xs text-muted-foreground">Downloaded</p>
						</div>
						<div>
							<p class="text-xl font-bold">{selectedRun.averageResponseTime.toFixed(0)}ms</p>
							<p class="text-xs text-muted-foreground">Avg Response</p>
						</div>
					</div>
				</div>

				<!-- Error Message -->
				{#if selectedRun.errorMessage}
					<div class="border border-red-200 dark:border-red-800 rounded-lg p-4 bg-red-50 dark:bg-red-950/20">
						<h4 class="font-medium mb-2 flex items-center gap-2 text-red-700 dark:text-red-300">
							<AlertTriangle class="h-4 w-4" />
							Error Message
						</h4>
						<p class="text-sm text-red-700 dark:text-red-300 font-mono whitespace-pre-wrap">{selectedRun.errorMessage}</p>
					</div>
				{/if}

				<!-- Error List -->
				{#if selectedRun.errors && selectedRun.errors.length > 0}
					<div class="border border-red-200 dark:border-red-800 rounded-lg p-4">
						<h4 class="font-medium mb-2 flex items-center gap-2 text-red-700 dark:text-red-300">
							<AlertTriangle class="h-4 w-4" />
							Errors ({selectedRun.errors.length})
						</h4>
						<ul class="space-y-1 max-h-40 overflow-y-auto">
							{#each selectedRun.errors as error}
								<li class="text-sm text-red-700 dark:text-red-300 font-mono">{error}</li>
							{/each}
						</ul>
					</div>
				{/if}

				<!-- Log Output -->
				{#if selectedRun.logOutput}
					{@const parsedLogs = (() => {
						try {
							const parsed = JSON.parse(selectedRun.logOutput);
							return Array.isArray(parsed) ? parsed : [parsed];
						} catch {
							return null;
						}
					})()}
					<div class="border rounded-lg p-4">
						<h4 class="font-medium mb-2 flex items-center gap-2">
							<FileText class="h-4 w-4" />
							Run Log ({parsedLogs ? parsedLogs.length + ' entries' : 'raw'})
						</h4>
						{#if parsedLogs}
							<div class="max-h-60 overflow-y-auto space-y-2">
								{#each parsedLogs as entry, i}
									<div class="text-xs border rounded p-2 bg-muted/50">
										<div class="flex items-center justify-between mb-1">
											<div class="flex items-center gap-2">
												{#if entry.status === 'running' || entry.status === 'started'}
													<span class="w-2 h-2 rounded-full bg-blue-500"></span>
												{:else if entry.status === 'completed' || entry.status === 'success'}
													<span class="w-2 h-2 rounded-full bg-green-500"></span>
												{:else if entry.status === 'failed' || entry.status === 'error'}
													<span class="w-2 h-2 rounded-full bg-red-500"></span>
												{:else}
													<span class="w-2 h-2 rounded-full bg-gray-500"></span>
												{/if}
												<span class="font-medium capitalize">{entry.status || entry.phase || 'update'}</span>
												{#if entry.phase}
													<span class="text-muted-foreground">/ {entry.phase}</span>
												{/if}
												{#if entry.subPhase}
													<span class="text-muted-foreground">/ {entry.subPhase}</span>
												{/if}
											</div>
											<span class="text-muted-foreground">
												{entry.timestamp ? new Date(entry.timestamp).toLocaleTimeString() : ''}
											</span>
										</div>
										{#if entry.message}
											<p class="text-muted-foreground">{entry.message}</p>
										{/if}
										{#if entry.details}
											<div class="mt-1 grid grid-cols-2 md:grid-cols-4 gap-x-4 gap-y-1 text-muted-foreground">
												{#if entry.details.TargetUrl || entry.details.targetUrl}
													<span class="col-span-full truncate">URL: {entry.details.TargetUrl || entry.details.targetUrl}</span>
												{/if}
												{#if entry.details.ScraperType || entry.details.scraperType}
													<span>Type: {entry.details.ScraperType || entry.details.scraperType}</span>
												{/if}
												{#if entry.details.itemsFound != null}
													<span>Found: {entry.details.itemsFound}</span>
												{/if}
												{#if entry.details.itemsProcessed != null}
													<span>Processed: {entry.details.itemsProcessed}</span>
												{/if}
												{#if entry.details.currentAction}
													<span class="col-span-full">Action: {entry.details.currentAction}</span>
												{/if}
											</div>
										{/if}
										{#if entry.error}
											<p class="text-red-500 mt-1">{entry.error}</p>
										{/if}
									</div>
								{/each}
							</div>
						{:else}
							<pre class="text-xs font-mono bg-muted p-3 rounded max-h-60 overflow-y-auto whitespace-pre-wrap">{selectedRun.logOutput}</pre>
						{/if}
					</div>
				{/if}
			</div>
		{/if}

		<Dialog.Footer>
			<Button variant="outline" onclick={() => dialogOpen = false}>Close</Button>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>