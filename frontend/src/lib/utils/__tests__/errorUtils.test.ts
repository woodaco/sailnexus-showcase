import { getErrorMessage, hasStatusCode, hasGeolocationErrorCode } from '../errorUtils';

describe('getErrorMessage', () => {
  it('returns the message from an Error instance', () => {
    const error = new Error('something broke');
    expect(getErrorMessage(error)).toBe('something broke');
  });

  it('returns the message from a TypeError instance', () => {
    const error = new TypeError('type mismatch');
    expect(getErrorMessage(error)).toBe('type mismatch');
  });

  it('returns a string error as-is', () => {
    expect(getErrorMessage('network failure')).toBe('network failure');
  });

  it('returns an empty string when given an empty string', () => {
    expect(getErrorMessage('')).toBe('');
  });

  it('returns the message from an object with a message property', () => {
    expect(getErrorMessage({ message: 'object error' })).toBe('object error');
  });

  it('coerces a non-string message property to string', () => {
    expect(getErrorMessage({ message: 42 })).toBe('42');
  });

  it('coerces a null message property to string', () => {
    expect(getErrorMessage({ message: null })).toBe('null');
  });

  it('returns default message for null', () => {
    expect(getErrorMessage(null)).toBe('An unknown error occurred');
  });

  it('returns default message for undefined', () => {
    expect(getErrorMessage(undefined)).toBe('An unknown error occurred');
  });

  it('returns default message for a number', () => {
    expect(getErrorMessage(404)).toBe('An unknown error occurred');
  });

  it('returns default message for a boolean', () => {
    expect(getErrorMessage(true)).toBe('An unknown error occurred');
  });

  it('returns default message for an object without a message property', () => {
    expect(getErrorMessage({ code: 500 })).toBe('An unknown error occurred');
  });
});

describe('hasStatusCode', () => {
  it('returns true for an object with a numeric statusCode', () => {
    const error = { statusCode: 404, message: 'Not Found' };
    expect(hasStatusCode(error)).toBe(true);
  });

  it('returns true for an object with statusCode and no message', () => {
    expect(hasStatusCode({ statusCode: 500 })).toBe(true);
  });

  it('returns true even when statusCode is a string (property exists)', () => {
    // The guard only checks 'statusCode' in error, not the type of the value
    expect(hasStatusCode({ statusCode: 'bad' })).toBe(true);
  });

  it('returns false for an object without statusCode', () => {
    expect(hasStatusCode({ code: 404, message: 'Not Found' })).toBe(false);
  });

  it('returns false for null', () => {
    expect(hasStatusCode(null)).toBe(false);
  });

  it('returns false for undefined', () => {
    expect(hasStatusCode(undefined)).toBe(false);
  });

  it('returns false for a string', () => {
    expect(hasStatusCode('error')).toBe(false);
  });

  it('returns false for a number', () => {
    expect(hasStatusCode(42)).toBe(false);
  });
});

describe('hasGeolocationErrorCode', () => {
  it('returns true for an object with a numeric code', () => {
    expect(hasGeolocationErrorCode({ code: 1, message: 'PERMISSION_DENIED' })).toBe(true);
  });

  it('returns true for an object with code 0', () => {
    expect(hasGeolocationErrorCode({ code: 0 })).toBe(true);
  });

  it('returns false when code is a string', () => {
    expect(hasGeolocationErrorCode({ code: 'PERMISSION_DENIED' })).toBe(false);
  });

  it('returns false when code is missing', () => {
    expect(hasGeolocationErrorCode({ message: 'error' })).toBe(false);
  });

  it('returns false for null', () => {
    expect(hasGeolocationErrorCode(null)).toBe(false);
  });

  it('returns false for undefined', () => {
    expect(hasGeolocationErrorCode(undefined)).toBe(false);
  });

  it('returns false for a primitive', () => {
    expect(hasGeolocationErrorCode(123)).toBe(false);
  });
});
