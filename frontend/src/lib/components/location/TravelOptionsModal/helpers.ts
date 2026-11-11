import { Car, Plane, Ship, Route } from '@lucide/svelte';
import type { Component } from 'svelte';
import type { IconProps } from '@lucide/svelte';

type IconComponent = Component<IconProps>;

export function getTravelMethodIcon(method: string): IconComponent {
  switch (method.toLowerCase()) {
    case 'driving':
    case 'drive':
      return Car;
    case 'flying':
    case 'flight':
      return Plane;
    case 'shipping':
      return Ship;
    default:
      return Route;
  }
}

export function getTravelMethodColor(method: string): string {
  switch (method.toLowerCase()) {
    case 'driving':
    case 'drive':
      return 'text-blue-600 bg-blue-100 dark:text-blue-400 dark:bg-blue-950';
    case 'flying':
    case 'flight':
      return 'text-indigo-600 bg-indigo-100 dark:text-indigo-400 dark:bg-indigo-950';
    case 'shipping':
      return 'text-orange-600 bg-orange-100 dark:text-orange-400 dark:bg-orange-950';
    default:
      return 'text-gray-600 bg-gray-100 dark:text-gray-400 dark:bg-gray-950';
  }
}

export function formatDuration(hours: number | undefined | null): string {
  if (hours === undefined || hours === null || !Number.isFinite(hours) || hours < 0) {
    return 'N/A';
  }
  if (hours < 1) return `${Math.round(hours * 60)}m`;
  if (hours < 24) return `${Math.round(hours * 10) / 10}h`;
  const days = Math.floor(hours / 24);
  const remainingHours = Math.round(hours % 24);
  return remainingHours > 0 ? `${days}d ${remainingHours}h` : `${days}d`;
}

export function calculateAdjustedCost(
  baseCost: number | undefined | null,
  travelers: number
): number {
  if (baseCost === undefined || baseCost === null || !Number.isFinite(baseCost)) {
    return 0;
  }
  const validTravelers = travelers > 0 ? travelers : 1;
  const result = baseCost * validTravelers;
  return Number.isFinite(result) ? result : 0;
}

export function openExternalBooking(url: string): void {
  window.open(url, '_blank', 'noopener,noreferrer');
}
