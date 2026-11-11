import type { Component } from 'svelte';
import {
    AlertCircle,
    AlertTriangle,
    ArrowRight,
    Clock,
    Filter,
    Settings,
    Shield,
    Target,
    Users,
    Zap
} from '@lucide/svelte';
import type { ConflictResolutionMethod, ConflictSeverity, ConflictType } from '$lib/types/scheduling';

export function getSeverityColor(severity: ConflictSeverity): string {
    switch (severity) {
        case 1:
            return 'text-yellow-400';
        case 2:
            return 'text-orange-400';
        case 3:
            return 'text-red-400';
        case 4:
            return 'text-red-500';
        default:
            return 'text-slate-400';
    }
}

export function getSeverityText(severity: ConflictSeverity): string {
    const severityMap: Record<number, string> = {
        1: 'Minor',
        2: 'Medium',
        3: 'Major',
        4: 'Critical'
    };
    return severityMap[severity as number] ?? 'Unknown';
}

export function getSeverityBadgeVariant(
    severity: ConflictSeverity
): 'default' | 'secondary' | 'destructive' | 'outline' {
    switch (severity) {
        case 4:
        case 3:
            return 'destructive';
        case 2:
            return 'outline';
        case 1:
            return 'secondary';
        default:
            return 'outline';
    }
}

export function getConflictTypeText(type: ConflictType): string {
    const typeMap: Record<number, string> = {
        1: 'Time Overlap',
        2: 'Resource Conflict',
        3: 'Dependency Conflict',
        4: 'Capacity Exceeded',
        5: 'Resource Overlap',
        6: 'Same Target Site',
        7: 'Maintenance Window',
        8: 'Peak Hours',
        9: 'Concurrency Limit'
    };
    return typeMap[type as number] ?? 'Unknown';
}

export function getConflictIcon(type: ConflictType): Component {
    switch (type) {
        case 1:
            return Clock as unknown as Component;
        case 2:
            return Users as unknown as Component;
        case 3:
            return ArrowRight as unknown as Component;
        case 4:
            return AlertTriangle as unknown as Component;
        case 5:
            return Shield as unknown as Component;
        case 6:
            return Target as unknown as Component;
        case 7:
            return Settings as unknown as Component;
        case 8:
            return Zap as unknown as Component;
        case 9:
            return Filter as unknown as Component;
        default:
            return AlertCircle as unknown as Component;
    }
}

export function getResolutionMethodText(method: ConflictResolutionMethod): string {
    const methodMap: Record<number, string> = {
        1: 'Manual Resolution',
        2: 'Auto Reschedule',
        3: 'Priority Boost',
        4: 'Resource Reallocation',
        5: 'Delay Execution',
        6: 'Cancel Conflicting'
    };
    return methodMap[method as number] ?? 'Unknown';
}

export interface ImpactAnalysisData {
    affectedJobs?: string[];
    cascadeEffects?: string[];
    estimatedResolutionTime?: string;
}

export function parseImpactAnalysis(raw: string | null | undefined): ImpactAnalysisData | null {
    if (!raw) return null;
    try {
        return JSON.parse(raw) as ImpactAnalysisData;
    } catch {
        return null;
    }
}
