import {
  PerformanceCache,
  VirtualScrollManager,
  debounce,
  throttle,
  BatchProcessor,
  PerformanceMetrics,
  ComponentStateManager,
  PerformanceManager
} from '../performanceOptimization';

// PerformanceCache

describe('PerformanceCache', () => {
  let cache: PerformanceCache;

  beforeEach(() => {
    vi.useFakeTimers();
    cache = new PerformanceCache();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('should store and retrieve a value', () => {
    cache.set('key1', 'value1');
    expect(cache.get('key1')).toBe('value1');
  });

  it('should store and retrieve complex objects', () => {
    const obj = { name: 'boat', price: 50000, tags: ['sailboat', 'used'] };
    cache.set('boat', obj);
    const retrieved = cache.get<typeof obj>('boat');
    expect(retrieved).toEqual(obj);
  });

  it('should return null for a non-existent key', () => {
    expect(cache.get('missing')).toBeNull();
  });

  it('should return data before TTL expires', () => {
    cache.set('key', 'data', 5000);
    vi.advanceTimersByTime(4999);
    expect(cache.get('key')).toBe('data');
  });

  it('should return null after TTL expires', () => {
    cache.set('key', 'data', 5000);
    vi.advanceTimersByTime(5001);
    expect(cache.get('key')).toBeNull();
  });

  it('should use default TTL of 30000ms when none specified', () => {
    cache.set('key', 'data');
    vi.advanceTimersByTime(29999);
    expect(cache.get('key')).toBe('data');
    vi.advanceTimersByTime(2);
    expect(cache.get('key')).toBeNull();
  });

  it('should delete expired entries on get()', () => {
    cache.set('key', 'data', 1000);
    vi.advanceTimersByTime(1001);
    cache.get('key');
    // After get removes it, has should also return false
    expect(cache.has('key')).toBe(false);
  });

  // has()
  it('has() should return true for a valid entry', () => {
    cache.set('key', 'val');
    expect(cache.has('key')).toBe(true);
  });

  it('has() should return false for a non-existent key', () => {
    expect(cache.has('nope')).toBe(false);
  });

  it('has() should return false for an expired entry', () => {
    cache.set('key', 'val', 1000);
    vi.advanceTimersByTime(1001);
    expect(cache.has('key')).toBe(false);
  });

  // clear()
  it('clear() should remove all entries', () => {
    cache.set('a', 1);
    cache.set('b', 2);
    cache.set('c', 3);
    cache.clear();
    expect(cache.get('a')).toBeNull();
    expect(cache.get('b')).toBeNull();
    expect(cache.get('c')).toBeNull();
  });

  // invalidate()
  it('invalidate() should remove entries matching the pattern', () => {
    cache.set('boats:listing:1', 'data1');
    cache.set('boats:listing:2', 'data2');
    cache.set('users:profile:1', 'data3');
    cache.invalidate('boats:listing');
    expect(cache.get('boats:listing:1')).toBeNull();
    expect(cache.get('boats:listing:2')).toBeNull();
    expect(cache.get('users:profile:1')).toBe('data3');
  });

  it('invalidate() should not remove entries that do not match', () => {
    cache.set('alpha', 1);
    cache.set('beta', 2);
    cache.invalidate('gamma');
    expect(cache.get('alpha')).toBe(1);
    expect(cache.get('beta')).toBe(2);
  });

  it('invalidate() should handle partial key matching', () => {
    cache.set('search:boats:price', 'a');
    cache.set('search:boats:name', 'b');
    cache.set('search:users:name', 'c');
    cache.invalidate('search:boats');
    expect(cache.get('search:boats:price')).toBeNull();
    expect(cache.get('search:boats:name')).toBeNull();
    expect(cache.get('search:users:name')).toBe('c');
  });

  // getStats()
  it('getStats() should return correct totals for active entries', () => {
    cache.set('a', 1, 10000);
    cache.set('b', 2, 10000);
    const stats = cache.getStats();
    expect(stats).toEqual({ total: 2, active: 2, expired: 0 });
  });

  it('getStats() should count expired entries correctly', () => {
    cache.set('a', 1, 1000);
    cache.set('b', 2, 5000);
    vi.advanceTimersByTime(2000);
    const stats = cache.getStats();
    expect(stats).toEqual({ total: 2, active: 1, expired: 1 });
  });

  it('getStats() should return zeros for an empty cache', () => {
    const stats = cache.getStats();
    expect(stats).toEqual({ total: 0, active: 0, expired: 0 });
  });

  // cleanup()
  it('cleanup() should remove only expired entries', () => {
    cache.set('short', 'data', 1000);
    cache.set('long', 'data', 60000);
    vi.advanceTimersByTime(2000);
    cache.cleanup();
    expect(cache.has('short')).toBe(false);
    expect(cache.has('long')).toBe(true);
  });

  // Overwrite existing key
  it('should overwrite an existing key with new value and TTL', () => {
    cache.set('key', 'old', 5000);
    cache.set('key', 'new', 10000);
    expect(cache.get('key')).toBe('new');
    vi.advanceTimersByTime(7000);
    expect(cache.get('key')).toBe('new');
  });
});

// VirtualScrollManager

describe('VirtualScrollManager', () => {
  const defaultOptions = {
    itemHeight: 50,
    containerHeight: 500,
    totalItems: 100
  };

  it('should calculate visible range at the top (scrollTop=0)', () => {
    const vsm = new VirtualScrollManager(defaultOptions);
    const result = vsm.calculateVisibleRange(0, 100);
    expect(result.startIndex).toBe(0);
    expect(result.offsetY).toBe(0);
    expect(result.totalHeight).toBe(5000);
    // visibleItems = ceil(500/50) = 10, endIndex = min(99, 0 + 10 + 10) = 20
    expect(result.endIndex).toBe(20);
    expect(result.visibleItems).toBe(21);
  });

  it('should calculate visible range in the middle', () => {
    const vsm = new VirtualScrollManager(defaultOptions);
    // scrollTop = 2500 means floor(2500/50) = 50, startIndex = max(0, 50-5) = 45
    const result = vsm.calculateVisibleRange(2500, 100);
    expect(result.startIndex).toBe(45);
    // endIndex = min(99, 45 + 10 + 10) = 65
    expect(result.endIndex).toBe(65);
    expect(result.offsetY).toBe(45 * 50);
  });

  it('should calculate visible range at the bottom', () => {
    const vsm = new VirtualScrollManager(defaultOptions);
    // scrollTop = 4500 -> floor(4500/50)=90 -> startIndex = max(0, 90-5) = 85
    const result = vsm.calculateVisibleRange(4500, 100);
    expect(result.startIndex).toBe(85);
    // endIndex = min(99, 85+10+10) = 99
    expect(result.endIndex).toBe(99);
    expect(result.visibleItems).toBe(15);
  });

  it('should clamp startIndex to 0 when scroll is near the top', () => {
    const vsm = new VirtualScrollManager(defaultOptions);
    const result = vsm.calculateVisibleRange(100, 100);
    // floor(100/50)=2, 2-5=-3 -> clamped to 0
    expect(result.startIndex).toBe(0);
  });

  it('should clamp endIndex to totalItems-1', () => {
    const vsm = new VirtualScrollManager({ ...defaultOptions, totalItems: 10 });
    const result = vsm.calculateVisibleRange(0, 10);
    expect(result.endIndex).toBe(9);
  });

  it('should use custom buffer when provided', () => {
    const vsm = new VirtualScrollManager({ ...defaultOptions, buffer: 2 });
    const result = vsm.calculateVisibleRange(1000, 100);
    // floor(1000/50)=20, startIndex = max(0, 20-2)=18
    expect(result.startIndex).toBe(18);
    // endIndex = min(99, 18+10+4) = 32
    expect(result.endIndex).toBe(32);
  });

  it('should use default buffer of 5 when not specified', () => {
    const vsm = new VirtualScrollManager(defaultOptions);
    const result = vsm.calculateVisibleRange(1000, 100);
    // floor(1000/50)=20, start=20-5=15, end=min(99,15+10+10)=35
    expect(result.startIndex).toBe(15);
    expect(result.endIndex).toBe(35);
  });

  it('getItemOffset should return the correct pixel offset', () => {
    const vsm = new VirtualScrollManager(defaultOptions);
    expect(vsm.getItemOffset(0)).toBe(0);
    expect(vsm.getItemOffset(10)).toBe(500);
    expect(vsm.getItemOffset(50)).toBe(2500);
  });

  it('updateOptions should change itemHeight', () => {
    const vsm = new VirtualScrollManager(defaultOptions);
    vsm.updateOptions({ itemHeight: 100 });
    expect(vsm.getItemOffset(5)).toBe(500);
  });

  it('updateOptions should change containerHeight', () => {
    const vsm = new VirtualScrollManager(defaultOptions);
    vsm.updateOptions({ containerHeight: 1000 });
    // visibleItems = ceil(1000/50) = 20
    const result = vsm.calculateVisibleRange(0, 100);
    // endIndex = min(99, 0+20+10) = 30
    expect(result.endIndex).toBe(30);
  });

  it('updateOptions should change buffer', () => {
    const vsm = new VirtualScrollManager(defaultOptions);
    vsm.updateOptions({ buffer: 0 });
    const result = vsm.calculateVisibleRange(1000, 100);
    // floor(1000/50)=20, start = max(0,20-0) = 20, end=min(99, 20+10+0) = 30
    expect(result.startIndex).toBe(20);
    expect(result.endIndex).toBe(30);
  });

  it('should compute correct totalHeight', () => {
    const vsm = new VirtualScrollManager(defaultOptions);
    const result = vsm.calculateVisibleRange(0, 200);
    expect(result.totalHeight).toBe(200 * 50);
  });
});

// debounce

describe('debounce', () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('should delay execution by the specified delay', () => {
    const fn = vi.fn();
    const debounced = debounce(fn, 200);

    debounced();
    expect(fn).not.toHaveBeenCalled();

    vi.advanceTimersByTime(200);
    expect(fn).toHaveBeenCalledTimes(1);
  });

  it('should use default delay of 300ms', () => {
    const fn = vi.fn();
    const debounced = debounce(fn);

    debounced();
    vi.advanceTimersByTime(299);
    expect(fn).not.toHaveBeenCalled();
    vi.advanceTimersByTime(1);
    expect(fn).toHaveBeenCalledTimes(1);
  });

  it('should reset the timer on subsequent calls', () => {
    const fn = vi.fn();
    const debounced = debounce(fn, 100);

    debounced();
    vi.advanceTimersByTime(50);
    debounced(); // reset
    vi.advanceTimersByTime(50);
    expect(fn).not.toHaveBeenCalled();
    vi.advanceTimersByTime(50);
    expect(fn).toHaveBeenCalledTimes(1);
  });

  it('should call with the latest arguments', () => {
    const fn = vi.fn();
    const debounced = debounce(fn, 100);

    debounced('first');
    debounced('second');
    debounced('third');
    vi.advanceTimersByTime(100);
    expect(fn).toHaveBeenCalledWith('third');
    expect(fn).toHaveBeenCalledTimes(1);
  });

  it('should allow multiple independent invocations after delay', () => {
    const fn = vi.fn();
    const debounced = debounce(fn, 100);

    debounced('a');
    vi.advanceTimersByTime(100);
    expect(fn).toHaveBeenCalledTimes(1);

    debounced('b');
    vi.advanceTimersByTime(100);
    expect(fn).toHaveBeenCalledTimes(2);
    expect(fn).toHaveBeenLastCalledWith('b');
  });
});

// throttle

describe('throttle', () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('should invoke immediately on first call', () => {
    const fn = vi.fn();
    const throttled = throttle(fn, 100);

    throttled();
    expect(fn).toHaveBeenCalledTimes(1);
  });

  it('should suppress calls within the delay window', () => {
    const fn = vi.fn();
    const throttled = throttle(fn, 100);

    throttled();
    throttled();
    throttled();
    expect(fn).toHaveBeenCalledTimes(1);
  });

  it('should allow a call after the delay has elapsed', () => {
    const fn = vi.fn();
    const throttled = throttle(fn, 100);

    throttled();
    vi.advanceTimersByTime(100);
    throttled();
    expect(fn).toHaveBeenCalledTimes(2);
  });

  it('should pass arguments through correctly', () => {
    const fn = vi.fn();
    const throttled = throttle(fn, 100);

    throttled('hello', 42);
    expect(fn).toHaveBeenCalledWith('hello', 42);
  });

  it('should use default delay of 16ms (~60fps)', () => {
    const fn = vi.fn();
    const throttled = throttle(fn);

    throttled();
    expect(fn).toHaveBeenCalledTimes(1);

    vi.advanceTimersByTime(15);
    throttled();
    expect(fn).toHaveBeenCalledTimes(1);

    vi.advanceTimersByTime(1);
    throttled();
    expect(fn).toHaveBeenCalledTimes(2);
  });
});

// BatchProcessor

describe('BatchProcessor', () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('should process all items in a single batch when count <= batchSize', async () => {
    const processor = new BatchProcessor<number>(10);
    const items = [1, 2, 3, 4, 5];
    const processed: number[][] = [];

    const promise = processor.addToBatch(items, async (batch) => {
      processed.push([...batch]);
    });

    // Flush the setTimeout(0) between batches
    await vi.runAllTimersAsync();
    await promise;

    expect(processed).toHaveLength(1);
    expect(processed[0]).toEqual([1, 2, 3, 4, 5]);
  });

  it('should split items into multiple batches', async () => {
    const processor = new BatchProcessor<number>(3);
    const items = [1, 2, 3, 4, 5, 6, 7];
    const processed: number[][] = [];

    const promise = processor.addToBatch(items, async (batch) => {
      processed.push([...batch]);
    });

    await vi.runAllTimersAsync();
    await promise;

    expect(processed).toHaveLength(3);
    expect(processed[0]).toEqual([1, 2, 3]);
    expect(processed[1]).toEqual([4, 5, 6]);
    expect(processed[2]).toEqual([7]);
  });

  it('should use default batch size of 50', async () => {
    const processor = new BatchProcessor<number>();
    const items = Array.from({ length: 120 }, (_, i) => i);
    const batchSizes: number[] = [];

    const promise = processor.addToBatch(items, async (batch) => {
      batchSizes.push(batch.length);
    });

    await vi.runAllTimersAsync();
    await promise;

    expect(batchSizes).toEqual([50, 50, 20]);
  });

  it('should not run concurrent processing (isProcessing guard)', async () => {
    const processor = new BatchProcessor<number>(5);
    const processed: number[][] = [];

    const promise1 = processor.addToBatch([1, 2, 3], async (batch) => {
      processed.push([...batch]);
    });

    // While first batch is still processing, add more items
    // The second call should queue items but not start a new processing loop
    const promise2 = processor.addToBatch([4, 5, 6], async (batch) => {
      processed.push([...batch]);
    });

    await vi.runAllTimersAsync();
    await Promise.all([promise1, promise2]);

    // All items should be processed; items from the second call
    // get queued and processed by the first processing loop
    const allProcessed = processed.flat();
    expect(allProcessed).toContain(1);
    expect(allProcessed).toContain(4);
  });

  it('should handle an empty item array', async () => {
    const processor = new BatchProcessor<number>(5);
    const fn = vi.fn();

    const promise = processor.addToBatch([], fn);
    await vi.runAllTimersAsync();
    await promise;

    // No items means no processing
    expect(fn).not.toHaveBeenCalled();
  });
});

// PerformanceMetrics

describe('PerformanceMetrics', () => {
  let metrics: PerformanceMetrics;

  beforeEach(() => {
    metrics = new PerformanceMetrics();
  });

  it('should record a duration between start and end', () => {
    let callCount = 0;
    const values = [100, 150];
    vi.spyOn(performance, 'now').mockImplementation(() => values[callCount++]);

    metrics.start('op');
    const duration = metrics.end('op');
    expect(duration).toBe(50);
  });

  it('end() should return 0 if start was not called', () => {
    const duration = metrics.end('unknown');
    expect(duration).toBe(0);
  });

  it('should accumulate multiple measurements for the same operation', () => {
    let callCount = 0;
    // Use non-zero start times since source treats 0 as falsy in (!startTime) check
    const values = [100, 110, 200, 230];
    vi.spyOn(performance, 'now').mockImplementation(() => values[callCount++]);

    metrics.start('op');  // now()=100
    metrics.end('op');    // now()=110, duration=10

    metrics.start('op');  // now()=200
    metrics.end('op');    // now()=230, duration=30

    expect(metrics.getAverageTime('op')).toBe(20); // (10+30)/2
  });

  it('getAverageTime should return 0 for unknown operations', () => {
    expect(metrics.getAverageTime('none')).toBe(0);
  });

  it('getMetricsSummary should return correct summary', () => {
    let callCount = 0;
    const values = [100, 110, 200, 230, 300, 305];
    vi.spyOn(performance, 'now').mockImplementation(() => values[callCount++]);

    metrics.start('a');  // 100
    metrics.end('a');    // 110, duration=10

    metrics.start('a');  // 200
    metrics.end('a');    // 230, duration=30

    metrics.start('b');  // 300
    metrics.end('b');    // 305, duration=5

    const summary = metrics.getMetricsSummary();
    expect(summary['a']).toEqual({ avg: 20, count: 2, total: 40 });
    expect(summary['b']).toEqual({ avg: 5, count: 1, total: 5 });
  });

  it('getMetricsSummary should return empty object when no metrics', () => {
    expect(metrics.getMetricsSummary()).toEqual({});
  });

  it('clear should remove all metrics and pending starts', () => {
    vi.spyOn(performance, 'now').mockImplementation(() => 100);
    metrics.start('op');
    metrics.clear();
    // end after clear should return 0 since startTimes was cleared
    const duration = metrics.end('op');
    expect(duration).toBe(0);
    expect(metrics.getMetricsSummary()).toEqual({});
  });

  it('should track multiple independent operations', () => {
    let callCount = 0;
    const values = [100, 105, 120, 125];
    vi.spyOn(performance, 'now').mockImplementation(() => values[callCount++]);

    metrics.start('x');   // now() = 100
    metrics.start('y');   // now() = 105
    const xDuration = metrics.end('x'); // now() = 120, duration = 120-100 = 20
    const yDuration = metrics.end('y'); // now() = 125, duration = 125-105 = 20

    expect(xDuration).toBe(20);
    expect(yDuration).toBe(20);
  });
});

// ComponentStateManager

describe('ComponentStateManager', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.stubGlobal('requestAnimationFrame', (cb: FrameRequestCallback) => setTimeout(cb, 0));
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  interface TestState {
    count: number;
    name: string;
    active: boolean;
  }

  const initialState: TestState = { count: 0, name: 'test', active: false };

  it('getState should return a copy of the initial state', () => {
    const mgr = new ComponentStateManager(initialState);
    const state = mgr.getState();
    expect(state).toEqual(initialState);
    // Should be a copy, not the same reference
    expect(state).not.toBe(initialState);
  });

  it('setState should update state after requestAnimationFrame', async () => {
    const mgr = new ComponentStateManager(initialState);
    mgr.setState({ count: 5 });
    // State is not updated synchronously
    expect(mgr.getState().count).toBe(0);

    await vi.advanceTimersByTimeAsync(0);
    expect(mgr.getState().count).toBe(5);
    expect(mgr.getState().name).toBe('test'); // unchanged field preserved
  });

  it('should merge multiple setState calls into one update', async () => {
    const mgr = new ComponentStateManager(initialState);
    const subscriber = vi.fn();
    mgr.subscribe(subscriber);

    mgr.setState({ count: 1 });
    mgr.setState({ name: 'updated' });
    mgr.setState({ active: true });

    await vi.advanceTimersByTimeAsync(0);

    // Subscriber should be called only once with the merged result
    expect(subscriber).toHaveBeenCalledTimes(1);
    expect(subscriber).toHaveBeenCalledWith({ count: 1, name: 'updated', active: true });
  });

  it('subscribe should receive state updates', async () => {
    const mgr = new ComponentStateManager(initialState);
    const subscriber = vi.fn();
    mgr.subscribe(subscriber);

    mgr.setState({ count: 10 });
    await vi.advanceTimersByTimeAsync(0);

    expect(subscriber).toHaveBeenCalledTimes(1);
    expect(subscriber).toHaveBeenCalledWith(expect.objectContaining({ count: 10 }));
  });

  it('unsubscribe should stop receiving updates', async () => {
    const mgr = new ComponentStateManager(initialState);
    const subscriber = vi.fn();
    const unsubscribe = mgr.subscribe(subscriber);

    mgr.setState({ count: 1 });
    await vi.advanceTimersByTimeAsync(0);
    expect(subscriber).toHaveBeenCalledTimes(1);

    unsubscribe();

    mgr.setState({ count: 2 });
    await vi.advanceTimersByTimeAsync(0);
    // Should still only have 1 call from before unsubscribe
    expect(subscriber).toHaveBeenCalledTimes(1);
  });

  it('multiple subscribers should all be notified', async () => {
    const mgr = new ComponentStateManager(initialState);
    const sub1 = vi.fn();
    const sub2 = vi.fn();
    mgr.subscribe(sub1);
    mgr.subscribe(sub2);

    mgr.setState({ count: 42 });
    await vi.advanceTimersByTimeAsync(0);

    expect(sub1).toHaveBeenCalledTimes(1);
    expect(sub2).toHaveBeenCalledTimes(1);
  });

  it('later setState calls should override earlier ones for same keys', async () => {
    const mgr = new ComponentStateManager(initialState);
    mgr.setState({ count: 1 });
    mgr.setState({ count: 2 });
    mgr.setState({ count: 3 });

    await vi.advanceTimersByTimeAsync(0);
    expect(mgr.getState().count).toBe(3);
  });

  it('getState should return a fresh copy each time', () => {
    const mgr = new ComponentStateManager(initialState);
    const s1 = mgr.getState();
    const s2 = mgr.getState();
    expect(s1).not.toBe(s2);
    expect(s1).toEqual(s2);
  });
});

// PerformanceManager

describe('PerformanceManager', () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('should expose cache via getCache()', () => {
    const pm = new PerformanceManager();
    expect(pm.getCache()).toBeInstanceOf(PerformanceCache);
    pm.destroy();
  });

  it('should expose metrics via getMetrics()', () => {
    const pm = new PerformanceManager();
    expect(pm.getMetrics()).toBeInstanceOf(PerformanceMetrics);
    pm.destroy();
  });

  it('should create a VirtualScrollManager', () => {
    const pm = new PerformanceManager();
    const vsm = pm.createVirtualScrollManager({
      itemHeight: 40,
      containerHeight: 400,
      totalItems: 50
    });
    expect(vsm).toBeInstanceOf(VirtualScrollManager);
    pm.destroy();
  });

  it('getPerformanceReport should return cache, metrics, and memory', () => {
    const pm = new PerformanceManager();
    const report = pm.getPerformanceReport();
    expect(report).toHaveProperty('cache');
    expect(report).toHaveProperty('metrics');
    expect(report).toHaveProperty('memory');
    expect(report.cache).toEqual({ total: 0, active: 0, expired: 0 });
    expect(report.metrics).toEqual({});
    expect(typeof report.memory).toBe('number');
    pm.destroy();
  });

  it('getPerformanceReport should reflect cached data', () => {
    const pm = new PerformanceManager();
    pm.getCache().set('key1', 'val1');
    pm.getCache().set('key2', 'val2');
    const report = pm.getPerformanceReport();
    expect(report.cache.active).toBe(2);
    pm.destroy();
  });

  it('getPerformanceReport should reflect recorded metrics', () => {
    const pm = new PerformanceManager();
    let callCount = 0;
    const values = [100, 200];
    vi.spyOn(performance, 'now').mockImplementation(() => values[callCount++]);
    pm.getMetrics().start('test-op');  // now()=100
    pm.getMetrics().end('test-op');    // now()=200, duration=100
    const report = pm.getPerformanceReport();
    expect(report.metrics['test-op']).toEqual({ avg: 100, count: 1, total: 100 });
    pm.destroy();
  });

  it('destroy should clear cache and metrics', () => {
    const pm = new PerformanceManager();
    pm.getCache().set('k', 'v');
    let callCount = 0;
    vi.spyOn(performance, 'now').mockImplementation(() => [100, 110][callCount++]);
    pm.getMetrics().start('x');
    pm.getMetrics().end('x');

    pm.destroy();

    expect(pm.getCache().get('k')).toBeNull();
    expect(pm.getMetrics().getMetricsSummary()).toEqual({});
  });

  it('optimizeForLowMemory should clear cache and metrics', () => {
    const pm = new PerformanceManager();
    pm.getCache().set('a', 1);
    let callCount = 0;
    vi.spyOn(performance, 'now').mockImplementation(() => [100, 105][callCount++]);
    pm.getMetrics().start('op');
    pm.getMetrics().end('op');

    pm.optimizeForLowMemory();

    expect(pm.getCache().get('a')).toBeNull();
    expect(pm.getMetrics().getMetricsSummary()).toEqual({});
    pm.destroy();
  });

  it('should auto-cleanup cache every 5 minutes', () => {
    const pm = new PerformanceManager();
    pm.getCache().set('short-lived', 'data', 1000);
    pm.getCache().set('long-lived', 'data', 600000);

    // Advance time past the short TTL but before cleanup interval
    vi.advanceTimersByTime(2000);
    // Entry is still in the map (just expired) before cleanup
    expect(pm.getCache().getStats().expired).toBe(1);

    // Advance to 5 minutes to trigger auto-cleanup
    vi.advanceTimersByTime(5 * 60 * 1000);
    // After cleanup, expired entry should be removed
    expect(pm.getCache().getStats().expired).toBe(0);
    expect(pm.getCache().has('long-lived')).toBe(true);

    pm.destroy();
  });
});
