<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import {
		RefreshCw,
		Server,
		Activity,
		CheckCircle,
		XCircle,
		BarChart3,
		Timer,
		MessageSquare,
		ChevronLeft,
		ChevronRight
	} from '@lucide/svelte';
	import type { LlmRequestLogSummaryDto } from '$lib/types/llmRequestLog';
	import { formatTimestamp, formatRelativeTime, formatDuration, formatNumber, truncateUrl } from './logFormatters';

	interface Pagination {
		page: number;
		pageSize: number;
		totalCount: number;
		totalPages: number;
	}

	interface Props {
		logs: LlmRequestLogSummaryDto[];
		loading: boolean;
		pagination: Pagination;
		cyberTheme?: boolean;
		onOpenDetails: (logId: number) => void;
		onGoToPage: (page: number) => void;
	}

	let { logs, loading, pagination, cyberTheme = false, onOpenDetails, onGoToPage }: Props = $props();

	function handleRowKey(e: KeyboardEvent, logId: number) {
		if (e.key === 'Enter' || e.key === ' ') {
			e.preventDefault();
			onOpenDetails(logId);
		}
	}
</script>

{#if cyberTheme}
	<div class="cyber-card p-0 data-stream relative overflow-hidden group min-w-0 w-full">
		<div class="absolute inset-0 bg-gradient-to-br from-slate-600/8 via-purple-500/5 to-cyan-500/8 group-hover:from-slate-600/15 group-hover:via-purple-500/10 group-hover:to-cyan-500/15 transition-all duration-500"></div>

		<div class="relative p-6 bg-gradient-to-r from-slate-700/30 to-slate-600/30 border-b border-cyan-400/20">
			<div class="flex items-center justify-between">
				<h3 class="holographic-text text-lg font-semibold flex items-center">
					<MessageSquare class="w-6 h-6 mr-3 text-cyan-400 animate-pulse" />
					Request Log History
				</h3>
				<div class="flex items-center space-x-2 px-3 py-1 bg-cyan-600/20 border border-cyan-400/30 rounded-lg">
					<BarChart3 class="w-4 h-4 text-cyan-400" />
					<span class="text-sm text-cyan-300 font-mono">{pagination.totalCount} Log Entries</span>
				</div>
			</div>
		</div>

		{#if loading && logs.length === 0}
			<div class="relative p-16 text-center">
				<div class="w-16 h-16 border-4 border-purple-400/30 rounded-full animate-spin mx-auto">
					<div class="absolute inset-4 border-2 border-cyan-400/40 rounded-full animate-ping"></div>
				</div>
				<div class="mt-6 text-purple-300/70 font-mono">Loading request logs...</div>
			</div>
		{:else if logs.length === 0}
			<div class="relative p-16 text-center">
				<div class="w-20 h-20 mx-auto mb-6 relative">
					<div class="absolute inset-0 border-2 border-purple-400/30 rounded-full animate-pulse">
						<div class="absolute inset-4 bg-gradient-to-br from-purple-500/10 to-cyan-500/10 rounded-full flex items-center justify-center">
							<MessageSquare class="w-8 h-8 text-purple-400/80" />
						</div>
					</div>
				</div>
				<h3 class="holographic-text text-lg font-bold mb-4">No Request Logs Found</h3>
				<p class="text-purple-300/70 max-w-md mx-auto mb-6">No request logs found matching your current filters.</p>
			</div>
		{:else}
			<div class="relative overflow-x-hidden w-full max-w-full">
				<table class="w-full table-fixed" style="word-break: break-word;">
					<colgroup>
						<col style="width: 36px;" />
						<col style="width: 13%;" />
						<col style="width: 15%;" />
						<col style="width: 15%;" />
						<col style="width: 12%;" />
						<col style="width: 13%;" />
						<col style="width: 10%;" />
						<col style="width: 18%;" />
					</colgroup>
					<thead class="bg-gradient-to-r from-slate-800/50 to-slate-700/50 border-b border-cyan-400/20">
						<tr>
							<th class="px-2 py-4 text-left text-xs font-medium text-cyan-300 uppercase tracking-wider"></th>
							<th class="px-3 py-4 text-left text-xs font-medium text-cyan-300 uppercase tracking-wider">
								<div class="flex items-center"><Timer class="w-4 h-4 mr-2 text-cyan-400 shrink-0" /><span>Timestamp</span></div>
							</th>
							<th class="px-3 py-4 text-left text-xs font-medium text-emerald-300 uppercase tracking-wider">
								<div class="flex items-center"><Server class="w-4 h-4 mr-2 text-emerald-400 shrink-0" /><span>Server</span></div>
							</th>
							<th class="px-3 py-4 text-left text-xs font-medium text-purple-300 uppercase tracking-wider">
								<div class="flex items-center"><Activity class="w-4 h-4 mr-2 text-purple-400 shrink-0" /><span>Model</span></div>
							</th>
							<th class="px-3 py-4 text-left text-xs font-medium text-amber-300 uppercase tracking-wider">Operation</th>
							<th class="px-3 py-4 text-left text-xs font-medium text-indigo-300 uppercase tracking-wider">Tokens</th>
							<th class="px-3 py-4 text-left text-xs font-medium text-orange-300 uppercase tracking-wider">Duration</th>
							<th class="px-3 py-4 text-left text-xs font-medium text-pink-300 uppercase tracking-wider">Status</th>
						</tr>
					</thead>
					<tbody class="divide-y divide-cyan-400/10">
						{#each logs as log (log.id)}
							<tr
								class="group hover:bg-gradient-to-r hover:from-slate-800/30 hover:to-slate-700/30 transition-all duration-300 cursor-pointer focus:outline-none focus:bg-slate-800/40"
								role="button"
								tabindex="0"
								onclick={() => onOpenDetails(log.id)}
								onkeydown={(e) => handleRowKey(e, log.id)}
							>
								<td class="px-2 py-4 align-top"><ChevronRight class="h-4 w-4 text-cyan-400/70 group-hover:text-cyan-300 transition-colors" /></td>
								<td class="px-3 py-4 align-top" style="overflow-wrap: anywhere;">
									<div class="text-sm font-medium text-cyan-200">{formatRelativeTime(log.requestTimestamp)}</div>
									<div class="text-xs text-cyan-300/60 mt-1">{formatTimestamp(log.requestTimestamp)}</div>
								</td>
								<td class="px-3 py-4 align-top" style="overflow-wrap: anywhere;">
									<div class="text-sm font-medium text-emerald-200 break-words">{log.serverName || 'Unknown'}</div>
									<div class="text-xs text-emerald-300/60 font-mono break-all">{truncateUrl(log.serverUrl)}</div>
								</td>
								<td class="px-3 py-4 align-top" style="overflow-wrap: anywhere;">
									<span class="text-sm text-purple-200 font-mono bg-purple-500/10 px-2 py-1 rounded border border-purple-400/20 inline-block" style="word-break: break-all; max-width: 100%;">{log.model}</span>
								</td>
								<td class="px-3 py-4 align-top" style="overflow-wrap: anywhere;"><span class="text-sm text-amber-200 break-words">{log.operationType}</span></td>
								<td class="px-3 py-4 align-top" style="overflow-wrap: anywhere;">
									<div class="text-sm text-indigo-200 break-words">
										<span class="text-indigo-300/60">P:</span> {formatNumber(log.promptTokens)}
										<span class="mx-1">/</span>
										<span class="text-indigo-300/60">C:</span> {formatNumber(log.completionTokens)}
									</div>
								</td>
								<td class="px-3 py-4 align-top" style="overflow-wrap: anywhere;"><span class="text-sm font-mono text-orange-200">{formatDuration(log.totalDurationMs)}</span></td>
								<td class="px-3 py-4 align-top" style="overflow-wrap: anywhere;">
									{#if log.success}
										<span class="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium bg-emerald-500/20 text-emerald-300 border border-emerald-400/30">
											<CheckCircle class="h-3 w-3 mr-1 shrink-0" />
											Success
										</span>
									{:else}
										<span class="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium bg-red-500/20 text-red-300 border border-red-400/30">
											<XCircle class="h-3 w-3 mr-1 shrink-0" />
											{log.errorCode || 'Error'}
										</span>
									{/if}
								</td>
							</tr>
						{/each}
					</tbody>
				</table>
			</div>

			{#if pagination.totalPages > 1}
				<div class="relative px-6 py-4 border-t border-cyan-400/20 bg-gradient-to-r from-slate-800/30 to-slate-700/30">
					<div class="flex flex-col sm:flex-row sm:items-center sm:justify-between space-y-4 sm:space-y-0">
						<div class="flex items-center space-x-3">
							<div class="w-2 h-2 bg-cyan-400 rounded-full animate-pulse"></div>
							<div class="text-sm text-cyan-300/80 font-mono">
								Displaying {((pagination.page - 1) * pagination.pageSize) + 1} to {Math.min(pagination.page * pagination.pageSize, pagination.totalCount)} of {pagination.totalCount}
							</div>
						</div>
						<div class="flex items-center space-x-2">
							<button
								type="button"
								onclick={() => onGoToPage(pagination.page - 1)}
								disabled={pagination.page <= 1}
								class="px-4 py-2 bg-gradient-to-r from-slate-600/80 to-slate-700/80 hover:from-slate-500/80 hover:to-slate-600/80 disabled:from-gray-600/50 disabled:to-gray-700/50 border border-slate-400/30 rounded-lg text-slate-200 font-medium transition-all duration-300 disabled:opacity-50 disabled:cursor-not-allowed flex items-center space-x-2"
							>
								<ChevronLeft class="w-4 h-4" />
								<span>Previous</span>
							</button>

							{#each Array.from({ length: Math.min(5, pagination.totalPages) }, (_, i) => Math.max(1, pagination.page - 2) + i) as pageNum}
								{#if pageNum <= pagination.totalPages}
									<button
										type="button"
										onclick={() => onGoToPage(pageNum)}
										class="px-3 py-2 border rounded-lg text-sm font-medium transition-all duration-300 {pageNum === pagination.page
											? 'bg-gradient-to-r from-cyan-600/80 to-blue-600/80 text-cyan-100 border-cyan-400/30 shadow-lg shadow-cyan-500/20'
											: 'bg-gradient-to-r from-slate-600/60 to-slate-700/60 hover:from-slate-500/60 hover:to-slate-600/60 border-slate-400/30 text-slate-200'}"
									>
										{pageNum}
									</button>
								{/if}
							{/each}

							<button
								type="button"
								onclick={() => onGoToPage(pagination.page + 1)}
								disabled={pagination.page >= pagination.totalPages}
								class="px-4 py-2 bg-gradient-to-r from-slate-600/80 to-slate-700/80 hover:from-slate-500/80 hover:to-slate-600/80 disabled:from-gray-600/50 disabled:to-gray-700/50 border border-slate-400/30 rounded-lg text-slate-200 font-medium transition-all duration-300 disabled:opacity-50 disabled:cursor-not-allowed flex items-center space-x-2"
							>
								<span>Next</span>
								<ChevronRight class="w-4 h-4" />
							</button>
						</div>
					</div>
				</div>
			{/if}

			<div class="relative px-6 py-4 border-t border-purple-400/20 bg-gradient-to-r from-purple-600/10 to-indigo-600/10">
				<div class="text-center">
					<p class="text-xs text-purple-300/60 italic font-mono mb-2">
						"AI request logs track all LLM API interactions for monitoring and debugging."
					</p>
					<div class="flex items-center justify-center space-x-4 text-xs text-cyan-300/50">
						<span>Last Refresh: {new Date().toLocaleTimeString()}</span>
						<div class="w-1 h-1 bg-cyan-400/50 rounded-full"></div>
						<span>Data Integrity: 100%</span>
						<div class="w-1 h-1 bg-purple-400/50 rounded-full"></div>
						<span>System Status: Active</span>
					</div>
				</div>
			</div>
		{/if}
	</div>
{:else}
	<Card>
		<CardHeader class="pb-4">
			<div class="flex items-center justify-between">
				<CardTitle class="text-lg flex items-center gap-2">
					<MessageSquare class="h-5 w-5" />
					Request Logs
				</CardTitle>
				<span class="text-sm text-muted-foreground">
					{pagination.totalCount.toLocaleString()} total records
				</span>
			</div>
		</CardHeader>
		<CardContent class="p-0">
			{#if loading && logs.length === 0}
				<div class="py-12 text-center">
					<RefreshCw class="h-8 w-8 animate-spin mx-auto text-muted-foreground" />
					<p class="mt-4 text-muted-foreground">Loading request logs...</p>
				</div>
			{:else if logs.length === 0}
				<div class="py-12 text-center">
					<MessageSquare class="h-12 w-12 mx-auto text-muted-foreground" />
					<h3 class="mt-4 text-lg font-medium">No request logs found</h3>
					<p class="mt-2 text-muted-foreground">Try adjusting your filters or wait for new requests.</p>
				</div>
			{:else}
				<div class="overflow-x-hidden w-full max-w-full">
					<table class="w-full table-fixed" style="word-break: break-word;">
						<colgroup>
							<col style="width: 36px;" />
							<col style="width: 13%;" />
							<col style="width: 15%;" />
							<col style="width: 15%;" />
							<col style="width: 12%;" />
							<col style="width: 13%;" />
							<col style="width: 10%;" />
							<col style="width: 18%;" />
						</colgroup>
						<thead class="bg-muted/50 border-b">
							<tr>
								<th class="px-2 py-3 text-left text-xs font-medium text-muted-foreground uppercase tracking-wider"></th>
								<th class="px-3 py-3 text-left text-xs font-medium text-muted-foreground uppercase tracking-wider">Timestamp</th>
								<th class="px-3 py-3 text-left text-xs font-medium text-muted-foreground uppercase tracking-wider">Server</th>
								<th class="px-3 py-3 text-left text-xs font-medium text-muted-foreground uppercase tracking-wider">Model</th>
								<th class="px-3 py-3 text-left text-xs font-medium text-muted-foreground uppercase tracking-wider">Operation</th>
								<th class="px-3 py-3 text-left text-xs font-medium text-muted-foreground uppercase tracking-wider">Tokens</th>
								<th class="px-3 py-3 text-left text-xs font-medium text-muted-foreground uppercase tracking-wider">Duration</th>
								<th class="px-3 py-3 text-left text-xs font-medium text-muted-foreground uppercase tracking-wider">Status</th>
							</tr>
						</thead>
						<tbody class="divide-y">
							{#each logs as log (log.id)}
								<tr
									class="hover:bg-muted/30 cursor-pointer transition-colors focus:outline-none focus:bg-muted/40"
									role="button"
									tabindex="0"
									onclick={() => onOpenDetails(log.id)}
									onkeydown={(e) => handleRowKey(e, log.id)}
								>
									<td class="px-2 py-3 align-top"><ChevronRight class="h-4 w-4 text-muted-foreground" /></td>
									<td class="px-3 py-3 align-top" style="overflow-wrap: anywhere;">
										<div class="text-sm font-medium">{formatRelativeTime(log.requestTimestamp)}</div>
										<div class="text-xs text-muted-foreground">{formatTimestamp(log.requestTimestamp)}</div>
									</td>
									<td class="px-3 py-3 align-top" style="overflow-wrap: anywhere;">
										<div class="text-sm font-medium break-words">{log.serverName || 'Unknown'}</div>
										<div class="text-xs text-muted-foreground font-mono break-all">{truncateUrl(log.serverUrl)}</div>
									</td>
									<td class="px-3 py-3 align-top" style="overflow-wrap: anywhere;">
										<Badge variant="outline" class="font-mono text-xs inline-block max-w-full" style="word-break: break-word;">{log.model}</Badge>
									</td>
									<td class="px-3 py-3 align-top" style="overflow-wrap: anywhere;"><span class="text-sm break-words">{log.operationType}</span></td>
									<td class="px-3 py-3 align-top" style="overflow-wrap: anywhere;">
										<div class="text-sm break-words">
											<span class="text-muted-foreground">P:</span> {formatNumber(log.promptTokens)}
											<span class="mx-1">/</span>
											<span class="text-muted-foreground">C:</span> {formatNumber(log.completionTokens)}
										</div>
									</td>
									<td class="px-3 py-3 align-top" style="overflow-wrap: anywhere;"><span class="text-sm font-mono">{formatDuration(log.totalDurationMs)}</span></td>
									<td class="px-3 py-3 align-top" style="overflow-wrap: anywhere;">
										{#if log.success}
											<Badge class="bg-green-100 dark:bg-green-900/50 text-green-800 dark:text-green-200 border-green-200 dark:border-green-700">
												<CheckCircle class="h-3 w-3 mr-1 shrink-0" />
												Success
											</Badge>
										{:else}
											<Badge class="bg-red-100 dark:bg-red-900/50 text-red-800 dark:text-red-200 border-red-200 dark:border-red-700">
												<XCircle class="h-3 w-3 mr-1 shrink-0" />
												{log.errorCode || 'Error'}
											</Badge>
										{/if}
									</td>
								</tr>
							{/each}
						</tbody>
					</table>
				</div>

				{#if pagination.totalPages > 1}
					<div class="flex items-center justify-between px-4 py-4 border-t">
						<div class="text-sm text-muted-foreground">
							Showing {((pagination.page - 1) * pagination.pageSize) + 1} to {Math.min(pagination.page * pagination.pageSize, pagination.totalCount)} of {pagination.totalCount.toLocaleString()} entries
						</div>
						<div class="flex items-center gap-2">
							<Button variant="outline" size="sm" onclick={() => onGoToPage(pagination.page - 1)} disabled={pagination.page <= 1}>
								<ChevronLeft class="h-4 w-4 mr-1" />
								Previous
							</Button>
							<div class="flex items-center gap-1">
								{#each Array.from({ length: Math.min(5, pagination.totalPages) }, (_, i) => Math.max(1, Math.min(pagination.page - 2, pagination.totalPages - 4)) + i) as pageNum}
									{#if pageNum <= pagination.totalPages}
										<Button
											variant={pageNum === pagination.page ? 'default' : 'outline'}
											size="sm"
											onclick={() => onGoToPage(pageNum)}
											class="min-w-[40px]"
										>
											{pageNum}
										</Button>
									{/if}
								{/each}
							</div>
							<Button variant="outline" size="sm" onclick={() => onGoToPage(pagination.page + 1)} disabled={pagination.page >= pagination.totalPages}>
								Next
								<ChevronRight class="h-4 w-4 ml-1" />
							</Button>
						</div>
					</div>
				{/if}
			{/if}
		</CardContent>
	</Card>
{/if}
