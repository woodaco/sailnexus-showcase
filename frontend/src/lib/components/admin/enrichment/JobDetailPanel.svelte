<script lang="ts">
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Button } from '$lib/components/ui/button';
	import { X } from '@lucide/svelte';
	import { formatDateTime } from '$lib/utils/dateUtils';
	import StageTimeline from './StageTimeline.svelte';
	import {
		EnrichmentPriorityLabel,
		EnrichmentScopeLabel,
		EnrichmentStatus,
		EnrichmentStatusLabel,
		ModerationStatus,
		ModerationStatusLabel,
		type BoatEnrichmentJobDto
	} from '$lib/types/enrichment';

	interface Props {
		job: BoatEnrichmentJobDto;
		busy?: boolean;
		disabled?: boolean;
		onClose: () => void;
		onApprove: (matchId: number, notes?: string) => void | Promise<void>;
		onReject: (reason: string) => void | Promise<void>;
		onCancel: () => void | Promise<void>;
		onRetry: () => void | Promise<void>;
	}

	let {
		job,
		busy = false,
		disabled = false,
		onClose,
		onApprove,
		onReject,
		onCancel,
		onRetry
	}: Props = $props();

	let approveMatchId = $state<number | null>(null);
	let approveNotes = $state('');
	let rejectReason = $state('');

	$effect(() => {
		// Reset form state whenever the job changes.
		approveMatchId = null;
		approveNotes = '';
		rejectReason = '';
	});

	const canCancel = $derived(
		job.status === EnrichmentStatus.Pending ||
			job.status === EnrichmentStatus.Queued ||
			job.status === EnrichmentStatus.Running ||
			job.status === EnrichmentStatus.AwaitingCallback ||
			job.status === EnrichmentStatus.AwaitingModeration
	);
	const canRetry = $derived(job.isRetryable);
	const canModerate = $derived(
		job.status === EnrichmentStatus.AwaitingModeration &&
			job.moderation === ModerationStatus.Pending
	);

	function handleApprove() {
		if (approveMatchId === null) return;
		void onApprove(approveMatchId, approveNotes.trim() || undefined);
	}

	function handleReject() {
		const trimmed = rejectReason.trim();
		if (!trimmed) return;
		void onReject(trimmed);
	}
</script>

<aside
	class="flex h-full w-full flex-col overflow-y-auto border-l bg-background p-4 md:w-[28rem]"
	aria-label="Enrichment job detail"
>
	<header class="mb-4 flex items-start justify-between">
		<div>
			<h2 class="text-lg font-semibold">Job #{job.id}</h2>
			<p class="text-xs text-muted-foreground">
				{EnrichmentScopeLabel[job.scope]} · {EnrichmentPriorityLabel[job.priority]} priority
			</p>
		</div>
		<Button variant="ghost" size="sm" onclick={onClose} aria-label="Close detail panel">
			<X class="h-4 w-4" />
		</Button>
	</header>

	<section class="mb-4 space-y-2">
		<div class="flex items-center gap-2">
			<Badge variant="secondary">{EnrichmentStatusLabel[job.status]}</Badge>
			{#if job.moderation !== undefined}
				<Badge variant="outline">Moderation: {ModerationStatusLabel[job.moderation]}</Badge>
			{/if}
		</div>
		<StageTimeline {job} />
	</section>

	<section class="mb-4 grid grid-cols-2 gap-3 text-xs">
		<div>
			<div class="font-medium text-muted-foreground">Created</div>
			<div>{formatDateTime(job.createdUtc)}</div>
		</div>
		<div>
			<div class="font-medium text-muted-foreground">Started</div>
			<div>{job.startedUtc ? formatDateTime(job.startedUtc) : '—'}</div>
		</div>
		<div>
			<div class="font-medium text-muted-foreground">Completed</div>
			<div>{job.completedUtc ? formatDateTime(job.completedUtc) : '—'}</div>
		</div>
		<div>
			<div class="font-medium text-muted-foreground">Attempts</div>
			<div>{job.attemptCount} / {job.maxAttempts}</div>
		</div>
		<div>
			<div class="font-medium text-muted-foreground">Matches</div>
			<div>{job.matchCount}</div>
		</div>
		<div>
			<div class="font-medium text-muted-foreground">Correlation</div>
			<div class="truncate font-mono">{job.correlationId ?? '—'}</div>
		</div>
		{#if job.boatId !== undefined}
			<div>
				<div class="font-medium text-muted-foreground">Boat ID</div>
				<div>#{job.boatId}</div>
			</div>
		{/if}
		{#if job.boatListingId !== undefined}
			<div>
				<div class="font-medium text-muted-foreground">Listing ID</div>
				<div>#{job.boatListingId}</div>
			</div>
		{/if}
		{#if job.make || job.model}
			<div class="col-span-2">
				<div class="font-medium text-muted-foreground">Make / Model</div>
				<div>
					{[job.make, job.model, job.year ? `(${job.year})` : null].filter(Boolean).join(' ')}
				</div>
			</div>
		{/if}
		{#if job.parentJobId !== undefined}
			<div>
				<div class="font-medium text-muted-foreground">Parent Job</div>
				<div>#{job.parentJobId}</div>
			</div>
		{/if}
	</section>

	{#if job.failureReason}
		<section class="mb-4 rounded border border-destructive/40 bg-destructive/10 p-3 text-xs">
			<div class="font-semibold text-destructive">Failure reason</div>
			<p class="mt-1 whitespace-pre-wrap">{job.failureReason}</p>
		</section>
	{/if}

	{#if job.moderationNotes}
		<section class="mb-4 rounded border bg-muted/30 p-3 text-xs">
			<div class="font-semibold">Moderation notes</div>
			<p class="mt-1 whitespace-pre-wrap">{job.moderationNotes}</p>
		</section>
	{/if}

	{#if canModerate}
		<section class="mb-4 space-y-3 rounded border p-3">
			<h3 class="text-sm font-semibold">Approve a match</h3>
			{#if job.matchCount === 0}
				<p class="text-xs text-muted-foreground">No matches are available for this job yet.</p>
			{:else}
				<p class="text-xs text-muted-foreground">
					{job.matchCount} match{job.matchCount === 1 ? '' : 'es'} attached. Enter the match ID you
					want to approve.
				</p>
				<label class="block text-xs">
					<span class="mb-1 block font-medium">Match ID</span>
					<input
						type="number"
						min="1"
						class="h-9 w-full rounded border bg-background px-2"
						bind:value={approveMatchId}
						disabled={busy || disabled}
					/>
				</label>
				<label class="block text-xs">
					<span class="mb-1 block font-medium">Notes (optional)</span>
					<textarea
						class="w-full rounded border bg-background p-2"
						rows="2"
						bind:value={approveNotes}
						disabled={busy || disabled}
					></textarea>
				</label>
				<Button
					size="sm"
					onclick={handleApprove}
					disabled={busy || disabled || approveMatchId === null}
				>
					Approve match
				</Button>
			{/if}

			<hr class="my-2" />

			<h3 class="text-sm font-semibold">Reject job</h3>
			<label class="block text-xs">
				<span class="mb-1 block font-medium">Reason</span>
				<textarea
					class="w-full rounded border bg-background p-2"
					rows="2"
					bind:value={rejectReason}
					disabled={busy || disabled}
				></textarea>
			</label>
			<Button
				size="sm"
				variant="destructive"
				onclick={handleReject}
				disabled={busy || disabled || rejectReason.trim() === ''}
			>
				Reject job
			</Button>
		</section>
	{/if}

	<footer class="mt-auto flex flex-wrap gap-2 pt-4">
		{#if canRetry}
			<Button size="sm" variant="outline" onclick={() => onRetry()} disabled={busy || disabled}>
				Retry
			</Button>
		{/if}
		{#if canCancel}
			<Button
				size="sm"
				variant="destructive"
				onclick={() => onCancel()}
				disabled={busy || disabled}
			>
				Cancel
			</Button>
		{/if}
	</footer>
</aside>
