// Model Comparison Lab — frontend types mirroring DTOs/ModelLab/ModelLabDtos.cs

export interface ModelLabSourceRef {
    sourceType: 'capture' | 'fixture';
    captureId?: number;
    fixtureKey?: string;
    templateKey: string;
}

export interface ModelLabModelRef {
    providerId: number;
    modelId: string;
    serverId?: number;
    label?: string;
}

export interface ModelLabRunRequest {
    source: ModelLabSourceRef;
    models: ModelLabModelRef[];
    groundTruth?: Record<string, unknown>;
    notes?: string;
    batchId?: number;
}

export interface ModelLabRunStartResponse {
    runId: number;
    runGuid: string;
    status: string;
    message: string;
}

export interface FieldScore {
    fieldName: string;
    extractedValue: unknown;
    expectedValue: unknown;
    matched: boolean;
    isCritical: boolean;
    toleranceUsed: number | null;
    comparisonMode: string;
}

export interface ModelLabTelemetry {
    modelUsed?: string | null;
    serverUrl?: string | null;
    promptTokens?: number | null;
    completionTokens?: number | null;
    latencyMs?: number | null;
    llmLatencyMs?: number | null;
    queueWaitMs?: number | null;
    estimatedCostUsd?: number | null;
    budgetSnapshot?: Record<string, unknown> | null;
}

export interface ModelLabAggregateScore {
    fieldsChecked: number;
    fieldsPassed: number;
    fieldsFailed: number;
    criticalFailures: number;
    criticalTotal: number;
    criticalMatchPct: number;
    totalMatchPct: number;
    weightedAccuracyPct: number;
    completenessPct: number;
    jsonValidity: boolean;
}

export interface ModelLabResult {
    id: number;
    providerId: number | null;
    serverId: number | null;
    modelId: string;
    label: string | null;
    ordinal: number;
    startedAt: string;
    completedAt: string | null;
    success: boolean;
    error: string | null;
    errorKind: string | null;
    extractedData: Record<string, unknown> | null;
    fieldScores: FieldScore[];
    aggregateScore: ModelLabAggregateScore | null;
    telemetry: ModelLabTelemetry | null;
    qualityScore: number | null;
}

export interface ModelLabRun {
    id: number;
    runGuid: string;
    createdAt: string;
    createdByUserId: string | null;
    sourceType: string;
    domReplayCaptureId: number | null;
    fixtureKey: string | null;
    templateKey: string;
    sourceUrl: string | null;
    sourceHash: string | null;
    groundTruth: Record<string, unknown> | null;
    status: string;
    durationMs: number | null;
    notes: string | null;
    warnings: string[];
    winners: Record<string, string> | null;
    results: ModelLabResult[];
    batchId: number | null;
}

export interface ModelLabRunListItem {
    id: number;
    runGuid: string;
    createdAt: string;
    sourceType: string;
    sourceLabel: string | null;
    templateKey: string;
    status: string;
    durationMs: number | null;
    modelCount: number;
    bestAccuracyPct: number | null;
    bestModelId: string | null;
}

export interface ModelLabLeaderboardRow {
    modelId: string;
    providerId: number | null;
    providerName: string | null;
    runCount: number;
    avgAccuracyPct: number;
    avgCriticalAccuracyPct: number;
    avgCompletenessPct: number;
    avgLatencyMs: number;
    avgCostUsd: number;
    weightedScore: number;
}

export interface ModelLabSourceCapture {
    captureId: number;
    url: string | null;
    domain: string | null;
    pageTitle: string | null;
    capturedAt: string;
    thumbnailBase64: string | null;
    sizeBytes: number;
    hasPromotedFixture: boolean;
}

export interface ModelLabSourceFixture {
    site: string;
    name: string;
    key: string;
    url: string | null;
    hasGroundTruth: boolean;
    notes: string | null;
}

export interface ModelLabModelOption {
    providerId: number;
    providerName: string;
    providerType: string;
    serverId: number | null;
    serverName: string | null;
    modelTag: string | null;
    modelId: string;
    displayName: string | null;
    contextWindow: number | null;
    inputCostPer1k: number | null;
    outputCostPer1k: number | null;
    capabilities: string[];
}

export interface ModelLabBatchRequest {
    fixtureKeys: string[];
    models: ModelLabModelRef[];
    templateKey: string;
    notes?: string;
}

export interface ModelLabBatchStartResponse {
    batchId: number;
    totalRuns: number;
    runIds: number[];
    message: string;
}

export interface ModelLabBatchCell {
    fixtureKey: string;
    modelId: string;
    runId: number | null;
    resultId: number | null;
    status: string;
    weightedAccuracyPct: number | null;
    criticalAccuracyPct: number | null;
    completenessPct: number | null;
    latencyMs: number | null;
    costUsd: number | null;
}

export interface ModelLabBatch {
    batchId: number;
    createdAt: string;
    templateKey: string;
    fixtureKeys: string[];
    modelIds: string[];
    cells: ModelLabBatchCell[];
    completedRuns: number;
    totalRuns: number;
}

// SignalR progress event payloads (from ScraperHub)
export interface ModelLabRunStartedEvent {
    runId: number;
    runGuid: string;
    source: ModelLabSourceRef;
    models: ModelLabModelRef[];
}

export interface ModelLabRunCompleteEvent {
    runId: number;
    runGuid: string;
    status: string;
    winners?: Record<string, string>;
}
