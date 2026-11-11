<script lang="ts">
	import { Edit3, Info, Pause, Play, RotateCcw, Square } from '@lucide/svelte';
	import { Button } from '$lib/components/ui/button';
	import { Badge } from '$lib/components/ui/badge';
	import * as Dialog from '$lib/components/ui/dialog';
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
		getStatusText
	} from './jobStatusUtils';

	interface Props {
		open: boolean;
		job: ScheduledJob | null;
		actionLoading: Record<number, boolean>;
		onOpenChange: (open: boolean) => void;
		onStartJob: (jobId: number) => void;
		onPauseJob: (jobId: number) => void;
		onCancelJob: (jobId: number) => void;
		onRetryJob: (jobId: number) => void;
		onOpenEdit: (job: ScheduledJob) => void;
	}

	let {
		open,
		job,
		actionLoading,
		onOpenChange,
		onStartJob,
		onPauseJob,
		onCancelJob,
		onRetryJob,
		onOpenEdit
	}: Props = $props();
</script>

{#if open && job}
	<Dialog.Root {open} {onOpenChange}>
		<Dialog.Content class="bg-gradient-to-br from-slate-800 via-slate-700 to-purple-900 border-2 border-purple-500/30 text-white max-w-3xl">
			<Dialog.Header class="relative">
				<div class="flex items-center space-x-4 mb-4">
					<div class="p-3 bg-gradient-to-br from-purple-600 to-cyan-600 rounded-xl shadow-lg">
						<Info class="w-6 h-6 text-white" />
					</div>
					<div>
						<Dialog.Title class="text-2xl font-bold text-transparent bg-gradient-to-r from-purple-300 to-cyan-300 bg-clip-text">
							Job Details: {job.jobName}
						</Dialog.Title>
						<p class="text-purple-200 font-mono text-sm">
							Comprehensive job information and controls
						</p>
					</div>
				</div>
			</Dialog.Header>

			<div class="space-y-6 py-4">
				<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
					<div>
						<h3 class="text-lg font-bold text-cyan-300 mb-3">Status & Controls</h3>
						<div class="space-y-2">
							<div class="flex items-center justify-between">
								<span class="text-gray-700 dark:text-slate-300">Status:</span>
								<Badge variant={getStatusBadgeVariant(job.jobStatus)}>
									{getStatusText(job.jobStatus)}
								</Badge>
							</div>
							<div class="flex items-center justify-between">
								<span class="text-gray-700 dark:text-slate-300">Priority:</span>
								<span class="{getPriorityColor(job.priority)} font-mono">
									{getPriorityText(job.priority)}
								</span>
							</div>
							<div class="flex items-center justify-between">
								<span class="text-gray-700 dark:text-slate-300">Success Rate:</span>
								<span class="text-green-400 font-mono">{(job.successRate * 100).toFixed(1)}%</span>
							</div>
						</div>
					</div>

					<div>
						<h3 class="text-lg font-bold text-cyan-300 mb-3">Schedule Info</h3>
						<div class="space-y-2 text-sm">
							<div class="flex items-center justify-between">
								<span class="text-gray-700 dark:text-slate-300">Next Run:</span>
								<span class="text-purple-300 font-mono">
									{job.nextScheduledTime ? format(new Date(job.nextScheduledTime), 'MMM dd, yyyy HH:mm') : 'N/A'}
								</span>
							</div>
							<div class="flex items-center justify-between">
								<span class="text-gray-700 dark:text-slate-300">Last Run:</span>
								<span class="text-purple-300 font-mono">
									{job.lastRunTime ? format(new Date(job.lastRunTime), 'MMM dd, yyyy HH:mm') : 'Never'}
								</span>
							</div>
							<div class="flex items-center justify-between">
								<span class="text-gray-700 dark:text-slate-300">Recurring:</span>
								<span class="text-purple-300 font-mono">
									{job.isRecurring ? 'Yes' : 'No'}
								</span>
							</div>
						</div>
					</div>
				</div>

				<div class="pt-4 border-t border-gray-200 dark:border-slate-600">
					<h3 class="text-lg font-bold text-cyan-300 mb-3">Quick Actions</h3>
					<div class="flex items-center space-x-2 flex-wrap gap-2">
						{#if canStart(job.jobStatus)}
							<Button
								onclick={() => onStartJob(job.id)}
								disabled={actionLoading[job.id]}
								class="bg-gradient-to-r from-green-600 to-green-700 hover:from-green-500 hover:to-green-600"
							>
								<Play class="w-4 h-4 mr-2" />
								Start Job
							</Button>
						{/if}
						{#if canPause(job.jobStatus)}
							<Button
								onclick={() => onPauseJob(job.id)}
								disabled={actionLoading[job.id]}
								class="bg-gradient-to-r from-yellow-600 to-yellow-700 hover:from-yellow-500 hover:to-yellow-600"
							>
								<Pause class="w-4 h-4 mr-2" />
								Pause Job
							</Button>
						{/if}
						{#if canCancel(job.jobStatus)}
							<Button
								onclick={() => onCancelJob(job.id)}
								disabled={actionLoading[job.id]}
								variant="destructive"
							>
								<Square class="w-4 h-4 mr-2" />
								Cancel Job
							</Button>
						{/if}
						{#if canRetry(job.jobStatus)}
							<Button
								onclick={() => onRetryJob(job.id)}
								disabled={actionLoading[job.id]}
								class="bg-gradient-to-r from-purple-600 to-purple-700 hover:from-purple-500 hover:to-purple-600"
							>
								<RotateCcw class="w-4 h-4 mr-2" />
								Retry Job
							</Button>
						{/if}
						<Button
							variant="outline"
							onclick={() => onOpenEdit(job)}
							class="border-cyan-400/30"
						>
							<Edit3 class="w-4 h-4 mr-2" />
							Edit Job
						</Button>
					</div>
				</div>
			</div>
		</Dialog.Content>
	</Dialog.Root>
{/if}
