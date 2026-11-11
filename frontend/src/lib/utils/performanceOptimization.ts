/**
 * Performance optimization utilities for the scheduling system
 * Includes virtual scrolling, caching, and batch operations
 */

// Cache configuration
const CACHE_EXPIRY = 30000; // 30 seconds
const VIRTUAL_SCROLL_BUFFER = 5; // Number of extra items to render
const BATCH_SIZE = 50; // Items per batch for virtual scrolling
const DEBOUNCE_DELAY = 300; // ms for search/filter debouncing

export interface CacheEntry<T> {
    data: T;
    timestamp: number;
    expiry: number;
}

export interface VirtualScrollOptions {
    itemHeight: number;
    containerHeight: number;
    buffer?: number;
    totalItems: number;
}

export interface VirtualScrollResult {
    startIndex: number;
    endIndex: number;
    visibleItems: number;
    offsetY: number;
    totalHeight: number;
}

/**
 * High-performance caching system
 */
export class PerformanceCache {
    private cache = new Map<string, CacheEntry<unknown>>();
    
    set<T>(key: string, data: T, ttl: number = CACHE_EXPIRY): void {
        this.cache.set(key, {
            data,
            timestamp: Date.now(),
            expiry: Date.now() + ttl
        });
    }
    
    get<T>(key: string): T | null {
        const entry = this.cache.get(key);
        if (!entry || Date.now() > entry.expiry) {
            this.cache.delete(key);
            return null;
        }
        return entry.data as T;
    }
    
    has(key: string): boolean {
        const entry = this.cache.get(key);
        return entry !== undefined && Date.now() <= entry.expiry;
    }
    
    clear(): void {
        this.cache.clear();
    }
    
    invalidate(pattern: string): void {
        for (const key of this.cache.keys()) {
            if (key.includes(pattern)) {
                this.cache.delete(key);
            }
        }
    }
    
    getStats() {
        let expired = 0;
        let active = 0;
        const now = Date.now();
        
        for (const entry of this.cache.values()) {
            if (now > entry.expiry) {
                expired++;
            } else {
                active++;
            }
        }
        
        return { total: this.cache.size, active, expired };
    }
    
    cleanup(): void {
        const now = Date.now();
        for (const [key, entry] of this.cache.entries()) {
            if (now > entry.expiry) {
                this.cache.delete(key);
            }
        }
    }
}

/**
 * Virtual scrolling calculations
 */
export class VirtualScrollManager {
    private itemHeight: number;
    private containerHeight: number;
    private buffer: number;
    
    constructor(options: VirtualScrollOptions) {
        this.itemHeight = options.itemHeight;
        this.containerHeight = options.containerHeight;
        this.buffer = options.buffer || VIRTUAL_SCROLL_BUFFER;
    }
    
    calculateVisibleRange(scrollTop: number, totalItems: number): VirtualScrollResult {
        const visibleItems = Math.ceil(this.containerHeight / this.itemHeight);
        const startIndex = Math.max(0, Math.floor(scrollTop / this.itemHeight) - this.buffer);
        const endIndex = Math.min(totalItems - 1, startIndex + visibleItems + this.buffer * 2);
        
        return {
            startIndex,
            endIndex,
            visibleItems: endIndex - startIndex + 1,
            offsetY: startIndex * this.itemHeight,
            totalHeight: totalItems * this.itemHeight
        };
    }
    
    getItemOffset(index: number): number {
        return index * this.itemHeight;
    }
    
    updateOptions(options: Partial<VirtualScrollOptions>): void {
        if (options.itemHeight) this.itemHeight = options.itemHeight;
        if (options.containerHeight) this.containerHeight = options.containerHeight;
        if (options.buffer !== undefined) this.buffer = options.buffer;
    }
}

/**
 * Debounce utility for search and filters
 */
export function debounce<T extends (...args: never[]) => unknown>(
    func: T,
    delay: number = DEBOUNCE_DELAY
): (...args: Parameters<T>) => void {
    let timeoutId: NodeJS.Timeout;
    
    return (...args: Parameters<T>) => {
        clearTimeout(timeoutId);
        timeoutId = setTimeout(() => func(...args), delay);
    };
}

/**
 * Throttle utility for scroll events
 */
export function throttle<T extends (...args: never[]) => unknown>(
    func: T,
    delay: number = 16 // ~60fps
): (...args: Parameters<T>) => void {
    let lastCall = 0;
    
    return (...args: Parameters<T>) => {
        const now = Date.now();
        if (now - lastCall >= delay) {
            lastCall = now;
            func(...args);
        }
    };
}

/**
 * Batch processing utility
 */
export class BatchProcessor<T> {
    private batchSize: number;
    private processingQueue: T[] = [];
    private isProcessing = false;
    
    constructor(batchSize: number = BATCH_SIZE) {
        this.batchSize = batchSize;
    }
    
    async addToBatch(items: T[], processor: (batch: T[]) => Promise<void>): Promise<void> {
        this.processingQueue.push(...items);
        
        if (!this.isProcessing) {
            await this.processBatches(processor);
        }
    }
    
    private async processBatches(processor: (batch: T[]) => Promise<void>): Promise<void> {
        this.isProcessing = true;
        
        try {
            while (this.processingQueue.length > 0) {
                const batch = this.processingQueue.splice(0, this.batchSize);
                await processor(batch);
                
                // Allow UI to update between batches
                await new Promise(resolve => setTimeout(resolve, 0));
            }
        } finally {
            this.isProcessing = false;
        }
    }
}

/**
 * Memory usage monitoring
 */
export class MemoryMonitor {
    private maxMemoryMB: number;
    private checkInterval: number;
    private intervalId: NodeJS.Timeout | null = null;
    private onMemoryWarning?: (usage: number) => void;
    
    constructor(maxMemoryMB: number = 100, checkInterval: number = 30000) {
        this.maxMemoryMB = maxMemoryMB;
        this.checkInterval = checkInterval;
    }
    
    startMonitoring(onWarning?: (usage: number) => void): void {
        this.onMemoryWarning = onWarning;
        
        this.intervalId = setInterval(() => {
            const usage = this.getMemoryUsage();
            if (usage > this.maxMemoryMB && this.onMemoryWarning) {
                this.onMemoryWarning(usage);
            }
        }, this.checkInterval);
    }
    
    stopMonitoring(): void {
        if (this.intervalId) {
            clearInterval(this.intervalId);
            this.intervalId = null;
        }
    }
    
    getMemoryUsage(): number {
        const perf = performance as Performance & { memory?: { usedJSHeapSize: number; totalJSHeapSize: number; jsHeapSizeLimit: number } };
        if (perf.memory && 'usedJSHeapSize' in perf.memory) {
            return perf.memory.usedJSHeapSize / 1024 / 1024; // Convert to MB
        }
        return 0;
    }

    forceGarbageCollection(): void {
        // Trigger garbage collection if available (Chrome DevTools)
        if (typeof window.gc === 'function') {
            window.gc();
        }
    }
}

/**
 * Image lazy loading utility
 */
export class LazyImageLoader {
    private observer: IntersectionObserver;
    private loadedImages = new Set<string>();
    
    constructor() {
        this.observer = new IntersectionObserver(
            (entries) => {
                entries.forEach(entry => {
                    if (entry.isIntersecting) {
                        this.loadImage(entry.target as HTMLImageElement);
                    }
                });
            },
            { rootMargin: '50px' }
        );
    }
    
    observe(img: HTMLImageElement): void {
        if (!img.dataset.src) return;
        
        this.observer.observe(img);
    }
    
    unobserve(img: HTMLImageElement): void {
        this.observer.unobserve(img);
    }
    
    private loadImage(img: HTMLImageElement): void {
        const src = img.dataset.src;
        if (!src || this.loadedImages.has(src)) return;
        
        img.src = src;
        this.loadedImages.add(src);
        this.observer.unobserve(img);
        
        // Remove data-src attribute after loading
        delete img.dataset.src;
    }
    
    disconnect(): void {
        this.observer.disconnect();
        this.loadedImages.clear();
    }
}

/**
 * Performance metrics collector
 */
export class PerformanceMetrics {
    private metrics: Map<string, number[]> = new Map();
    private startTimes: Map<string, number> = new Map();
    
    start(operation: string): void {
        this.startTimes.set(operation, performance.now());
    }
    
    end(operation: string): number {
        const startTime = this.startTimes.get(operation);
        if (!startTime) return 0;
        
        const duration = performance.now() - startTime;
        this.startTimes.delete(operation);
        
        if (!this.metrics.has(operation)) {
            this.metrics.set(operation, []);
        }
        this.metrics.get(operation)!.push(duration);
        
        return duration;
    }
    
    getAverageTime(operation: string): number {
        const times = this.metrics.get(operation);
        if (!times || times.length === 0) return 0;
        
        return times.reduce((sum, time) => sum + time, 0) / times.length;
    }
    
    getMetricsSummary(): Record<string, { avg: number; count: number; total: number }> {
        const summary: Record<string, { avg: number; count: number; total: number }> = {};
        
        for (const [operation, times] of this.metrics.entries()) {
            const total = times.reduce((sum, time) => sum + time, 0);
            summary[operation] = {
                avg: total / times.length,
                count: times.length,
                total
            };
        }
        
        return summary;
    }
    
    clear(): void {
        this.metrics.clear();
        this.startTimes.clear();
    }
}

/**
 * Component state manager for performance
 */
export class ComponentStateManager<T> {
    private state: T;
    private subscribers = new Set<(state: T) => void>();
    private updateQueue: Partial<T>[] = [];
    private isUpdating = false;
    
    constructor(initialState: T) {
        this.state = { ...initialState };
    }
    
    getState(): T {
        return { ...this.state };
    }
    
    setState(updates: Partial<T>): void {
        this.updateQueue.push(updates);
        this.scheduleUpdate();
    }
    
    subscribe(callback: (state: T) => void): () => void {
        this.subscribers.add(callback);
        return () => this.subscribers.delete(callback);
    }
    
    private scheduleUpdate(): void {
        if (this.isUpdating) return;
        
        this.isUpdating = true;
        
        requestAnimationFrame(() => {
            // Merge all queued updates
            const mergedUpdates = this.updateQueue.reduce((acc, update) => ({ ...acc, ...update }), {});
            this.updateQueue = [];
            
            // Apply updates
            this.state = { ...this.state, ...mergedUpdates };
            
            // Notify subscribers
            this.subscribers.forEach(callback => callback(this.state));
            
            this.isUpdating = false;
        });
    }
}

/**
 * Global performance optimization manager
 */
export class PerformanceManager {
    private cache = new PerformanceCache();
    private metrics = new PerformanceMetrics();
    private memoryMonitor = new MemoryMonitor();
    private lazyLoader = new LazyImageLoader();
    private batchProcessor = new BatchProcessor();
    
    constructor() {
        // Auto-cleanup cache every 5 minutes
        setInterval(() => {
            this.cache.cleanup();
        }, 5 * 60 * 1000);
    }
    
    getCache(): PerformanceCache {
        return this.cache;
    }
    
    getMetrics(): PerformanceMetrics {
        return this.metrics;
    }
    
    getMemoryMonitor(): MemoryMonitor {
        return this.memoryMonitor;
    }
    
    getLazyLoader(): LazyImageLoader {
        return this.lazyLoader;
    }
    
    getBatchProcessor(): BatchProcessor<unknown> {
        return this.batchProcessor;
    }
    
    createVirtualScrollManager(options: VirtualScrollOptions): VirtualScrollManager {
        return new VirtualScrollManager(options);
    }
    
    startMemoryMonitoring(onWarning?: (usage: number) => void): void {
        this.memoryMonitor.startMonitoring(onWarning);
    }
    
    getPerformanceReport(): {
        cache: ReturnType<PerformanceCache['getStats']>;
        metrics: ReturnType<PerformanceMetrics['getMetricsSummary']>;
        memory: number;
    } {
        return {
            cache: this.cache.getStats(),
            metrics: this.metrics.getMetricsSummary(),
            memory: this.memoryMonitor.getMemoryUsage()
        };
    }
    
    optimizeForLowMemory(): void {
        this.cache.clear();
        this.metrics.clear();
        this.memoryMonitor.forceGarbageCollection();
    }
    
    destroy(): void {
        this.cache.clear();
        this.metrics.clear();
        this.memoryMonitor.stopMonitoring();
        this.lazyLoader.disconnect();
    }
}

// Global performance manager instance
export const performanceManager = new PerformanceManager();

// Default exports for common use cases
export default {
    PerformanceCache,
    VirtualScrollManager,
    BatchProcessor,
    MemoryMonitor,
    LazyImageLoader,
    PerformanceMetrics,
    ComponentStateManager,
    PerformanceManager,
    performanceManager,
    debounce,
    throttle,
    CACHE_EXPIRY,
    VIRTUAL_SCROLL_BUFFER,
    BATCH_SIZE,
    DEBOUNCE_DELAY
};