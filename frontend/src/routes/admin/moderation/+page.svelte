<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { getContext, onMount } from 'svelte';
	import { apiService, type BulkModerationResultDto } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import ModerationRejectDialog from '$lib/components/admin/moderation/ModerationRejectDialog.svelte';
	import type { PendingSubmission } from './sections/types';
	import BulkFailuresBanner from './sections/BulkFailuresBanner.svelte';
	import SubmissionDetailsDialog from './sections/SubmissionDetailsDialog.svelte';
	import UserSubmissionsSection from './sections/UserSubmissionsSection.svelte';
	import { ADMIN_MODERATION_CONTEXT, type AdminModerationContext } from './context';

	type RejectPayload = { notes: string; category?: string; affectedFields?: string[] };

	interface RawSubmissionItem {
		id: number;
		type?: string;
		title?: string;
		make?: string;
		model?: string;
		submitterName?: string;
		submitterId?: number;
		submittedDate?: string;
		createdDate?: string;
		qualityScore?: number;
		status?: string;
		imageUrl?: string;
		primaryImageUrl?: string;
		price?: number;
		year?: number;
		yearBuilt?: number;
		length?: number;
		lengthOverall?: number;
		location?: string;
		description?: string;
		submitterApprovedCount?: number;
		submitterRejectedCount?: number;
	}

	const ctx = getContext<AdminModerationContext>(ADMIN_MODERATION_CONTEXT);

	let submissions = $state<PendingSubmission[]>([]);
	let loading = $state(true);
	let error = $state<string | null>(null);
	let currentPage = $state(1);
	let pageSize = $state(20);
	let totalCount = $state(0);
	let totalPages = $state(0);
	let typeTab = $state<'listings' | 'boats'>('listings');
	let processingIds = $state<Set<number>>(new Set());
	let selectedIds = $state<Set<number>>(new Set());

	let showRejectModal = $state(false);
	let rejectingSubmission = $state<PendingSubmission | null>(null);
	let showDetailsModal = $state(false);
	let viewingSubmission = $state<PendingSubmission | null>(null);
	let showBulkRejectDialog = $state(false);

	let lastBulkFailures = $state<BulkModerationResultDto['failures']>([]);
	let lastBulkAction = $state<'approved' | 'rejected' | null>(null);

	const hasSelected = $derived(selectedIds.size > 0);
	const allSelected = $derived(submissions.length > 0 && selectedIds.size === submissions.length);

	function mapToPendingSubmission(item: RawSubmissionItem & {
		submittedBy?: string;
		sourceMatchId?: number;
		hasDomCapture?: boolean;
		sailboatDataUrl?: string;
		confidenceScore?: number;
		isSystemDiscovered?: boolean;
	}): PendingSubmission {
		const rawType = item.type?.toLowerCase();
		const mappedType: 'listing' | 'boat' =
			rawType === 'listing' ? 'listing' :
			rawType === 'boat' || rawType === 'boatmodel' ? 'boat' :
			item.price !== undefined ? 'listing' : 'boat';

		return {
			id: item.id,
			type: mappedType,
			title: item.title || `${item.make} ${item.model}`,
			make: item.make || '',
			model: item.model || '',
			submitterName: item.submittedBy || item.submitterName || 'Unknown',
			submitterId: item.submitterId || 0,
			submittedDate: item.submittedDate || item.createdDate || '',
			qualityScore: item.qualityScore || item.confidenceScore || 0,
			status: item.status || 'Pending',
			imageUrl: item.imageUrl || item.primaryImageUrl,
			price: item.price,
			year: item.year || item.yearBuilt,
			length: item.length || item.lengthOverall,
			location: item.location,
			description: item.description,
			submitterApprovedCount: item.submitterApprovedCount || 0,
			submitterRejectedCount: item.submitterRejectedCount || 0,
			sourceMatchId: item.sourceMatchId,
			hasDomCapture: item.hasDomCapture,
			sailboatDataUrl: item.sailboatDataUrl,
			confidenceScore: item.confidenceScore,
			isSystemDiscovered: item.isSystemDiscovered
		};
	}

	async function load() {
		loading = true;
		error = null;
		try {
			const listingsOnly = typeTab === 'listings';
			const response = await apiService.getPendingSubmissions(currentPage, pageSize, listingsOnly, false);
			if (response.success && response.data) {
				const items = (response.data.items || []) as RawSubmissionItem[];
				submissions = items.map(mapToPendingSubmission);
				totalCount = response.data.totalCount || 0;
				totalPages = response.data.totalPages || Math.ceil(totalCount / pageSize);
			} else {
				error = response.error || 'Failed to load user submissions';
			}
		} catch (err) {
			error = err instanceof Error ? err.message : 'An error occurred';
			logger.error('Error loading user submissions:', err);
		} finally {
			loading = false;
		}
	}

	onMount(load);

	function adjustForType(type: 'listing' | 'boat', delta: number) {
		if (type === 'listing') ctx.adjustUserListings(delta);
		else ctx.adjustUserBoats(delta);
	}

	async function approve(submission: PendingSubmission) {
		processingIds.add(submission.id);
		processingIds = processingIds;
		try {
			const response = await apiService.approveSubmission({
				entityId: submission.id,
				isListing: submission.type === 'listing'
			});
			if (response.success) {
				submissions = submissions.filter((s) => s.id !== submission.id);
				totalCount--;
				adjustForType(submission.type, -1);
				notifications.add({ type: 'success', title: 'Approved', message: `${submission.title} has been approved.` });
			} else {
				notifications.add({ type: 'error', title: 'Error', message: response.error || 'Failed to approve submission' });
			}
		} catch {
			notifications.add({ type: 'error', title: 'Error', message: 'Failed to approve submission' });
		} finally {
			processingIds.delete(submission.id);
			processingIds = processingIds;
		}
	}

	function openRejectModal(submission: PendingSubmission) {
		rejectingSubmission = submission;
		showRejectModal = true;
	}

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
		if (payload.affectedFields && payload.affectedFields.length > 0) {
			parts.push(`[Fields: ${payload.affectedFields.join(', ')}]`);
		}
		parts.push(payload.notes.trim());
		return parts.join(' ');
	}

	async function confirmReject(payload: RejectPayload) {
		if (!rejectingSubmission || !payload.notes.trim()) {
			notifications.add({ type: 'error', title: 'Error', message: 'Rejection reason is required' });
			return;
		}
		const submission = rejectingSubmission;
		processingIds.add(submission.id);
		processingIds = processingIds;
		try {
			const response = await apiService.rejectSubmission({
				entityId: submission.id,
				isListing: submission.type === 'listing',
				notes: formatRejectionNotes(payload)
			});
			if (response.success) {
				submissions = submissions.filter((s) => s.id !== submission.id);
				totalCount--;
				adjustForType(submission.type, -1);
				showRejectModal = false;
				rejectingSubmission = null;
				notifications.add({ type: 'success', title: 'Rejected', message: 'Submission has been rejected.' });
			} else {
				notifications.add({ type: 'error', title: 'Error', message: response.error || 'Failed to reject submission' });
			}
		} catch {
			notifications.add({ type: 'error', title: 'Error', message: 'Failed to reject submission' });
		} finally {
			processingIds.delete(submission.id);
			processingIds = processingIds;
		}
	}

	function toggleSelect(id: number) {
		if (selectedIds.has(id)) selectedIds.delete(id);
		else selectedIds.add(id);
		selectedIds = selectedIds;
	}

	function toggleSelectAll() {
		if (allSelected) selectedIds.clear();
		else submissions.forEach((s) => selectedIds.add(s.id));
		selectedIds = selectedIds;
	}

	function clearSelection() {
		selectedIds.clear();
		selectedIds = selectedIds;
	}

	function surfaceOutcome(result: BulkModerationResultDto, action: 'approved' | 'rejected', attempted: number) {
		lastBulkFailures = result.failures;
		lastBulkAction = action;
		if (result.failureCount === 0) {
			notifications.add({
				type: 'success',
				title: action === 'approved' ? 'Bulk Approve Complete' : 'Bulk Reject Complete',
				message: `${result.successCount} of ${attempted} ${action}.`
			});
		} else {
			result.failures.forEach((f) =>
				logger.error(`Bulk ${action} failed for ${f.isListing ? 'listing' : 'boat'} ${f.entityId}: ${f.code} ${f.message}`)
			);
			notifications.add({
				type: 'warning',
				title: `Bulk ${action === 'approved' ? 'Approve' : 'Reject'} Partial`,
				message: `${result.successCount} ${action}, ${result.failureCount} failed. See details below.`
			});
		}
	}

	async function bulkApprove() {
		if (selectedIds.size === 0) return;
		const toApprove = submissions.filter((s) => selectedIds.has(s.id));
		const items = toApprove.map((s) => ({ entityId: s.id, isListing: s.type === 'listing' }));
		toApprove.forEach((s) => processingIds.add(s.id));
		processingIds = processingIds;
		const response = await apiService.bulkApproveModeration(items);
		const result = response?.data;
		if (!response?.success || !result) {
			toApprove.forEach((s) => processingIds.delete(s.id));
			processingIds = processingIds;
			notifications.add({ type: 'error', title: 'Bulk Approve Failed', message: response?.message || 'Server error during bulk approve.' });
			return;
		}
		const succeededSet = new Set(result.succeeded);
		submissions = submissions.filter((s) => {
			if (!succeededSet.has(s.id)) return true;
			totalCount--;
			adjustForType(s.type, -1);
			return false;
		});
		toApprove.forEach((s) => processingIds.delete(s.id));
		processingIds = processingIds;
		clearSelection();
		surfaceOutcome(result, 'approved', toApprove.length);
	}

	function requestBulkReject() {
		if (selectedIds.size === 0) return;
		showBulkRejectDialog = true;
	}

	async function confirmBulkReject(payload: RejectPayload) {
		if (!payload.notes.trim()) return;
		const reason = formatRejectionNotes(payload);
		showBulkRejectDialog = false;
		const toReject = submissions.filter((s) => selectedIds.has(s.id));
		const items = toReject.map((s) => ({ entityId: s.id, isListing: s.type === 'listing' }));
		toReject.forEach((s) => processingIds.add(s.id));
		processingIds = processingIds;
		const response = await apiService.bulkRejectModeration(items, reason);
		const result = response?.data;
		if (!response?.success || !result) {
			toReject.forEach((s) => processingIds.delete(s.id));
			processingIds = processingIds;
			notifications.add({ type: 'error', title: 'Bulk Reject Failed', message: response?.message || 'Server error during bulk reject.' });
			return;
		}
		const succeededSet = new Set(result.succeeded);
		submissions = submissions.filter((s) => {
			if (!succeededSet.has(s.id)) return true;
			totalCount--;
			adjustForType(s.type, -1);
			return false;
		});
		toReject.forEach((s) => processingIds.delete(s.id));
		processingIds = processingIds;
		clearSelection();
		surfaceOutcome(result, 'rejected', toReject.length);
	}

	function handleTypeTabChange(tab: string) {
		typeTab = tab as 'listings' | 'boats';
		currentPage = 1;
		clearSelection();
		load();
	}

	function goToPage(page: number) {
		currentPage = page;
		load();
	}

	function dismissBulkFailures() {
		lastBulkFailures = [];
		lastBulkAction = null;
	}

	function openDetailsModal(submission: PendingSubmission) {
		viewingSubmission = submission;
		showDetailsModal = true;
	}

	function handleDetailsApprove() {
		if (!viewingSubmission) return;
		const sub = viewingSubmission;
		showDetailsModal = false;
		approve(sub);
	}

	function handleDetailsReject() {
		if (!viewingSubmission) return;
		const sub = viewingSubmission;
		showDetailsModal = false;
		openRejectModal(sub);
	}
</script>

<BulkFailuresBanner failures={lastBulkFailures} action={lastBulkAction} onDismiss={dismissBulkFailures} />

<UserSubmissionsSection
	{submissions}
	{loading}
	{error}
	{typeTab}
	{processingIds}
	{selectedIds}
	{hasSelected}
	{allSelected}
	userListingsCount={ctx.userListingsCount}
	userBoatsCount={ctx.userBoatsCount}
	{currentPage}
	{totalPages}
	onTypeTabChange={handleTypeTabChange}
	onToggleSelect={toggleSelect}
	onToggleSelectAll={toggleSelectAll}
	onClearSelection={clearSelection}
	onBulkApprove={bulkApprove}
	onBulkReject={requestBulkReject}
	onApprove={approve}
	onReject={openRejectModal}
	onViewDetails={openDetailsModal}
	onRetry={load}
	onPageChange={goToPage}
/>

<ModerationRejectDialog
	bind:open={showRejectModal}
	title="Reject Submission"
	description={`Why are you rejecting "${rejectingSubmission?.title ?? 'this submission'}"? The reason is saved for audit and, for user submissions, sent to the submitter.`}
	onConfirm={confirmReject}
	onCancel={() => {
		showRejectModal = false;
		rejectingSubmission = null;
	}}
/>

<SubmissionDetailsDialog
	bind:open={showDetailsModal}
	submission={viewingSubmission}
	onClose={() => (showDetailsModal = false)}
	onApprove={handleDetailsApprove}
	onReject={handleDetailsReject}
/>

<ModerationRejectDialog
	bind:open={showBulkRejectDialog}
	title="Bulk Reject"
	description="Reason applied to every selected item. Recorded in the rejection log."
	onConfirm={confirmBulkReject}
	onCancel={() => (showBulkRejectDialog = false)}
/>
