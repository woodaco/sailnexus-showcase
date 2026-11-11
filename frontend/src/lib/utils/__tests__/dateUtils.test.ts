import { formatDate, formatDateTime, formatRelativeTime } from '../dateUtils';

describe('dateUtils', () => {
  describe('formatDate', () => {
    it('returns "N/A" for null', () => {
      expect(formatDate(null)).toBe('N/A');
    });

    it('returns "N/A" for undefined', () => {
      expect(formatDate(undefined)).toBe('N/A');
    });

    it('returns "N/A" for empty string', () => {
      expect(formatDate('')).toBe('N/A');
    });

    it('returns "Invalid date" for an unparseable string', () => {
      expect(formatDate('not a date')).toBe('Invalid date');
    });

    it('returns "Never" for the C# DateTime.MinValue sentinel (year 0001)', () => {
      // The whole reason this guard exists — see the file's leading comment.
      expect(formatDate('0001-01-01T00:00:00')).toBe('Never');
    });

    it('returns "Never" for any year before 1900', () => {
      expect(formatDate('1850-06-15T12:00:00Z')).toBe('Never');
    });

    it('formats a valid ISO string with the default locale options', () => {
      // Use a date format that works regardless of timezone — fix to noon UTC
      // and assert the year + month appear, since day-of-month can shift
      // ±1 across timezones.
      const formatted = formatDate('2025-06-15T12:00:00Z');
      expect(formatted).toMatch(/2025/);
      expect(formatted).toMatch(/Jun/);
    });

    it('accepts a Date instance directly', () => {
      const d = new Date('2024-03-10T12:00:00Z');
      const formatted = formatDate(d);
      expect(formatted).toMatch(/2024/);
      expect(formatted).toMatch(/Mar/);
    });

    it('respects custom Intl options', () => {
      const formatted = formatDate('2025-06-15T12:00:00Z', { year: 'numeric', month: 'long' });
      expect(formatted).toMatch(/June/);
      expect(formatted).toMatch(/2025/);
    });
  });

  describe('formatDateTime', () => {
    it('returns "N/A" for nullish input', () => {
      expect(formatDateTime(null)).toBe('N/A');
      expect(formatDateTime(undefined)).toBe('N/A');
    });

    it('returns "Never" for the year-0001 sentinel', () => {
      expect(formatDateTime('0001-01-01T00:00:00')).toBe('Never');
    });

    it('returns "Invalid date" for garbage', () => {
      expect(formatDateTime('garbage')).toBe('Invalid date');
    });

    it('includes both date and time components', () => {
      const formatted = formatDateTime('2025-06-15T15:30:00Z');
      expect(formatted).toMatch(/2025/);
      expect(formatted).toMatch(/Jun/);
      // Time part is locale-formatted (12h or 24h). Just verify there is one.
      expect(formatted).toMatch(/\d{1,2}:\d{2}/);
    });
  });

  describe('formatRelativeTime', () => {
    beforeEach(() => {
      // Pin "now" to a fixed point so relative deltas are deterministic.
      vi.useFakeTimers();
      vi.setSystemTime(new Date('2025-07-01T12:00:00Z'));
    });

    afterEach(() => {
      vi.useRealTimers();
    });

    it('returns "N/A" for nullish', () => {
      expect(formatRelativeTime(null)).toBe('N/A');
      expect(formatRelativeTime(undefined)).toBe('N/A');
    });

    it('returns "Never" for the year-0001 sentinel', () => {
      expect(formatRelativeTime('0001-01-01T00:00:00')).toBe('Never');
    });

    it('returns "N/A" for an invalid string', () => {
      expect(formatRelativeTime('not-a-date')).toBe('N/A');
    });

    it('returns "just now" for a moment under one minute ago', () => {
      const thirtySecondsAgo = new Date('2025-07-01T11:59:30Z');
      expect(formatRelativeTime(thirtySecondsAgo)).toBe('just now');
    });

    it('returns minutes-ago for sub-hour deltas', () => {
      const tenMinutesAgo = new Date('2025-07-01T11:50:00Z');
      expect(formatRelativeTime(tenMinutesAgo)).toBe('10m ago');
    });

    it('returns hours-ago for sub-day deltas', () => {
      const fiveHoursAgo = new Date('2025-07-01T07:00:00Z');
      expect(formatRelativeTime(fiveHoursAgo)).toBe('5h ago');
    });

    it('returns days-ago for sub-30-day deltas', () => {
      const tenDaysAgo = new Date('2025-06-21T12:00:00Z');
      expect(formatRelativeTime(tenDaysAgo)).toBe('10d ago');
    });

    it('falls back to absolute formatDate when older than 30 days', () => {
      const fortyDaysAgo = new Date('2025-05-22T12:00:00Z');
      const formatted = formatRelativeTime(fortyDaysAgo);
      // No "ago" suffix once the threshold flips to absolute.
      expect(formatted).not.toMatch(/ago/);
      expect(formatted).toMatch(/2025/);
      expect(formatted).toMatch(/May/);
    });

    it('handles a Date instance directly', () => {
      const fifteenMinutesAgo = new Date('2025-07-01T11:45:00Z');
      expect(formatRelativeTime(fifteenMinutesAgo)).toBe('15m ago');
    });
  });
});
