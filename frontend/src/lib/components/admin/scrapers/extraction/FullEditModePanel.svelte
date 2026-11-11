<script lang="ts">
    import type { FieldCorrection, ApproveExtractionRequest } from '$lib/types/extractionReview';

    interface Props {
        extractedData: Record<string, unknown>;
        reviewId: number;
        onApprove: (corrections: FieldCorrection[], notes: string) => Promise<void>;
        onCancel: () => void;
    }

    let { extractedData, reviewId, onApprove, onCancel }: Props = $props();

    // Internal state
    let fullEditData = $state<Record<string, string | number | null>>({});
    let validationErrors = $state<Record<string, string>>({});
    let approvalNotes = $state('');
    let processing = $state(false);
    let error = $state<string | null>(null);

    // All possible boat listing fields with metadata
    const allFieldDefinitions: {
        name: string;
        label: string;
        type: 'text' | 'number' | 'textarea' | 'select';
        required: boolean;
        placeholder?: string;
        options?: string[];
        group: 'basic' | 'specs' | 'seller' | 'other';
    }[] = [
        // Basic info (required)
        { name: 'make', label: 'Make', type: 'text', required: true, placeholder: 'e.g., Beneteau', group: 'basic' },
        { name: 'model', label: 'Model', type: 'text', required: true, placeholder: 'e.g., Oceanis 45', group: 'basic' },
        { name: 'year', label: 'Year', type: 'number', required: true, placeholder: 'e.g., 2020', group: 'basic' },
        { name: 'price', label: 'Price', type: 'number', required: true, placeholder: 'e.g., 250000', group: 'basic' },
        { name: 'currency', label: 'Currency', type: 'select', required: false, options: ['USD', 'EUR', 'GBP', 'AUD', 'CAD', 'NZD'], group: 'basic' },
        { name: 'location', label: 'Location', type: 'text', required: false, placeholder: 'e.g., San Diego, CA', group: 'basic' },

        // Specifications
        { name: 'length', label: 'Length (ft)', type: 'number', required: false, placeholder: 'e.g., 45', group: 'specs' },
        { name: 'beam', label: 'Beam (ft)', type: 'number', required: false, placeholder: 'e.g., 14', group: 'specs' },
        { name: 'draft', label: 'Draft (ft)', type: 'number', required: false, placeholder: 'e.g., 6.5', group: 'specs' },
        { name: 'displacement', label: 'Displacement (lbs)', type: 'number', required: false, placeholder: 'e.g., 22000', group: 'specs' },
        { name: 'condition', label: 'Condition', type: 'select', required: false, options: ['New', 'Excellent', 'Good', 'Fair', 'Poor', 'Project'], group: 'specs' },
        { name: 'hullMaterial', label: 'Hull Material', type: 'select', required: false, options: ['Fiberglass', 'Aluminum', 'Steel', 'Wood', 'Carbon Fiber', 'Composite', 'Other'], group: 'specs' },
        { name: 'hullType', label: 'Hull Type', type: 'select', required: false, options: ['Monohull', 'Catamaran', 'Trimaran', 'Other'], group: 'specs' },
        { name: 'engineType', label: 'Engine Type', type: 'text', required: false, placeholder: 'e.g., Yanmar 4JH57', group: 'specs' },
        { name: 'engineHours', label: 'Engine Hours', type: 'number', required: false, placeholder: 'e.g., 1200', group: 'specs' },
        { name: 'fuelType', label: 'Fuel Type', type: 'select', required: false, options: ['Diesel', 'Gasoline', 'Electric', 'Hybrid', 'None'], group: 'specs' },
        { name: 'fuelCapacity', label: 'Fuel Capacity (gal)', type: 'number', required: false, placeholder: 'e.g., 80', group: 'specs' },
        { name: 'waterCapacity', label: 'Water Capacity (gal)', type: 'number', required: false, placeholder: 'e.g., 150', group: 'specs' },
        { name: 'cabins', label: 'Cabins', type: 'number', required: false, placeholder: 'e.g., 3', group: 'specs' },
        { name: 'berths', label: 'Berths', type: 'number', required: false, placeholder: 'e.g., 6', group: 'specs' },
        { name: 'heads', label: 'Heads', type: 'number', required: false, placeholder: 'e.g., 2', group: 'specs' },

        // Seller info
        { name: 'sellerName', label: 'Seller Name', type: 'text', required: false, placeholder: 'e.g., John Smith', group: 'seller' },
        { name: 'sellerPhone', label: 'Seller Phone', type: 'text', required: false, placeholder: 'e.g., (555) 123-4567', group: 'seller' },
        { name: 'sellerEmail', label: 'Seller Email', type: 'text', required: false, placeholder: 'e.g., seller@example.com', group: 'seller' },
        { name: 'sellerType', label: 'Seller Type', type: 'select', required: false, options: ['Private', 'Dealer', 'Broker'], group: 'seller' },

        // Other
        { name: 'description', label: 'Description', type: 'textarea', required: false, placeholder: 'Full listing description...', group: 'other' },
        { name: 'imageUrl', label: 'Primary Image URL', type: 'text', required: false, placeholder: 'https://...', group: 'other' },
    ];

    // Group labels for display
    const groupLabels: Record<string, string> = {
        basic: 'Basic Information',
        specs: 'Specifications',
        seller: 'Seller Information',
        other: 'Additional Details'
    };

    initializeFullEditData();

    function initializeFullEditData() {
        const data: Record<string, string | number | null> = {};

        // Initialize with extracted data first
        for (const field of allFieldDefinitions) {
            const extractedValue = extractedData[field.name];
            if (extractedValue !== undefined && extractedValue !== null) {
                if (field.type === 'number') {
                    data[field.name] = typeof extractedValue === 'number' ? extractedValue : parseFloat(String(extractedValue)) || null;
                } else {
                    data[field.name] = String(extractedValue);
                }
            } else {
                data[field.name] = field.type === 'number' ? null : '';
            }
        }

        fullEditData = data;
        validationErrors = {};
    }

    function handleFullEditFieldChange(fieldName: string, value: string | number | null) {
        fullEditData = { ...fullEditData, [fieldName]: value };

        // Clear validation error for this field when user starts typing
        if (validationErrors[fieldName]) {
            const newErrors = { ...validationErrors };
            delete newErrors[fieldName];
            validationErrors = newErrors;
        }
    }

    function validateFullEditData(): boolean {
        const errors: Record<string, string> = {};

        for (const field of allFieldDefinitions) {
            if (field.required) {
                const value = fullEditData[field.name];
                if (value === null || value === '' || value === undefined) {
                    errors[field.name] = `${field.label} is required`;
                } else if (field.type === 'number' && isNaN(Number(value))) {
                    errors[field.name] = `${field.label} must be a valid number`;
                }
            }

            // Additional validation for numeric fields
            if (field.type === 'number' && fullEditData[field.name] !== null && fullEditData[field.name] !== '') {
                const numVal = Number(fullEditData[field.name]);
                if (isNaN(numVal)) {
                    errors[field.name] = `${field.label} must be a valid number`;
                } else if (numVal < 0 && ['year', 'price', 'length', 'cabins', 'berths', 'heads', 'engineHours'].includes(field.name)) {
                    errors[field.name] = `${field.label} cannot be negative`;
                }
            }

            // Year validation
            if (field.name === 'year' && fullEditData.year !== null && fullEditData.year !== '') {
                const year = Number(fullEditData.year);
                const currentYear = new Date().getFullYear();
                if (year < 1800 || year > currentYear + 2) {
                    errors.year = `Year must be between 1800 and ${currentYear + 2}`;
                }
            }
        }

        validationErrors = errors;
        return Object.keys(errors).length === 0;
    }

    function buildCorrectionsFromFullEdit(): FieldCorrection[] {
        const corrections: FieldCorrection[] = [];

        for (const field of allFieldDefinitions) {
            const originalValue = extractedData[field.name];
            const newValue = fullEditData[field.name];

            // Normalize for comparison
            const origStr = originalValue === null || originalValue === undefined ? '' : String(originalValue);
            const newStr = newValue === null || newValue === undefined ? '' : String(newValue);

            // If values differ, create a correction
            if (origStr !== newStr) {
                corrections.push({
                    fieldName: field.name,
                    originalValue: origStr || null,
                    newValue: newStr || null,
                    editedAt: new Date().toISOString(),
                    reason: 'Full edit mode correction'
                });
            }
        }

        return corrections;
    }

    function getFieldsByGroup(group: string) {
        return allFieldDefinitions.filter(f => f.group === group);
    }

    // Derived values
    let fullEditHasChanges = $derived.by(() => {
        for (const field of allFieldDefinitions) {
            const originalValue = extractedData[field.name];
            const newValue = fullEditData[field.name];
            const origStr = originalValue === null || originalValue === undefined ? '' : String(originalValue);
            const newStr = newValue === null || newValue === undefined ? '' : String(newValue);
            if (origStr !== newStr) return true;
        }
        return false;
    });

    let fullEditChangeCount = $derived.by(() => {
        let count = 0;
        for (const field of allFieldDefinitions) {
            const originalValue = extractedData[field.name];
            const newValue = fullEditData[field.name];
            const origStr = originalValue === null || originalValue === undefined ? '' : String(originalValue);
            const newStr = newValue === null || newValue === undefined ? '' : String(newValue);
            if (origStr !== newStr) count++;
        }
        return count;
    });

    let hasValidationErrors = $derived(Object.keys(validationErrors).length > 0);
    let requiredFieldsCount = $derived(allFieldDefinitions.filter(f => f.required).length);
    let filledRequiredFieldsCount = $derived.by(() => {
        return allFieldDefinitions.filter(f => {
            if (!f.required) return false;
            const value = fullEditData[f.name];
            return value !== null && value !== '' && value !== undefined;
        }).length;
    });

    async function handleApproveWithFullEdit() {
        if (!validateFullEditData()) {
            error = 'Please fix validation errors before approving';
            return;
        }

        processing = true;
        error = null;

        try {
            const corrections = buildCorrectionsFromFullEdit();
            const notes = approvalNotes || 'Approved with full edit mode corrections';
            await onApprove(corrections, notes);
        } catch (e) {
            error = e instanceof Error ? e.message : 'Failed to approve';
        } finally {
            processing = false;
        }
    }
</script>

<!-- Full Edit Mode UI -->
<div class="flex-1 overflow-auto p-6 bg-purple-50/30">
    <div class="max-w-4xl mx-auto">
        <!-- Error display -->
        {#if error}
            <div class="mb-4 p-3 bg-red-50 border border-red-200 rounded-lg text-red-700 text-sm">
                {error}
                <button type="button" class="ml-2 underline" onclick={() => error = null}>Dismiss</button>
            </div>
        {/if}

        <!-- Full Edit Mode Header -->
        <div class="bg-purple-100 border border-purple-200 rounded-lg p-4 mb-6">
            <div class="flex items-center gap-3">
                <svg class="w-6 h-6 text-purple-600" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M11 5H6a2 2 0 00-2 2v11a2 2 0 002 2h11a2 2 0 002-2v-5m-1.414-9.414a2 2 0 112.828 2.828L11.828 15H9v-2.828l8.586-8.586z" />
                </svg>
                <div>
                    <h3 class="font-semibold text-purple-800">Full Edit Mode</h3>
                    <p class="text-sm text-purple-600">
                        Edit all listing fields before approval. Required fields are marked with an asterisk (*).
                    </p>
                </div>
            </div>
            <div class="mt-3 flex items-center gap-4 text-sm">
                <span class="text-purple-700">
                    Required: {filledRequiredFieldsCount}/{requiredFieldsCount} filled
                </span>
                {#if fullEditHasChanges}
                    <span class="text-orange-600">
                        {fullEditChangeCount} field(s) modified
                    </span>
                {/if}
                {#if hasValidationErrors}
                    <span class="text-red-600">
                        {Object.keys(validationErrors).length} validation error(s)
                    </span>
                {/if}
            </div>
        </div>

        <!-- Field Groups -->
        {#each ['basic', 'specs', 'seller', 'other'] as group}
            {@const groupFields = getFieldsByGroup(group)}
            <div class="bg-card rounded-lg shadow-sm border mb-6">
                <div class="px-4 py-3 bg-gray-50 border-b rounded-t-lg">
                    <h4 class="font-medium text-foreground">{groupLabels[group]}</h4>
                </div>
                <div class="p-4">
                    <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
                        {#each groupFields as field}
                            {@const hasError = !!validationErrors[field.name]}
                            {@const originalValue = extractedData[field.name]}
                            {@const currentValue = fullEditData[field.name]}
                            {@const isModified = (() => {
                                const origStr = originalValue === null || originalValue === undefined ? '' : String(originalValue);
                                const currStr = currentValue === null || currentValue === undefined ? '' : String(currentValue);
                                return origStr !== currStr;
                            })()}

                            <div class="{field.type === 'textarea' ? 'md:col-span-2' : ''}">
                                <label
                                    for="full-edit-{field.name}"
                                    class="block text-sm font-medium mb-1 {hasError ? 'text-red-600' : 'text-foreground'}"
                                >
                                    {field.label}
                                    {#if field.required}
                                        <span class="text-red-500">*</span>
                                    {/if}
                                    {#if isModified}
                                        <span class="ml-2 px-1.5 py-0.5 text-xs bg-orange-100 text-orange-700 rounded">Modified</span>
                                    {/if}
                                </label>

                                {#if field.type === 'textarea'}
                                    <textarea
                                        id="full-edit-{field.name}"
                                        class="w-full px-3 py-2 text-sm border rounded-md resize-y min-h-[100px] focus:outline-none focus:ring-2 {hasError
                                            ? 'border-red-300 focus:ring-red-200 bg-red-50'
                                            : isModified
                                                ? 'border-orange-300 focus:ring-orange-200 bg-orange-50'
                                                : 'border-gray-300 focus:ring-blue-200'}"
                                        placeholder={field.placeholder}
                                        value={currentValue ?? ''}
                                        oninput={(e) => handleFullEditFieldChange(field.name, e.currentTarget.value)}
                                    ></textarea>
                                {:else if field.type === 'select'}
                                    <select
                                        id="full-edit-{field.name}"
                                        class="w-full px-3 py-2 text-sm border rounded-md focus:outline-none focus:ring-2 {hasError
                                            ? 'border-red-300 focus:ring-red-200 bg-red-50'
                                            : isModified
                                                ? 'border-orange-300 focus:ring-orange-200 bg-orange-50'
                                                : 'border-gray-300 focus:ring-blue-200'}"
                                        value={currentValue ?? ''}
                                        onchange={(e) => handleFullEditFieldChange(field.name, e.currentTarget.value)}
                                    >
                                        <option value="">-- Select --</option>
                                        {#each field.options || [] as option}
                                            <option value={option}>{option}</option>
                                        {/each}
                                    </select>
                                {:else if field.type === 'number'}
                                    <input
                                        id="full-edit-{field.name}"
                                        type="number"
                                        class="w-full px-3 py-2 text-sm border rounded-md focus:outline-none focus:ring-2 {hasError
                                            ? 'border-red-300 focus:ring-red-200 bg-red-50'
                                            : isModified
                                                ? 'border-orange-300 focus:ring-orange-200 bg-orange-50'
                                                : 'border-gray-300 focus:ring-blue-200'}"
                                        placeholder={field.placeholder}
                                        value={currentValue ?? ''}
                                        oninput={(e) => handleFullEditFieldChange(field.name, e.currentTarget.value ? Number(e.currentTarget.value) : null)}
                                    />
                                {:else}
                                    <input
                                        id="full-edit-{field.name}"
                                        type="text"
                                        class="w-full px-3 py-2 text-sm border rounded-md focus:outline-none focus:ring-2 {hasError
                                            ? 'border-red-300 focus:ring-red-200 bg-red-50'
                                            : isModified
                                                ? 'border-orange-300 focus:ring-orange-200 bg-orange-50'
                                                : 'border-gray-300 focus:ring-blue-200'}"
                                        placeholder={field.placeholder}
                                        value={currentValue ?? ''}
                                        oninput={(e) => handleFullEditFieldChange(field.name, e.currentTarget.value)}
                                    />
                                {/if}

                                {#if hasError}
                                    <p class="mt-1 text-xs text-red-600">{validationErrors[field.name]}</p>
                                {/if}

                                {#if isModified && originalValue !== null && originalValue !== undefined && String(originalValue) !== ''}
                                    <p class="mt-1 text-xs text-muted-foreground">
                                        Original: <span class="font-mono">{String(originalValue)}</span>
                                    </p>
                                {/if}
                            </div>
                        {/each}
                    </div>
                </div>
            </div>
        {/each}
    </div>
</div>

<!-- Full Edit Mode Action Bar -->
<div class="bg-card border-t px-6 py-4">
    <div class="flex items-center justify-between">
        <div class="flex items-center gap-4">
            <span class="text-sm text-purple-600 flex items-center gap-2">
                <svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M11 5H6a2 2 0 00-2 2v11a2 2 0 002 2h11a2 2 0 002-2v-5m-1.414-9.414a2 2 0 112.828 2.828L11.828 15H9v-2.828l8.586-8.586z" />
                </svg>
                Full Edit Mode Active
            </span>
            {#if fullEditHasChanges}
                <span class="text-sm text-orange-600">
                    {fullEditChangeCount} field(s) modified
                </span>
            {/if}
            {#if hasValidationErrors}
                <span class="text-sm text-red-600 flex items-center gap-1">
                    <svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                        <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 8v4m0 4h.01M21 12a9 9 0 11-18 0 9 9 0 0118 0z" />
                    </svg>
                    {Object.keys(validationErrors).length} validation error(s)
                </span>
            {/if}
        </div>

        <div class="flex items-center gap-3">
            <input
                type="text"
                class="px-3 py-2 border rounded-lg text-sm w-64"
                placeholder="Approval notes (optional)"
                bind:value={approvalNotes}
            />

            <button type="button"
                class="px-4 py-2 bg-gray-200 text-foreground rounded-lg hover:bg-gray-300 transition-colors"
                onclick={onCancel}
            >
                Cancel
            </button>

            <button type="button"
                class="px-4 py-2 bg-purple-600 text-white rounded-lg hover:bg-purple-700 transition-colors disabled:opacity-50 flex items-center gap-2"
                onclick={handleApproveWithFullEdit}
                disabled={processing || hasValidationErrors}
                title={hasValidationErrors ? 'Fix validation errors before approving' : ''}
            >
                {#if processing}
                    <svg class="animate-spin w-4 h-4" fill="none" viewBox="0 0 24 24">
                        <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"></circle>
                        <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4zm2 5.291A7.962 7.962 0 014 12H0c0 3.042 1.135 5.824 3 7.938l3-2.647z"></path>
                    </svg>
                {/if}
                {fullEditHasChanges ? 'Approve with Edits' : 'Approve'}
            </button>
        </div>
    </div>
</div>
