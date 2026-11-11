<script lang="ts">
	import { CheckCircle, Edit3, Info, RotateCcw } from '@lucide/svelte';
	import { Button } from '$lib/components/ui/button';
	import * as Dialog from '$lib/components/ui/dialog';
	import type { ScheduledJob } from '$lib/types/scheduling';

	export interface EditJobForm {
		jobName: string;
		description: string;
		priority: number;
		estimatedDurationMinutes: number;
		maxRetries: number;
		retryDelayMinutes: number;
		tags: string;
	}

	interface Props {
		open: boolean;
		job: ScheduledJob | null;
		form: EditJobForm;
		saving: boolean;
		onOpenChange: (open: boolean) => void;
		onSave: () => void;
		onCancel: () => void;
	}

	let { open, job, form = $bindable(), saving, onOpenChange, onSave, onCancel }: Props = $props();
</script>

<Dialog.Root {open} {onOpenChange}>
	<Dialog.Content class="bg-gradient-to-br from-slate-800 via-slate-700 to-blue-900 border-2 border-blue-500/30 text-white max-w-lg">
		<Dialog.Header>
			<div class="flex items-center space-x-3 mb-2">
				<div class="p-2 bg-gradient-to-br from-blue-500 to-cyan-600 rounded-lg">
					<Edit3 class="w-5 h-5 text-white" />
				</div>
				<Dialog.Title class="text-xl font-bold text-transparent bg-gradient-to-r from-blue-300 to-cyan-300 bg-clip-text">
					Edit Job
				</Dialog.Title>
			</div>
			<Dialog.Description class="text-slate-300">
				Modify job settings and configuration
			</Dialog.Description>
		</Dialog.Header>

		{#if job}
			<form onsubmit={(e) => { e.preventDefault(); onSave(); }} class="space-y-4 py-4">
				<div class="space-y-2">
					<label for="edit-jobName" class="text-sm font-medium text-gray-700 dark:text-slate-300">Job Name</label>
					<input
						id="edit-jobName"
						type="text"
						bind:value={form.jobName}
						required
						class="w-full px-3 py-2 bg-gray-100 dark:bg-slate-700 border border-gray-300 dark:border-slate-600 rounded-lg text-gray-900 dark:text-white placeholder-gray-400 dark:placeholder-slate-400 focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent"
						placeholder="Enter job name"
					/>
				</div>

				<div class="space-y-2">
					<label for="edit-description" class="text-sm font-medium text-gray-700 dark:text-slate-300">Description</label>
					<textarea
						id="edit-description"
						bind:value={form.description}
						rows="2"
						class="w-full px-3 py-2 bg-gray-100 dark:bg-slate-700 border border-gray-300 dark:border-slate-600 rounded-lg text-gray-900 dark:text-white placeholder-gray-400 dark:placeholder-slate-400 focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent resize-none"
						placeholder="Optional description"
					></textarea>
				</div>

				<div class="grid grid-cols-2 gap-4">
					<div class="space-y-2">
						<label for="edit-priority" class="text-sm font-medium text-gray-700 dark:text-slate-300">Priority</label>
						<select
							id="edit-priority"
							bind:value={form.priority}
							class="w-full px-3 py-2 bg-gray-100 dark:bg-slate-700 border border-gray-300 dark:border-slate-600 rounded-lg text-gray-900 dark:text-white focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent"
						>
							<option value={1}>Low</option>
							<option value={2}>Normal</option>
							<option value={3}>High</option>
							<option value={4}>Critical</option>
							<option value={5}>Emergency</option>
						</select>
					</div>

					<div class="space-y-2">
						<label for="edit-duration" class="text-sm font-medium text-gray-700 dark:text-slate-300">Duration (min)</label>
						<input
							id="edit-duration"
							type="number"
							bind:value={form.estimatedDurationMinutes}
							min="1"
							max="1440"
							class="w-full px-3 py-2 bg-gray-100 dark:bg-slate-700 border border-gray-300 dark:border-slate-600 rounded-lg text-gray-900 dark:text-white focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent"
						/>
					</div>
				</div>

				<div class="grid grid-cols-2 gap-4">
					<div class="space-y-2">
						<label for="edit-maxRetries" class="text-sm font-medium text-gray-700 dark:text-slate-300">Max Retries</label>
						<input
							id="edit-maxRetries"
							type="number"
							bind:value={form.maxRetries}
							min="0"
							max="10"
							class="w-full px-3 py-2 bg-gray-100 dark:bg-slate-700 border border-gray-300 dark:border-slate-600 rounded-lg text-gray-900 dark:text-white focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent"
						/>
					</div>

					<div class="space-y-2">
						<label for="edit-retryDelay" class="text-sm font-medium text-gray-700 dark:text-slate-300">Retry Delay (min)</label>
						<input
							id="edit-retryDelay"
							type="number"
							bind:value={form.retryDelayMinutes}
							min="1"
							max="60"
							class="w-full px-3 py-2 bg-gray-100 dark:bg-slate-700 border border-gray-300 dark:border-slate-600 rounded-lg text-gray-900 dark:text-white focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent"
						/>
					</div>
				</div>

				<div class="space-y-2">
					<label for="edit-tags" class="text-sm font-medium text-gray-700 dark:text-slate-300">Tags (comma-separated)</label>
					<input
						id="edit-tags"
						type="text"
						bind:value={form.tags}
						class="w-full px-3 py-2 bg-gray-100 dark:bg-slate-700 border border-gray-300 dark:border-slate-600 rounded-lg text-gray-900 dark:text-white placeholder-gray-400 dark:placeholder-slate-400 focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent"
						placeholder="tag1, tag2, tag3"
					/>
				</div>

				<div class="bg-blue-900/30 border border-blue-500/30 rounded-lg p-3">
					<div class="flex items-start space-x-2">
						<Info class="w-5 h-5 text-blue-400 flex-shrink-0 mt-0.5" />
						<div class="text-sm text-blue-200">
							<p><strong>Scraper:</strong> {job.scraperName}</p>
							<p><strong>Schedule:</strong> {job.isRecurring ? 'Recurring' : 'One-time'}</p>
						</div>
					</div>
				</div>

				<div class="flex justify-end space-x-3 pt-2">
					<Button type="button" variant="outline" onclick={onCancel} class="border-slate-500">
						Cancel
					</Button>
					<Button type="submit" disabled={saving} class="bg-gradient-to-r from-blue-600 to-cyan-600">
						{#if saving}
							<RotateCcw class="w-4 h-4 mr-2 animate-spin" />
							Saving...
						{:else}
							<CheckCircle class="w-4 h-4 mr-2" />
							Save Changes
						{/if}
					</Button>
				</div>
			</form>
		{/if}
	</Dialog.Content>
</Dialog.Root>
