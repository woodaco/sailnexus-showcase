<script lang="ts">
	import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
	import { Activity, StopCircle } from '@lucide/svelte';
	import { Button } from '$lib/components/ui/button';
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Badge } from '$lib/components/ui/badge';
	import { formatHistoricalTime, isValidPastDate, normalizeStatus } from './jobStatusUtils';

	interface Props {
		actionLoading: Record<number, boolean>;
		stopLoading: Record<number, boolean>;
		onStopExecution: (executionId: number, jobName: string) => void;
		onCancelJob: (jobId: number) => void;
	}

	let { actionLoading, stopLoading, onStopExecution, onCancelJob }: Props = $props();
</script>

{#if schedulingStore.runningJobs.length > 0}
	<Card class="bg-gradient-to-br from-slate-700/80 to-orange-900/80 border-orange-500/30">
		<CardHeader class="pb-3">
			<div class="flex items-center justify-between">
				<CardTitle class="text-lg font-bold text-orange-300 flex items-center space-x-2">
					<Activity class="w-5 h-5 animate-pulse" />
					<span>Currently Running</span>
				</CardTitle>
				<Badge variant="outline" class="bg-orange-600/20 text-orange-300 border-orange-400/30 animate-pulse">
					{schedulingStore.runningJobs.length} Running
				</Badge>
			</div>
		</CardHeader>
		<CardContent class="pt-0">
			<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-3">
				{#each schedulingStore.runningJobs as job}
					{@const runningExecution = schedulingStore.executions.find(e => e.scheduledJobId === job.id && normalizeStatus(e.status) === 3)}
					<div class="flex items-center justify-between p-3 bg-gray-100 dark:bg-slate-700/50 rounded-lg border border-orange-500/30">
						<div class="flex items-center space-x-3 flex-1 min-w-0">
							<div class="p-2 bg-orange-600/30 rounded-lg">
								<Activity class="w-4 h-4 text-orange-400 animate-pulse" />
							</div>
							<div class="flex-1 min-w-0">
								<p class="text-sm font-medium text-gray-900 dark:text-white truncate">{job.jobName}</p>
								<p class="text-xs text-orange-300 font-mono">{job.scraperName}</p>
								{#if isValidPastDate(job.startedTime)}
									<p class="text-xs text-slate-400">
										Started {formatHistoricalTime(job.startedTime)}
									</p>
								{/if}
							</div>
						</div>
						<div class="flex items-center space-x-2">
							<Button
								size="sm"
								variant="destructive"
								onclick={() => {
									if (runningExecution) {
										onStopExecution(runningExecution.id, job.jobName);
									} else {
										onCancelJob(job.id);
									}
								}}
								disabled={runningExecution ? stopLoading[runningExecution.id] : actionLoading[job.id]}
								class="h-8 px-3"
								title="Stop Running Job"
							>
								<StopCircle class="w-4 h-4 mr-1" />
								Stop
							</Button>
						</div>
					</div>
				{/each}
			</div>
		</CardContent>
	</Card>
{/if}
