/**
 * Contract tests for the pure error-envelope helpers exported by
 * `apiService.ts` plus the `RateLimitError` 429 channel.
 *
 * Every other suite in the repo mocks `$lib/services/apiService`, so these
 * functions — which decide the error text every page in the SPA renders, and
 * the ONLY path by which a 429 reaches the login countdown UI — have never
 * been executed under test. This file imports the REAL module.
 */

import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';

vi.mock('$lib/config', () => ({
  config: {
    apiUrl: 'http://localhost:5000',
    imageServiceUrl: 'http://localhost:5000',
    isDev: true,
    isProd: false,
    mode: 'development',
  },
}));

import {
  apiService,
  extractErrorMessage,
  extractErrorCode,
  extractValidationErrors,
  extractResponseData,
  fetchJson,
  RateLimitError,
} from '../apiService';

// A fixed instant so every Date.now()/Date.parse() assertion is deterministic.
const NOW = new Date('2026-01-15T12:00:00.000Z').getTime();

describe('extractErrorMessage', () => {
  it('prefers message over error, details and errors', () => {
    expect(
      extractErrorMessage({ message: 'M', error: 'E', details: 'D', errors: { a: ['x'] } })
    ).toBe('M');
  });

  it('falls back to a string error when message is absent', () => {
    expect(extractErrorMessage({ error: 'E', details: 'D', errors: { a: ['x'] } })).toBe('E');
  });

  it('reads error.message when error is an object', () => {
    expect(
      extractErrorMessage({ error: { message: 'OM', code: 'C' }, details: 'D' })
    ).toBe('OM');
  });

  it('falls through an object error that has no message', () => {
    expect(extractErrorMessage({ error: { code: 'C' }, details: 'D' })).toBe('D');
  });

  it('uses details when message and error are absent', () => {
    expect(extractErrorMessage({ details: 'D', errors: { a: ['x'] } })).toBe('D');
  });

  it('formats validation errors as "field: message" joined by "; " in insertion order', () => {
    expect(
      extractErrorMessage({ errors: { email: ['required', 'too short'], name: ['bad'] } })
    ).toBe('email: required; email: too short; name: bad');
  });

  it('treats an empty message as absent and falls through to error', () => {
    expect(extractErrorMessage({ message: '', error: 'E' })).toBe('E');
  });

  it('treats an empty details as absent and falls through to errors', () => {
    expect(extractErrorMessage({ details: '', errors: { a: ['x'] } })).toBe('a: x');
  });

  it('ignores a non-array errors value and returns the fallback', () => {
    expect(extractErrorMessage({ errors: { a: 'notanarray' } as never })).toBe(
      'Unknown error occurred'
    );
  });

  it('returns the fallback for an empty errors map', () => {
    expect(extractErrorMessage({ errors: {} })).toBe('Unknown error occurred');
  });

  it.each([
    ['null', null],
    ['undefined', undefined],
    ['a string', 'a string'],
    ['a number', 42],
    ['an empty array', []],
    ['an empty object', {}],
  ])('returns the default fallback for %s', (_label, input) => {
    expect(extractErrorMessage(input)).toBe('Unknown error occurred');
  });

  it('returns a caller-supplied fallback verbatim', () => {
    expect(extractErrorMessage(null, 'HTTP 500: Internal Server Error')).toBe(
      'HTTP 500: Internal Server Error'
    );
    expect(extractErrorMessage({}, 'HTTP 404: Not Found')).toBe('HTTP 404: Not Found');
  });

  it('does not coerce a non-string message', () => {
    // message: 123 is not a string -> falls through to error
    expect(extractErrorMessage({ message: 123 as never, error: 'E' })).toBe('E');
  });
});

describe('extractErrorCode', () => {
  it('returns errorCode when present', () => {
    expect(extractErrorCode({ errorCode: 'X' })).toBe('X');
  });

  it('returns error.code when errorCode is absent', () => {
    expect(extractErrorCode({ error: { code: 'Y' } })).toBe('Y');
  });

  it('prefers errorCode over error.code', () => {
    expect(extractErrorCode({ errorCode: 'X', error: { code: 'Y' } })).toBe('X');
  });

  it('returns undefined for a plain-string error', () => {
    expect(extractErrorCode({ error: 'plain string' })).toBeUndefined();
  });

  it.each([
    ['null', null],
    ['undefined', undefined],
    ['a string', 'nope'],
    ['an empty object', {}],
  ])('returns undefined for %s', (_label, input) => {
    expect(extractErrorCode(input)).toBeUndefined();
  });
});

describe('extractValidationErrors', () => {
  it('returns the errors map unchanged', () => {
    expect(extractValidationErrors({ errors: { a: ['x'] } })).toEqual({ a: ['x'] });
  });

  it('returns undefined when there is no errors key', () => {
    expect(extractValidationErrors({})).toBeUndefined();
    expect(extractValidationErrors({ message: 'M' })).toBeUndefined();
  });

  it.each([
    ['null', null],
    ['undefined', undefined],
    ['a string', 'string'],
  ])('returns undefined for %s', (_label, input) => {
    expect(extractValidationErrors(input)).toBeUndefined();
  });
});

describe('extractResponseData', () => {
  it('returns data on a successful envelope', () => {
    expect(extractResponseData({ success: true, data: { id: 1 } })).toEqual({ id: 1 });
  });

  it('returns null when success is false even though data is present', () => {
    expect(extractResponseData({ success: false, data: { id: 1 } })).toBeNull();
  });

  it.each([
    ['null data', null],
    ['undefined data', undefined],
    // Documented footgun: falsy-but-valid payloads are swallowed.
    ['zero', 0],
    ['empty string', ''],
    ['false', false],
  ])('returns null for %s', (_label, data) => {
    expect(extractResponseData({ success: true, data })).toBeNull();
  });

  it('returns an empty array unchanged (truthy)', () => {
    expect(extractResponseData({ success: true, data: [] })).toEqual([]);
  });
});

describe('RateLimitError.parseRetryAfter', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(NOW);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('parses delta-seconds', () => {
    expect(RateLimitError.parseRetryAfter('120')).toBe(120);
  });

  it('trims surrounding whitespace before parsing', () => {
    expect(RateLimitError.parseRetryAfter('  120  ')).toBe(120);
  });

  it.each([
    ['null', null],
    ['empty string', ''],
  ])('returns the default fallback of 60 for %s', (_label, input) => {
    expect(RateLimitError.parseRetryAfter(input)).toBe(60);
  });

  it('returns the fallback for a non-numeric value', () => {
    expect(RateLimitError.parseRetryAfter('abc')).toBe(60);
  });

  it('rejects a partially numeric value rather than truncating it', () => {
    // parseInt('120abc') === 120, but String(120) !== '120abc' so the guard rejects it.
    expect(RateLimitError.parseRetryAfter('120abc')).toBe(60);
  });

  it('clamps a negative delta-seconds to 0', () => {
    expect(RateLimitError.parseRetryAfter('-5')).toBe(0);
  });

  it('honours a custom fallback for the unparseable case', () => {
    expect(RateLimitError.parseRetryAfter('abc', 7)).toBe(7);
    expect(RateLimitError.parseRetryAfter(null, 7)).toBe(7);
  });

  it('parses an HTTP-date in the future as whole seconds from now, rounding up', () => {
    const future = new Date(NOW + 90_000).toUTCString();
    expect(RateLimitError.parseRetryAfter(future)).toBe(90);

    // Half a second into the window the remainder is 89.5s. It must round UP:
    // rounding down hands the caller a deadline that is still rate limited.
    vi.setSystemTime(NOW + 500);
    expect(RateLimitError.parseRetryAfter(future)).toBe(90);
  });

  it('clamps an HTTP-date in the past to 0', () => {
    const past = new Date(NOW - 90_000).toUTCString();
    expect(RateLimitError.parseRetryAfter(past)).toBe(0);
  });
});

describe('RateLimitError constructor', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(NOW);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('clamps a negative retryAfterSeconds to 0', () => {
    const e = new RateLimitError(-3, '/api/auth/login');
    expect(e.retryAfterSeconds).toBe(0);
    expect(e.retryAt).toBe(NOW);
  });

  it('floors a fractional retryAfterSeconds and computes retryAt from it', () => {
    const e = new RateLimitError(2.9, '/api/auth/login');
    expect(e.retryAfterSeconds).toBe(2);
    expect(e.retryAt).toBe(NOW + 2000);
  });

  it('carries the 429 identity and default message', () => {
    const e = new RateLimitError(2.9, '/api/auth/login');
    expect(e.name).toBe('RateLimitError');
    expect(e.statusCode).toBe(429);
    expect(e.endpoint).toBe('/api/auth/login');
    // NOTE: the message uses the RAW constructor argument, not the floored field.
    expect(e.message).toBe('Rate limit exceeded. Retry in 2.9s.');
    expect(e).toBeInstanceOf(Error);
  });

  it('uses an explicit message when supplied', () => {
    expect(new RateLimitError(5, '/x', 'slow down').message).toBe('slow down');
  });
});

describe('RateLimitError.record / consumeLatest', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(NOW);
    // Drain any stash left by a previous test.
    RateLimitError.consumeLatest();
  });

  afterEach(() => {
    RateLimitError.consumeLatest();
    vi.useRealTimers();
  });

  it('returns null when nothing was recorded', () => {
    expect(RateLimitError.consumeLatest()).toBeNull();
    expect(RateLimitError.consumeLatest('/api/auth/login')).toBeNull();
  });

  it('reads and clears the stash for a matching endpoint', () => {
    const e = new RateLimitError(60, '/api/auth/login');
    RateLimitError.record(e);
    expect(RateLimitError.consumeLatest('/api/auth/login')).toBe(e);
    expect(RateLimitError.consumeLatest('/api/auth/login')).toBeNull();
  });

  it('does not leak another endpoint\'s 429 and does not clear the stash', () => {
    const e = new RateLimitError(60, '/api/auth/login');
    RateLimitError.record(e);
    expect(RateLimitError.consumeLatest('/api/other')).toBeNull();
    // Still there for the endpoint that owns it.
    expect(RateLimitError.consumeLatest('/api/auth/login')).toBe(e);
  });

  it('returns the stash regardless of endpoint when called with no argument', () => {
    const e = new RateLimitError(60, '/api/anything');
    RateLimitError.record(e);
    expect(RateLimitError.consumeLatest()).toBe(e);
  });

  it('keeps only the most recent recorded error', () => {
    const first = new RateLimitError(60, '/api/a');
    const second = new RateLimitError(60, '/api/b');
    RateLimitError.record(first);
    RateLimitError.record(second);
    expect(RateLimitError.consumeLatest()).toBe(second);
    expect(RateLimitError.consumeLatest()).toBeNull();
  });

  it('discards an entry more than 5s past its retryAt', () => {
    const e = new RateLimitError(0, '/api/auth/login');
    RateLimitError.record(e);
    vi.setSystemTime(NOW + 6000);
    expect(RateLimitError.consumeLatest()).toBeNull();
    // …and the stash was cleared, not merely skipped.
    vi.setSystemTime(NOW);
    expect(RateLimitError.consumeLatest()).toBeNull();
  });

  it('still returns an entry inside the 5s grace window', () => {
    const e = new RateLimitError(0, '/api/auth/login');
    RateLimitError.record(e);
    vi.setSystemTime(NOW + 4000);
    expect(RateLimitError.consumeLatest()).toBe(e);
  });
});

describe('fetchJson', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('unwraps the envelope for a GET', async () => {
    const get = vi
      .spyOn(apiService, 'get')
      .mockResolvedValue({ success: true, data: { ok: 1 } } as never);

    await expect(fetchJson('/x')).resolves.toEqual({ ok: 1 });
    expect(get).toHaveBeenCalledTimes(1);
    expect(get).toHaveBeenCalledWith('/x');
  });

  it('posts an empty object when no body is supplied', async () => {
    const post = vi
      .spyOn(apiService, 'post')
      .mockResolvedValue({ success: true, data: { ok: 1 } } as never);

    await expect(fetchJson('/x', { method: 'POST' })).resolves.toEqual({ ok: 1 });
    expect(post).toHaveBeenCalledWith('/x', {});
  });

  it('forwards an explicit POST body', async () => {
    const post = vi
      .spyOn(apiService, 'post')
      .mockResolvedValue({ success: true, data: 'done' } as never);

    await expect(fetchJson('/x', { method: 'POST', body: { a: 1 } })).resolves.toBe('done');
    expect(post).toHaveBeenCalledWith('/x', { a: 1 });
  });

  it('routes PUT to apiService.put with the empty-object default', async () => {
    const put = vi
      .spyOn(apiService, 'put')
      .mockResolvedValue({ success: true, data: { ok: 1 } } as never);

    await fetchJson('/x', { method: 'PUT' });
    expect(put).toHaveBeenCalledWith('/x', {});
  });

  it('routes DELETE to apiService.delete with only the path', async () => {
    const del = vi
      .spyOn(apiService, 'delete')
      .mockResolvedValue({ success: true, data: { ok: 1 } } as never);

    await fetchJson('/x', { method: 'DELETE' });
    expect(del).toHaveBeenCalledWith('/x');
  });

  it('rejects with the envelope message when success is false', async () => {
    vi.spyOn(apiService, 'get').mockResolvedValue({ success: false, message: 'nope' } as never);

    await expect(fetchJson('/x')).rejects.toThrow(new Error('nope'));
  });

  it('rejects with a path-specific default when data is null', async () => {
    vi.spyOn(apiService, 'get').mockResolvedValue({ success: true, data: null } as never);

    await expect(fetchJson('/x')).rejects.toThrow(new Error('Request to /x failed'));
  });

  it('rejects when data is undefined', async () => {
    vi.spyOn(apiService, 'get').mockResolvedValue({ success: true } as never);

    await expect(fetchJson('/y')).rejects.toThrow(new Error('Request to /y failed'));
  });

  it('resolves falsy-but-present data (0 is a valid payload here)', async () => {
    vi.spyOn(apiService, 'get').mockResolvedValue({ success: true, data: 0 } as never);

    await expect(fetchJson<number>('/x')).resolves.toBe(0);
  });
});
