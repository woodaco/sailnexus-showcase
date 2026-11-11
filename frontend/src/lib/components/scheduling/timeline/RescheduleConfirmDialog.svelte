<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import * as Dialog from '$lib/components/ui/dialog';
	import { Move, AlertTriangle, CheckCircle } from '@lucide/svelte';
	import { format } from 'date-fns';

	interface PendingReschedule {
		jobId: number;
		newTime: Date;
		newScraperId: number;
		jobName: string;
		oldTime: Date;
	}

	interface Props {
		open: boolean;
		pending: PendingReschedule | null;
		onConfirm: () => void;
		onCancel: () => void;
	}

	let { open, pending, onConfirm, onCancel }: Props = $props();
</script>

<Dialog.Root {open} onOpenChange={(o) => { if (!o) onCancel(); }}>
	<Dialog.Content class="bg-gradient-to-br from-slate-800 via-slate-700 to-indigo-900 border-2 border-indigo-500/30 text-white max-w-md">
		<Dialog.Header>
			<div class="flex items-center space-x-3 mb-2">
				<div class="p-2 bg-gradient-to-br from-amber-500 to-orange-600 rounded-lg">
					<Move class="w-5 h-5 text-white" />
				</div>
				<Dialog.Title class="text-xl font-bold text-transparent bg-gradient-to-r from-amber-300 to-orange-300 bg-clip-text">
					Confirm Reschedule
				</Dialog.Title>
			</div>
			<Dialog.Description class="text-slate-300">
				Are you sure you want to reschedule this job?
			</Dialog.Description>
		</Dialog.Header>

		{#if pending}
			<div class="py-4 space-y-4">
				<div class="bg-gray-100 dark:bg-slate-700/50 rounded-lg p-4 space-y-3">
					<div class="flex justify-between items-center">
						<span class="text-slate-400">Job:</span>
						<span class="text-white font-medium">{pending.jobName}</span>
					</div>
					<div class="border-t border-gray-200 dark:border-slate-600 pt-3">
						<div class="flex items-center justify-between text-sm">
							<div class="text-center">
								<p class="text-slate-400 mb-1">From</p>
								<p class="text-red-300 font-mono">{format(pending.oldTime, 'MMM dd, HH:mm')}</p>
							</div>
							<div class="text-2xl text-cyan-400">→</div>
							<div class="text-center">
								<p class="text-slate-400 mb-1">To</p>
								<p class="text-green-300 font-mono">{format(pending.newTime, 'MMM dd, HH:mm')}</p>
							</div>
						</div>
					</div>
				</div>

				<div class="bg-amber-900/30 border border-amber-500/30 rounded-lg p-3">
					<div class="flex items-start space-x-2">
						<AlertTriangle class="w-5 h-5 text-amber-400 flex-shrink-0 mt-0.5" />
						<p class="text-sm text-amber-200">
							This will update the job schedule. Any conflicts will be detected automatically.
						</p>
					</div>
				</div>
			</div>

			<div class="flex justify-end space-x-3 pt-2">
				<Button variant="outline" onclick={onCancel} class="border-slate-500">
					Cancel
				</Button>
				<Button onclick={onConfirm} class="bg-gradient-to-r from-green-600 to-emerald-600">
					<CheckCircle class="w-4 h-4 mr-2" />
					Confirm Reschedule
				</Button>
			</div>
		{/if}
	</Dialog.Content>
</Dialog.Root>
