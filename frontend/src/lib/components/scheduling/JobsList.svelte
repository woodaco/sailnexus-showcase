<script lang="ts">
	import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
	import {
		Calendar,
		ChevronRight,
		Edit3,
		Pause,
		Play,
		Plus,
		RotateCcw,
		Settings,
		Square,
		Zap
	} from '@lucide/svelte';
	import { Button } from '$lib/components/ui/button';
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Badge } from '$lib/components/ui/badge';
	import { format } from 'date-fns';
	import type { ScheduledJob } from '$lib/types/scheduling';
	import {
		canCancel,
		canPause,
		canRetry,
		canStart,
		getPriorityColor,
		getPriorityText,
		getStatusBadgeVariant,
		getStatusText,
		normalizeStatus
	} from './jobStatusUtils';

	interface Props {
		actionLoading: Record<number, boolean>;
		resettingStuck: boolean;
		onCreateJob?: () => void;
		onOpenJob: (job: ScheduledJob) => void;
		onOpenEdit: (job: ScheduledJob, event?: Event) => void;
		onStartJob: (jobId: number) => void;
		onPauseJob: (jobId: number) => void;
		onCancelJob: (jobId: number) => void;
		onRetryJob: (jobId: number) => void;
		onExecuteNow: (jobId: number) => void;
		onResetStuck: () => void;
	}

	let {
		actionLoading,
		resettingStuck,
		onCreateJob,
		onOpenJob,
		onOpenEdit,
		onStartJob,
		onPauseJob,
		onCancelJob,
		onRetryJob,
		onExecuteNow,
		onResetStuck
	}: Props = $props();

	let viewMode = $state<'grid' | 'list'>('grid');
</script>

<Card class="bg-gradient-to-br from-slate-800/90 to-slate-700/90 border-2 border-cyan-500/30">
	<CardHeader>
		<div class="flex items-center justify-between">
			<div class="flex items-center space-x-4">
				<div class="p-3 bg-gradient-to-br from-cyan-600 to-purple-600 rounded-xl shadow-lg">
					<Settings class="w-6 h-6 text-white" />
				</div>
				<div>
					<CardTitle class="text-xl font-bold text-transparent bg-gradient-to-r from-cyan-300 to-purple-300 bg-clip-text">
						Job Management Center
					</CardTitle>
					<p class="text-cyan-200 font-mono text-sm">
						Monitor and control all scheduled operations
					</p>
				</div>
			</div>
			<div class="flex items-center space-x-2">
				<Button
					variant="outline"
					size="sm"
					onclick={() => (viewMode = viewMode === 'grid' ? 'list' : 'grid')}
					class="border-cyan-400/30"
				>
					{viewMode === 'grid' ? 'List View' : 'Grid View'}
				</Button>
				{#if schedulingStore.runningJobs.length > 0}
					<Button
						variant="outline"
						size="sm"
						onclick={onResetStuck}
						disabled={resettingStuck}
						class="border-orange-400/30 hover:bg-orange-600/20"
						title="Reset jobs stuck in Running state"
					>
						<RotateCcw class="w-4 h-4 mr-1 {resettingStuck ? 'animate-spin' : ''}" />
						Reset Stuck
					</Button>
				{/if}
				<Button
					size="sm"
					onclick={() => onCreateJob?.()}
					class="bg-gradient-to-r from-purple-600 to-cyan-600 hover:from-purple-500 hover:to-cyan-500"
				>
					<Plus class="w-4 h-4 mr-2" />
					New Job
				</Button>
			</div>
		</div>
	</CardHeader>
	<CardContent>
		{#if schedulingStore.jobs.length === 0}
			<div class="text-center py-16">
				<div class="p-8 bg-gradient-to-br from-slate-700/50 to-slate-600/50 rounded-xl border border-cyan-500/30 inline-block">
					<Calendar class="w-16 h-16 text-cyan-400 mx-auto mb-4" />
					<h3 class="text-xl font-bold text-cyan-300 mb-2">No Jobs Scheduled</h3>
					<p class="text-purple-200 font-mono">
						Create your first scheduled job to get started
					</p>
					<Button onclick={() => onCreateJob?.()} class="mt-4 bg-gradient-to-r from-purple-600 to-cyan-600">
						<Plus class="w-4 h-4 mr-2" />
						Schedule Job
					</Button>
				</div>
			</div>
		{:else if viewMode === 'grid'}
			<!-- Grid View -->
			<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
				{#each schedulingStore.jobs as job}
					<Card class="bg-gradient-to-br from-slate-700 to-slate-600 border border-purple-500/30 hover:border-cyan-400/50 transition-all duration-300 group cursor-pointer" onclick={() => onOpenJob(job)}>
						<CardHeader class="pb-3">
							<div class="flex items-center justify-between">
								<div class="flex items-center space-x-2">
									<div class="p-2 bg-gradient-to-br from-purple-600 to-cyan-600 rounded-lg group-hover:from-cyan-600 group-hover:to-purple-600 transition-all duration-300">
										<Zap class="w-4 h-4 text-white" />
									</div>
									<div>
										<h4 class="font-bold text-white group-hover:text-cyan-200 transition-colors text-sm truncate">
											{job.jobName}
										</h4>
										<p class="text-xs text-cyan-300 font-mono">{job.scraperName}</p>
									</div>
								</div>
								<Badge variant={getStatusBadgeVariant(job.jobStatus)} class="text-xs">
									{getStatusText(job.jobStatus)}
								</Badge>
							</div>
						</CardHeader>
						<CardContent class="pt-0">
							<div class="space-y-2">
								<div class="flex items-center justify-between text-xs">
									<span class="text-gray-500 dark:text-slate-400">Priority:</span>
									<span class="{getPriorityColor(job.priority)} font-mono">{getPriorityText(job.priority)}</span>
								</div>
								<div class="flex items-center justify-between text-xs">
									<span class="text-gray-500 dark:text-slate-400">Next Run:</span>
									<span class="text-purple-300 font-mono">
										{job.nextScheduledTime ? format(new Date(job.nextScheduledTime), 'MMM dd HH:mm') : 'N/A'}
									</span>
								</div>
								<div class="flex items-center justify-between text-xs">
									<span class="text-gray-500 dark:text-slate-400">Success Rate:</span>
									<span class="text-green-400 font-mono">{(job.successRate * 100).toFixed(1)}%</span>
								</div>

								<!-- Quick Actions -->
								<div class="flex items-center space-x-1 pt-2" onclick={(e) => e.stopPropagation()} onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.stopPropagation(); } }} role="toolbar" tabindex="0">
									{#if canStart(job.jobStatus)}
										<Button
											size="sm"
											variant="ghost"
											onclick={() => onStartJob(job.id)}
											disabled={actionLoading[job.id]}
											class="h-7 w-7 p-0 hover:bg-green-600/20"
											title="Start Job"
										>
											<Play class="w-3 h-3 text-green-400" />
										</Button>
									{/if}
									{#if canPause(job.jobStatus)}
										<Button
											size="sm"
											variant="ghost"
											onclick={() => onPauseJob(job.id)}
											disabled={actionLoading[job.id]}
											class="h-7 w-7 p-0 hover:bg-yellow-600/20"
											title="Pause Job"
										>
											<Pause class="w-3 h-3 text-yellow-400" />
										</Button>
									{/if}
									{#if canCancel(job.jobStatus)}
										<Button
											size="sm"
											variant="ghost"
											onclick={() => onCancelJob(job.id)}
											disabled={actionLoading[job.id]}
											class="h-7 w-7 p-0 hover:bg-red-600/20"
											title="Cancel Job"
										>
											<Square class="w-3 h-3 text-red-400" />
										</Button>
									{/if}
									{#if canRetry(job.jobStatus)}
										<Button
											size="sm"
											variant="ghost"
											onclick={() => onRetryJob(job.id)}
											disabled={actionLoading[job.id]}
											class="h-7 w-7 p-0 hover:bg-purple-600/20"
											title="Retry Job"
										>
											<RotateCcw class="w-3 h-3 text-purple-400" />
										</Button>
									{/if}
									<Button
										size="sm"
										variant="ghost"
										onclick={() => onExecuteNow(job.id)}
										disabled={actionLoading[job.id] || normalizeStatus(job.jobStatus) === 3}
										class="h-7 w-7 p-0 hover:bg-cyan-600/20"
										title="Run Now"
									>
										<Zap class="w-3 h-3 text-cyan-400" />
									</Button>
									<Button
										size="sm"
										variant="ghost"
										onclick={(e) => onOpenEdit(job, e)}
										class="h-7 w-7 p-0 hover:bg-blue-600/20"
										title="Edit Job"
									>
										<Edit3 class="w-3 h-3 text-blue-400" />
									</Button>
								</div>
							</div>
						</CardContent>
					</Card>
				{/each}
			</div>
		{:else}
			<!-- List View -->
			<div class="space-y-2">
				{#each schedulingStore.jobs as job}
					<div class="flex items-center justify-between p-4 bg-gradient-to-r from-slate-700 to-slate-600 rounded-lg border border-purple-500/30 hover:border-cyan-400/50 transition-all duration-300 group cursor-pointer" onclick={() => onOpenJob(job)} onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); onOpenJob(job); } }} role="button" tabindex="0" aria-label="Open job details for {job.jobName}">
						<div class="flex items-center space-x-4 flex-1">
							<div class="p-2 bg-gradient-to-br from-purple-600 to-cyan-600 rounded-lg group-hover:from-cyan-600 group-hover:to-purple-600 transition-all duration-300">
								<Zap class="w-5 h-5 text-white" />
							</div>
							<div class="flex-1">
								<div class="flex items-center space-x-4">
									<h4 class="font-bold text-white group-hover:text-cyan-200 transition-colors">
										{job.jobName}
									</h4>
									<Badge variant={getStatusBadgeVariant(job.jobStatus)}>
										{getStatusText(job.jobStatus)}
									</Badge>
									<span class="{getPriorityColor(job.priority)} text-sm font-mono">
										{getPriorityText(job.priority)}
									</span>
								</div>
								<div class="flex items-center space-x-6 mt-1">
									<p class="text-sm text-cyan-300 font-mono">{job.scraperName}</p>
									<p class="text-sm text-purple-300 font-mono">
										Next: {job.nextScheduledTime ? format(new Date(job.nextScheduledTime), 'MMM dd HH:mm') : 'N/A'}
									</p>
									<p class="text-sm text-green-400 font-mono">
										Success: {(job.successRate * 100).toFixed(1)}%
									</p>
								</div>
							</div>
						</div>

						<div class="flex items-center space-x-2" onclick={(e) => e.stopPropagation()} onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.stopPropagation(); } }} role="toolbar" tabindex="0">
							{#if canStart(job.jobStatus)}
								<Button
									size="sm"
									variant="ghost"
									onclick={() => onStartJob(job.id)}
									disabled={actionLoading[job.id]}
									class="hover:bg-green-600/20"
									title="Start Job"
								>
									<Play class="w-4 h-4 text-green-400" />
								</Button>
							{/if}
							{#if canPause(job.jobStatus)}
								<Button
									size="sm"
									variant="ghost"
									onclick={() => onPauseJob(job.id)}
									disabled={actionLoading[job.id]}
									class="hover:bg-yellow-600/20"
									title="Pause Job"
								>
									<Pause class="w-4 h-4 text-yellow-400" />
								</Button>
							{/if}
							{#if canCancel(job.jobStatus)}
								<Button
									size="sm"
									variant="ghost"
									onclick={() => onCancelJob(job.id)}
									disabled={actionLoading[job.id]}
									class="hover:bg-red-600/20"
									title="Cancel Job"
								>
									<Square class="w-4 h-4 text-red-400" />
								</Button>
							{/if}
							{#if canRetry(job.jobStatus)}
								<Button
									size="sm"
									variant="ghost"
									onclick={() => onRetryJob(job.id)}
									disabled={actionLoading[job.id]}
									class="hover:bg-purple-600/20"
									title="Retry Job"
								>
									<RotateCcw class="w-4 h-4 text-purple-400" />
								</Button>
							{/if}
							<Button
								size="sm"
								variant="ghost"
								onclick={() => onExecuteNow(job.id)}
								disabled={actionLoading[job.id] || normalizeStatus(job.jobStatus) === 3}
								class="hover:bg-cyan-600/20"
								title="Run Now"
							>
								<Zap class="w-4 h-4 text-cyan-400" />
							</Button>
							<Button
								size="sm"
								variant="ghost"
								onclick={(e) => onOpenEdit(job, e)}
								class="hover:bg-blue-600/20"
								title="Edit Job"
							>
								<Edit3 class="w-4 h-4 text-blue-400" />
							</Button>
							<Button
								size="sm"
								variant="ghost"
								onclick={() => onOpenJob(job)}
								class="hover:bg-cyan-600/20"
							>
								<ChevronRight class="w-4 h-4 text-cyan-400" />
							</Button>
						</div>
					</div>
				{/each}
			</div>
		{/if}
	</CardContent>
</Card>
