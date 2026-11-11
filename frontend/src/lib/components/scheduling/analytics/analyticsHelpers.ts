import { ScheduleHealthStatus } from '$lib/types/scheduling';

export function safeNumber(value: number | undefined | null, defaultValue: number = 0): number {
  if (value === undefined || value === null || isNaN(value)) return defaultValue;
  return value;
}

export function safePercent(value: number | undefined | null): string {
  const num = safeNumber(value, 0);
  return `${(num * 100).toFixed(1)}%`;
}

export function getHealthScore(status: string): number {
  switch (status.toLowerCase()) {
    case 'excellent': return 95;
    case 'good': return 80;
    case 'fair': return 65;
    case 'poor': return 45;
    case 'warning': return 30;
    case 'critical': return 15;
    default: return 50;
  }
}

export function getHealthColor(status: string): string {
  switch (status.toLowerCase()) {
    case 'excellent': return 'text-emerald-400';
    case 'good': return 'text-green-400';
    case 'fair': return 'text-yellow-400';
    case 'poor': return 'text-orange-400';
    case 'warning': return 'text-red-400';
    case 'critical': return 'text-red-500';
    default: return 'text-cyan-400';
  }
}

export function healthStatusToString(status: ScheduleHealthStatus): string {
  switch (status) {
    case ScheduleHealthStatus.Excellent: return 'Excellent';
    case ScheduleHealthStatus.Good: return 'Good';
    case ScheduleHealthStatus.Fair: return 'Fair';
    case ScheduleHealthStatus.Poor: return 'Poor';
    case ScheduleHealthStatus.Warning: return 'Warning';
    default: return 'Unknown';
  }
}

export function formatDuration(minutes: number): string {
  if (minutes < 60) return `${Math.round(minutes)}m`;
  const hours = Math.floor(minutes / 60);
  const remainingMinutes = Math.round(minutes % 60);
  return remainingMinutes > 0 ? `${hours}h ${remainingMinutes}m` : `${hours}h`;
}

export interface DistributionData {
  hourly: Record<string | number, number>;
  priority: Record<string | number, number>;
  scraper: Record<string | number, number>;
}
