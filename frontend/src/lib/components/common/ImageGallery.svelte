<script lang="ts">
    import { onMount } from 'svelte';
    import LoadingSpinner from './LoadingSpinner.svelte';

    interface ProcessedImageSizes {
        thumbnail?: string;
        small?: string;
        medium?: string;
        large?: string;
        original?: string;
    }

    interface ListingImage {
        id: number;
        url: string;
        altText?: string;
        width?: number;
        height?: number;
        sizeInBytes?: number;
        isPrimary: boolean;
        displayOrder: number;
        processedSizes?: ProcessedImageSizes;
    }

    interface Props {
        images: ListingImage[];
        loading?: boolean;
        showThumbnails?: boolean;
        autoplay?: boolean;
        autoplayInterval?: number;
        enableZoom?: boolean;
        enableFullscreen?: boolean;
        className?: string;
        onImageChanged?: (data: { index: number; image: ListingImage | null }) => void;
        onImageError?: (data: { image: ListingImage | null; index: number }) => void;
    }

    let {
        images,
        loading = false,
        showThumbnails = true,
        autoplay = false,
        autoplayInterval = 5000,
        enableZoom = true,
        enableFullscreen = true,
        className = '',
        onImageChanged,
        onImageError
    }: Props = $props();

    let currentIndex = $state(0);
    let isFullscreen = $state(false);
    let isZoomed = $state(false);
    let zoomLevel = $state(1);
    let panX = $state(0);
    let panY = $state(0);
    let isDragging = $state(false);
    let lastPanX = $state(0);
    let lastPanY = $state(0);
    let autoplayTimer: number | null = null;
    let galleryContainer: HTMLElement;

    // Reactive viewport width used to pick the best processed image size.
    // Seeded to a desktop width so SSR (where `window` is undefined) renders
    // the large/medium source for crawlers and OG cards; a resize listener
    // (client-only, wired in onMount) keeps it in lockstep after hydration.
    let viewportWidth = $state(1280);

    // Computed values
    const sortedImages = $derived.by(() => {
        if (!images || images.length === 0) return [];
        return [...images].sort((a, b) => {
            // Primary images first, then by display order
            if (a.isPrimary && !b.isPrimary) return -1;
            if (!a.isPrimary && b.isPrimary) return 1;
            return a.displayOrder - b.displayOrder;
        });
    });

    const currentImage = $derived(sortedImages[currentIndex] || null);

    const currentImageUrl = $derived.by(() => {
        if (!currentImage) return '';

        // Use the best available size based on screen size and zoom
        const { processedSizes } = currentImage;
        if (!processedSizes) return currentImage?.url;
        
        if (isZoomed || isFullscreen) {
            return processedSizes.original || processedSizes.large || processedSizes.medium || currentImage?.url;
        }
        
        // Use appropriate size for current view (viewportWidth is SSR-safe).
        if (viewportWidth >= 1200) {
            return processedSizes.large || processedSizes.medium || currentImage?.url;
        } else if (viewportWidth >= 768) {
            return processedSizes.medium || processedSizes.small || currentImage?.url;
        } else {
            return processedSizes.small || processedSizes.medium || currentImage?.url;
        }
    });

    const thumbnailUrl = $derived((image: ListingImage) => {
        return image.processedSizes?.thumbnail || image.processedSizes?.small || image.url;
    });

    // Navigation functions
    function goToNext() {
        if (sortedImages.length === 0) return;
        currentIndex = (currentIndex + 1) % sortedImages.length;
        onImageChanged?.({ index: currentIndex, image: currentImage });
    }

    function goToPrevious() {
        if (sortedImages.length === 0) return;
        currentIndex = currentIndex === 0 ? sortedImages.length - 1 : currentIndex - 1;
        onImageChanged?.({ index: currentIndex, image: currentImage });
    }

    function goToImage(index: number) {
        if (index >= 0 && index < sortedImages.length) {
            currentIndex = index;
            onImageChanged?.({ index: currentIndex, image: currentImage });
        }
    }

    // Autoplay functions
    function startAutoplay() {
        if (!autoplay || sortedImages.length <= 1) return;
        stopAutoplay();
        autoplayTimer = window.setInterval(goToNext, autoplayInterval);
    }

    function stopAutoplay() {
        if (autoplayTimer) {
            clearInterval(autoplayTimer);
            autoplayTimer = null;
        }
    }

    // Zoom and pan functions
    function handleZoom(event: WheelEvent) {
        if (!enableZoom) return;
        
        event.preventDefault();
        const delta = event.deltaY > 0 ? -0.1 : 0.1;
        const newZoomLevel = Math.max(1, Math.min(5, zoomLevel + delta));
        
        if (newZoomLevel === 1) {
            resetZoom();
        } else {
            zoomLevel = newZoomLevel;
            isZoomed = true;
        }
    }

    function resetZoom() {
        zoomLevel = 1;
        panX = 0;
        panY = 0;
        isZoomed = false;
    }

    function handleMouseDown(event: MouseEvent) {
        if (!isZoomed) return;
        
        isDragging = true;
        lastPanX = event.clientX;
        lastPanY = event.clientY;
        event.preventDefault();
    }

    function handleMouseMove(event: MouseEvent) {
        if (!isDragging || !isZoomed) return;
        
        const deltaX = event.clientX - lastPanX;
        const deltaY = event.clientY - lastPanY;
        
        panX += deltaX;
        panY += deltaY;
        
        lastPanX = event.clientX;
        lastPanY = event.clientY;
    }

    function handleMouseUp() {
        isDragging = false;
    }

    // Fullscreen functions
    function toggleFullscreen() {
        if (!enableFullscreen) return;
        
        if (!isFullscreen) {
            if (galleryContainer.requestFullscreen) {
                galleryContainer.requestFullscreen();
            }
        } else {
            if (document.exitFullscreen) {
                document.exitFullscreen();
            }
        }
    }

    function handleFullscreenChange() {
        isFullscreen = !!document.fullscreenElement;
        if (!isFullscreen) {
            resetZoom();
        }
    }

    // Keyboard navigation
    function handleKeydown(event: KeyboardEvent) {
        if (!isFullscreen && !galleryContainer.contains(document.activeElement)) return;
        
        switch (event.key) {
            case 'ArrowLeft':
                event.preventDefault();
                goToPrevious();
                break;
            case 'ArrowRight':
                event.preventDefault();
                goToNext();
                break;
            case 'Escape':
                if (isFullscreen) {
                    event.preventDefault();
                    toggleFullscreen();
                } else if (isZoomed) {
                    event.preventDefault();
                    resetZoom();
                }
                break;
            case ' ':
                event.preventDefault();
                if (autoplay) {
                    stopAutoplay();
                } else {
                    startAutoplay();
                }
                break;
            case '+':
            case '=':
                if (enableZoom) {
                    event.preventDefault();
                    zoomLevel = Math.min(5, zoomLevel + 0.2);
                    isZoomed = zoomLevel > 1;
                }
                break;
            case '-':
                if (enableZoom) {
                    event.preventDefault();
                    const newZoom = Math.max(1, zoomLevel - 0.2);
                    if (newZoom === 1) {
                        resetZoom();
                    } else {
                        zoomLevel = newZoom;
                    }
                }
                break;
            case '0':
                if (enableZoom) {
                    event.preventDefault();
                    resetZoom();
                }
                break;
        }
    }

    // Touch handling for mobile
    let touchStartX = 0;
    let touchStartY = 0;
    let touchDistance = 0;

    function handleTouchStart(event: TouchEvent) {
        if (event.touches.length === 1) {
            touchStartX = event.touches[0].clientX;
            touchStartY = event.touches[0].clientY;
        } else if (event.touches.length === 2) {
            const touch1 = event.touches[0];
            const touch2 = event.touches[1];
            touchDistance = Math.sqrt(
                Math.pow(touch2.clientX - touch1.clientX, 2) + 
                Math.pow(touch2.clientY - touch1.clientY, 2)
            );
        }
    }

    function handleTouchMove(event: TouchEvent) {
        if (event.touches.length === 2 && enableZoom) {
            event.preventDefault();
            const touch1 = event.touches[0];
            const touch2 = event.touches[1];
            const newDistance = Math.sqrt(
                Math.pow(touch2.clientX - touch1.clientX, 2) + 
                Math.pow(touch2.clientY - touch1.clientY, 2)
            );
            
            const scale = newDistance / touchDistance;
            const newZoom = Math.max(1, Math.min(5, zoomLevel * scale));
            
            if (newZoom === 1) {
                resetZoom();
            } else {
                zoomLevel = newZoom;
                isZoomed = true;
            }
            
            touchDistance = newDistance;
        }
    }

    function handleTouchEnd(event: TouchEvent) {
        if (event.changedTouches.length === 1 && event.touches.length === 0) {
            const touchEndX = event.changedTouches[0].clientX;
            const touchEndY = event.changedTouches[0].clientY;
            
            const deltaX = touchEndX - touchStartX;
            const deltaY = touchEndY - touchStartY;
            const distance = Math.sqrt(deltaX * deltaX + deltaY * deltaY);
            
            // Swipe threshold
            if (distance > 50) {
                if (Math.abs(deltaX) > Math.abs(deltaY)) {
                    if (deltaX > 0) {
                        goToPrevious();
                    } else {
                        goToNext();
                    }
                }
            }
        }
    }

    // Lifecycle
    onMount(() => {
        document.addEventListener('fullscreenchange', handleFullscreenChange);
        document.addEventListener('keydown', handleKeydown);
        document.addEventListener('mousemove', handleMouseMove);
        document.addEventListener('mouseup', handleMouseUp);

        // Sync the SSR seed to the real viewport, then track resizes so the
        // gallery re-picks the appropriate processed image size live.
        const syncViewportWidth = () => { viewportWidth = window.innerWidth; };
        syncViewportWidth();
        window.addEventListener('resize', syncViewportWidth);

        if (autoplay) {
            startAutoplay();
        }

        return () => {
            document.removeEventListener('fullscreenchange', handleFullscreenChange);
            document.removeEventListener('keydown', handleKeydown);
            document.removeEventListener('mousemove', handleMouseMove);
            document.removeEventListener('mouseup', handleMouseUp);
            window.removeEventListener('resize', syncViewportWidth);
            stopAutoplay();
        };
    });

    // Watch for image changes
    $effect(() => {
        if (autoplay && !isFullscreen) {
            startAutoplay();
        } else {
            stopAutoplay();
        }
    });

    // Image loading error handler
    function handleImageError(event: Event) {
        const img = event.target as HTMLImageElement;
        const fallbackUrl = currentImage?.url;
        
        if (img.src !== fallbackUrl && fallbackUrl) {
            img.src = fallbackUrl;
        } else {
            // Show placeholder or error state
            onImageError?.({ image: currentImage, index: currentIndex });
        }
    }
</script>

<div 
    bind:this={galleryContainer}
    class="image-gallery {className} {isFullscreen ? 'fullscreen' : ''}"
    class:loading
>
    {#if loading}
        <div class="loading-container">
            <LoadingSpinner size="lg" />
            <p>Loading images...</p>
        </div>
    {:else if sortedImages.length === 0}
        <div class="no-images">
            <svg width="64" height="64" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <rect x="3" y="3" width="18" height="18" rx="2" ry="2"/>
                <circle cx="8.5" cy="8.5" r="1.5"/>
                <polyline points="21,15 16,10 5,21"/>
            </svg>
            <p>No images available</p>
        </div>
    {:else}
        <!-- Main image display -->
        <div 
            class="main-image-container"
            onwheel={handleZoom}
            onmousedown={handleMouseDown}
            ontouchstart={handleTouchStart}
            ontouchmove={handleTouchMove}
            ontouchend={handleTouchEnd}
            ondblclick={() => enableZoom && (isZoomed ? resetZoom() : (zoomLevel = 2, isZoomed = true))}
            tabindex="0"
            role="button"
        >
            <img
                src={currentImageUrl}
                alt={currentImage?.altText || `Image ${currentIndex + 1} of ${sortedImages.length}`}
                class="main-image"
                data-testid="main-image"
                class:zoomed={isZoomed}
                style:transform="scale({zoomLevel}) translate({panX / zoomLevel}px, {panY / zoomLevel}px)"
                onerror={handleImageError}
                loading="eager"
                style:cursor={isZoomed ? (isDragging ? 'grabbing' : 'grab') : (enableZoom ? 'zoom-in' : 'default')}
            />
            
            <!-- Navigation arrows -->
            {#if sortedImages.length > 1}
                <button type="button"
                    class="nav-arrow prev"
                    onclick={goToPrevious}
                    onkeydown={(e) => {
                        if (e.key === 'Enter' || e.key === ' ') {
                            e.preventDefault();
                            goToPrevious();
                        }
                    }}
                    aria-label="Previous image"
                    data-testid="prev-image"
                    disabled={loading}
                >
                    <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                        <polyline points="15,18 9,12 15,6"/>
                    </svg>
                </button>
                
                <button type="button"
                    class="nav-arrow next"
                    onclick={goToNext}
                    onkeydown={(e) => {
                        if (e.key === 'Enter' || e.key === ' ') {
                            e.preventDefault();
                            goToNext();
                        }
                    }}
                    aria-label="Next image"
                    data-testid="next-image"
                    disabled={loading}
                >
                    <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                        <polyline points="9,18 15,12 9,6"/>
                    </svg>
                </button>
            {/if}
            
            <!-- Controls overlay -->
            <div class="controls-overlay">
                <div class="image-counter">
                    {currentIndex + 1} / {sortedImages.length}
                </div>
                
                <div class="control-buttons">
                    {#if enableZoom && isZoomed}
                        <button type="button"
                            class="control-btn"
                            onclick={resetZoom}
                            aria-label="Reset zoom"
                            title="Reset zoom (0)"
                        >
                            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                                <circle cx="11" cy="11" r="8"/>
                                <path d="M21 21l-4.35-4.35"/>
                                <path d="M11 8v6"/>
                                <path d="M8 11h6"/>
                            </svg>
                        </button>
                    {/if}
                    
                    {#if enableFullscreen}
                        <button type="button"
                            class="control-btn"
                            onclick={toggleFullscreen}
                            aria-label={isFullscreen ? 'Exit fullscreen' : 'Enter fullscreen'}
                            title={isFullscreen ? 'Exit fullscreen (Esc)' : 'Fullscreen'}
                        >
                            {#if isFullscreen}
                                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                                    <path d="M8 3v3a2 2 0 0 1-2 2H3m18 0h-3a2 2 0 0 1-2-2V3m0 18v-3a2 2 0 0 1 2-2h3M3 16h3a2 2 0 0 1 2 2v3"/>
                                </svg>
                            {:else}
                                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                                    <path d="M8 3H5a2 2 0 0 0-2 2v3m18 0V5a2 2 0 0 0-2-2h-3m0 18h3a2 2 0 0 0 2-2v-3M3 16v3a2 2 0 0 0 2 2h3"/>
                                </svg>
                            {/if}
                        </button>
                    {/if}
                    
                    {#if sortedImages.length > 1}
                        <button type="button"
                            class="control-btn"
                            class:active={autoplay}
                            onclick={() => autoplay ? stopAutoplay() : startAutoplay()}
                            aria-label={autoplay ? 'Stop autoplay' : 'Start autoplay'}
                            title={autoplay ? 'Stop autoplay (Space)' : 'Start autoplay (Space)'}
                        >
                            {#if autoplay}
                                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                                    <rect x="6" y="4" width="4" height="16"/>
                                    <rect x="14" y="4" width="4" height="16"/>
                                </svg>
                            {:else}
                                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                                    <polygon points="5,3 19,12 5,21"/>
                                </svg>
                            {/if}
                        </button>
                    {/if}
                </div>
            </div>
        </div>
        
        <!-- Thumbnail strip -->
        {#if showThumbnails && sortedImages.length > 1}
            <div class="thumbnails-container">
                <div class="thumbnails">
                    {#each sortedImages as image, index (image.id)}
                        <button type="button"
                            class="thumbnail"
                            class:active={index === currentIndex}
                            class:primary={image.isPrimary}
                            onclick={() => goToImage(index)}
                            onkeydown={(e) => {
                                if (e.key === 'Enter' || e.key === ' ') {
                                    e.preventDefault();
                                    goToImage(index);
                                }
                            }}
                            aria-label={`View image ${index + 1}`}
                            tabindex="0"
                        >
                            <img
                                src={thumbnailUrl(image)}
                                alt={image.altText || `Thumbnail ${index + 1}`}
                                loading="lazy"
                                onerror={(e) => {
                                    const img = e.target as HTMLImageElement;
                                    if (img.src !== image.url) {
                                        img.src = image.url;
                                    }
                                }}
                            />
                            {#if image.isPrimary}
                                <div class="primary-badge" title="Primary image">
                                    <svg width="12" height="12" viewBox="0 0 24 24" fill="currentColor">
                                        <polygon points="12,2 15.09,8.26 22,9.27 17,14.14 18.18,21.02 12,17.77 5.82,21.02 7,14.14 2,9.27 8.91,8.26"/>
                                    </svg>
                                </div>
                            {/if}
                        </button>
                    {/each}
                </div>
            </div>
        {/if}
    {/if}
</div>

<style>
    .image-gallery {
        position: relative;
        width: 100%;
        height: 100%;
        display: flex;
        flex-direction: column;
        background: linear-gradient(135deg, #0f172a, #1e293b);
        border-radius: 12px;
        overflow: hidden;
        outline: none;
        box-shadow: 0 10px 25px -5px rgb(0 0 0 / 0.1), 0 8px 10px -6px rgb(0 0 0 / 0.1);
    }

    .image-gallery.fullscreen {
        position: fixed;
        top: 0;
        left: 0;
        width: 100vw;
        height: 100vh;
        z-index: 9999;
        border-radius: 0;
    }

    .loading-container,
    .no-images {
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        flex: 1;
        min-height: 0;
        color: #94a3b8;
        gap: 1rem;
    }

    .no-images svg {
        opacity: 0.5;
    }

    .main-image-container {
        position: relative;
        width: 100%;
        flex: 1;
        min-height: 0;
        display: flex;
        align-items: center;
        justify-content: center;
        overflow: hidden;
    }

    .main-image {
        max-width: 100%;
        max-height: 100%;
        min-width: 100px;
        min-height: 100px;
        object-fit: contain;
        transition: transform 0.2s ease;
        user-select: none;
        -webkit-user-drag: none;
    }

    .main-image.zoomed {
        transition: none;
    }

    .nav-arrow {
        position: absolute;
        top: 50%;
        transform: translateY(-50%);
        background: rgba(15, 23, 42, 0.8);
        backdrop-filter: blur(8px);
        border: 1px solid rgba(255, 255, 255, 0.1);
        border-radius: 50%;
        width: 48px;
        height: 48px;
        display: flex;
        align-items: center;
        justify-content: center;
        color: white;
        cursor: pointer;
        transition: all 0.2s ease;
        z-index: 10;
        box-shadow: 0 4px 6px -1px rgb(0 0 0 / 0.1), 0 2px 4px -2px rgb(0 0 0 / 0.1);
    }

    .nav-arrow:hover:not(:disabled) {
        background: rgba(15, 23, 42, 0.95);
        border-color: rgba(255, 255, 255, 0.2);
        transform: translateY(-50%) scale(1.1);
        box-shadow: 0 8px 12px -2px rgb(0 0 0 / 0.2), 0 4px 6px -1px rgb(0 0 0 / 0.1);
    }

    .nav-arrow:active:not(:disabled) {
        transform: translateY(-50%) scale(0.9);
    }

    .nav-arrow:disabled {
        opacity: 0.3;
        cursor: not-allowed;
    }

    .nav-arrow.prev {
        left: 1rem;
    }

    .nav-arrow.next {
        right: 1rem;
    }

    .controls-overlay {
        position: absolute;
        top: 1rem;
        left: 1rem;
        right: 1rem;
        display: flex;
        justify-content: space-between;
        align-items: flex-start;
        pointer-events: none;
        z-index: 10;
    }

    .image-counter {
        background: rgba(15, 23, 42, 0.9);
        backdrop-filter: blur(8px);
        border: 1px solid rgba(255, 255, 255, 0.1);
        color: white;
        padding: 0.5rem 1rem;
        border-radius: 20px;
        font-size: 0.875rem;
        font-weight: 500;
        pointer-events: auto;
        box-shadow: 0 4px 6px -1px rgb(0 0 0 / 0.1), 0 2px 4px -2px rgb(0 0 0 / 0.1);
    }

    .control-buttons {
        display: flex;
        gap: 0.5rem;
        pointer-events: auto;
    }

    .control-btn {
        background: rgba(15, 23, 42, 0.8);
        backdrop-filter: blur(8px);
        border: 1px solid rgba(255, 255, 255, 0.1);
        border-radius: 50%;
        width: 40px;
        height: 40px;
        display: flex;
        align-items: center;
        justify-content: center;
        color: white;
        cursor: pointer;
        transition: all 0.2s ease;
        box-shadow: 0 4px 6px -1px rgb(0 0 0 / 0.1), 0 2px 4px -2px rgb(0 0 0 / 0.1);
    }

    .control-btn:hover {
        background: rgba(15, 23, 42, 0.95);
        border-color: rgba(255, 255, 255, 0.2);
        transform: scale(1.1);
        box-shadow: 0 8px 12px -2px rgb(0 0 0 / 0.2), 0 4px 6px -1px rgb(0 0 0 / 0.1);
    }

    .control-btn:active {
        transform: scale(0.9);
    }

    .control-btn.active {
        background: rgba(14, 165, 233, 0.9);
        border-color: rgba(14, 165, 233, 0.5);
        box-shadow: 0 0 0 2px rgba(14, 165, 233, 0.2), 0 4px 6px -1px rgb(0 0 0 / 0.1);
    }

    .thumbnails-container {
        position: relative;
        flex-shrink: 0;
        height: 80px;
        background: linear-gradient(to top, rgba(15, 23, 42, 0.95), rgba(15, 23, 42, 0.6));
        backdrop-filter: blur(8px);
        border-top: 1px solid rgba(255, 255, 255, 0.1);
        padding: 0.5rem;
        overflow-x: auto;
        overflow-y: hidden;
    }

    .thumbnails {
        display: flex;
        gap: 0.5rem;
        height: 100%;
        align-items: center;
        padding: 0 1rem;
    }

    .thumbnail {
        position: relative;
        flex-shrink: 0;
        width: 60px;
        height: 60px;
        border-radius: 8px;
        overflow: hidden;
        border: 2px solid transparent;
        cursor: pointer;
        transition: all 0.2s ease;
        background: linear-gradient(135deg, #374151, #4b5563);
        box-shadow: 0 2px 4px -1px rgb(0 0 0 / 0.1), 0 1px 2px -1px rgb(0 0 0 / 0.1);
    }

    .thumbnail:hover {
        border-color: rgba(255, 255, 255, 0.5);
        transform: scale(1.05);
        box-shadow: 0 0 0 2px rgba(14, 165, 233, 0.2), 0 4px 6px -1px rgb(0 0 0 / 0.2), 0 2px 4px -2px rgb(0 0 0 / 0.1);
    }

    .thumbnail.active {
        border-color: #0ea5e9;
        transform: scale(1.1);
        box-shadow: 0 0 0 2px rgba(14, 165, 233, 0.2), 0 4px 6px -1px rgb(0 0 0 / 0.2);
    }

    .thumbnail.primary {
        border-color: #f59e0b;
        box-shadow: 0 0 0 2px rgba(245, 158, 11, 0.2), 0 2px 4px -1px rgb(0 0 0 / 0.1);
    }

    .thumbnail img {
        width: 100%;
        height: 100%;
        object-fit: cover;
    }

    .primary-badge {
        position: absolute;
        top: 2px;
        right: 2px;
        width: 16px;
        height: 16px;
        background: linear-gradient(135deg, #f59e0b, #d97706);
        border-radius: 50%;
        display: flex;
        align-items: center;
        justify-content: center;
        color: white;
        font-size: 8px;
        box-shadow: 0 2px 4px -1px rgb(0 0 0 / 0.2), 0 1px 2px -1px rgb(0 0 0 / 0.1);
    }

    /* Mobile responsive */
    @media (max-width: 768px) {
        .nav-arrow {
            width: 40px;
            height: 40px;
        }

        .control-btn {
            width: 36px;
            height: 36px;
        }

        .thumbnails-container {
            height: 70px;
            flex-shrink: 0;
        }

        .thumbnail {
            width: 50px;
            height: 50px;
        }

        .controls-overlay {
            top: 0.5rem;
            left: 0.5rem;
            right: 0.5rem;
        }
    }

    /* Loading state */
    .image-gallery.loading .main-image-container {
        pointer-events: none;
    }

    /* Scrollbar for thumbnails */
    .thumbnails-container::-webkit-scrollbar {
        height: 4px;
    }

    .thumbnails-container::-webkit-scrollbar-track {
        background: rgba(0, 0, 0, 0.3);
    }

    .thumbnails-container::-webkit-scrollbar-thumb {
        background: rgba(255, 255, 255, 0.5);
        border-radius: 2px;
    }

    .thumbnails-container::-webkit-scrollbar-thumb:hover {
        background: rgba(255, 255, 255, 0.7);
    }
</style>
