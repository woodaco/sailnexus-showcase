import type { PipelineStep } from '$lib/types/extractionPipeline';

export function formatDuration(ms: number): string {
    if (ms < 1000) return `${Math.round(ms)}ms`;
    if (ms < 60000) return `${(ms / 1000).toFixed(1)}s`;
    return `${(ms / 60000).toFixed(1)}m`;
}

export function truncateUrl(url: string, maxLen = 60): string {
    if (!url) return '';
    if (url.length <= maxLen) return url;
    return url.substring(0, maxLen) + '...';
}

export function getDomainShort(domain: string): string {
    return domain?.replace(/^www\./, '').split('/')[0] || '';
}

export interface StepStatusInfo {
    borderColor: string;
    bgColor: string;
    iconColor: string;
    statusText: string;
    hasWarnings: boolean;
    hasErrors: boolean;
}

export function getStepStatusInfo(step: PipelineStep): StepStatusInfo {
    const hasErrors = !step.success || (step.errorCount && step.errorCount > 0) || (step.validationErrors && step.validationErrors.length > 0);
    const hasWarnings = Boolean((step.warningCount && step.warningCount > 0) || (step.validationWarnings && step.validationWarnings.length > 0));
    const hasRepair = !!step.repairMethodUsed;

    if (hasErrors) {
        return {
            borderColor: 'border-l-red-500',
            bgColor: 'bg-red-500/5',
            iconColor: 'text-red-400',
            statusText: 'Failed',
            hasWarnings,
            hasErrors: true
        };
    }
    if (hasRepair) {
        return {
            borderColor: 'border-l-yellow-500',
            bgColor: 'bg-yellow-500/5',
            iconColor: 'text-yellow-400',
            statusText: 'Repaired',
            hasWarnings,
            hasErrors: false
        };
    }
    if (hasWarnings) {
        return {
            borderColor: 'border-l-orange-500',
            bgColor: 'bg-orange-500/5',
            iconColor: 'text-orange-400',
            statusText: 'Warnings',
            hasWarnings: true,
            hasErrors: false
        };
    }
    return {
        borderColor: 'border-l-green-500',
        bgColor: 'bg-green-500/5',
        iconColor: 'text-green-400',
        statusText: 'Success',
        hasWarnings: false,
        hasErrors: false
    };
}

export function stepHasData(step: PipelineStep): boolean {
    return !!(
        step.inputData ||
        step.outputData ||
        step.metadata ||
        step.validationErrors?.length ||
        step.validationWarnings?.length ||
        step.repairNotes?.length ||
        step.llmModel ||
        step.tokenCount ||
        step.completenessScore !== null ||
        step.semanticRelevanceScore !== null
    );
}
