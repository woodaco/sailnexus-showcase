<script lang="ts">
    import { XCircle } from '@lucide/svelte';
    import * as Dialog from '$lib/components/ui/dialog';
    import * as Button from '$lib/components/ui/button';

    export interface RejectPayload {
        notes: string;
        category?: string;
        affectedFields?: string[];
    }

    interface Props {
        open: boolean;
        title?: string;
        description?: string;
        processing?: boolean;
        // When present, moderators can tag which fields the rejection applies to.
        // Only surfaced by extraction-review rejections today.
        availableFields?: string[];
        onConfirm: (payload: RejectPayload) => void | Promise<void>;
        onCancel: () => void;
    }

    let {
        open = $bindable(),
        title = 'Reject',
        description = 'Provide a reason for rejection.',
        processing = false,
        availableFields = [],
        onConfirm,
        onCancel
    }: Props = $props();

    // Structured reason categories — mirrors RejectionDialog.svelte so the
    // extraction-pipeline learner receives consistent labels across both
    // entry points (single-review panel and moderation queue).
    const REASONS = [
        { id: 'wrong_field_value', label: 'Wrong Field Value', template: 'The extracted value is incorrect. ' },
        { id: 'wrong_element', label: 'Wrong Element Selected', template: 'Data extracted from wrong DOM element. ' },
        { id: 'missing_data', label: 'Missing Critical Data', template: 'Required fields are missing. ' },
        { id: 'duplicate_listing', label: 'Duplicate Listing', template: 'This listing already exists in the database. ' },
        { id: 'not_a_listing', label: 'Not a Boat Listing', template: 'Page does not contain a valid boat listing. ' },
        { id: 'parsing_error', label: 'Parsing Error', template: 'Value was not parsed correctly (e.g., price, dimensions). ' },
        { id: 'wrong_currency', label: 'Wrong Currency/Units', template: 'Currency or measurement units incorrectly detected. ' },
        { id: 'low_quality_data', label: 'Low Quality Data', template: 'Extracted data quality is too low to be useful. ' },
        { id: 'spam_or_irrelevant', label: 'Spam / Irrelevant', template: 'Submission is spam or unrelated to sailboats. ' }
    ] as const;

    let selectedCategory = $state<string | null>(null);
    let notes = $state('');
    let affected = $state<string[]>([]);

    // Reset state whenever the dialog transitions from closed to open so a
    // stale draft from a prior row doesn't bleed into the next rejection.
    let prevOpen = $state(false);
    $effect(() => {
        if (open && !prevOpen) {
            selectedCategory = null;
            notes = '';
            affected = [];
        }
        prevOpen = open;
    });

    function pickReason(r: typeof REASONS[number]) {
        if (selectedCategory === r.id) {
            selectedCategory = null;
            return;
        }
        selectedCategory = r.id;
        if (!notes.includes(r.template.trim())) {
            notes = r.template + notes;
        }
    }

    function toggleField(name: string) {
        affected = affected.includes(name)
            ? affected.filter(f => f !== name)
            : [...affected, name];
    }

    async function handleConfirm() {
        if (!notes.trim()) return;
        await onConfirm({
            notes: notes.trim(),
            category: selectedCategory ?? undefined,
            affectedFields: affected.length > 0 ? affected : undefined
        });
    }

    function handleCancel() {
        onCancel();
    }
</script>

<Dialog.Root bind:open>
    <Dialog.Content class="cyber-card max-w-lg">
        <Dialog.Header>
            <Dialog.Title class="holographic-text">{title}</Dialog.Title>
            <Dialog.Description class="text-cyan-300/70">
                {description}
            </Dialog.Description>
        </Dialog.Header>

        <div class="py-2 space-y-4">
            <!-- Quick reason chips -->
            <div>
                <span class="block text-xs font-medium text-cyan-300/80 mb-2" id="reject-reasons-label">
                    Common Reasons <span class="text-cyan-400/50 font-normal">(click to add a template)</span>
                </span>
                <div class="flex flex-wrap gap-2" role="group" aria-labelledby="reject-reasons-label">
                    {#each REASONS as r (r.id)}
                        <button
                            type="button"
                            class="px-3 py-1.5 text-xs rounded-full border transition-colors
                                {selectedCategory === r.id
                                    ? 'bg-red-500/20 border-red-400 text-red-200'
                                    : 'bg-slate-800/60 border-cyan-400/30 text-cyan-300/80 hover:bg-cyan-400/10 hover:text-cyan-100'}"
                            onclick={() => pickReason(r)}
                            disabled={processing}
                        >
                            {r.label}
                        </button>
                    {/each}
                </div>
            </div>

            <!-- Notes textarea -->
            <div>
                <label class="block text-xs font-medium text-cyan-300/80 mb-2" for="reject-notes">
                    Details <span class="text-cyan-400/50 font-normal">(required — specific feedback trains the extraction system)</span>
                </label>
                <textarea
                    id="reject-notes"
                    bind:value={notes}
                    placeholder={`Describe what was wrong and how it should look. Example: "Price extracted from wrong element - should use the listing price, not MSRP"`}
                    class="w-full h-28 px-3 py-2 bg-slate-900/60 border border-cyan-400/30 rounded-md text-cyan-100 placeholder:text-cyan-400/40 focus:outline-none focus:ring-2 focus:ring-cyan-500/40 focus:border-cyan-400 resize-none"
                    disabled={processing}
                ></textarea>
            </div>

            <!-- Affected fields (extraction reviews only) -->
            {#if availableFields.length > 0}
                <div>
                    <span class="block text-xs font-medium text-cyan-300/80 mb-2" id="reject-fields-label">
                        Affected Fields <span class="text-cyan-400/50 font-normal">(optional)</span>
                    </span>
                    <div
                        class="flex flex-wrap gap-2 max-h-28 overflow-y-auto p-2 bg-slate-900/40 border border-cyan-400/20 rounded-md"
                        role="group"
                        aria-labelledby="reject-fields-label"
                    >
                        {#each availableFields as f (f)}
                            <button
                                type="button"
                                class="px-2 py-1 text-xs rounded border transition-colors
                                    {affected.includes(f)
                                        ? 'bg-red-500/20 border-red-400 text-red-200'
                                        : 'bg-slate-800/60 border-cyan-400/30 text-cyan-300/80 hover:bg-cyan-400/10'}"
                                onclick={() => toggleField(f)}
                                disabled={processing}
                            >
                                {f}
                            </button>
                        {/each}
                    </div>
                </div>
            {/if}
        </div>

        <Dialog.Footer>
            <div class="flex-1 text-xs text-cyan-300/60">
                {#if selectedCategory}
                    Category: <span class="font-medium text-cyan-200">{REASONS.find(r => r.id === selectedCategory)?.label}</span>
                {/if}
            </div>
            <Button.Root variant="ghost" onclick={handleCancel} disabled={processing} class="text-cyan-300">
                Cancel
            </Button.Root>
            <Button.Root variant="destructive" onclick={handleConfirm} disabled={processing || !notes.trim()}>
                <XCircle class="w-4 h-4 mr-2" />
                {processing ? 'Rejecting…' : 'Confirm Rejection'}
            </Button.Root>
        </Dialog.Footer>
    </Dialog.Content>
</Dialog.Root>
