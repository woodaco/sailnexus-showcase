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
	import type { ExtractionReviewListItem } from '$lib/types/extractionReview';
	import { getQualityBadgeColor } from './types';

	interface Props {
		listings: ExtractionReviewListItem[];
		loading: boolean;
		error: string | null;
		processingIds: Set<number>;
		selectedIds: Set<number>;
		allSelected: boolean;
		currentPage: number;
		totalPages: number;
		showDomPreview: boolean;
		selectedForDom: ExtractionReviewListItem | null;
		onToggleSelect: (id: number) => void;
		onToggleSelectAll: () => void;
		onApprove: (l: ExtractionReviewListItem) => void;
		onReject: (l: ExtractionReviewListItem) => void;
		onOpenFullReview: (l: ExtractionReviewListItem) => void;
		onToggleDomPreview: (l: ExtractionReviewListItem) => void;
		onCloseDomPreview: () => void;
		onRetry: () => void;
		onPageChange: (p: number) => void;
	}

	let {
		listings,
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
		onOpenFullReview,
		onToggleDomPreview,
		onCloseDomPreview,
		onRetry,
		onPageChange
	}: Props = $props();
</script>

{#if loading}
	<div class="cyber-card p-12 text-center">
		<Loader2 class="w-12 h-12 animate-spin text-cyan-400 mx-auto mb-4" />
		<p class="text-cyan-300/70">Loading extracted listings...</p>
	</div>
{:else if error}
	<div class="cyber-card p-8 text-center">
		<AlertCircle class="w-12 h-12 text-red-400 mx-auto mb-4" />
		<h3 class="text-lg font-semibold text-red-300 mb-2">Error Loading Extracted Listings</h3>
		<p class="text-cyan-300/70 mb-4">{error}</p>
		<Button.Root onclick={onRetry} class="bg-cyan-600 hover:bg-cyan-700">
			Try Again
		</Button.Root>
	</div>
{:else if listings.length === 0}
	<div class="cyber-card p-12 text-center">
		<CheckCircle class="w-16 h-16 text-green-400 mx-auto mb-4" />
		<h3 class="text-xl font-semibold text-green-300 mb-2">All Caught Up!</h3>
		<p class="text-cyan-300/70">No pending extracted listings to review.</p>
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
						<th class="p-4 text-left text-cyan-300 font-medium">Listing</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Source</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Quality</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Date</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Actions</th>
					</tr>
				</thead>
				<tbody>
					{#each listings as listing, index (listing.id)}
						<tr
							class="border-b border-cyan-400/10 hover:bg-cyan-400/5 transition-colors"
							in:fly={{ y: 20, duration: 200, delay: index * 30 }}
						>
							<td class="p-4">
								<Checkbox.Root
									checked={selectedIds.has(listing.id)}
									onCheckedChange={() => onToggleSelect(listing.id)}
									class="border-cyan-400/50"
								/>
							</td>
							<td class="p-4">
								<div class="flex items-center gap-3">
									<div class="w-16 h-12 bg-gray-100 dark:bg-slate-700 rounded border border-gray-200 dark:border-cyan-400/20 flex items-center justify-center">
										<Sailboat class="w-6 h-6 text-cyan-400/50" />
									</div>
									<div>
										<p class="font-medium text-cyan-100 line-clamp-1">
											{listing.sourceUrl.split('/').pop() || 'Listing'}
										</p>
										<p class="text-sm text-cyan-300/70">
											Review #{listing.id}
										</p>
									</div>
								</div>
							</td>
							<td class="p-4">
								<div class="flex flex-col gap-1">
									<Badge variant="outline" class="border-purple-400/50 text-purple-300 text-xs">
										{listing.domain}
									</Badge>
									{#if listing.hasVisualCapture}
										<Badge variant="outline" class="border-green-400/50 text-green-300 text-xs">
											DOM Captured
										</Badge>
									{:else}
										<Badge
											variant="outline"
											class="border-amber-400/50 text-amber-300 text-xs"
											title="DOM replay wasn't captured for this extraction — you can still review the extracted fields."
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
											class="h-full {getQualityBadgeColor(listing.qualityScore)}"
											style="width: {listing.qualityScore * 100}%"
										></div>
									</div>
									<span class="text-sm text-cyan-300">{Math.round(listing.qualityScore * 100)}%</span>
								</div>
							</td>
							<td class="p-4">
								<span class="text-cyan-300/70">{formatDate(listing.createdAt)}</span>
							</td>
							<td class="p-4">
								<div class="flex items-center gap-2">
									<Button.Root
										size="sm"
										variant="ghost"
										onclick={() => onOpenFullReview(listing)}
										class="text-cyan-300 hover:text-cyan-100 hover:bg-cyan-400/10"
										title="Review extracted data and source page"
									>
										<Eye class="w-4 h-4" />
									</Button.Root>
									{#if listing.hasVisualCapture}
										<Button.Root
											size="sm"
											variant="ghost"
											onclick={() => onToggleDomPreview(listing)}
											class={showDomPreview && selectedForDom?.id === listing.id
												? 'text-purple-300 bg-purple-400/20'
												: 'text-purple-300 hover:text-purple-100 hover:bg-purple-400/10'}
											title="Quick DOM preview inline"
										>
											<Globe class="w-4 h-4" />
										</Button.Root>
									{/if}
									<Button.Root
										size="sm"
										onclick={() => onApprove(listing)}
										disabled={processingIds.has(listing.id)}
										class="bg-green-600 hover:bg-green-700 text-white"
										title="Approve"
									>
										{#if processingIds.has(listing.id)}
											<Loader2 class="w-4 h-4 animate-spin" />
										{:else}
											<CheckCircle class="w-4 h-4" />
										{/if}
									</Button.Root>
									<Button.Root
										size="sm"
										variant="destructive"
										onclick={() => onReject(listing)}
										disabled={processingIds.has(listing.id)}
										title="Reject"
									>
										<XCircle class="w-4 h-4" />
									</Button.Root>
								</div>
							</td>
						</tr>

						{#if showDomPreview && selectedForDom?.id === listing.id}
							<tr in:fly={{ y: -10, duration: 200 }}>
								<td colspan="6" class="p-0">
									<div class="border-t border-b border-purple-400/30 bg-gray-50 dark:bg-slate-900/50">
										<div class="p-3 flex items-center justify-between bg-purple-900/20 border-b border-purple-400/20">
											<div class="flex items-center gap-3">
												<Globe class="w-5 h-5 text-purple-400" />
												<span class="text-sm text-purple-300 font-medium">
													Source: {listing.domain}
												</span>
												<a
													href={listing.sourceUrl}
													target="_blank"
													rel="noopener noreferrer"
													class="text-xs text-purple-400 hover:text-purple-300 underline"
												>
													Open Original
												</a>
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
												captureId={listing.extractionCaptureId}
												sourceUrl={listing.sourceUrl}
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
