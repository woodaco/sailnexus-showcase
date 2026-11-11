import { getFocalPointStyle } from '../image';

describe('getFocalPointStyle', () => {
  it('defaults to center 50% 50% when both coordinates are missing', () => {
    expect(getFocalPointStyle()).toBe('50% 50%');
  });

  it('defaults x to 50% when only y is provided', () => {
    expect(getFocalPointStyle(undefined, 0.25)).toBe('50% 25%');
  });

  it('defaults y to 50% when only x is provided', () => {
    expect(getFocalPointStyle(0.75)).toBe('75% 50%');
  });

  it('treats null as missing (uses default)', () => {
    // null != null is false in == comparison; helper uses != null so null falls through.
    expect(getFocalPointStyle(null as unknown as number, null as unknown as number)).toBe('50% 50%');
  });

  it('rounds fractional inputs to whole percent', () => {
    expect(getFocalPointStyle(0.337, 0.662)).toBe('34% 66%');
  });

  it('clamps nothing — passes 0 and 1 through to 0% and 100%', () => {
    expect(getFocalPointStyle(0, 1)).toBe('0% 100%');
  });

  it('handles 0 explicitly (does not get treated as missing)', () => {
    // 0 != null is true so 0 must NOT be defaulted to 50.
    expect(getFocalPointStyle(0, 0)).toBe('0% 0%');
  });
});
