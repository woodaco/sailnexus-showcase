<script lang="ts">
    import type { ExtractedElement } from '$lib/types/extractionReview';

    interface Props {
        elements: ExtractedElement[];
        selectedElement: ExtractedElement | null;
        hoveredElement: ExtractedElement | null;
        scale: number;
        viewportWidth: number;
        viewportHeight: number;
        onElementClick: (element: ExtractedElement) => void;
        onElementHover: (element: ExtractedElement | null) => void;
    }

    let {
        elements,
        selectedElement,
        hoveredElement,
        scale,
        viewportWidth,
        viewportHeight,
        onElementClick,
        onElementHover
    }: Props = $props();

    function getHighlightColor(element: ExtractedElement): string {
        if (element.isFlagged) return 'rgba(239, 68, 68, 0.4)';
        if (element.confidence < 0.5) return 'rgba(251, 191, 36, 0.4)';
        if (element.confidence >= 0.9) return 'rgba(34, 197, 94, 0.4)';
        return 'rgba(59, 130, 246, 0.4)';
    }

    function getBorderColor(element: ExtractedElement): string {
        if (element.isFlagged) return '#ef4444';
        if (element.confidence < 0.5) return '#f59e0b';
        if (element.confidence >= 0.9) return '#22c55e';
        return '#3b82f6';
    }
</script>

<div class="absolute inset-0 pointer-events-none">
    {#each elements as element}
        {#if element.boundingBox && element.boundingBox.width > 0}
            <button type="button"
                class="absolute border-2 cursor-pointer transition-all duration-150 pointer-events-auto"
                style="
                    left: {element.boundingBox.x}px;
                    top: {element.boundingBox.y}px;
                    width: {element.boundingBox.width}px;
                    height: {element.boundingBox.height}px;
                    background-color: {hoveredElement?.fieldName === element.fieldName || selectedElement?.fieldName === element.fieldName
                        ? getHighlightColor(element)
                        : 'transparent'};
                    border-color: {getBorderColor(element)};
                    opacity: {selectedElement?.fieldName === element.fieldName ? 1 : 0.7};
                "
                onmouseenter={() => onElementHover(element)}
                onmouseleave={() => onElementHover(null)}
                onfocus={() => onElementHover(element)}
                onblur={() => onElementHover(null)}
                onclick={() => onElementClick(element)}
                aria-label={element.fieldName}
                title="{element.fieldName}: {element.extractedValue}"
            >
                <span
                    class="absolute -top-5 left-0 text-xs px-1 py-0.5 rounded whitespace-nowrap"
                    style="background-color: {getBorderColor(element)}; color: white;"
                >
                    {element.fieldName}
                </span>
            </button>
        {/if}
    {/each}
</div>
