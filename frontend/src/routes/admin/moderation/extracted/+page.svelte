<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { getContext, onMount } from 'svelte';
	import { Button } from '$lib/components/ui/button';
	import * as extractionReviewService from '$lib/services/extractionReviewService';
	import type { ExtractionReviewListItem } from '$lib/types/extractionReview';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { CheckCircle, XCircle } from '@lucide/svelte';
	import ExtractionReviewPanel from '$lib/components/admin/scrapers/extraction/ExtractionReviewPanel.svelte';
	import ModerationRejectDialog from '$lib/components/admin/moderation/ModerationRejectDialog.svelte';
	import ExtractedListingsSection from '../sections/ExtractedListingsSection.svelte';
	import { ADMIN_MODERATION_CONTEXT, type AdminModerationContext } from '../context';

	type RejectPayload = { notes: string; category?: string; affectedFields?: string[] };

	const ctx = getContext<AdminModerationContext>(ADMIN_MODERATION_CONTEXT);

	let listings = $state<ExtractionReviewListItem[]>([]);
	let loading = $state(true);
	let error = $state<string | null>(null);
	let currentPage = $state(1);
	let pageSize = $state(20);
	let totalPages = $state(0);
	let processingIds = $state<Set<number>>(new Set());
	let selectedIds = $state<Set<number>>(new Set());

	let showRejectDialog = $state(false);
	let rejectingItem = $state<ExtractionReviewListItem | null>(null);
	let showBulkRejectDialog = $state(false);
	let showDomPreview = $state(false);
	let selectedForDom = $state<ExtractionReviewListItem | null>(null);
	let fullReviewListingId = $state<number | null>(null);

	const hasSelected = $derived(selectedIds.size > 0);
	const allSelected = $derived(listings.length > 0 && selectedIds.size === listings.length);

	const REJECTION_CATEGORY_LABELS: Record<string, string> = {
		wrong_field_value: 'Wrong Field Value',
		wrong_element: 'Wrong Element Selected',
		missing_data: 'Missing Critical Data',
		duplicate_listing: 'Duplicate Listing',
		not_a_listing: 'Not a Boat Listing',
		parsing_error: 'Parsing Error',
		wrong_currency: 'Wrong Currency/Units',
		low_quality_data: 'Low Quality Data',
		spam_or_irrelevant: 'Spam / Irrelevant'
	};

	function formatRejectionNotes(payload: RejectPayload): string {
		const parts: string[] = [];
		if (payload.category) {
			parts.push(`[Category: ${REJECTION_CATEGORY_LABELS[payload.category] ?? payload.category}]`);
		}
		if (payload.affectedFields?.length) {
			parts.push(`[Fields: ${payload.affectedFields.join(', ')}]`);
		}
		parts.push(payload.notes.trim());
		return parts.join(' ');
	}

	async function load() {
		loading = true;
		error = null;
		try {
			const result = await extractionReviewService.getPendingReviews({
				status: 'Pending',
				page: currentPage,
				pageSize
			});
			listings = result.items;
			totalPages = result.totalPages;
		} catch (err) {
			error = err instanceof Error ? err.message : 'An error occurred';
			logger.error('Error loading extracted listings:', err);
		} finally {
			loading = false;
		}
	}

	onMount(load);

	async function approve(item: ExtractionReviewListItem) {
		processingIds.add(item.id);
		processingIds = processingIds;
		try {
			await extractionReviewService.approveReview(item.id, { reviewNotes: 'Approved from moderation queue' });
			listings = listings.filter((l) => l.id !== item.id);
			ctx.adjustExtractedListings(-1);
			notifications.add({ type: 'success', title: 'Approved', message: `Listing from ${item.domain} has been approved.` });
		} catch (err) {
			notifications.add({ type: 'error', title: 'Error', message: err instanceof Error ? err.message : 'Failed to approve listing' });
		} finally {
			processingIds.delete(item.id);
			processingIds = processingIds;
		}
	}

	async function rejectListing(item: ExtractionReviewListItem, reason: string, category?: string, affectedFields?: string[]) {
		processingIds.add(item.id);
		processingIds = processingIds;
		try {
			await extractionReviewService.rejectReview(item.id, {
				reviewNotes: reason,
				rejectionCategory: category,
				affectedFields
			});
			listings = listings.filter((l) => l.id !== item.id);
			ctx.adjustExtractedListings(-1);
			notifications.add({ type: 'success', title: 'Rejected', message: `Listing from ${item.domain} has been rejected.` });
		} catch (err) {
			notifications.add({ type: 'error', title: 'Error', message: err instanceof Error ? err.message : 'Failed to reject listing' });
		} finally {
			processingIds.delete(item.id);
			processingIds = processingIds;
		}
	}

	function requestReject(item: ExtractionReviewListItem) {
		rejectingItem = item;
		showRejectDialog = true;
	}

	async function confirmReject(payload: RejectPayload) {
		if (!rejectingItem || !payload.notes.trim()) return;
		const item = rejectingItem;
		showRejectDialog = false;
		rejectingItem = null;
		await rejectListing(item, payload.notes.trim(), payload.category, payload.affectedFields);
	}

	function toggleSelect(id: number) {
		if (selectedIds.has(id)) selectedIds.delete(id);
		else selectedIds.add(id);
		selectedIds = selectedIds;
	}

	function toggleSelectAll() {
		if (allSelected) selectedIds.clear();
		else listings.forEach((s) => selectedIds.add(s.id));
		selectedIds = selectedIds;
	}

	function clearSelection() {
		selectedIds.clear();
		selectedIds = selectedIds;
	}

	async function bulkApprove() {
		if (selectedIds.size === 0) return;
		const toApprove = listings.filter((s) => selectedIds.has(s.id));
		for (const item of toApprove) {
			await approve(item);
		}
		clearSelection();
	}

	function requestBulkReject() {
		if (selectedIds.size === 0) return;
		showBulkRejectDialog = true;
	}

	async function confirmBulkReject(payload: RejectPayload) {
		if (!payload.notes.trim()) return;
		const reason = formatRejectionNotes(payload);
		showBulkRejectDialog = false;
		const toReject = listings.filter((s) => selectedIds.has(s.id));
		for (const item of toReject) {
			await rejectListing(item, reason);
		}
		clearSelection();
		notifications.add({ type: 'success', title: 'Bulk Rejection Complete', message: `${toReject.length} listings rejected.` });
	}

	function toggleDomPreview(item: ExtractionReviewListItem) {
		if (showDomPreview && selectedForDom?.id === item.id) {
			showDomPreview = false;
			selectedForDom = null;
			return;
		}
		showDomPreview = true;
		selectedForDom = item;
	}

	function closeDomPreview() {
		showDomPreview = false;
		selectedForDom = null;
	}

	function goToPage(page: number) {
		currentPage = page;
		load();
	}

	function openFullReview(listing: ExtractionReviewListItem) {
		showDomPreview = false;
		selectedForDom = null;
		fullReviewListingId = listing.id;
	}

	function closeFullReview() {
		fullReviewListingId = null;
	}

	function handleFullReviewApproved() {
		fullReviewListingId = null;
		notifications.add({ type: 'success', title: 'Approved', message: 'Extraction approved' });
		load();
		ctx.refreshCounts();
	}

	function handleFullReviewRejected() {
		fullReviewListingId = null;
		notifications.add({ type: 'success', title: 'Rejected', message: 'Extraction rejected' });
		load();
		ctx.refreshCounts();
	}
</script>

{#if fullReviewListingId}
	<div class="fixed inset-0 z-50 bg-white dark:bg-slate-950">
		<ExtractionReviewPanel
			reviewId={fullReviewListingId}
			onApproved={handleFullReviewApproved}
			onRejected={handleFullReviewRejected}
			onClose={closeFullReview}
		/>
	</div>
{/if}

{#if hasSelected}
	<div class="flex flex-wrap items-center justify-between gap-2 rounded-md border border-cyan-400/20 bg-cyan-400/5 px-3 py-2 text-sm text-cyan-100">
		<span>{selectedIds.size} selected</span>
		<div class="flex flex-wrap items-center gap-2">
			<Button variant="outline" size="sm" onclick={bulkApprove}>
				<CheckCircle class="mr-1 h-4 w-4" /> Bulk approve
			</Button>
			<Button variant="outline" size="sm" onclick={requestBulkReject}>
				<XCircle class="mr-1 h-4 w-4" /> Bulk reject
			</Button>
			<Button variant="ghost" size="sm" onclick={clearSelection}>Clear</Button>
		</div>
	</div>
{/if}

<ExtractedListingsSection
	{listings}
	{loading}
	{error}
	{processingIds}
	{selectedIds}
	{allSelected}
	{currentPage}
	{totalPages}
	{showDomPreview}
	{selectedForDom}
	onToggleSelect={toggleSelect}
	onToggleSelectAll={toggleSelectAll}
	onApprove={approve}
	onReject={requestReject}
	onOpenFullReview={openFullReview}
	onToggleDomPreview={toggleDomPreview}
	onCloseDomPreview={closeDomPreview}
	onRetry={load}
	onPageChange={goToPage}
/>

<ModerationRejectDialog
	bind:open={showRejectDialog}
	title="Reject Extracted Listing"
	description={`Why are you rejecting this listing from "${rejectingItem?.domain ?? 'unknown source'}"? Category + affected fields feed the extraction learner.`}
	onConfirm={confirmReject}
	onCancel={() => {
		showRejectDialog = false;
		rejectingItem = null;
	}}
/>

<ModerationRejectDialog
	bind:open={showBulkRejectDialog}
	title="Bulk Reject Listings"
	description="Reason applied to every selected listing. Recorded in the rejection log."
	onConfirm={confirmBulkReject}
	onCancel={() => (showBulkRejectDialog = false)}
/>
