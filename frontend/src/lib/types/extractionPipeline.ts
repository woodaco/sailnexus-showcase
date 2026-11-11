// Types for Extraction Pipeline Visibility System

export interface PipelineStep {
    id: number;
    captureId: number;
    stepNumber: number;
    stageName: string;
    timestamp: string;
    durationMs: number;
    success: boolean;
    error: string | null;
    inputData: Record<string, unknown> | null;
    outputData: Record<string, unknown> | null;
    metadata: Record<string, unknown> | null;
    decision: string | null;
    fieldCount: number | null;
    errorCount: number | null;
    warningCount: number | null;
    llmModel: string | null;
    tokenCount: number | null;
    repairMethodUsed: string | null;
    repairNotes: string[] | null;
    validationErrors: string[] | null;
    validationWarnings: string[] | null;
    completenessScore: number | null;
    semanticRelevanceScore: number | null;
    schemaComplianceScore: number | null;
    contentAccuracyScore: number | null;
    extractionConfidenceScore: number | null;
}

export interface AppliedLearningRule {
    ruleId: string;
    ruleName: string;
    ruleType: string;
    ruleCategory: string | null;
    description: string | null;
    confidenceScore: number;
    impactScore: number;
    wasSuccessful: boolean;
    effect: string | null;
    appliedAtStage: string | null;
}

export interface PipelineCapture {
    id: number;
    scraperRunId: number;
    scraperConfigurationId: number;
    scraperName: string;
    capturedAt: string;
    sourceUrl: string;
    domain: string;
    extractionSuccess: boolean;
    finalStage: string;
    totalDurationMs: number;
    overallError: string | null;
    qualityScore: number;
    qualityLevel: string;
    extractedData: Record<string, unknown> | null;
    lastReplayedAt: string | null;
    replayResult: Record<string, unknown> | null;
    replayImproved: boolean | null;
    replayRegressed: boolean | null;
    hasVisualCapture: boolean;
    steps: PipelineStep[];
    appliedLearningRules: AppliedLearningRule[];
    appliedLearningRulesCount: number;
}

export interface PipelineCaptureListItem {
    id: number;
    scraperRunId: number;
    scraperConfigurationId: number;
    scraperName: string;
    capturedAt: string;
    sourceUrl: string;
    domain: string;
    extractionSuccess: boolean;
    finalStage: string;
    totalDurationMs: number;
    qualityScore: number;
    qualityLevel: string;
    stepCount: number;
    failedStepCount: number;
    hasVisualCapture: boolean;
    appliedLearningRulesCount: number;
}

export interface CaptureFilterRequest {
    scraperRunId?: number;
    scraperConfigurationId?: number;
    domain?: string;
    extractionSuccess?: boolean;
    qualityLevel?: string;
    fromDate?: string;
    toDate?: string;
    page?: number;
    pageSize?: number;
    sortBy?: string;
    sortDescending?: boolean;
}

export interface CapturePagedResult {
    items: PipelineCaptureListItem[];
    totalCount: number;
    page: number;
    pageSize: number;
}

export interface CaptureStats {
    totalCaptures: number;
    successfulCaptures: number;
    failedCaptures: number;
    successRate: number;
    averageDurationMs: number;
    averageQualityScore: number;
    capturesByDomain: Record<string, number>;
    capturesByQualityLevel: Record<string, number>;
    failuresByStage: Record<string, number>;
    repairMethodsUsed: Record<string, number>;
    capturesLast24Hours: number;
    capturesLastWeek: number;
}

export interface FieldDifference {
    fieldName: string;
    originalValue: unknown;
    comparisonValue: unknown;
    differenceType: 'Added' | 'Removed' | 'Changed';
}

export interface StepDifference {
    stageName: string;
    originalSuccess: boolean;
    comparisonSuccess: boolean;
    durationDifference: number;
    originalMethod: string | null;
    comparisonMethod: string | null;
}

export interface CaptureComparison {
    original: PipelineCapture;
    comparison: PipelineCapture;
    sameSourceUrl: boolean;
    sameExtractionSuccess: boolean;
    qualityDifference: number;
    durationDifference: number;
    fieldDifferences: FieldDifference[];
    stepDifferences: StepDifference[];
}

// Pipeline stage definitions for UI display
export const PIPELINE_STAGES = [
    { name: 'url_input', label: 'URL Input', icon: 'link' },
    { name: 'html_fetch', label: 'HTML Fetch', icon: 'download' },
    { name: 'content_analysis', label: 'Content Analysis', icon: 'search' },
    { name: 'content_cleaning', label: 'Content Cleaning', icon: 'filter' },
    { name: 'markdown_conversion', label: 'Markdown Convert', icon: 'file-text' },
    { name: 'pattern_cache', label: 'Pattern Cache', icon: 'database' },
    { name: 'semantic_classification', label: 'Classification', icon: 'tag' },
    { name: 'prompt_construction', label: 'Prompt Build', icon: 'edit' },
    { name: 'llm_execution', label: 'LLM Execution', icon: 'cpu' },
    { name: 'json_repair', label: 'JSON Repair', icon: 'tool' },
    { name: 'post_processing', label: 'Post-Process', icon: 'settings' },
    { name: 'validation', label: 'Validation', icon: 'check-circle' },
    { name: 'quality_assessment', label: 'Quality Check', icon: 'bar-chart' },
    { name: 'final_output', label: 'Final Output', icon: 'check' }
] as const;

export type StageName = typeof PIPELINE_STAGES[number]['name'];

export function getStageInfo(stageName: string) {
    return PIPELINE_STAGES.find(s => s.name === stageName) || { name: stageName, label: stageName, icon: 'circle' };
}

export function getQualityColor(level: string): string {
    switch (level?.toUpperCase()) {
        case 'EXCELLENT': return 'text-green-600';
        case 'GOOD': return 'text-blue-600';
        case 'ACCEPTABLE': return 'text-yellow-600';
        case 'POOR': return 'text-orange-600';
        case 'FAILED': return 'text-red-600';
        default: return 'text-gray-600';
    }
}

export function getQualityBgColor(level: string): string {
    switch (level?.toUpperCase()) {
        case 'EXCELLENT': return 'bg-green-100';
        case 'GOOD': return 'bg-blue-100';
        case 'ACCEPTABLE': return 'bg-yellow-100';
        case 'POOR': return 'bg-orange-100';
        case 'FAILED': return 'bg-red-100';
        default: return 'bg-gray-100';
    }
}
