<script lang="ts">
    import type { ExtractionReviewListItem } from '$lib/types/extractionReview';
    import { formatReviewStatus, getStatusColor, getStatusBgColor } from '$lib/types/extractionReview';
    import * as reviewService from '$lib/services/extractionReviewService';

    interface Props {
        reviews: ExtractionReviewListItem[];
        onBulkApproved?: (count: number, reviewIds: number[]) => void;
    }

    let { reviews, onBulkApproved }: Props = $props();

    // Bulk selection state
    let selectedIds = $state<Set<number>>(new Set());
    let bulkProcessing = $state(false);
    let bulkProgress = $state<{ current: number; total: number; completed: number[]; failed: number[] }>({
        current: 0,
        total: 0,
        completed: [],
        failed: []
    });
    let showBulkConfirmModal = $state(false);
    let bulkApprovalNotes = $state('');
    let bulkPromoteToFixtures = $state(false);
    let error = $state<string | null>(null);

    // Derived values
    let allSelected = $derived(reviews.length > 0 && selectedIds.size === reviews.length);
    let someSelected = $derived(selectedIds.size > 0 && selectedIds.size < reviews.length);
    let selectedCount = $derived(selectedIds.size);

    let selectAllCheckbox = $state<HTMLInputElement | null>(null);

    $effect(() => {
        if (selectAllCheckbox) {
            selectAllCheckbox.indeterminate = someSelected && !allSelected;
        }
    });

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

    function toggleSelection(id: number) {
        const newSet = new Set(selectedIds);
        if (newSet.has(id)) {
            newSet.delete(id);
        } else {
            newSet.add(id);
        }
        selectedIds = newSet;
    }

    function toggleSelectAll() {
        if (selectedIds.size === reviews.length) {
            selectedIds = new Set();
        } else {
            selectedIds = new Set(reviews.map(r => r.id));
        }
    }

    function isSelected(id: number): boolean {
        return selectedIds.has(id);
    }

    function openBulkConfirmModal() {
        if (selectedIds.size === 0) return;
        showBulkConfirmModal = true;
    }

    function closeBulkConfirmModal() {
        showBulkConfirmModal = false;
        bulkApprovalNotes = '';
        bulkPromoteToFixtures = false;
    }

    async function handleBulkApprove() {
        if (selectedIds.size === 0) return;

        bulkProcessing = true;
        bulkProgress = {
            current: 0,
            total: selectedIds.size,
            completed: [],
            failed: []
        };

        const idsToProcess = Array.from(selectedIds);

        try {
            const result = await reviewService.bulkApprove(
                idsToProcess,
                bulkApprovalNotes || undefined,
                bulkPromoteToFixtures
            );

            bulkProgress = {
                ...bulkProgress,
                current: result.affectedCount,
                completed: idsToProcess
            };

            // Clear selection and close modal
            selectedIds = new Set();
            showBulkConfirmModal = false;
            bulkApprovalNotes = '';
            bulkPromoteToFixtures = false;

            // Notify parent component
            onBulkApproved?.(result.affectedCount, idsToProcess);
        } catch (e) {
            error = e instanceof Error ? e.message : 'Failed to bulk approve reviews';
            bulkProgress = {
                ...bulkProgress,
                failed: idsToProcess
            };
        } finally {
            bulkProcessing = false;
        }
    }
</script>

<!-- Header info for bulk mode -->
<div class="flex items-center gap-3">
    <button type="button"
        class="px-4 py-2 bg-green-600 text-white rounded-lg hover:bg-green-700 transition-colors disabled:opacity-50 flex items-center gap-2"
        onclick={openBulkConfirmModal}
        disabled={selectedCount === 0 || bulkProcessing}
    >
        <svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M5 13l4 4L19 7" />
        </svg>
        Approve Selected ({selectedCount})
    </button>
</div>

<!-- Header subtitle info -->
{#snippet headerSubtitle()}
    {reviews.length} review(s) available
    {#if selectedCount > 0}
        <span class="text-blue-600"> - {selectedCount} selected</span>
    {/if}
{/snippet}

<!-- Error display -->
{#if error}
    <div class="mx-6 mt-4 p-3 bg-red-50 border border-red-200 rounded-lg text-red-700 text-sm">
        {error}
        <button type="button" class="ml-2 underline" onclick={() => error = null}>Dismiss</button>
    </div>
{/if}

<!-- Main list content -->
<div class="flex-1 overflow-auto p-6">
    <!-- Progress indicator during bulk processing -->
    {#if bulkProcessing}
        <div class="mb-6 bg-blue-50 border border-blue-200 rounded-lg p-4">
            <div class="flex items-center gap-3 mb-2">
                <svg class="animate-spin w-5 h-5 text-blue-600" fill="none" viewBox="0 0 24 24">
                    <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"></circle>
                    <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4zm2 5.291A7.962 7.962 0 014 12H0c0 3.042 1.135 5.824 3 7.938l3-2.647z"></path>
                </svg>
                <span class="text-blue-800 font-medium">Processing bulk approval...</span>
            </div>
            <div class="w-full bg-blue-200 rounded-full h-2">
                <div
                    class="bg-blue-600 h-2 rounded-full transition-all duration-300"
                    style="width: {bulkProgress.total > 0 ? (bulkProgress.current / bulkProgress.total) * 100 : 0}%"
                ></div>
            </div>
            <p class="text-sm text-blue-600 mt-2">
                {bulkProgress.current} of {bulkProgress.total} processed
            </p>
        </div>
    {/if}

    <!-- Select All / Deselect All -->
    <div class="mb-4 flex items-center justify-between bg-card rounded-lg shadow-sm p-3 border">
        <label class="flex items-center gap-3 cursor-pointer">
            <input
                type="checkbox"
                bind:this={selectAllCheckbox}
                class="w-5 h-5 rounded border-gray-300 text-blue-600 focus:ring-blue-500"
                checked={allSelected}
                onchange={toggleSelectAll}
            />
            <span class="text-sm font-medium text-foreground">
                {#if allSelected}
                    Deselect All
                {:else}
                    Select All ({reviews.length})
                {/if}
            </span>
        </label>
        {#if selectedCount > 0}
            <span class="text-sm text-blue-600 font-medium">
                {selectedCount} item(s) selected
            </span>
        {/if}
    </div>

    <!-- Review items list with checkboxes -->
    <div class="space-y-3">
        {#each reviews as item (item.id)}
            <div
                class="bg-card rounded-lg shadow-sm border p-4 hover:shadow-md transition-shadow {isSelected(item.id) ? 'ring-2 ring-blue-500 border-blue-300' : ''}"
            >
                <div class="flex items-start gap-4">
                    <!-- Checkbox -->
                    <input
                        type="checkbox"
                        class="mt-1 w-5 h-5 rounded border-gray-300 text-blue-600 focus:ring-blue-500"
                        checked={isSelected(item.id)}
                        onchange={() => toggleSelection(item.id)}
                    />

                    <!-- Review info -->
                    <div class="flex-1 min-w-0">
                        <div class="flex items-center gap-3 mb-2">
                            <span class="font-medium text-foreground">#{item.id}</span>
                            <span class="text-sm text-muted-foreground">{item.domain}</span>
                            <span class="px-2 py-0.5 rounded text-xs font-medium {getStatusBgColor(item.status)} {getStatusColor(item.status)}">
                                {formatReviewStatus(item.status)}
                            </span>
                            {#if item.autoApproved}
                                <span class="px-2 py-0.5 rounded text-xs bg-purple-100 text-purple-700">
                                    Auto
                                </span>
                            {/if}
                        </div>

                        <div class="text-sm text-muted-foreground truncate mb-2">
                            {item.sourceUrl}
                        </div>

                        <div class="flex items-center gap-4 text-xs text-muted-foreground">
                            <span class="px-2 py-0.5 rounded {getQualityColor(item.qualityLevel)}">
                                {item.qualityLevel} ({(item.qualityScore * 100).toFixed(0)}%)
                            </span>
                            {#if item.hasVisualCapture}
                                <span class="flex items-center gap-1">
                                    <svg class="w-3 h-3" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                                        <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 16l4.586-4.586a2 2 0 012.828 0L16 16m-2-2l1.586-1.586a2 2 0 012.828 0L20 14m-6-6h.01M6 20h12a2 2 0 002-2V6a2 2 0 00-2-2H6a2 2 0 00-2 2v12a2 2 0 002 2z" />
                                    </svg>
                                    Has capture
                                </span>
                            {/if}
                            {#if item.hasPromotedFixture}
                                <span class="flex items-center gap-1 px-2 py-0.5 rounded bg-emerald-100 text-emerald-700">
                                    <svg class="w-3 h-3" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                                        <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M5 13l4 4L19 7" />
                                    </svg>
                                    Promoted
                                </span>
                            {/if}
                            {#if item.fieldsEditedCount > 0}
                                <span class="text-orange-600">
                                    {item.fieldsEditedCount} edit(s)
                                </span>
                            {/if}
                            <span>
                                {new Date(item.createdAt).toLocaleDateString()}
                            </span>
                        </div>
                    </div>
                </div>
            </div>
        {/each}
    </div>

    {#if reviews.length === 0}
        <div class="text-center py-12 text-muted-foreground">
            <svg class="w-12 h-12 mx-auto mb-4 text-gray-300" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M9 5H7a2 2 0 00-2 2v12a2 2 0 002 2h10a2 2 0 002-2V7a2 2 0 00-2-2h-2M9 5a2 2 0 002 2h2a2 2 0 002-2M9 5a2 2 0 012-2h2a2 2 0 012 2" />
            </svg>
            <p class="font-medium">No reviews to display</p>
            <p class="text-sm">Pass reviews via the reviews prop to enable bulk mode.</p>
        </div>
    {/if}
</div>

<!-- Bulk Approval Confirmation Modal -->
{#if showBulkConfirmModal}
    <div class="fixed inset-0 bg-black/50 flex items-center justify-center z-50">
        <div class="bg-card rounded-lg shadow-xl w-full max-w-md mx-4">
            <div class="p-6">
                <div class="flex items-center gap-3 mb-4">
                    <div class="w-10 h-10 bg-green-100 rounded-full flex items-center justify-center">
                        <svg class="w-6 h-6 text-green-600" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M5 13l4 4L19 7" />
                        </svg>
                    </div>
                    <div>
                        <h3 class="text-lg font-semibold text-foreground">Bulk Approve Reviews</h3>
                        <p class="text-sm text-muted-foreground">
                            {selectedCount} review(s) selected
                        </p>
                    </div>
                </div>

                <p class="text-sm text-muted-foreground mb-4">
                    Are you sure you want to approve all {selectedCount} selected reviews?
                    This action will create boat listings from the extracted data.
                </p>

                <!-- Optional notes -->
                <div class="mb-4">
                    <label class="block text-sm font-medium text-foreground mb-2" for="bulk-approval-notes">
                        Notes <span class="text-gray-400 font-normal">(optional)</span>
                    </label>
                    <input
                        id="bulk-approval-notes"
                        type="text"
                        class="w-full px-3 py-2 border rounded-lg text-sm focus:ring-2 focus:ring-green-200 focus:border-green-400"
                        placeholder="Add a note for this bulk approval..."
                        bind:value={bulkApprovalNotes}
                    />
                </div>

                <!-- Promote to fixture library -->
                <div class="mb-4">
                    <label class="flex items-start gap-2 cursor-pointer">
                        <input
                            type="checkbox"
                            class="mt-0.5 w-4 h-4 rounded border-gray-300"
                            bind:checked={bulkPromoteToFixtures}
                        />
                        <div class="text-sm">
                            <div class="font-medium text-foreground">Promote to fixture library</div>
                            <div class="text-xs text-muted-foreground">
                                Save every approved scrape's rendered HTML as an extraction-test fixture
                                (guard-railed to listings with a DOM replay and complete year/make/model).
                            </div>
                        </div>
                    </label>
                </div>

                <!-- Selected items preview -->
                <div class="bg-gray-50 rounded-lg p-3 max-h-32 overflow-y-auto mb-4">
                    <p class="text-xs font-medium text-muted-foreground mb-2">Selected Reviews:</p>
                    <div class="space-y-1">
                        {#each reviews.filter(r => selectedIds.has(r.id)) as item}
                            <div class="text-xs text-muted-foreground flex items-center gap-2">
                                <span class="font-medium">#{item.id}</span>
                                <span class="truncate">{item.domain}</span>
                                <span class="px-1.5 py-0.5 rounded text-[10px] {getQualityColor(item.qualityLevel)}">
                                    {item.qualityLevel}
                                </span>
                            </div>
                        {/each}
                    </div>
                </div>
            </div>
            <div class="bg-gray-50 px-6 py-4 rounded-b-lg flex justify-end gap-3">
                <button type="button"
                    class="px-4 py-2 text-muted-foreground hover:text-foreground"
                    onclick={closeBulkConfirmModal}
                    disabled={bulkProcessing}
                >
                    Cancel
                </button>
                <button type="button"
                    class="px-4 py-2 bg-green-600 text-white rounded-lg hover:bg-green-700 disabled:opacity-50 flex items-center gap-2"
                    onclick={handleBulkApprove}
                    disabled={bulkProcessing}
                >
                    {#if bulkProcessing}
                        <svg class="animate-spin w-4 h-4" fill="none" viewBox="0 0 24 24">
                            <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"></circle>
                            <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4zm2 5.291A7.962 7.962 0 014 12H0c0 3.042 1.135 5.824 3 7.938l3-2.647z"></path>
                        </svg>
                        Processing...
                    {:else}
                        Approve {selectedCount} Reviews
                    {/if}
                </button>
            </div>
        </div>
    </div>
{/if}
