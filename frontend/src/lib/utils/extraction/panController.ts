/**
 * Mouse-drag pan + Ctrl/Cmd-keyboard zoom controller for a scrollable
 * viewport. Encapsulates listener wiring and cursor management so the
 * host component just calls `attach(node)` from a Svelte action and
 * reads/sets `scale` via the provided state hooks.
 */
export interface PanZoomCallbacks {
    /** Read the current viewport element (may be null until bound). */
    getViewport: () => HTMLDivElement | null;
    /** Read the current scale value. */
    getScale: () => number;
    /** Update the scale value. */
    setScale: (next: number) => void;
    /** Update the panning state flag. */
    setIsPanning: (panning: boolean) => void;
    /** Reset zoom + viewport scroll to the canonical 0.6 default. */
    resetZoom: () => void;
}

export interface PanScale {
    minScale?: number;
    maxScale?: number;
    step?: number;
}

export function createPanController(cb: PanZoomCallbacks, opts: PanScale = {}) {
    const minScale = opts.minScale ?? 0.25;
    const maxScale = opts.maxScale ?? 1.5;
    const step = opts.step ?? 0.1;

    let isPanning = false;
    let panStart = { x: 0, y: 0 };
    let scrollStart = { x: 0, y: 0 };

    function handlePanStart(e: MouseEvent) {
        const viewport = cb.getViewport();
        if (e.button === 0 && viewport) {
            isPanning = true;
            cb.setIsPanning(true);
            panStart = { x: e.clientX, y: e.clientY };
            scrollStart = { x: viewport.scrollLeft, y: viewport.scrollTop };
            viewport.style.cursor = 'grabbing';
        }
    }

    function handlePanMove(e: MouseEvent) {
        const viewport = cb.getViewport();
        if (!isPanning || !viewport) return;
        viewport.scrollLeft = scrollStart.x - (e.clientX - panStart.x);
        viewport.scrollTop = scrollStart.y - (e.clientY - panStart.y);
    }

    function handlePanEnd() {
        isPanning = false;
        cb.setIsPanning(false);
        const viewport = cb.getViewport();
        if (viewport) viewport.style.cursor = 'grab';
    }

    function handleKeydown(e: KeyboardEvent) {
        if (e.ctrlKey || e.metaKey) {
            if (e.key === '=' || e.key === '+') {
                e.preventDefault();
                cb.setScale(Math.min(cb.getScale() + step, maxScale));
            } else if (e.key === '-') {
                e.preventDefault();
                cb.setScale(Math.max(cb.getScale() - step, minScale));
            } else if (e.key === '0') {
                e.preventDefault();
                cb.resetZoom();
            }
        }
    }

    return {
        attach(node: HTMLElement) {
            node.tabIndex = 0;
            node.addEventListener('mousedown', handlePanStart);
            node.addEventListener('mousemove', handlePanMove);
            node.addEventListener('mouseup', handlePanEnd);
            node.addEventListener('mouseleave', handlePanEnd);
            node.addEventListener('keydown', handleKeydown);
            return {
                destroy() {
                    node.removeEventListener('mousedown', handlePanStart);
                    node.removeEventListener('mousemove', handlePanMove);
                    node.removeEventListener('mouseup', handlePanEnd);
                    node.removeEventListener('mouseleave', handlePanEnd);
                    node.removeEventListener('keydown', handleKeydown);
                }
            };
        }
    };
}
