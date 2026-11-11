<script lang="ts">
    interface Props {
        scale: number;
        showHighlights: boolean;
        highlightMode: 'bounding-box' | 'xpath';
        highlightedCount: number;
        totalElements: number;
        failedHighlights: string[];
        onScaleChange: (scale: number) => void;
        onHighlightsToggle: (show: boolean) => void;
        onHighlightModeChange: (mode: 'bounding-box' | 'xpath') => void;
        onFitToWidth: () => void;
        onResetZoom: () => void;
    }

    let {
        scale,
        showHighlights,
        highlightMode,
        highlightedCount,
        totalElements,
        failedHighlights,
        onScaleChange,
        onHighlightsToggle,
        onHighlightModeChange,
        onFitToWidth,
        onResetZoom
    }: Props = $props();

    function zoomIn() {
        onScaleChange(Math.min(scale + 0.1, 1.5));
    }

    function zoomOut() {
        onScaleChange(Math.max(scale - 0.1, 0.25));
    }
</script>

<!-- Toolbar -->
<div class="flex items-center justify-between bg-slate-800 px-4 py-2 border-b border-slate-700 flex-shrink-0">
    <div class="flex items-center gap-4">
        <label class="flex items-center gap-2 text-sm text-slate-200 cursor-pointer">
            <input
                type="checkbox"
                checked={showHighlights}
                onchange={() => onHighlightsToggle(!showHighlights)}
                class="w-4 h-4 rounded border-slate-600 bg-slate-700 text-cyan-500 focus:ring-cyan-500"
            />
            Show Highlights
        </label>
        <span class="text-sm text-slate-400">
            {totalElements} elements tracked
        </span>
        <span class="text-xs text-slate-500">
            (Drag to pan, scroll to navigate)
        </span>
    </div>
    <div class="flex items-center gap-2">
        <button type="button"
            class="px-3 py-1.5 bg-slate-700 rounded text-sm text-slate-200 hover:bg-slate-600 transition-colors font-medium"
            onclick={zoomOut}
            title="Zoom Out (Ctrl+-)"
            aria-label="Zoom out"
        >
            −
        </button>
        <button type="button"
            class="px-4 py-1.5 bg-slate-600 rounded text-sm text-slate-100 hover:bg-slate-500 transition-colors font-medium min-w-[70px]"
            onclick={onResetZoom}
            title="Click to reset zoom"
            aria-label="Reset zoom"
        >
            {Math.round(scale * 100)}%
        </button>
        <button type="button"
            class="px-3 py-1.5 bg-slate-700 rounded text-sm text-slate-200 hover:bg-slate-600 transition-colors font-medium"
            onclick={zoomIn}
            title="Zoom In (Ctrl++)"
            aria-label="Zoom in"
        >
            +
        </button>
        <div class="w-px h-6 bg-slate-600 mx-1"></div>
        <button type="button"
            class="px-3 py-1.5 bg-cyan-600 rounded text-sm text-white hover:bg-cyan-500 transition-colors font-medium"
            onclick={onFitToWidth}
            title="Fit to viewport width"
            aria-label="Fit to view"
        >
            Fit
        </button>
    </div>
</div>
