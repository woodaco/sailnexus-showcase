<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Badge } from '$lib/components/ui/badge';
	import * as Dialog from '$lib/components/ui/dialog';
	import { Clock, AlertTriangle, Eye, Edit3 } from '@lucide/svelte';
	import { format } from 'date-fns';
	import type { ScheduledJob } from '$lib/types/scheduling';

	interface Props {
		open: boolean;
		job: ScheduledJob;
		statusColor: string;
		statusText: string;
		isInConflict: boolean;
		onClose: () => void;
	}

	let { open, job, statusColor, statusText, isInConflict, onClose }: Props = $props();
</script>

<Dialog.Root {open} onOpenChange={(o) => { if (!o) onClose(); }}>
	<Dialog.Content class="bg-gradient-to-br from-slate-800 via-slate-700 to-purple-900 border-2 border-purple-500/30 text-white max-w-2xl">
		<Dialog.Header class="relative">
			<div class="flex items-center space-x-4 mb-4">
				<div class="p-3 bg-gradient-to-br from-purple-600 to-cyan-600 rounded-xl shadow-lg">
					<Clock class="w-6 h-6 text-white" />
				</div>
				<div>
					<Dialog.Title class="text-2xl font-bold text-transparent bg-gradient-to-r from-purple-300 to-cyan-300 bg-clip-text">
						Timeline Job Details
					</Dialog.Title>
					<p class="text-purple-200 font-mono text-sm">
						{job.jobName} • {job.scraperName}
					</p>
				</div>
			</div>
		</Dialog.Header>

		<div class="space-y-4 py-4">
			<div class="grid grid-cols-2 gap-4 text-sm">
				<div>
					<span class="text-gray-700 dark:text-slate-300">Status:</span>
					<Badge variant="outline" class="ml-2 {statusColor.replace('bg-', 'text-')}">
						{statusText}
					</Badge>
				</div>
				<div>
					<span class="text-gray-700 dark:text-slate-300">Scheduled:</span>
					<span class="text-purple-300 font-mono ml-2">
						{format(new Date(job.scheduledTime), 'MMM dd, yyyy HH:mm')}
					</span>
				</div>
				<div>
					<span class="text-gray-700 dark:text-slate-300">Duration:</span>
					<span class="text-cyan-300 font-mono ml-2">
						{job.estimatedDurationMinutes || 60} minutes
					</span>
				</div>
				<div>
					<span class="text-gray-700 dark:text-slate-300">Conflicts:</span>
					<span class="text-red-300 font-mono ml-2">
						{isInConflict ? 'Yes' : 'None'}
					</span>
				</div>
			</div>

			<div class="pt-4 border-t border-gray-200 dark:border-slate-600">
				<p class="text-sm text-gray-700 dark:text-slate-300 mb-2">Quick Actions:</p>
				<div class="flex items-center space-x-2">
					<Button size="sm" class="bg-gradient-to-r from-cyan-600 to-purple-600">
						<Edit3 class="w-4 h-4 mr-2" />
						Edit Schedule
					</Button>
					<Button size="sm" variant="outline" class="border-cyan-400/30">
						<Eye class="w-4 h-4 mr-2" />
						View Details
					</Button>
					{#if isInConflict}
						<Button size="sm" variant="destructive">
							<AlertTriangle class="w-4 h-4 mr-2" />
							Resolve Conflict
						</Button>
					{/if}
				</div>
			</div>
		</div>
	</Dialog.Content>
</Dialog.Root>
