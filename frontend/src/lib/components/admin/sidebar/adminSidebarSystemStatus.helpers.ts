import type { SidebarSystemStatus } from '$lib/types/adminSystemStatus';
import { SystemHealthLevel } from '$lib/types/adminSystemStatus';

export const HEALTHY_RATE = 0.95;

export function fmtMem(bytes: number): string {
    if (!bytes || bytes <= 0) return '—';
    const mb = bytes / 1024 / 1024;
    if (mb >= 1024) return `${(mb / 1024).toFixed(1)}GB`;
    return `${Math.round(mb)}MB`;
}

export function fmtMs(ms: number): string {
    if (!ms || ms <= 0) return '—';
    if (ms >= 1000) return `${(ms / 1000).toFixed(1)}s`;
    return `${Math.round(ms)}ms`;
}

export function fmtPct(rate: number): string {
    return `${Math.round(rate * 100)}%`;
}

export function pillClass(loading: boolean, data: SidebarSystemStatus | null): string {
    if (loading) return 'bg-neutral-500 animate-pulse';
    switch (data?.health) {
        case SystemHealthLevel.Critical:
            return 'bg-coral-500';
        case SystemHealthLevel.Degraded:
            return 'bg-amber-400';
        case SystemHealthLevel.Healthy:
        default:
            return 'bg-seafoam-400';
    }
}

export function pillAriaLabel(loading: boolean, data: SidebarSystemStatus | null): string {
    if (loading) return 'System status: loading';
    const suffix = data?.healthReason ? ` — ${data.healthReason}` : '';
    switch (data?.health) {
        case SystemHealthLevel.Critical:
            return `System status: critical${suffix}`;
        case SystemHealthLevel.Degraded:
            return `System status: degraded${suffix}`;
        default:
            return 'System status: healthy';
    }
}
