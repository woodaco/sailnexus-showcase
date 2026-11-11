import type { JobPriority, RecurrenceType } from '$lib/types/scheduling';
import type { Component } from 'svelte';

export interface JobForm {
    // Step 1
    creationType: string; // 'manual' | 'template' | 'quick'
    selectedTemplateId: number;
    // Step 2
    jobName: string;
    description: string;
    tags: string;
    // Step 3
    scraperConfigurationId: number;
    scraperName: string;
    targetUrl: string;
    customSettings: string;
    // Step 4
    scheduleType: string; // 'immediate' | 'scheduled' | 'recurring'
    scheduledTime: string;
    cronExpression: string;
    recurrenceType: RecurrenceType;
    recurrenceInterval: number;
    endDate: string;
    // Step 5
    priority: JobPriority;
    estimatedDurationMinutes: number;
    timeoutMinutes: number;
    maxRetryAttempts: number;
    retryDelayMinutes: number;
    requiresApproval: boolean;
    // Step 6
    notifyOnSuccess: boolean;
    notifyOnFailure: boolean;
    notifyOnStart: boolean;
    webhookUrl: string;
    metadata: string;
}

export interface AvailableScraper {
    id: number;
    name: string;
    description: string;
    isActive?: boolean;
}

export interface QuickPreset {
    id: string;
    name: string;
    description: string;
    icon: Component;
    config: Partial<JobForm>;
}

export function getPriorityColor(priority: JobPriority): string {
    switch (priority) {
        case 1: return 'text-gray-400';
        case 2: return 'text-blue-400';
        case 3: return 'text-yellow-400';
        case 4: return 'text-orange-400';
        case 5: return 'text-red-400';
        default: return 'text-cyan-400';
    }
}

export function getPriorityText(priority: JobPriority): string {
    const priorityMap: Record<number, string> = { 1: 'Low', 2: 'Normal', 3: 'High', 4: 'Critical', 5: 'Emergency' };
    return priorityMap[priority] || 'Normal';
}
