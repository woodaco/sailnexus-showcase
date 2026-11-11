import { withRetry } from '../retry';

describe('withRetry', () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('returns the result on first successful attempt', async () => {
    const fn = vi.fn().mockResolvedValue('success');
    const result = await withRetry(fn);
    expect(result).toBe('success');
    expect(fn).toHaveBeenCalledTimes(1);
  });

  it('succeeds on the second attempt after one failure', async () => {
    const fn = vi.fn()
      .mockRejectedValueOnce(new Error('fail-1'))
      .mockResolvedValueOnce('ok');

    const promise = withRetry(fn, 3, 100);

    // First attempt fails, then waits 100ms (100 * 2^0)
    await vi.advanceTimersByTimeAsync(100);

    const result = await promise;
    expect(result).toBe('ok');
    expect(fn).toHaveBeenCalledTimes(2);
  });

  it('succeeds on the third attempt after two failures', async () => {
    const fn = vi.fn()
      .mockRejectedValueOnce(new Error('fail-1'))
      .mockRejectedValueOnce(new Error('fail-2'))
      .mockResolvedValueOnce('finally');

    const promise = withRetry(fn, 3, 100);

    // First retry delay: 100 * 2^0 = 100ms
    await vi.advanceTimersByTimeAsync(100);
    // Second retry delay: 100 * 2^1 = 200ms
    await vi.advanceTimersByTimeAsync(200);

    const result = await promise;
    expect(result).toBe('finally');
    expect(fn).toHaveBeenCalledTimes(3);
  });

  it('throws the last error when all attempts are exhausted', async () => {
    const fn = vi.fn()
      .mockRejectedValueOnce(new Error('fail-1'))
      .mockRejectedValueOnce(new Error('fail-2'))
      .mockRejectedValueOnce(new Error('fail-3'));

    const promise = withRetry(fn, 3, 100);
    // Attach catch immediately to prevent unhandled rejection
    const catchPromise = promise.catch((e: Error) => e);

    // Advance past both retry delays
    await vi.advanceTimersByTimeAsync(100); // delay after attempt 1
    await vi.advanceTimersByTimeAsync(200); // delay after attempt 2

    const error = await catchPromise;
    expect(error).toBeInstanceOf(Error);
    expect((error as Error).message).toBe('fail-3');
    expect(fn).toHaveBeenCalledTimes(3);
  });

  it('uses default maxAttempts of 3', async () => {
    const fn = vi.fn()
      .mockRejectedValueOnce(new Error('e1'))
      .mockRejectedValueOnce(new Error('e2'))
      .mockRejectedValueOnce(new Error('e3'));

    const promise = withRetry(fn);
    const catchPromise = promise.catch((e: Error) => e);

    await vi.advanceTimersByTimeAsync(1000); // 1000 * 2^0
    await vi.advanceTimersByTimeAsync(2000); // 1000 * 2^1

    const error = await catchPromise;
    expect(error).toBeInstanceOf(Error);
    expect((error as Error).message).toBe('e3');
    expect(fn).toHaveBeenCalledTimes(3);
  });

  it('applies exponential backoff delays', async () => {
    const fn = vi.fn()
      .mockRejectedValueOnce(new Error('e1'))
      .mockRejectedValueOnce(new Error('e2'))
      .mockRejectedValueOnce(new Error('e3'))
      .mockResolvedValue('done');

    const promise = withRetry(fn, 4, 100);

    // Attempt 1 fails -> delay = 100 * 2^0 = 100ms
    await vi.advanceTimersByTimeAsync(100);
    // Attempt 2 fails -> delay = 100 * 2^1 = 200ms
    await vi.advanceTimersByTimeAsync(200);
    // Attempt 3 fails -> delay = 100 * 2^2 = 400ms
    await vi.advanceTimersByTimeAsync(400);

    const result = await promise;
    expect(result).toBe('done');
    expect(fn).toHaveBeenCalledTimes(4);
  });

  it('converts a non-Error thrown value to an Error', async () => {
    const fn = vi.fn()
      .mockRejectedValueOnce('string error');

    const promise = withRetry(fn, 1, 100);
    const catchPromise = promise.catch((e: unknown) => e);

    const error = await catchPromise;
    expect(error).toBeInstanceOf(Error);
    expect((error as Error).message).toBe('string error');
  });

  it('converts a numeric thrown value to an Error', async () => {
    const fn = vi.fn()
      .mockRejectedValueOnce(404);

    const promise = withRetry(fn, 1, 100);
    const catchPromise = promise.catch((e: unknown) => e);

    const error = await catchPromise;
    expect(error).toBeInstanceOf(Error);
    expect((error as Error).message).toBe('404');
  });

  it('handles maxAttempts of 1 with no retries', async () => {
    const fn = vi.fn().mockRejectedValueOnce(new Error('only try'));

    const promise = withRetry(fn, 1, 100);
    const catchPromise = promise.catch((e: unknown) => e);

    const error = await catchPromise;
    expect(error).toBeInstanceOf(Error);
    expect((error as Error).message).toBe('only try');
    expect(fn).toHaveBeenCalledTimes(1);
  });

  it('resolves with various return types', async () => {
    const fnNumber = vi.fn().mockResolvedValue(42);
    expect(await withRetry(fnNumber)).toBe(42);

    const fnNull = vi.fn().mockResolvedValue(null);
    expect(await withRetry(fnNull)).toBeNull();

    const fnObj = vi.fn().mockResolvedValue({ key: 'value' });
    expect(await withRetry(fnObj)).toEqual({ key: 'value' });
  });
});
