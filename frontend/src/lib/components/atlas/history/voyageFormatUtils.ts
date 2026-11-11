/**
 * Simple formatting helpers for the History Atlas voyage visualization.
 * Pure functions — no framework deps.
 */

export function formatDistance(nm: number | null): string {
  if (!nm) return '\u2014';
  return `${nm.toLocaleString()} nm`;
}

export function formatDuration(startYear: number, endYear: number): string {
  const diff = endYear - startYear;
  if (diff === 0) return `${startYear}`;
  if (diff === 1) return '~1 year';
  return `${diff} years`;
}

export function formatCrew(count: number | null): string {
  if (!count) return '\u2014';
  if (count === 1) return 'Solo';
  return `${count} crew`;
}

export function waypointKindLabel(kind: number): string {
  switch (kind) {
    case 0: return 'Departure';
    case 1: return 'Port of Call';
    case 2: return 'Discovery';
    case 3: return 'Event';
    case 4: return 'Arrival';
    default: return 'Waypoint';
  }
}

export function waypointKindColor(kind: number): string {
  switch (kind) {
    case 0: return '#22c55e'; // green - departure
    case 1: return '#3b82f6'; // blue - port
    case 2: return '#eab308'; // gold - discovery
    case 3: return '#ef4444'; // red - event
    case 4: return '#22c55e'; // green - arrival
    default: return '#94a3b8';
  }
}
