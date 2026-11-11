<script lang="ts">
    import { onMount } from 'svelte';
    import type {
        ExtractionReview,
        ExtractionReviewListItem,
        ExtractedElement,
        FieldCorrection,
        ApproveExtractionRequest,
        RejectExtractionRequest,
        ReviewStatus
    } from '$lib/types/extractionReview';
    import { formatReviewStatus, getStatusColor, getStatusBgColor } from '$lib/types/extractionReview';
    import * as reviewService from '$lib/services/extractionReviewService';
    import { logger } from '$lib/utils/logger';
    import DomReplayViewer from './DomReplayViewer.svelte';

    const log = logger.scoped('ExtractionReviewPanel');
    import FieldEditor from './FieldEditor.svelte';
    import ExtractionComparisonView from './ExtractionComparisonView.svelte';
    import RejectionDialog from './RejectionDialog.svelte';
    import BulkReviewActions from './BulkReviewActions.svelte';
    import FullEditModePanel from './FullEditModePanel.svelte';

    interface Props {
        reviewId?: number;
        reviews?: ExtractionReviewListItem[];
        onApproved?: (review: ExtractionReview) => void;
        onRejected?: (review: ExtractionReview) => void;
        onBulkApproved?: (count: number, reviewIds: number[]) => void;
        onClose?: () => void;
    }

    let { reviewId, reviews = [], onApproved, onRejected, onBulkApproved, onClose }: Props = $props();

    // Determine if we're in list mode (bulk operations) or single review mode
    let isListMode = $derived(reviews.length > 0 && !reviewId);

    // State
    let loading = $state(true);
    let error = $state<string | null>(null);
    let review = $state<ExtractionReview | null>(null);
    let elements = $state<ExtractedElement[]>([]);
    let extractedData = $state<Record<string, unknown>>({});
    let pendingCorrections = $state<FieldCorrection[]>([]);
    let approvalNotes = $state('');
    let promoteToFixture = $state(false);
    let showRejectModal = $state(false);
    let processing = $state(false);

    // Full Edit Mode state
    let fullEditMode = $state(false);

    // Layout state
    let viewMode = $state<'split' | 'dom' | 'fields' | 'compare'>('dom');
    let selectedElement = $state<ExtractedElement | null>(null);
    let comparisonSelectedField = $state<string | null>(null);

    onMount(async () => {
        // Only load single review if we have a reviewId (not in list mode)
        if (reviewId && !isListMode) {
            await loadReview();
        } else if (isListMode) {
            // In list mode, no loading needed - reviews are passed as prop
            loading = false;
        }
    });

    async function loadReview() {
        if (!reviewId) {
            error = 'No review ID provided';
            loading = false;
            return;
        }

        loading = true;
        error = null;

        try {
            review = await reviewService.getReviewById(reviewId);

            if (review.extractionCapture?.extractedDataJson) {
                try {
                    extractedData = JSON.parse(review.extractionCapture.extractedDataJson);
                } catch (err) {
                    log.warn('Invalid extractedDataJson; defaulting to empty', { error: String(err) });
                    extractedData = {};
                }
            }

            if (review.extractionCaptureId) {
                try {
                    elements = await reviewService.getExtractedElements(review.extractionCaptureId);
                } catch (err) {
                    log.warn('getExtractedElements failed; defaulting to empty list', { error: String(err) });
                    elements = [];
                }
            }

            // Default-check "Promote to fixture" when the capture is high
            // quality AND we have a DOM replay to pull HTML from AND we
            // haven't already promoted this listing.
            const hasDomReplay = review.domReplayCapture != null;
            promoteToFixture = (
                review.qualityLevel === 'EXCELLENT'
                && hasDomReplay
                && !review.hasPromotedFixture
            );
        } catch (e) {
            error = e instanceof Error ? e.message : 'Failed to load review';
        } finally {
            loading = false;
        }
    }

    function handleElementClick(element: ExtractedElement) {
        selectedElement = element;
    }

    function handleFieldChange(fieldName: string, originalValue: unknown, newValue: unknown) {
        const existingIdx = pendingCorrections.findIndex(c => c.fieldName === fieldName);

        if (originalValue === newValue) {
            // Remove correction if value reverted to original
            if (existingIdx >= 0) {
                pendingCorrections = pendingCorrections.filter((_, i) => i !== existingIdx);
            }
        } else {
            const correction: FieldCorrection = {
                fieldName,
                originalValue: String(originalValue ?? ''),
                newValue: String(newValue ?? ''),
                editedAt: new Date().toISOString(),
                reason: null
            };

            if (existingIdx >= 0) {
                pendingCorrections = [
                    ...pendingCorrections.slice(0, existingIdx),
                    correction,
                    ...pendingCorrections.slice(existingIdx + 1)
                ];
            } else {
                pendingCorrections = [...pendingCorrections, correction];
            }
        }
    }

    function handleCorrectionsUpdate(corrections: FieldCorrection[]) {
        pendingCorrections = corrections;
    }

    async function handleApprove() {
        if (!review) return;
        processing = true;
        error = null;

        try {
            const request: ApproveExtractionRequest = {
                reviewNotes: approvalNotes || undefined,
                fieldCorrections: pendingCorrections.length > 0 ? pendingCorrections : undefined,
                promoteToFixture: promoteToFixture && canPromoteToFixture ? true : undefined
            };

            const result = await reviewService.approveReview(review.id, request);
            onApproved?.(result);
        } catch (e) {
            error = e instanceof Error ? e.message : 'Failed to approve';
        } finally {
            processing = false;
        }
    }

    async function handleReject(request: RejectExtractionRequest) {
        if (!review) return;
        processing = true;
        error = null;

        try {
            const result = await reviewService.rejectReview(review.id, request);
            showRejectModal = false;
            onRejected?.(result);
        } catch (e) {
            error = e instanceof Error ? e.message : 'Failed to reject';
        } finally {
            processing = false;
        }
    }

    async function handleFullEditApprove(corrections: FieldCorrection[], notes: string) {
        if (!review) return;

        const request: ApproveExtractionRequest = {
            reviewNotes: notes,
            fieldCorrections: corrections.length > 0 ? corrections : undefined,
            promoteToFixture: promoteToFixture && canPromoteToFixture ? true : undefined
        };

        const result = await reviewService.approveReview(review.id, request);
        onApproved?.(result);
    }

    // Derived values
    let hasChanges = $derived(pendingCorrections.length > 0);
    let canApprove = $derived(review?.status === 'Pending' || review?.status === 'NeedsEdit');
    let canReject = $derived(review?.status === 'Pending' || review?.status === 'NeedsEdit');
    let uniqueFieldNames = $derived([...new Set(elements.map(e => e.fieldName))].filter(Boolean));
    // Can't promote to fixture without a DOM replay (that's where the HTML
    // comes from), and not meaningful to re-promote a review whose listing is
    // already in the fixture library.
    let canPromoteToFixture = $derived(
        review != null
        && review.domReplayCapture != null
        && !review.hasPromotedFixture
    );

    function getQualityColor(level: string): string {
        switch (level) {
            case 'EXCELLENT': return 'text-green-600 bg-green-100';
            case 'GOOD': return 'text-blue-600 bg-blue-100';
            case 'ACCEPTABLE': return 'text-yellow-600 bg-yellow-100';
            case 'POOR': return 'text-orange-600 bg-orange-100';
            case 'FAILED': return 'text-red-600 bg-red-100';
            default: return 'text-muted-foreground bg-gray-100';
        }
    }

    function toggleFullEditMode() {
        fullEditMode = !fullEditMode;
    }
</script>

<div class="extraction-review-panel h-full flex flex-col bg-gray-50">
    <!-- Header -->
    <div class="bg-card border-b px-6 py-4">
        <div class="flex items-center justify-between">
            <div class="flex items-center gap-4">
                <button type="button"
                    class="p-2 hover:bg-gray-100 rounded-lg transition-colors"
                    onclick={onClose}
                    title="Close"
                    aria-label="Close review panel"
                >
                    <svg class="w-5 h-5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                        <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M6 18L18 6M6 6l12 12" />
                    </svg>
                </button>
                <div>
                    {#if isListMode}
                        <h2 class="text-lg font-semibold text-foreground">
                            Bulk Review Extractions
                        </h2>
                        <p class="text-sm text-muted-foreground mt-1">
                            {reviews.length} review(s) available
                        </p>
                    {:else}
                        <h2 class="text-lg font-semibold text-foreground">
                            Review Extraction #{reviewId}
                        </h2>
                        {#if review}
                            <div class="flex items-center gap-3 text-sm text-muted-foreground mt-1">
                                <span>{review.extractionCapture?.domain || 'Unknown source'}</span>
                                <span class="px-2 py-0.5 rounded text-xs font-medium {getQualityColor(review.qualityLevel)}">
                                    {review.qualityLevel} ({(review.qualityScore * 100).toFixed(0)}%)
                                </span>
                                {#if review.autoApproved}
                                    <span class="px-2 py-0.5 rounded text-xs bg-purple-100 text-purple-700">
                                        Auto-Approved
                                    </span>
                                {/if}
                            </div>
                        {/if}
                    {/if}
                </div>
            </div>

            <div class="flex items-center gap-3">
                {#if isListMode}
                    <!-- Bulk actions rendered by BulkReviewActions header button -->
                {:else}
                    <!-- Full Edit Mode toggle -->
                    {#if canApprove}
                        <button type="button"
                            class="px-3 py-1.5 text-sm rounded-lg border transition-colors {fullEditMode
                                ? 'bg-purple-600 text-white border-purple-600 hover:bg-purple-700'
                                : 'bg-card text-purple-600 border-purple-300 hover:bg-purple-50'}"
                            onclick={toggleFullEditMode}
                            title="Toggle full edit mode to edit all fields"
                        >
                            <span class="flex items-center gap-1.5">
                                <svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                                    <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M11 5H6a2 2 0 00-2 2v11a2 2 0 002 2h11a2 2 0 002-2v-5m-1.414-9.414a2 2 0 112.828 2.828L11.828 15H9v-2.828l8.586-8.586z" />
                                </svg>
                                {fullEditMode ? 'Exit Full Edit' : 'Full Edit Mode'}
                            </span>
                        </button>
                    {/if}

                    <!-- View mode toggle -->
                    <div class="flex items-center gap-2 bg-gray-100 p-1 rounded-lg">
                        <button type="button"
                            class="px-3 py-1.5 text-sm rounded {viewMode === 'compare' ? 'bg-card shadow text-foreground' : 'text-muted-foreground hover:text-foreground'}"
                            onclick={() => viewMode = 'compare'}
                            disabled={fullEditMode}
                            title="Side-by-side comparison of HTML and extracted data with confidence scores"
                        >
                            Compare
                        </button>
                        <button type="button"
                            class="px-3 py-1.5 text-sm rounded {viewMode === 'split' ? 'bg-card shadow text-foreground' : 'text-muted-foreground hover:text-foreground'}"
                            onclick={() => viewMode = 'split'}
                            disabled={fullEditMode}
                        >
                            Split
                        </button>
                        <button type="button"
                            class="px-3 py-1.5 text-sm rounded {viewMode === 'dom' ? 'bg-card shadow text-foreground' : 'text-muted-foreground hover:text-foreground'}"
                            onclick={() => viewMode = 'dom'}
                            disabled={fullEditMode}
                        >
                            DOM View
                        </button>
                        <button type="button"
                            class="px-3 py-1.5 text-sm rounded {viewMode === 'fields' ? 'bg-card shadow text-foreground' : 'text-muted-foreground hover:text-foreground'}"
                            onclick={() => viewMode = 'fields'}
                            disabled={fullEditMode}
                        >
                            Fields Only
                        </button>
                    </div>
                {/if}
            </div>
        </div>
    </div>

    <!-- Error display -->
    {#if error}
        <div class="mx-6 mt-4 p-3 bg-red-50 border border-red-200 rounded-lg text-red-700 text-sm">
            {error}
            <button type="button" class="ml-2 underline" onclick={() => error = null}>Dismiss</button>
        </div>
    {/if}

    <!-- Main content -->
    {#if loading}
        <div class="flex-1 flex items-center justify-center">
            <div class="text-muted-foreground">Loading review...</div>
        </div>
    {:else if isListMode}
        <!-- List Mode: Bulk review selection -->
        <BulkReviewActions {reviews} {onBulkApproved} />
    {:else if review}
        {#if fullEditMode}
            <!-- Full Edit Mode -->
            <FullEditModePanel
                {extractedData}
                reviewId={review.id}
                onApprove={handleFullEditApprove}
                onCancel={toggleFullEditMode}
            />

            <!-- Source URL reference -->
            {#if review.extractionCapture?.sourceUrl}
                <div class="mx-6 mb-4 bg-gray-100 rounded-lg p-3 text-sm">
                    <span class="text-muted-foreground">Source:</span>
                    <a
                        href={review.extractionCapture.sourceUrl}
                        target="_blank"
                        rel="noopener noreferrer"
                        class="text-blue-600 hover:underline ml-2 truncate inline-block max-w-lg"
                    >
                        {review.extractionCapture.sourceUrl}
                    </a>
                </div>
            {/if}
        {:else}
            <!-- Comparison View Mode -->
            {#if viewMode === 'compare'}
                <div class="flex-1 overflow-hidden">
                    {#if review.extractionCaptureId}
                        <ExtractionComparisonView
                            captureId={review.extractionCaptureId}
                            sourceUrl={review.extractionCapture?.sourceUrl}
                            {extractedData}
                            {elements}
                            selectedField={comparisonSelectedField}
                            onFieldSelect={(field) => comparisonSelectedField = field}
                        />
                    {:else}
                        <div class="flex flex-col items-center justify-center h-full text-muted-foreground p-8">
                            <svg class="w-16 h-16 text-gray-300 mb-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 5H7a2 2 0 00-2 2v12a2 2 0 002 2h10a2 2 0 002-2V7a2 2 0 00-2-2h-2M9 5a2 2 0 002 2h2a2 2 0 002-2M9 5a2 2 0 012-2h2a2 2 0 012 2" />
                            </svg>
                            <p class="text-muted-foreground font-medium mb-2 text-lg">No DOM Capture Available for Comparison</p>
                            <p class="text-gray-400 text-sm text-center max-w-md mb-4">
                                The comparison view requires a captured DOM snapshot to highlight where values were extracted from.
                                Try using the "Fields Only" view to review the extracted data.
                            </p>
                            <button type="button"
                                class="px-4 py-2 bg-blue-600 text-white rounded-lg hover:bg-blue-700 transition-colors"
                                onclick={() => viewMode = 'fields'}
                            >
                                Switch to Fields View
                            </button>
                        </div>
                    {/if}
                </div>
            {:else}
            <!-- Normal View Mode -->
            <div class="flex-1 overflow-hidden flex {viewMode === 'split' ? 'flex-row' : 'flex-col'}">
                <!-- DOM Viewer -->
                {#if viewMode === 'split' || viewMode === 'dom'}
                    <div class="{viewMode === 'split' ? 'w-1/2 border-r' : 'flex-1'} overflow-auto p-4">
                        {#if review.extractionCaptureId}
                            <DomReplayViewer
                                captureId={review.extractionCaptureId}
                                sourceUrl={review.extractionCapture?.sourceUrl}
                                onElementClick={handleElementClick}
                            />
                        {:else}
                            <div class="flex flex-col items-center justify-center h-full text-muted-foreground p-8">
                                <svg class="w-12 h-12 text-gray-400 mb-3" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                                    <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 12h6m-6 4h6m2 5H7a2 2 0 01-2-2V5a2 2 0 012-2h5.586a1 1 0 01.707.293l5.414 5.414a1 1 0 01.293.707V19a2 2 0 01-2 2z" />
                                </svg>
                                <p class="text-muted-foreground font-medium mb-2">No DOM capture available</p>
                                <p class="text-gray-400 text-sm text-center max-w-xs mb-4">
                                    The page HTML was not captured for this extraction.
                                    You can still review the extracted fields.
                                </p>
                                {#if review.extractionCapture?.sourceUrl}
                                    <a
                                        href={review.extractionCapture.sourceUrl}
                                        target="_blank"
                                        rel="noopener noreferrer"
                                        class="inline-flex items-center gap-2 px-4 py-2 bg-blue-600 text-white rounded hover:bg-blue-700 transition-colors text-sm"
                                    >
                                        <svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                                            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M10 6H6a2 2 0 00-2 2v10a2 2 0 002 2h10a2 2 0 002-2v-4M14 4h6m0 0v6m0-6L10 14" />
                                        </svg>
                                        View Original Page
                                    </a>
                                {/if}
                            </div>
                        {/if}
                    </div>
                {/if}

                <!-- Field Editor -->
                {#if viewMode === 'split' || viewMode === 'fields'}
                    <div class="{viewMode === 'split' ? 'w-1/2' : 'flex-1'} overflow-auto p-4">
                        <div class="bg-card rounded-lg shadow p-4">
                            <FieldEditor
                                {extractedData}
                                {elements}
                                onFieldChange={handleFieldChange}
                                onSave={handleCorrectionsUpdate}
                                readonly={!canApprove}
                            />
                        </div>

                        <!-- Selected element info -->
                        {#if selectedElement}
                            <div class="mt-4 bg-blue-50 rounded-lg p-4 border border-blue-200">
                                <h4 class="font-medium text-blue-800 mb-2">Selected Element</h4>
                                <dl class="text-sm space-y-1">
                                    <div class="flex">
                                        <dt class="w-24 text-blue-600">Field:</dt>
                                        <dd class="text-blue-800">{selectedElement.fieldName}</dd>
                                    </div>
                                    <div class="flex">
                                        <dt class="w-24 text-blue-600">Value:</dt>
                                        <dd class="text-blue-800 truncate">{selectedElement.extractedValue || '(empty)'}</dd>
                                    </div>
                                    <div class="flex">
                                        <dt class="w-24 text-blue-600">Confidence:</dt>
                                        <dd class="text-blue-800">{(selectedElement.confidence * 100).toFixed(0)}%</dd>
                                    </div>
                                    <div class="flex">
                                        <dt class="w-24 text-blue-600">Stage:</dt>
                                        <dd class="text-blue-800">{selectedElement.extractedAtStage}</dd>
                                    </div>
                                    {#if selectedElement.cssSelector}
                                        <div class="flex">
                                            <dt class="w-24 text-blue-600">Selector:</dt>
                                            <dd class="text-blue-800 font-mono text-xs truncate">{selectedElement.cssSelector}</dd>
                                        </div>
                                    {/if}
                                </dl>
                            </div>
                        {/if}
                    </div>
                {/if}
            </div>
            {/if}

            <!-- Action bar (normal mode only - full edit has its own) -->
            <div class="bg-card border-t px-6 py-4">
                <div class="flex items-center justify-between">
                    <div class="flex items-center gap-4">
                        {#if hasChanges}
                            <span class="text-sm text-orange-600">
                                {pendingCorrections.length} field correction(s) pending
                            </span>
                        {/if}

                        {#if review.flaggedFields && review.flaggedFields.length > 0}
                            <span class="text-sm text-red-600">
                                {review.flaggedFields.length} field(s) flagged for review
                            </span>
                        {/if}
                    </div>

                    <div class="flex items-center gap-3">
                        <!-- Promote to fixture library (only for Pending approvals) -->
                        {#if canApprove}
                            <label
                                class="flex items-center gap-2 text-sm select-none"
                                class:opacity-40={!canPromoteToFixture}
                                class:cursor-not-allowed={!canPromoteToFixture}
                                class:cursor-pointer={canPromoteToFixture}
                                title={canPromoteToFixture
                                    ? 'Save this scraped page as a fixture for the extraction test library'
                                    : review?.hasPromotedFixture
                                        ? 'Already promoted to fixture library'
                                        : 'No DOM replay capture available — cannot promote'}
                            >
                                <input
                                    type="checkbox"
                                    class="w-4 h-4 rounded border-gray-300"
                                    bind:checked={promoteToFixture}
                                    disabled={!canPromoteToFixture}
                                />
                                <span>Promote to fixture library</span>
                                {#if review?.hasPromotedFixture}
                                    <span class="text-xs text-green-600 font-medium">(already promoted)</span>
                                {/if}
                            </label>
                        {/if}

                        <!-- Approval notes -->
                        {#if canApprove}
                            <input
                                type="text"
                                class="px-3 py-2 border rounded-lg text-sm w-64"
                                placeholder="Approval notes (optional)"
                                bind:value={approvalNotes}
                            />
                        {/if}

                        <!-- Action buttons -->
                        {#if canReject}
                            <button type="button"
                                class="px-4 py-2 bg-red-100 text-red-700 rounded-lg hover:bg-red-200 transition-colors disabled:opacity-50"
                                onclick={() => showRejectModal = true}
                                disabled={processing}
                            >
                                Reject
                            </button>
                        {/if}

                        {#if canApprove}
                            <button type="button"
                                class="px-4 py-2 bg-green-600 text-white rounded-lg hover:bg-green-700 transition-colors disabled:opacity-50"
                                onclick={handleApprove}
                                disabled={processing}
                            >
                                {hasChanges ? 'Approve with Corrections' : 'Approve'}
                            </button>
                        {/if}

                        {#if !canApprove && !canReject}
                            <span class="text-sm text-muted-foreground">
                                This review has already been {formatReviewStatus(review.status).toLowerCase()}
                            </span>
                        {/if}
                    </div>
                </div>
            </div>
        {/if}
    {:else}
        <div class="flex-1 flex items-center justify-center">
            <div class="text-red-500">Failed to load review</div>
        </div>
    {/if}
</div>

<!-- Rejection Dialog -->
<RejectionDialog
    show={showRejectModal}
    reviewId={reviewId ?? 0}
    {uniqueFieldNames}
    {processing}
    onReject={handleReject}
    onClose={() => showRejectModal = false}
/>

<style>
    .extraction-review-panel {
        min-height: 600px;
    }
</style>
