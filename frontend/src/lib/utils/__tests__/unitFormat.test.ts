import {
  formatFeet,
  formatInches,
  formatPounds,
  formatSquareFeet,
  formatGallons,
  formatKnots,
  formatHorsepower,
  formatMeasurement,
  getUnitPreference,
  setUnitPreference,
} from '../unitFormat';

describe('unitFormat', () => {
  describe('null / NaN handling', () => {
    it('every formatter returns null for nullish input', () => {
      const formatters = [formatFeet, formatInches, formatPounds, formatSquareFeet, formatGallons, formatKnots, formatHorsepower];
      for (const f of formatters) {
        expect(f(null)).toBeNull();
        expect(f(undefined)).toBeNull();
        expect(f(NaN)).toBeNull();
      }
    });

    it('every formatter returns null for non-numeric strings', () => {
      const formatters = [formatFeet, formatInches, formatPounds, formatSquareFeet, formatGallons, formatKnots, formatHorsepower];
      for (const f of formatters) {
        expect(f('abc')).toBeNull();
      }
    });

    it('every formatter accepts numeric strings', () => {
      // Sanity check that "42" parses to a number for each helper
      expect(formatFeet('42.5')?.primary).toMatch(/42\.5\s*ft/);
      expect(formatPounds('12000')?.primary).toMatch(/12,?000\s*lbs/);
    });
  });

  describe('imperial-primary helpers', () => {
    it('formatFeet converts to meters in secondary', () => {
      const r = formatFeet(40);
      // 40 ft = 12.192 m → rounded to 12.19
      expect(r?.primary).toBe('40 ft');
      expect(r?.secondary).toBe('12.19 m');
      expect(r?.display).toBe('40 ft (12.19 m)');
    });

    it('formatInches converts to centimeters', () => {
      const r = formatInches(10);
      // 10 in = 25.4 cm
      expect(r?.primary).toBe('10 in');
      expect(r?.secondary).toBe('25.4 cm');
    });

    it('formatPounds rounds whole numbers and converts to kg', () => {
      const r = formatPounds(10000);
      // 10000 lbs = 4535.92 kg → rounds to 4,536
      expect(r?.primary).toMatch(/10,?000\s*lbs/);
      expect(r?.secondary).toMatch(/4,?536\s*kg/);
    });

    it('formatSquareFeet converts to m²', () => {
      const r = formatSquareFeet(100);
      // 100 sq ft = 9.2903 m²
      expect(r?.primary).toMatch(/100\s*sq ft/);
      expect(r?.secondary).toMatch(/9\.3\s*m²/);
    });

    it('formatGallons converts to liters', () => {
      const r = formatGallons(50);
      // 50 gal = 189.27 L → rounded to 189
      expect(r?.primary).toMatch(/50\s*gal/);
      expect(r?.secondary).toMatch(/189\s*L/);
    });

    it('formatKnots converts to km/h', () => {
      const r = formatKnots(7);
      // 7 kn = 12.964 km/h → rounded to 13
      expect(r?.primary).toBe('7 kn');
      expect(r?.secondary).toMatch(/13(\.0)?\s*km\/h/);
    });

    it('formatHorsepower converts to kW', () => {
      const r = formatHorsepower(100);
      // 100 HP = 74.57 kW
      expect(r?.primary).toMatch(/100\s*HP/);
      expect(r?.secondary).toMatch(/74\.6\s*kW/);
    });
  });

  describe('getUnitPreference / setUnitPreference', () => {
    beforeEach(() => {
      localStorage.clear();
    });

    it('defaults to imperial when no preference is stored', () => {
      expect(getUnitPreference()).toBe('imperial');
    });

    it('returns metric when explicitly stored', () => {
      localStorage.setItem('units', 'metric');
      expect(getUnitPreference()).toBe('metric');
    });

    it('returns imperial when stored value is anything else', () => {
      localStorage.setItem('units', 'garbage');
      expect(getUnitPreference()).toBe('imperial');
    });

    it('setUnitPreference persists to localStorage', () => {
      setUnitPreference('metric');
      expect(localStorage.getItem('units')).toBe('metric');
      setUnitPreference('imperial');
      expect(localStorage.getItem('units')).toBe('imperial');
    });
  });

  describe('formatMeasurement', () => {
    beforeEach(() => {
      localStorage.clear();
    });

    it('returns null when measurement is null/undefined', () => {
      expect(formatMeasurement(null)).toBeNull();
      expect(formatMeasurement(undefined)).toBeNull();
    });

    it('returns null when value is non-numeric', () => {
      expect(formatMeasurement({ value: 'abc', unit: 'ft' })).toBeNull();
    });

    it('handles ft input with imperial preference (no flip)', () => {
      const r = formatMeasurement({ value: 40, unit: 'ft' }, 'imperial');
      expect(r?.primary).toBe('40 ft');
      expect(r?.secondary).toBe('12.19 m');
    });

    it('flips primary/secondary when preference is metric', () => {
      const r = formatMeasurement({ value: 40, unit: 'ft' }, 'metric');
      expect(r?.primary).toBe('12.19 m');
      expect(r?.secondary).toBe('40 ft');
      expect(r?.display).toBe('12.19 m (40 ft)');
    });

    it('converts metric source units back through the imperial pipeline', () => {
      // 12.192 m -> 40 ft -> primary "40 ft"
      const r = formatMeasurement({ value: 12.192, unit: 'm' }, 'imperial');
      expect(r?.primary).toBe('40 ft');
    });

    it('treats unit aliases case-insensitively', () => {
      expect(formatMeasurement({ value: 40, unit: 'FT' }, 'imperial')?.primary).toBe('40 ft');
      expect(formatMeasurement({ value: 40, unit: 'Feet' }, 'imperial')?.primary).toBe('40 ft');
      expect(formatMeasurement({ value: 100, unit: 'POUNDS' }, 'imperial')?.primary).toMatch(/100\s*lbs/);
    });

    it('round-trips kg → lbs without precision drift in display', () => {
      // 10000 lbs → 4535.92 kg. Going kg → lbs should land back at ~10000 lbs.
      const r = formatMeasurement({ value: 4535.92, unit: 'kg' }, 'imperial');
      expect(r?.primary).toMatch(/10,?000\s*lbs/);
    });

    it('falls through unrecognised units without crashing', () => {
      const r = formatMeasurement({ value: 5, unit: 'parsec' }, 'imperial');
      expect(r?.primary).toMatch(/5\s*parsec/);
      expect(r?.secondary).toBe(r?.primary);
    });

    it('honors stored localStorage preference when no explicit pref is passed', () => {
      localStorage.setItem('units', 'metric');
      const r = formatMeasurement({ value: 40, unit: 'ft' });
      expect(r?.primary).toBe('12.19 m');
    });

    it('handles all length aliases (in / inches / cm)', () => {
      expect(formatMeasurement({ value: 10, unit: 'in' }, 'imperial')?.primary).toBe('10 in');
      expect(formatMeasurement({ value: 25.4, unit: 'cm' }, 'imperial')?.primary).toBe('10 in');
    });

    it('handles area aliases (sqft / m²)', () => {
      expect(formatMeasurement({ value: 100, unit: 'sqft' }, 'imperial')?.primary).toMatch(/100\s*sq ft/);
      expect(formatMeasurement({ value: 9.2903, unit: 'm²' }, 'imperial')?.primary).toMatch(/100\s*sq ft/);
    });

    it('handles volume aliases (gal / l)', () => {
      expect(formatMeasurement({ value: 50, unit: 'gallons' }, 'imperial')?.primary).toMatch(/50\s*gal/);
      // 189.27 L → 50 gal
      expect(formatMeasurement({ value: 189.2706, unit: 'L' }, 'imperial')?.primary).toMatch(/50\s*gal/);
    });
  });
});
