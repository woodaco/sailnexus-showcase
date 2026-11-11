import {
  formatPrice,
  formatLength,
  formatWeight,
  getBoatAge,
  getPricePerFoot,
  getRatingColor,
  getRatingLabel,
  formatDisplacement,
  formatSailArea,
  formatDraft,
  formatBeam,
  formatPriceCompact,
  getCurrencySymbol,
} from '../boat';

// formatPrice
describe('formatPrice', () => {
  it('returns "Price on request" for null', () => {
    expect(formatPrice(null)).toBe('Price on request');
  });

  it('returns "Price on request" for undefined', () => {
    expect(formatPrice(undefined)).toBe('Price on request');
  });

  it('returns "Price on request" for 0', () => {
    expect(formatPrice(0)).toBe('Price on request');
  });

  it('formats a typical boat price as USD without decimals', () => {
    expect(formatPrice(150000)).toBe('$150,000');
  });

  it('formats small positive values', () => {
    expect(formatPrice(1)).toBe('$1');
  });

  it('formats large numbers with comma grouping', () => {
    expect(formatPrice(2500000)).toBe('$2,500,000');
  });

  it('formats negative numbers with a minus sign', () => {
    const result = formatPrice(-500);
    expect(result).toContain('500');
    // Intl may use a minus sign or accounting parentheses depending on locale
    expect(result).toMatch(/-\$500|\(\$500\)/);
  });
});

// formatLength
describe('formatLength', () => {
  it('returns "N/A" for null', () => {
    expect(formatLength(null)).toBe('N/A');
  });

  it('returns "N/A" for undefined', () => {
    expect(formatLength(undefined)).toBe('N/A');
  });

  it('formats a whole number to one decimal place with ft suffix', () => {
    expect(formatLength(35)).toBe('35.0 ft');
  });

  it('formats a fractional length to one decimal place', () => {
    expect(formatLength(42.56)).toBe('42.6 ft');
  });

  it('handles zero', () => {
    expect(formatLength(0)).toBe('0.0 ft');
  });
});

// formatWeight
describe('formatWeight', () => {
  it('returns "N/A" for null', () => {
    expect(formatWeight(null)).toBe('N/A');
  });

  it('returns "N/A" for undefined', () => {
    expect(formatWeight(undefined)).toBe('N/A');
  });

  it('formats weight with locale grouping and lbs suffix', () => {
    expect(formatWeight(12500)).toBe('12,500 lbs');
  });

  it('handles zero weight', () => {
    expect(formatWeight(0)).toBe('0 lbs');
  });

  it('handles small weight values', () => {
    expect(formatWeight(50)).toBe('50 lbs');
  });
});

// getBoatAge
describe('getBoatAge', () => {
  it('returns undefined for null', () => {
    expect(getBoatAge(null)).toBeUndefined();
  });

  it('returns undefined for undefined', () => {
    expect(getBoatAge(undefined)).toBeUndefined();
  });

  it('calculates age from current year', () => {
    const currentYear = new Date().getFullYear();
    expect(getBoatAge(currentYear)).toBe(0);
  });

  it('calculates age for a past year', () => {
    const currentYear = new Date().getFullYear();
    expect(getBoatAge(2000)).toBe(currentYear - 2000);
  });

  it('returns negative age for a future year', () => {
    const currentYear = new Date().getFullYear();
    expect(getBoatAge(currentYear + 5)).toBe(-5);
  });
});

// getPricePerFoot
describe('getPricePerFoot', () => {
  it('returns 0 when price is 0', () => {
    expect(getPricePerFoot(0, 35)).toBe(0);
  });

  it('returns 0 when length is 0', () => {
    expect(getPricePerFoot(150000, 0)).toBe(0);
  });

  it('returns 0 when both are 0', () => {
    expect(getPricePerFoot(0, 0)).toBe(0);
  });

  it('calculates and rounds price per foot', () => {
    expect(getPricePerFoot(150000, 35)).toBe(Math.round(150000 / 35));
  });

  it('rounds to nearest integer', () => {
    // 100000 / 33 = 3030.303... => 3030
    expect(getPricePerFoot(100000, 33)).toBe(3030);
  });
});

// getRatingColor
describe('getRatingColor', () => {
  it('returns gray for undefined', () => {
    expect(getRatingColor(undefined)).toBe('bg-gray-100');
  });

  it('returns green for rating >= 8', () => {
    expect(getRatingColor(8)).toBe('bg-green-100 text-green-800');
  });

  it('returns green for rating of 10', () => {
    expect(getRatingColor(10)).toBe('bg-green-100 text-green-800');
  });

  it('returns yellow for rating >= 6 and < 8', () => {
    expect(getRatingColor(6)).toBe('bg-yellow-100 text-yellow-800');
  });

  it('returns yellow for rating 7.9', () => {
    expect(getRatingColor(7.9)).toBe('bg-yellow-100 text-yellow-800');
  });

  it('returns orange for rating >= 4 and < 6', () => {
    expect(getRatingColor(4)).toBe('bg-orange-100 text-orange-800');
  });

  it('returns orange for rating 5.9', () => {
    expect(getRatingColor(5.9)).toBe('bg-orange-100 text-orange-800');
  });

  it('returns red for rating < 4', () => {
    expect(getRatingColor(3.9)).toBe('bg-red-100 text-red-800');
  });

  it('returns red for rating 0', () => {
    expect(getRatingColor(0)).toBe('bg-red-100 text-red-800');
  });
});

// getRatingLabel
describe('getRatingLabel', () => {
  it('returns "Unrated" for undefined', () => {
    expect(getRatingLabel(undefined)).toBe('Unrated');
  });

  it('returns "Excellent" for rating >= 8', () => {
    expect(getRatingLabel(8)).toBe('Excellent');
  });

  it('returns "Excellent" for rating 10', () => {
    expect(getRatingLabel(10)).toBe('Excellent');
  });

  it('returns "Good" for rating >= 6 and < 8', () => {
    expect(getRatingLabel(6)).toBe('Good');
  });

  it('returns "Good" for rating 7.9', () => {
    expect(getRatingLabel(7.9)).toBe('Good');
  });

  it('returns "Fair" for rating >= 4 and < 6', () => {
    expect(getRatingLabel(4)).toBe('Fair');
  });

  it('returns "Fair" for rating 5.9', () => {
    expect(getRatingLabel(5.9)).toBe('Fair');
  });

  it('returns "Poor" for rating < 4', () => {
    expect(getRatingLabel(3.9)).toBe('Poor');
  });

  it('returns "Poor" for rating 0', () => {
    expect(getRatingLabel(0)).toBe('Poor');
  });
});

// formatDisplacement
describe('formatDisplacement', () => {
  it('returns "N/A" for null', () => {
    expect(formatDisplacement(null)).toBe('N/A');
  });

  it('returns "N/A" for undefined', () => {
    expect(formatDisplacement(undefined)).toBe('N/A');
  });

  it('formats displacement with locale grouping and lbs suffix', () => {
    expect(formatDisplacement(18500)).toBe('18,500 lbs');
  });

  it('handles zero displacement', () => {
    expect(formatDisplacement(0)).toBe('0 lbs');
  });
});

// formatSailArea
describe('formatSailArea', () => {
  it('returns "N/A" for null', () => {
    expect(formatSailArea(null)).toBe('N/A');
  });

  it('returns "N/A" for undefined', () => {
    expect(formatSailArea(undefined)).toBe('N/A');
  });

  it('formats sail area with locale grouping and sq ft suffix', () => {
    expect(formatSailArea(1250)).toBe('1,250 sq ft');
  });

  it('handles zero sail area', () => {
    expect(formatSailArea(0)).toBe('0 sq ft');
  });
});

// formatDraft
describe('formatDraft', () => {
  it('returns "N/A" for null', () => {
    expect(formatDraft(null)).toBe('N/A');
  });

  it('returns "N/A" for undefined', () => {
    expect(formatDraft(undefined)).toBe('N/A');
  });

  it('formats draft to one decimal place with ft suffix', () => {
    expect(formatDraft(5.8)).toBe('5.8 ft');
  });

  it('formats a whole number draft to one decimal place', () => {
    expect(formatDraft(6)).toBe('6.0 ft');
  });

  it('handles zero draft', () => {
    expect(formatDraft(0)).toBe('0.0 ft');
  });
});

// formatBeam
describe('formatBeam', () => {
  it('returns "N/A" for null', () => {
    expect(formatBeam(null)).toBe('N/A');
  });

  it('returns "N/A" for undefined', () => {
    expect(formatBeam(undefined)).toBe('N/A');
  });

  it('formats beam to one decimal place with ft suffix', () => {
    expect(formatBeam(12.3)).toBe('12.3 ft');
  });

  it('formats a whole number beam to one decimal place', () => {
    expect(formatBeam(11)).toBe('11.0 ft');
  });

  it('handles zero beam', () => {
    expect(formatBeam(0)).toBe('0.0 ft');
  });
});

// getCurrencySymbol
describe('getCurrencySymbol', () => {
  it('returns the USD symbol by default', () => {
    expect(getCurrencySymbol()).toBe('$');
  });

  it('returns the symbol for a given currency code', () => {
    expect(getCurrencySymbol('USD')).toBe('$');
    expect(getCurrencySymbol('EUR')).toBe('€');
    expect(getCurrencySymbol('GBP')).toBe('£');
  });

  it('falls back to the raw code for unknown currencies', () => {
    // 'ZZZ' is an unassigned ISO 4217 code; Intl emits no symbol for it, so
    // the fallback to the raw code guarantees a non-empty string either way.
    const symbol = getCurrencySymbol('ZZZ');
    expect(symbol.length).toBeGreaterThan(0);
  });
});

// formatPrice (currency-aware)
describe('formatPrice currency', () => {
  it('formats EUR with the euro sign and no USD dollars', () => {
    const result = formatPrice(150000, 'EUR');
    expect(result).toContain('€');
    expect(result).not.toContain('$');
  });

  it('formats GBP with the pound sign and no USD dollars', () => {
    const result = formatPrice(150000, 'GBP');
    expect(result).toContain('£');
    expect(result).not.toContain('$');
  });

  it('still formats USD with the dollar sign by default', () => {
    expect(formatPrice(150000)).toBe('$150,000');
  });

  it('renders EUR with the localized symbol for a realistic listing', () => {
    // A French boat listed in euros must not display a $ prefix.
    expect(formatPrice(289500, 'EUR')).toBe('€289,500');
  });
});

// formatPriceCompact (currency-aware)
describe('formatPriceCompact currency', () => {
  it('uses the EUR symbol for mid-range values (K bucket)', () => {
    expect(formatPriceCompact(150000, 'EUR')).toBe('€150K');
  });

  it('uses the EUR symbol for large values (M bucket)', () => {
    expect(formatPriceCompact(2500000, 'EUR')).toBe('€2.5M');
  });

  it('uses the GBP symbol for mid-range values (K bucket)', () => {
    expect(formatPriceCompact(42000, 'GBP')).toBe('£42K');
  });

  it('uses the currency symbol for sub-thousand values', () => {
    expect(formatPriceCompact(769.231, 'EUR')).toBe('€769');
  });

  it('keeps the USD default for the K bucket', () => {
    expect(formatPriceCompact(150000)).toBe('$150K');
  });

  it('keeps the USD default for the M bucket', () => {
    expect(formatPriceCompact(2500000)).toBe('$2.5M');
  });

  it('returns N/A for null regardless of currency', () => {
    expect(formatPriceCompact(null, 'EUR')).toBe('N/A');
  });
});
