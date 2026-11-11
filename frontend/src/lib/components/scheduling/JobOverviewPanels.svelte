<script lang="ts">
	import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
	import { Activity, ChevronRight, Clock, History, StopCircle } from '@lucide/svelte';
	import { Button } from '$lib/components/ui/button';
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Badge } from '$lib/components/ui/badge';
	import { formatDistanceToNow } from 'date-fns';
	import type { ScheduledJob } from '$lib/types/scheduling';
	import {
		formatDuration,
		formatHistoricalTime,
		getExecutionStatusColor,
		getExecutionStatusIcon,
		getPriorityColor,
		getPriorityText,
		getStatusBadgeVariant,
		getStatusText,
		normalizeStatus
	} from './jobStatusUtils';

	interface Props {
		stopLoading: Record<number, boolean>;
		onOpenJob: (job: ScheduledJob) => void;
		onStopExecution: (executionId: number, jobName: string) => void;
	}

	let { stopLoading, onOpenJob, onStopExecution }: Props = $props();
</script>

<div class="grid grid-cols-1 lg:grid-cols-3 gap-6">
	<!-- Active Jobs Panel -->
	<Card class="bg-gradient-to-br from-slate-700/80 to-blue-900/80 border-blue-500/30">
		<CardHeader class="pb-3">
			<div class="flex items-center justify-between">
				<CardTitle class="text-lg font-bold text-blue-300 flex items-center space-x-2">
					<Activity class="w-5 h-5" />
					<span>Active Jobs</span>
				</CardTitle>
				<Badge variant="outline" class="bg-blue-600/20 text-blue-300 border-blue-400/30">
					{schedulingStore.activeJobs.length}
				</Badge>
			</div>
		</CardHeader>
		<CardContent class="pt-0">
			<div class="space-y-2 max-h-48 overflow-y-auto">
				{#each schedulingStore.activeJobs.slice(0, 5) as job}
					<div class="flex items-center justify-between p-2 bg-gray-100 dark:bg-gray-100 dark:bg-slate-700/50 rounded-lg">
						<div class="flex-1">
							<p class="text-sm font-medium text-gray-900 dark:text-white truncate">{job.jobName}</p>
							<p class="text-xs text-blue-600 dark:text-blue-300 font-mono">{job.scraperName}</p>
						</div>
						<div class="flex items-center space-x-2">
							<Badge variant={getStatusBadgeVariant(job.jobStatus)} class="text-xs">
								{getStatusText(job.jobStatus)}
							</Badge>
							<Button
								size="sm"
								variant="ghost"
								onclick={() => onOpenJob(job)}
								class="h-6 w-6 p-0"
							>
								<ChevronRight class="w-3 h-3" />
							</Button>
						</div>
					</div>
				{/each}
				{#if schedulingStore.activeJobs.length === 0}
					<div class="text-center py-6 text-gray-500 dark:text-slate-400">
						<Activity class="w-8 h-8 mx-auto mb-2 opacity-50" />
						<p class="text-sm font-mono">No active jobs</p>
					</div>
				{/if}
			</div>
		</CardContent>
	</Card>

	<!-- Upcoming Jobs Panel -->
	<Card class="bg-gradient-to-br from-slate-700/80 to-cyan-900/80 border-cyan-500/30">
		<CardHeader class="pb-3">
			<div class="flex items-center justify-between">
				<CardTitle class="text-lg font-bold text-cyan-300 flex items-center space-x-2">
					<Clock class="w-5 h-5" />
					<span>Upcoming</span>
				</CardTitle>
				<Badge variant="outline" class="bg-cyan-600/20 text-cyan-300 border-cyan-400/30">
					{schedulingStore.upcomingJobs.length}
				</Badge>
			</div>
		</CardHeader>
		<CardContent class="pt-0">
			<div class="space-y-2 max-h-48 overflow-y-auto">
				{#each schedulingStore.upcomingJobs.slice(0, 5) as job}
					<div class="flex items-center justify-between p-2 bg-gray-100 dark:bg-slate-700/50 rounded-lg">
						<div class="flex-1">
							<p class="text-sm font-medium text-gray-900 dark:text-white truncate">{job.jobName}</p>
							<p class="text-xs text-cyan-300 font-mono">
								{formatDistanceToNow(new Date(job.scheduledTime), { addSuffix: true })}
							</p>
						</div>
						<div class="flex items-center space-x-2">
							<span class="text-xs {getPriorityColor(job.priority)} font-mono">
								{getPriorityText(job.priority)}
							</span>
							<Button
								size="sm"
								variant="ghost"
								onclick={() => onOpenJob(job)}
								class="h-6 w-6 p-0"
							>
								<ChevronRight class="w-3 h-3" />
							</Button>
						</div>
					</div>
				{/each}
				{#if schedulingStore.upcomingJobs.length === 0}
					<div class="text-center py-6 text-gray-500 dark:text-slate-400">
						<Clock class="w-8 h-8 mx-auto mb-2 opacity-50" />
						<p class="text-sm font-mono">No upcoming jobs</p>
					</div>
				{/if}
			</div>
		</CardContent>
	</Card>

	<!-- Recent Execution History Panel -->
	<Card class="bg-gradient-to-br from-slate-700/80 to-purple-900/80 border-purple-500/30">
		<CardHeader class="pb-3">
			<div class="flex items-center justify-between">
				<CardTitle class="text-lg font-bold text-purple-300 flex items-center space-x-2">
					<History class="w-5 h-5" />
					<span>Execution History</span>
				</CardTitle>
				<Badge variant="outline" class="bg-purple-600/20 text-purple-300 border-purple-400/30">
					{schedulingStore.executions.length}
				</Badge>
			</div>
		</CardHeader>
		<CardContent class="pt-0">
			<div class="space-y-2 max-h-48 overflow-y-auto">
				{#each schedulingStore.executionsWithJobNames
					.filter(e => normalizeStatus(e.status) !== 3)
					.slice(0, 8) as execution}
					{@const StatusIcon = getExecutionStatusIcon(execution.status)}
					<div class="flex items-center justify-between p-2 bg-gray-100 dark:bg-slate-700/50 rounded-lg group">
						<div class="flex items-center space-x-3 flex-1 min-w-0">
							<StatusIcon class="w-4 h-4 {getExecutionStatusColor(execution.status)} flex-shrink-0" />
							<div class="flex-1 min-w-0">
								<p class="text-xs font-medium text-gray-900 dark:text-white truncate">{execution.jobName}</p>
								<div class="flex items-center space-x-2 text-xs text-purple-300 font-mono">
									<span>{formatHistoricalTime(execution.startedAt)}</span>
									{#if execution.durationSeconds}
										<span class="text-gray-400 dark:text-slate-400">·</span>
										<span>{formatDuration(execution.durationSeconds)}</span>
									{/if}
								</div>
								{#if execution.errorMessage}
									<p class="text-xs text-red-400 truncate mt-0.5" title={execution.errorMessage}>
										{execution.errorMessage}
									</p>
								{/if}
							</div>
						</div>
						<div class="flex items-center space-x-1">
							<Badge variant={getStatusBadgeVariant(execution.status)} class="text-[10px] px-1.5 py-0">
								{getStatusText(execution.status)}
							</Badge>
							{#if normalizeStatus(execution.status) === 3}
								<Button
									size="sm"
									variant="ghost"
									onclick={() => onStopExecution(execution.id, execution.jobName)}
									disabled={stopLoading[execution.id]}
									class="h-6 w-6 p-0 hover:bg-red-600/20 opacity-0 group-hover:opacity-100 transition-opacity"
									title="Stop Execution"
								>
									<StopCircle class="w-3 h-3 text-red-400" />
								</Button>
							{/if}
						</div>
					</div>
				{/each}
				{#if schedulingStore.executions.length === 0}
					<div class="text-center py-6 text-gray-500 dark:text-slate-400">
						<History class="w-8 h-8 mx-auto mb-2 opacity-50" />
						<p class="text-sm font-mono">No execution history</p>
					</div>
				{/if}
			</div>
		</CardContent>
	</Card>
</div>
