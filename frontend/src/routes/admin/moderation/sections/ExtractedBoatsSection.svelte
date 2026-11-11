<script lang="ts">
	import { fly } from 'svelte/transition';
	import { formatDate } from '$lib/utils/dateUtils';
	import {
		CheckCircle, XCircle, Eye, AlertCircle, Loader2, X,
		ChevronLeft, ChevronRight, Sailboat, Globe
	} from '@lucide/svelte';
	import * as Button from '$lib/components/ui/button';
	import * as Checkbox from '$lib/components/ui/checkbox';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import DomReplayViewer from '$lib/components/admin/scrapers/extraction/DomReplayViewer.svelte';
	import { type PendingSubmission, getQualityBadgeColor } from './types';

	interface Props {
		boats: PendingSubmission[];
		loading: boolean;
		error: string | null;
		processingIds: Set<number>;
		selectedIds: Set<number>;
		allSelected: boolean;
		currentPage: number;
		totalPages: number;
		showDomPreview: boolean;
		selectedForDom: PendingSubmission | null;
		onToggleSelect: (id: number) => void;
		onToggleSelectAll: () => void;
		onApprove: (s: PendingSubmission) => void;
		onReject: (s: PendingSubmission) => void;
		onViewDetails: (s: PendingSubmission) => void;
		onToggleDomPreview: (s: PendingSubmission) => void;
		onCloseDomPreview: () => void;
		onRetry: () => void;
		onPageChange: (p: number) => void;
	}

	let {
		boats,
		loading,
		error,
		processingIds,
		selectedIds,
		allSelected,
		currentPage,
		totalPages,
		showDomPreview,
		selectedForDom,
		onToggleSelect,
		onToggleSelectAll,
		onApprove,
		onReject,
		onViewDetails,
		onToggleDomPreview,
		onCloseDomPreview,
		onRetry,
		onPageChange
	}: Props = $props();
</script>

{#if loading}
	<div class="cyber-card p-12 text-center">
		<Loader2 class="w-12 h-12 animate-spin text-cyan-400 mx-auto mb-4" />
		<p class="text-cyan-300/70">Loading extracted boats...</p>
	</div>
{:else if error}
	<div class="cyber-card p-8 text-center">
		<AlertCircle class="w-12 h-12 text-red-400 mx-auto mb-4" />
		<h3 class="text-lg font-semibold text-red-300 mb-2">Error Loading Extracted Boats</h3>
		<p class="text-cyan-300/70 mb-4">{error}</p>
		<Button.Root onclick={onRetry} class="bg-cyan-600 hover:bg-cyan-700">
			Try Again
		</Button.Root>
	</div>
{:else if boats.length === 0}
	<div class="cyber-card p-12 text-center">
		<CheckCircle class="w-16 h-16 text-green-400 mx-auto mb-4" />
		<h3 class="text-xl font-semibold text-green-300 mb-2">All Caught Up!</h3>
		<p class="text-cyan-300/70">No pending extracted boats to review.</p>
	</div>
{:else}
	<div class="cyber-card overflow-hidden">
		<div class="overflow-x-auto">
			<table class="w-full">
				<thead class="bg-gray-50 dark:bg-slate-800/50 border-b border-gray-200 dark:border-cyan-400/20">
					<tr>
						<th class="p-4 text-left">
							<Checkbox.Root
								checked={allSelected}
								onCheckedChange={onToggleSelectAll}
								class="border-cyan-400/50"
							/>
						</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Boat Model</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Source</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Quality</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Date</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Actions</th>
					</tr>
				</thead>
				<tbody>
					{#each boats as submission, index (submission.id)}
						<tr
							class="border-b border-cyan-400/10 hover:bg-cyan-400/5 transition-colors"
							in:fly={{ y: 20, duration: 200, delay: index * 30 }}
						>
							<td class="p-4">
								<Checkbox.Root
									checked={selectedIds.has(submission.id)}
									onCheckedChange={() => onToggleSelect(submission.id)}
									class="border-cyan-400/50"
								/>
							</td>
							<td class="p-4">
								<div class="flex items-center gap-3">
									<div class="w-12 h-12 bg-purple-900/30 rounded border border-purple-400/20 flex items-center justify-center">
										<Sailboat class="w-6 h-6 text-purple-400" />
									</div>
									<div>
										<p class="font-medium text-cyan-100 line-clamp-1">
											{submission.make} {submission.model}
										</p>
										<p class="text-sm text-cyan-300/70">
											ID: {submission.id}
										</p>
									</div>
								</div>
							</td>
							<td class="p-4">
								<div class="flex flex-col gap-1">
									<Badge variant="outline" class="border-purple-400/50 text-purple-300 text-xs">
										sailboatdata.com
									</Badge>
									{#if submission.hasDomCapture}
										<Badge variant="outline" class="border-green-400/50 text-green-300 text-xs">
											DOM Captured
										</Badge>
									{:else}
										<Badge
											variant="outline"
											class="border-amber-400/50 text-amber-300 text-xs"
											title="DOM replay wasn't captured for this boat — review via the Details modal instead."
										>
											No DOM
										</Badge>
									{/if}
								</div>
							</td>
							<td class="p-4">
								<div class="flex items-center gap-2">
									<div class="w-16 h-2 bg-gray-200 dark:bg-slate-700 rounded-full overflow-hidden">
										<div
											class="h-full {getQualityBadgeColor(submission.qualityScore)}"
											style="width: {submission.qualityScore * 100}%"
										></div>
									</div>
									<span class="text-sm text-cyan-300">{Math.round(submission.qualityScore * 100)}%</span>
								</div>
							</td>
							<td class="p-4">
								<span class="text-cyan-300/70">{formatDate(submission.submittedDate)}</span>
							</td>
							<td class="p-4">
								<div class="flex items-center gap-2">
									<Button.Root
										size="sm"
										variant="ghost"
										onclick={() => onViewDetails(submission)}
										class="text-cyan-300 hover:text-cyan-100 hover:bg-cyan-400/10"
										title="View Details"
									>
										<Eye class="w-4 h-4" />
									</Button.Root>
									<Button.Root
										size="sm"
										variant="ghost"
										onclick={() => onToggleDomPreview(submission)}
										class={showDomPreview && selectedForDom?.id === submission.id
											? 'text-purple-300 bg-purple-400/20'
											: submission.hasDomCapture
												? 'text-purple-300 hover:text-purple-100 hover:bg-purple-400/10'
												: 'text-amber-300/70 hover:text-amber-200 hover:bg-amber-400/10'}
										title={submission.hasDomCapture ? 'View Source Page' : 'No DOM captured — open to see why'}
									>
										<Globe class="w-4 h-4" />
									</Button.Root>
									<Button.Root
										size="sm"
										onclick={() => onApprove(submission)}
										disabled={processingIds.has(submission.id)}
										class="bg-green-600 hover:bg-green-700 text-white"
										title="Approve"
									>
										{#if processingIds.has(submission.id)}
											<Loader2 class="w-4 h-4 animate-spin" />
										{:else}
											<CheckCircle class="w-4 h-4" />
										{/if}
									</Button.Root>
									<Button.Root
										size="sm"
										variant="destructive"
										onclick={() => onReject(submission)}
										disabled={processingIds.has(submission.id)}
										title="Reject"
									>
										<XCircle class="w-4 h-4" />
									</Button.Root>
								</div>
							</td>
						</tr>

						{#if showDomPreview && selectedForDom?.id === submission.id}
							<tr in:fly={{ y: -10, duration: 200 }}>
								<td colspan="6" class="p-0">
									<div class="border-t border-b border-purple-400/30 bg-gray-50 dark:bg-slate-900/50">
										<div class="p-3 flex items-center justify-between bg-purple-900/20 border-b border-purple-400/20">
											<div class="flex items-center gap-3">
												<Globe class="w-5 h-5 text-purple-400" />
												<span class="text-sm text-purple-300 font-medium">
													Source: sailboatdata.com
												</span>
												{#if submission.sailboatDataUrl}
													<a
														href={submission.sailboatDataUrl}
														target="_blank"
														rel="noopener noreferrer"
														class="text-xs text-purple-400 hover:text-purple-300 underline"
													>
														Open Original
													</a>
												{/if}
												{#if !submission.hasDomCapture}
													<Badge variant="outline" class="border-amber-400/50 text-amber-300 text-xs">
														No DOM Capture — use Details to review
													</Badge>
												{/if}
											</div>
											<Button.Root
												size="sm"
												variant="ghost"
												onclick={onCloseDomPreview}
												class="text-purple-300 hover:text-purple-100"
											>
												<X class="w-4 h-4" />
											</Button.Root>
										</div>
										<div style="height: 600px;">
											<DomReplayViewer
												boatId={submission.id}
												sourceUrl={submission.sailboatDataUrl}
											/>
										</div>
									</div>
								</td>
							</tr>
						{/if}
					{/each}
				</tbody>
			</table>
		</div>
	</div>

	{#if totalPages > 1}
		<div class="flex items-center justify-center gap-2 mt-6">
			<Button.Root
				variant="outline"
				size="sm"
				onclick={() => onPageChange(currentPage - 1)}
				disabled={currentPage <= 1}
				class="border-cyan-400/50 text-cyan-300"
			>
				<ChevronLeft class="w-4 h-4" />
				Previous
			</Button.Root>

			<span class="text-sm text-cyan-300/70 mx-4">
				Page {currentPage} of {totalPages}
			</span>

			<Button.Root
				variant="outline"
				size="sm"
				onclick={() => onPageChange(currentPage + 1)}
				disabled={currentPage >= totalPages}
				class="border-cyan-400/50 text-cyan-300"
			>
				Next
				<ChevronRight class="w-4 h-4" />
			</Button.Root>
		</div>
	{/if}
{/if}
