<script lang="ts">
	import { fade, fly } from 'svelte/transition';
	import { formatDate } from '$lib/utils/dateUtils';
	import { formatPrice } from '$lib/utils/boat';
	import {
		CheckCircle, XCircle, Eye, AlertCircle, User, Loader2, CheckCheck, X,
		ChevronLeft, ChevronRight, Sailboat
	} from '@lucide/svelte';
	import * as Tabs from '$lib/components/ui/tabs';
	import * as Button from '$lib/components/ui/button';
	import * as Checkbox from '$lib/components/ui/checkbox';
	import { type PendingSubmission, getQualityBadgeColor } from './types';

	interface Props {
		submissions: PendingSubmission[];
		loading: boolean;
		error: string | null;
		typeTab: 'listings' | 'boats';
		processingIds: Set<number>;
		selectedIds: Set<number>;
		hasSelected: boolean;
		allSelected: boolean;
		userListingsCount: number;
		userBoatsCount: number;
		currentPage: number;
		totalPages: number;
		onTypeTabChange: (tab: string) => void;
		onToggleSelect: (id: number) => void;
		onToggleSelectAll: () => void;
		onClearSelection: () => void;
		onBulkApprove: () => void;
		onBulkReject: () => void;
		onApprove: (s: PendingSubmission) => void;
		onReject: (s: PendingSubmission) => void;
		onViewDetails: (s: PendingSubmission) => void;
		onRetry: () => void;
		onPageChange: (p: number) => void;
	}

	let {
		submissions,
		loading,
		error,
		typeTab,
		processingIds,
		selectedIds,
		hasSelected,
		allSelected,
		userListingsCount,
		userBoatsCount,
		currentPage,
		totalPages,
		onTypeTabChange,
		onToggleSelect,
		onToggleSelectAll,
		onClearSelection,
		onBulkApprove,
		onBulkReject,
		onApprove,
		onReject,
		onViewDetails,
		onRetry,
		onPageChange
	}: Props = $props();
</script>

<div class="cyber-card p-4">
	<div class="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4">
		<Tabs.Root value={typeTab} onValueChange={onTypeTabChange} class="w-full lg:w-auto">
			<Tabs.List class="bg-gray-100 dark:bg-slate-800/50 border border-gray-200 dark:border-cyan-400/20">
				<Tabs.Trigger value="listings" class="data-[state=active]:bg-cyan-500/20 data-[state=active]:text-cyan-300 flex items-center gap-2">
					<Sailboat class="w-4 h-4" />
					Listings
					{#if userListingsCount > 0}
						<span class="ml-1 px-1.5 py-0.5 text-xs bg-blue-500 text-white rounded-full">{userListingsCount}</span>
					{/if}
				</Tabs.Trigger>
				<Tabs.Trigger value="boats" class="data-[state=active]:bg-cyan-500/20 data-[state=active]:text-cyan-300 flex items-center gap-2">
					<Sailboat class="w-4 h-4" />
					Boats
					{#if userBoatsCount > 0}
						<span class="ml-1 px-1.5 py-0.5 text-xs bg-green-500 text-white rounded-full">{userBoatsCount}</span>
					{/if}
				</Tabs.Trigger>
			</Tabs.List>
		</Tabs.Root>

		{#if hasSelected}
			<div class="flex items-center gap-3" transition:fade={{ duration: 150 }}>
				<span class="text-sm text-cyan-300/70">{selectedIds.size} selected</span>
				<Button.Root size="sm" class="bg-green-600 hover:bg-green-700" onclick={onBulkApprove}>
					<CheckCheck class="w-4 h-4 mr-2" />
					Approve All
				</Button.Root>
				<Button.Root size="sm" variant="destructive" onclick={onBulkReject}>
					<XCircle class="w-4 h-4 mr-2" />
					Reject All
				</Button.Root>
				<Button.Root size="sm" variant="ghost" onclick={onClearSelection} class="text-cyan-300/70">
					<X class="w-4 h-4" />
				</Button.Root>
			</div>
		{/if}
	</div>
</div>

{#if loading}
	<div class="cyber-card p-12 text-center">
		<Loader2 class="w-12 h-12 animate-spin text-cyan-400 mx-auto mb-4" />
		<p class="text-cyan-300/70">Loading user submissions...</p>
	</div>
{:else if error}
	<div class="cyber-card p-8 text-center">
		<AlertCircle class="w-12 h-12 text-red-400 mx-auto mb-4" />
		<h3 class="text-lg font-semibold text-red-300 mb-2">Error Loading Submissions</h3>
		<p class="text-cyan-300/70 mb-4">{error}</p>
		<Button.Root onclick={onRetry} class="bg-cyan-600 hover:bg-cyan-700">
			Try Again
		</Button.Root>
	</div>
{:else if submissions.length === 0}
	<div class="cyber-card p-12 text-center">
		<CheckCircle class="w-16 h-16 text-green-400 mx-auto mb-4" />
		<h3 class="text-xl font-semibold text-green-300 mb-2">All Caught Up!</h3>
		<p class="text-cyan-300/70">
			{#if typeTab === 'listings'}
				No pending user-submitted listings to review.
			{:else}
				No pending user-submitted boats to review.
			{/if}
		</p>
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
						<th class="p-4 text-left text-cyan-300 font-medium">
							{typeTab === 'listings' ? 'Listing' : 'Boat Model'}
						</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Submitter</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Quality</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Date</th>
						<th class="p-4 text-left text-cyan-300 font-medium">Actions</th>
					</tr>
				</thead>
				<tbody>
					{#each submissions as submission, index (submission.id)}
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
									{#if typeTab === 'listings' && submission.imageUrl}
										<img
											src={submission.imageUrl}
											alt={submission.title}
											class="w-16 h-12 object-cover rounded border border-cyan-400/20"
										/>
									{:else if typeTab === 'listings'}
										<div class="w-16 h-12 bg-gray-100 dark:bg-slate-700 rounded border border-gray-200 dark:border-cyan-400/20 flex items-center justify-center">
											<Sailboat class="w-6 h-6 text-cyan-400/50" />
										</div>
									{:else}
										<div class="w-12 h-12 bg-green-900/30 rounded border border-green-400/20 flex items-center justify-center">
											<Sailboat class="w-6 h-6 text-green-400" />
										</div>
									{/if}
									<div>
										<p class="font-medium text-cyan-100 line-clamp-1">
											{#if typeTab === 'listings'}
												{submission.title}
											{:else}
												{submission.make} {submission.model}
											{/if}
										</p>
										<p class="text-sm text-cyan-300/70">
											{#if typeTab === 'listings'}
												{#if submission.price}
													{formatPrice(submission.price)} &bull;
												{/if}
												{#if submission.year}
													{submission.year} &bull;
												{/if}
												{#if submission.length}
													{submission.length}ft
												{/if}
											{:else}
												ID: {submission.id}
											{/if}
										</p>
									</div>
								</div>
							</td>
							<td class="p-4">
								<div class="flex items-center gap-2">
									<User class="w-4 h-4 text-cyan-400/50" />
									<div>
										<p class="text-cyan-100">{submission.submitterName}</p>
										<div class="flex items-center gap-2 text-xs text-cyan-300/70">
											<span class="text-green-400">{submission.submitterApprovedCount || 0} approved</span>
											<span class="text-red-400">{submission.submitterRejectedCount || 0} rejected</span>
										</div>
									</div>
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
