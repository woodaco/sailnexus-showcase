import { describe, expect, it } from 'vitest';
import {
    fmtMem,
    fmtMs,
    fmtPct,
    pillClass,
    pillAriaLabel,
} from './adminSidebarSystemStatus.helpers';
import type { SidebarSystemStatus } from '$lib/types/adminSystemStatus';
import { SystemHealthLevel } from '$lib/types/adminSystemStatus';

function makeStatus(
    health: SystemHealthLevel,
    healthReason: string | null = null
): SidebarSystemStatus {
    return {
        collectedAtUtc: '2026-05-16T09:00:00Z',
        health,
        healthReason,
        scrapers: null,
        llm: null,
        managedLlm: null,
        enrichment: null,
        hangfire: null,
        resources: null,
    };
}

describe('fmtMem', () => {
    it('renders em dash for zero or negative bytes', () => {
        expect(fmtMem(0)).toBe('—');
        expect(fmtMem(-1)).toBe('—');
    });

    it('renders MB when under one GiB', () => {
        expect(fmtMem(700 * 1024 * 1024)).toBe('700MB');
    });

    it('renders GB with one decimal place when at least one GiB', () => {
        expect(fmtMem(6.2 * 1024 * 1024 * 1024)).toBe('6.2GB');
    });
});

describe('fmtMs', () => {
    it('returns em dash for zero', () => {
        expect(fmtMs(0)).toBe('—');
    });

    it('returns ms for sub-second values', () => {
        expect(fmtMs(450)).toBe('450ms');
    });

    it('returns seconds with one decimal place for ≥1000ms', () => {
        expect(fmtMs(2400)).toBe('2.4s');
    });
});

describe('fmtPct', () => {
    it('rounds the rate to the nearest whole percent', () => {
        expect(fmtPct(0.943)).toBe('94%');
        expect(fmtPct(0.949)).toBe('95%');
        expect(fmtPct(1)).toBe('100%');
    });
});

describe('pillClass', () => {
    it('shows a neutral pulsing pill while loading', () => {
        expect(pillClass(true, null)).toContain('animate-pulse');
    });

    it('renders coral for critical health', () => {
        expect(pillClass(false, makeStatus(SystemHealthLevel.Critical))).toBe('bg-coral-500');
    });

    it('renders amber for degraded health', () => {
        expect(pillClass(false, makeStatus(SystemHealthLevel.Degraded))).toBe('bg-amber-400');
    });

    it('renders seafoam for healthy', () => {
        expect(pillClass(false, makeStatus(SystemHealthLevel.Healthy))).toBe('bg-seafoam-400');
    });

    it('treats missing data as healthy', () => {
        expect(pillClass(false, null)).toBe('bg-seafoam-400');
    });
});

describe('pillAriaLabel', () => {
    it('reflects loading state', () => {
        expect(pillAriaLabel(true, null)).toBe('System status: loading');
    });

    it('appends the health reason for critical state', () => {
        const label = pillAriaLabel(
            false,
            makeStatus(SystemHealthLevel.Critical, "container 'sailnexus-redis' is not running")
        );
        expect(label).toContain('critical');
        expect(label).toContain('sailnexus-redis');
    });

    it('omits the reason suffix when none provided', () => {
        expect(pillAriaLabel(false, makeStatus(SystemHealthLevel.Healthy))).toBe(
            'System status: healthy'
        );
    });
});
