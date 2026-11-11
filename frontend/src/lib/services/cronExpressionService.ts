/**
 * Pure cron expression utilities — no state, no DI.
 * Extracted from schedulingStore to keep the store focused on job state.
 *
 * Format: 6-part cron (seconds minutes hours dayOfMonth month dayOfWeek)
 */

export interface CronPreset {
  label: string;
  value: string;
  description: string;
}

export const cronPresets: ReadonlyArray<CronPreset> = [
  { label: 'Every 15 minutes', value: '0 */15 * * * *', description: 'Runs every 15 minutes' },
  { label: 'Every 30 minutes', value: '0 */30 * * * *', description: 'Runs every 30 minutes' },
  { label: 'Every hour', value: '0 0 * * * *', description: 'Runs at the start of every hour' },
  { label: 'Every 2 hours', value: '0 0 */2 * * *', description: 'Runs every 2 hours' },
  { label: 'Every 6 hours', value: '0 0 */6 * * *', description: 'Runs every 6 hours' },
  { label: 'Daily at midnight', value: '0 0 0 * * *', description: 'Runs daily at 12:00 AM' },
  { label: 'Daily at 6 AM', value: '0 0 6 * * *', description: 'Runs daily at 6:00 AM' },
  { label: 'Daily at noon', value: '0 0 12 * * *', description: 'Runs daily at 12:00 PM' },
  { label: 'Weekly on Monday', value: '0 0 0 * * 1', description: 'Runs every Monday at midnight' },
  { label: 'Weekly on Sunday', value: '0 0 0 * * 0', description: 'Runs every Sunday at midnight' },
  { label: 'Monthly on 1st', value: '0 0 0 1 * *', description: 'Runs on the 1st of every month' }
];

export const timeZones: ReadonlyArray<string> = [
  'UTC',
  'America/New_York',
  'America/Chicago',
  'America/Denver',
  'America/Los_Angeles',
  'Europe/London',
  'Europe/Paris',
  'Europe/Berlin',
  'Asia/Tokyo',
  'Asia/Shanghai',
  'Australia/Sydney'
];

export function validateCronExpression(expression: string): boolean {
  const parts = expression.trim().split(/\s+/);
  if (parts.length !== 6) return false;

  const ranges: [number, number][] = [
    [0, 59],  // seconds
    [0, 59],  // minutes
    [0, 23],  // hours
    [1, 31],  // day of month
    [1, 12],  // month
    [0, 6]    // day of week
  ];

  const cronFieldRegex = /^(\*|[0-9]+(-[0-9]+)?)(\/(0*[1-9][0-9]*))?$/;

  for (let i = 0; i < 6; i++) {
    const field = parts[i];
    const [min, max] = ranges[i];

    const segments = field.split(',');
    for (const segment of segments) {
      if (!cronFieldRegex.test(segment)) return false;

      const stepMatch = segment.match(/^(\*|[0-9]+(-[0-9]+)?)(\/(0*[1-9][0-9]*))?$/);
      if (!stepMatch) return false;

      const base = stepMatch[1];
      if (base !== '*') {
        if (base.includes('-')) {
          const [start, end] = base.split('-').map(Number);
          if (isNaN(start) || isNaN(end)) return false;
          if (start < min || start > max || end < min || end > max) return false;
          if (start > end) return false;
        } else {
          const num = Number(base);
          if (isNaN(num) || num < min || num > max) return false;
        }
      }
    }
  }

  return true;
}

export function describeCronExpression(expression: string): string {
  const preset = cronPresets.find(p => p.value === expression);
  if (preset) return preset.description;

  const parts = expression.split(' ');
  if (parts.length !== 6) return 'Invalid cron expression';

  return `Custom schedule: ${expression}`;
}

export function getNextRunTime(cronExpression: string, _timeZone: string = 'UTC'): Date | null {
  try {
    const parts = cronExpression.split(' ');
    if (parts.length !== 6) return null;

    const [seconds, minutes, hours, dayOfMonth, month, dayOfWeek] = parts;
    const now = new Date();

    const parseField = (field: string, min: number, max: number): number[] => {
      if (field === '*') {
        return Array.from({ length: max - min + 1 }, (_, i) => min + i);
      }
      if (field.includes('/')) {
        const [base, step] = field.split('/');
        const stepNum = parseInt(step);
        const start = base === '*' ? min : parseInt(base);
        const result: number[] = [];
        for (let i = start; i <= max; i += stepNum) {
          result.push(i);
        }
        return result;
      }
      if (field.includes(',')) {
        return field.split(',').map(v => parseInt(v));
      }
      if (field.includes('-')) {
        const [start, end] = field.split('-').map(v => parseInt(v));
        return Array.from({ length: end - start + 1 }, (_, i) => start + i);
      }
      return [parseInt(field)];
    };

    const validSeconds = parseField(seconds, 0, 59);
    const validMinutes = parseField(minutes, 0, 59);
    const validHours = parseField(hours, 0, 23);
    const validDays = parseField(dayOfMonth, 1, 31);
    const validMonths = parseField(month, 1, 12);
    const validDaysOfWeek = parseField(dayOfWeek, 0, 6);

    const maxIterations = 7 * 24 * 60;
    let candidate = new Date(now);
    candidate.setSeconds(0);
    candidate.setMilliseconds(0);

    for (let i = 0; i < maxIterations; i++) {
      candidate = new Date(candidate.getTime() + 60000);

      const candMonth = candidate.getMonth() + 1;
      const candDay = candidate.getDate();
      const candDayOfWeek = candidate.getDay();
      const candHour = candidate.getHours();
      const candMinute = candidate.getMinutes();

      const monthMatch = validMonths.includes(candMonth);
      const dayMatch = validDays.includes(candDay);
      const dayOfWeekMatch = dayOfWeek === '*' || validDaysOfWeek.includes(candDayOfWeek);
      const hourMatch = validHours.includes(candHour);
      const minuteMatch = validMinutes.includes(candMinute);

      if (monthMatch && dayMatch && dayOfWeekMatch && hourMatch && minuteMatch) {
        candidate.setSeconds(validSeconds[0]);
        return candidate;
      }
    }

    return null;
  } catch {
    return null;
  }
}
