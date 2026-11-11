<script lang="ts">
    import type { RejectExtractionRequest } from '$lib/types/extractionReview';

    interface Props {
        show: boolean;
        reviewId: number;
        uniqueFieldNames: string[];
        processing: boolean;
        onReject: (request: RejectExtractionRequest) => Promise<void>;
        onClose: () => void;
    }

    let { show, reviewId, uniqueFieldNames, processing, onReject, onClose }: Props = $props();

    // Internal state
    let selectedRejectionReason = $state<string | null>(null);
    let rejectionNotes = $state('');
    let affectedFields = $state<string[]>([]);

    // Common rejection reasons with structured feedback categories
    const commonRejectionReasons = [
        {
            id: 'wrong_field_value',
            label: 'Wrong Field Value',
            template: 'The extracted value for {field} is incorrect. '
        },
        {
            id: 'wrong_element',
            label: 'Wrong Element Selected',
            template: 'Data extracted from wrong DOM element. '
        },
        {
            id: 'missing_data',
            label: 'Missing Critical Data',
            template: 'Required fields are missing from extraction. '
        },
        {
            id: 'duplicate_listing',
            label: 'Duplicate Listing',
            template: 'This listing already exists in the database. '
        },
        {
            id: 'not_a_listing',
            label: 'Not a Boat Listing',
            template: 'Page does not contain a valid boat listing. '
        },
        {
            id: 'parsing_error',
            label: 'Parsing Error',
            template: 'Value was not parsed correctly (e.g., price, dimensions). '
        },
        {
            id: 'wrong_currency',
            label: 'Wrong Currency/Units',
            template: 'Currency or measurement units incorrectly detected. '
        },
        {
            id: 'low_quality_data',
            label: 'Low Quality Data',
            template: 'Extracted data quality is too low to be useful. '
        }
    ] as const;

    function selectRejectionReason(reason: typeof commonRejectionReasons[number]) {
        if (selectedRejectionReason === reason.id) {
            // Deselect if already selected
            selectedRejectionReason = null;
        } else {
            selectedRejectionReason = reason.id;
            // Prepend template to existing notes if notes don't already contain it
            if (!rejectionNotes.includes(reason.template.trim())) {
                rejectionNotes = reason.template + rejectionNotes;
            }
        }
    }

    function toggleAffectedField(fieldName: string) {
        if (affectedFields.includes(fieldName)) {
            affectedFields = affectedFields.filter(f => f !== fieldName);
        } else {
            affectedFields = [...affectedFields, fieldName];
        }
    }

    function resetRejectionForm() {
        selectedRejectionReason = null;
        affectedFields = [];
        rejectionNotes = '';
    }

    async function handleReject() {
        if (!rejectionNotes.trim()) return;

        const request: RejectExtractionRequest = {
            reviewNotes: rejectionNotes,
            rejectionCategory: selectedRejectionReason ?? undefined,
            affectedFields: affectedFields.length > 0 ? affectedFields : undefined
        };

        await onReject(request);
        resetRejectionForm();
    }

    function handleClose() {
        resetRejectionForm();
        onClose();
    }
</script>

{#if show}
    <div class="fixed inset-0 bg-black/50 flex items-center justify-center z-50">
        <div class="bg-card rounded-lg shadow-xl w-full max-w-lg mx-4">
            <div class="p-6">
                <h3 class="text-lg font-semibold text-foreground mb-2">Reject Extraction</h3>
                <p class="text-sm text-muted-foreground mb-4">
                    Please provide a reason for rejecting this extraction. This feedback trains the extraction system to improve accuracy.
                </p>

                <!-- Common rejection reasons -->
                <div class="mb-4">
                    <span class="block text-sm font-medium text-foreground mb-2" id="common-reasons-label">Common Reasons</span>
                    <div class="flex flex-wrap gap-2" role="group" aria-labelledby="common-reasons-label">
                        {#each commonRejectionReasons as reason}
                            <button
                                type="button"
                                class="px-3 py-1.5 text-sm rounded-full border transition-colors
                                    {selectedRejectionReason === reason.id
                                        ? 'bg-red-100 border-red-300 text-red-700'
                                        : 'bg-gray-50 border-gray-200 text-muted-foreground hover:bg-gray-100'}"
                                onclick={() => selectRejectionReason(reason)}
                            >
                                {reason.label}
                            </button>
                        {/each}
                    </div>
                </div>

                <!-- Detailed reason textarea -->
                <div>
                    <label class="block text-sm font-medium text-foreground mb-2" for="rejection-details">
                        Details <span class="text-gray-400 font-normal">(required)</span>
                    </label>
                    <textarea
                        id="rejection-details"
                        class="w-full px-3 py-2 border rounded-lg resize-none h-28 focus:ring-2 focus:ring-red-200 focus:border-red-400"
                        placeholder="Describe specifically what was wrong and how it should be extracted..."
                        bind:value={rejectionNotes}
                    ></textarea>
                    <p class="mt-1 text-xs text-muted-foreground">
                        Specific feedback helps the system learn. Example: "Price extracted from wrong element - should use the listing price, not MSRP"
                    </p>
                </div>

                <!-- Affected fields selection -->
                {#if uniqueFieldNames.length > 0}
                    <div class="mt-4">
                        <span class="block text-sm font-medium text-foreground mb-2" id="affected-fields-label">
                            Affected Fields <span class="text-gray-400 font-normal">(optional)</span>
                        </span>
                        <div class="flex flex-wrap gap-2 max-h-24 overflow-y-auto p-2 bg-gray-50 rounded-lg border" role="group" aria-labelledby="affected-fields-label">
                            {#each uniqueFieldNames as fieldName}
                                <button
                                    type="button"
                                    class="px-2 py-1 text-xs rounded border transition-colors
                                        {affectedFields.includes(fieldName)
                                            ? 'bg-red-100 border-red-300 text-red-700'
                                            : 'bg-card border-gray-200 text-muted-foreground hover:bg-gray-100'}"
                                    onclick={() => toggleAffectedField(fieldName)}
                                >
                                    {fieldName}
                                </button>
                            {/each}
                        </div>
                    </div>
                {/if}
            </div>
            <div class="bg-gray-50 px-6 py-4 rounded-b-lg flex justify-between items-center">
                <span class="text-xs text-muted-foreground">
                    {#if selectedRejectionReason}
                        Category: <span class="font-medium">{commonRejectionReasons.find(r => r.id === selectedRejectionReason)?.label}</span>
                    {/if}
                </span>
                <div class="flex gap-3">
                    <button type="button"
                        class="px-4 py-2 text-muted-foreground hover:text-foreground"
                        onclick={handleClose}
                        disabled={processing}
                    >
                        Cancel
                    </button>
                    <button type="button"
                        class="px-4 py-2 bg-red-600 text-white rounded-lg hover:bg-red-700 disabled:opacity-50"
                        onclick={handleReject}
                        disabled={processing || !rejectionNotes.trim()}
                    >
                        {processing ? 'Rejecting...' : 'Confirm Rejection'}
                    </button>
                </div>
            </div>
        </div>
    </div>
{/if}
