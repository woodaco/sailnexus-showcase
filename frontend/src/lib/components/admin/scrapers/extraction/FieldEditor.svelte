<script lang="ts">
    import type { ExtractedElement, FieldCorrection } from '$lib/types/extractionReview';

    interface Props {
        extractedData: Record<string, unknown>;
        elements: ExtractedElement[];
        onFieldChange?: (fieldName: string, originalValue: unknown, newValue: unknown) => void;
        onSave?: (corrections: FieldCorrection[]) => void;
        readonly?: boolean;
    }

    let { extractedData, elements, onFieldChange, onSave, readonly = false }: Props = $props();

    // Track edits
    let editedFields = $state<Map<string, { original: unknown; current: unknown; reason: string }>>(new Map());
    let activeField = $state<string | null>(null);

    function getElementForField(fieldName: string): ExtractedElement | undefined {
        return elements.find(e => e.fieldName === fieldName);
    }

    function getConfidenceColor(confidence: number): string {
        if (confidence >= 0.9) return 'text-green-600';
        if (confidence >= 0.7) return 'text-blue-600';
        if (confidence >= 0.5) return 'text-yellow-600';
        return 'text-red-600';
    }

    function getConfidenceBg(confidence: number): string {
        if (confidence >= 0.9) return 'bg-green-50 border-green-200';
        if (confidence >= 0.7) return 'bg-blue-50 border-blue-200';
        if (confidence >= 0.5) return 'bg-yellow-50 border-yellow-200';
        return 'bg-red-50 border-red-200';
    }

    function handleFieldEdit(fieldName: string, newValue: unknown) {
        const original = extractedData[fieldName];

        if (newValue === original) {
            // Reset to original
            const newEdits = new Map(editedFields);
            newEdits.delete(fieldName);
            editedFields = newEdits;
        } else {
            const existing = editedFields.get(fieldName);
            const newEdits = new Map(editedFields);
            newEdits.set(fieldName, {
                original,
                current: newValue,
                reason: existing?.reason || ''
            });
            editedFields = newEdits;
        }

        onFieldChange?.(fieldName, original, newValue);
    }

    function handleReasonChange(fieldName: string, reason: string) {
        const existing = editedFields.get(fieldName);
        if (existing) {
            const newEdits = new Map(editedFields);
            newEdits.set(fieldName, { ...existing, reason });
            editedFields = newEdits;
        }
    }

    function getCurrentValue(fieldName: string): string | number | null {
        const edit = editedFields.get(fieldName);
        const val = edit ? edit.current : extractedData[fieldName];
        if (val == null) return null;
        if (typeof val === 'string' || typeof val === 'number') return val;
        return String(val);
    }

    function isEdited(fieldName: string): boolean {
        return editedFields.has(fieldName);
    }

    function saveCorrections() {
        const corrections: FieldCorrection[] = [];

        for (const [fieldName, edit] of editedFields) {
            corrections.push({
                fieldName,
                originalValue: String(edit.original ?? ''),
                newValue: String(edit.current ?? ''),
                editedAt: new Date().toISOString(),
                reason: edit.reason || null
            });
        }

        onSave?.(corrections);
    }

    function resetAllEdits() {
        editedFields = new Map();
    }

    function getDisplayValue(value: unknown): string {
        if (value === null || value === undefined) return '(empty)';
        if (typeof value === 'object') return JSON.stringify(value, null, 2);
        return String(value);
    }

    // Field display names
    const fieldLabels: Record<string, string> = {
        make: 'Make',
        model: 'Model',
        year: 'Year',
        price: 'Price',
        length: 'Length (ft)',
        location: 'Location',
        condition: 'Condition',
        hullMaterial: 'Hull Material',
        engineType: 'Engine Type',
        fuelType: 'Fuel Type',
        description: 'Description',
        sellerName: 'Seller Name',
        sellerPhone: 'Seller Phone',
        sellerEmail: 'Seller Email'
    };

    // Derived: has edits
    let hasEdits = $derived(editedFields.size > 0);

    // Derived: sorted field names
    let sortedFields = $derived(
        Object.keys(extractedData).sort((a, b) => {
            // Priority fields first
            const priority = ['make', 'model', 'year', 'price', 'length', 'location'];
            const aIdx = priority.indexOf(a);
            const bIdx = priority.indexOf(b);
            if (aIdx !== -1 && bIdx !== -1) return aIdx - bIdx;
            if (aIdx !== -1) return -1;
            if (bIdx !== -1) return 1;
            return a.localeCompare(b);
        })
    );
</script>

<div class="field-editor">
    <!-- Header with actions -->
    <div class="flex items-center justify-between mb-4 pb-3 border-b">
        <h3 class="font-semibold text-gray-800">Extracted Fields</h3>
        {#if !readonly && hasEdits}
            <div class="flex items-center gap-2">
                <span class="text-sm text-orange-600">{editedFields.size} field(s) modified</span>
                <button type="button"
                    class="px-3 py-1.5 text-sm bg-gray-200 text-gray-700 rounded hover:bg-gray-300"
                    onclick={resetAllEdits}
                >
                    Reset All
                </button>
                <button type="button"
                    class="px-3 py-1.5 text-sm bg-blue-600 text-white rounded hover:bg-blue-700"
                    onclick={saveCorrections}
                >
                    Save Changes
                </button>
            </div>
        {/if}
    </div>

    <!-- Field list -->
    <div class="space-y-3">
        {#each sortedFields as fieldName}
            {@const element = getElementForField(fieldName)}
            {@const confidence = element?.confidence ?? 1.0}
            {@const isFlagged = element?.isFlagged ?? false}
            {@const edited = isEdited(fieldName)}

            <div
                class="field-row p-3 rounded-lg border transition-all {edited ? 'bg-orange-50 border-orange-300' : getConfidenceBg(confidence)} {isFlagged ? 'ring-2 ring-red-300' : ''}"
                class:active={activeField === fieldName}
            >
                <!-- Field header -->
                <div class="flex items-center justify-between mb-2">
                    <div class="flex items-center gap-2">
                        <span class="font-medium text-gray-700">
                            {fieldLabels[fieldName] || fieldName}
                        </span>
                        {#if isFlagged}
                            <span class="px-1.5 py-0.5 text-xs bg-red-100 text-red-700 rounded">
                                Flagged
                            </span>
                        {/if}
                        {#if edited}
                            <span class="px-1.5 py-0.5 text-xs bg-orange-100 text-orange-700 rounded">
                                Modified
                            </span>
                        {/if}
                    </div>
                    <span class="text-xs {getConfidenceColor(confidence)}">
                        {(confidence * 100).toFixed(0)}% confidence
                    </span>
                </div>

                <!-- Flag reason if present -->
                {#if isFlagged && element?.flagReason}
                    <div class="mb-2 text-xs text-red-600 bg-red-50 px-2 py-1 rounded">
                        {element.flagReason}
                    </div>
                {/if}

                <!-- Field input -->
                {#if readonly}
                    <div class="text-sm text-gray-800 bg-white/50 px-3 py-2 rounded border border-gray-200">
                        {getDisplayValue(getCurrentValue(fieldName))}
                    </div>
                {:else}
                    {#if fieldName === 'description'}
                        <textarea
                            class="w-full px-3 py-2 text-sm border rounded-md resize-y min-h-[80px] focus:outline-none focus:ring-2 focus:ring-blue-500"
                            value={getCurrentValue(fieldName) ?? ''}
                            onfocus={() => activeField = fieldName}
                            onblur={() => activeField = null}
                            oninput={(e) => handleFieldEdit(fieldName, e.currentTarget.value)}
                        ></textarea>
                    {:else if ['year', 'price', 'length', 'beam', 'draft', 'displacement', 'engineHours', 'cabins', 'berths', 'heads', 'fuelCapacity', 'waterCapacity', 'enginePower'].includes(fieldName)}
                        <input
                            type="number"
                            class="w-full px-3 py-2 text-sm border rounded-md focus:outline-none focus:ring-2 focus:ring-blue-500"
                            value={getCurrentValue(fieldName) ?? ''}
                            onfocus={() => activeField = fieldName}
                            onblur={() => activeField = null}
                            oninput={(e) => handleFieldEdit(fieldName, e.currentTarget.value ? Number(e.currentTarget.value) : null)}
                        />
                    {:else}
                        <input
                            type="text"
                            class="w-full px-3 py-2 text-sm border rounded-md focus:outline-none focus:ring-2 focus:ring-blue-500"
                            value={getCurrentValue(fieldName) ?? ''}
                            onfocus={() => activeField = fieldName}
                            onblur={() => activeField = null}
                            oninput={(e) => handleFieldEdit(fieldName, e.currentTarget.value)}
                        />
                    {/if}
                {/if}

                <!-- Edit reason (only when edited) -->
                {#if edited && !readonly}
                    <div class="mt-2">
                        <input
                            type="text"
                            class="w-full px-2 py-1 text-xs border border-orange-200 rounded bg-white focus:outline-none focus:ring-1 focus:ring-orange-400"
                            placeholder="Reason for change (optional)"
                            value={editedFields.get(fieldName)?.reason ?? ''}
                            oninput={(e) => handleReasonChange(fieldName, e.currentTarget.value)}
                        />
                    </div>
                {/if}

                <!-- Original value (when edited) -->
                {#if edited}
                    <div class="mt-2 text-xs text-gray-500">
                        Original: <span class="font-mono">{getDisplayValue(editedFields.get(fieldName)?.original)}</span>
                    </div>
                {/if}

                <!-- Element source info -->
                {#if element}
                    <div class="mt-2 text-xs text-gray-400 flex items-center gap-3">
                        <span>Stage: {element.extractedAtStage}</span>
                        {#if element.cssSelector}
                            <span class="font-mono truncate max-w-[200px]" title={element.cssSelector}>
                                {element.cssSelector}
                            </span>
                        {/if}
                    </div>
                {/if}
            </div>
        {/each}
    </div>

    <!-- Empty state -->
    {#if sortedFields.length === 0}
        <div class="text-center text-gray-500 py-8">
            No extracted data available
        </div>
    {/if}
</div>

<style>
    .field-editor {
        background-color: white;
    }

    .field-row.active {
        box-shadow: 0 0 0 2px rgb(96 165 250);
    }
</style>
