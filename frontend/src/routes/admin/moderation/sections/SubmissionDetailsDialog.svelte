<script lang="ts">
	import { formatPrice } from '$lib/utils/boat';
	import { User, Globe, ThumbsUp, ThumbsDown, CheckCircle, XCircle } from '@lucide/svelte';
	import * as Dialog from '$lib/components/ui/dialog';
	import * as Button from '$lib/components/ui/button';
	import { type PendingSubmission, getQualityBadgeColor } from './types';

	interface Props {
		open: boolean;
		submission: PendingSubmission | null;
		onClose: () => void;
		onApprove: () => void;
		onReject: () => void;
	}

	let { open = $bindable(), submission, onClose, onApprove, onReject }: Props = $props();
</script>

<Dialog.Root bind:open>
	<Dialog.Content class="cyber-card max-w-2xl max-h-[80vh] overflow-y-auto">
		<Dialog.Header>
			<Dialog.Title class="holographic-text">{submission?.title}</Dialog.Title>
			<Dialog.Description class="text-cyan-300/70">
				Full submission details
			</Dialog.Description>
		</Dialog.Header>

		{#if submission}
			<div class="py-4 space-y-4">
				{#if submission.imageUrl}
					<img
						src={submission.imageUrl}
						alt={submission.title}
						class="w-full h-64 object-cover rounded-lg border border-cyan-400/20"
					/>
				{/if}

				<div class="grid grid-cols-2 gap-4">
					<div class="cyber-card p-3">
						<p class="text-xs text-cyan-400/70 mb-1">Make</p>
						<p class="text-cyan-100">{submission.make || 'N/A'}</p>
					</div>
					<div class="cyber-card p-3">
						<p class="text-xs text-cyan-400/70 mb-1">Model</p>
						<p class="text-cyan-100">{submission.model || 'N/A'}</p>
					</div>
					<div class="cyber-card p-3">
						<p class="text-xs text-cyan-400/70 mb-1">Price</p>
						<p class="text-cyan-100">{formatPrice(submission.price)}</p>
					</div>
					<div class="cyber-card p-3">
						<p class="text-xs text-cyan-400/70 mb-1">Year</p>
						<p class="text-cyan-100">{submission.year || 'N/A'}</p>
					</div>
					<div class="cyber-card p-3">
						<p class="text-xs text-cyan-400/70 mb-1">Length</p>
						<p class="text-cyan-100">{submission.length ? `${submission.length}ft` : 'N/A'}</p>
					</div>
					<div class="cyber-card p-3">
						<p class="text-xs text-cyan-400/70 mb-1">Location</p>
						<p class="text-cyan-100">{submission.location || 'N/A'}</p>
					</div>
				</div>

				{#if submission.description}
					<div class="cyber-card p-4">
						<p class="text-xs text-cyan-400/70 mb-2">Description</p>
						<p class="text-cyan-100 whitespace-pre-wrap">{submission.description}</p>
					</div>
				{/if}

				{#if !submission.isSystemDiscovered}
					<div class="cyber-card p-4">
						<p class="text-xs text-cyan-400/70 mb-2">Submitter</p>
						<div class="flex items-center justify-between">
							<div class="flex items-center gap-2">
								<User class="w-5 h-5 text-cyan-400" />
								<span class="text-cyan-100">{submission.submitterName}</span>
							</div>
							<div class="flex items-center gap-4 text-sm">
								<span class="text-green-400">
									<ThumbsUp class="w-4 h-4 inline mr-1" />
									{submission.submitterApprovedCount || 0}
								</span>
								<span class="text-red-400">
									<ThumbsDown class="w-4 h-4 inline mr-1" />
									{submission.submitterRejectedCount || 0}
								</span>
							</div>
						</div>
					</div>
				{:else}
					<div class="cyber-card p-4">
						<p class="text-xs text-cyan-400/70 mb-2">Source</p>
						<div class="flex items-center gap-2">
							<Globe class="w-5 h-5 text-purple-400" />
							<span class="text-cyan-100">System Extracted</span>
							{#if submission.sailboatDataUrl}
								<a
									href={submission.sailboatDataUrl}
									target="_blank"
									rel="noopener noreferrer"
									class="text-xs text-purple-400 hover:text-purple-300 underline ml-2"
								>
									View Source
								</a>
							{/if}
						</div>
					</div>
				{/if}

				<div class="cyber-card p-4">
					<p class="text-xs text-cyan-400/70 mb-2">Quality Score</p>
					<div class="flex items-center gap-3">
						<div class="flex-1 h-3 bg-gray-200 dark:bg-slate-700 rounded-full overflow-hidden">
							<div
								class="h-full {getQualityBadgeColor(submission.qualityScore)} transition-all"
								style="width: {submission.qualityScore * 100}%"
							></div>
						</div>
						<span class="text-lg font-bold text-cyan-100">
							{Math.round(submission.qualityScore * 100)}%
						</span>
					</div>
				</div>
			</div>
		{/if}

		<Dialog.Footer>
			<Button.Root variant="ghost" onclick={onClose} class="text-cyan-300">
				Close
			</Button.Root>
			<Button.Root onclick={onReject} variant="destructive">
				<XCircle class="w-4 h-4 mr-2" />
				Reject
			</Button.Root>
			<Button.Root onclick={onApprove} class="bg-green-600 hover:bg-green-700">
				<CheckCircle class="w-4 h-4 mr-2" />
				Approve
			</Button.Root>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>
