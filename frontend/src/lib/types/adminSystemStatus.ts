// Mirror of SailNexus.DTOs.Admin.SystemStatus.SidebarSystemStatusDto.
// Hand-written until the backend type generator is extended to cover
// Admin DTOs; nullable sections match the backend contract that "source
// unavailable" returns null rather than a fake zero.

export enum SystemHealthLevel {
    Healthy = 0,
    Degraded = 1,
    Critical = 2,
}

export interface ScrapersSection {
    runningNow: number;
    enabledTotal: number;
    errorsLastHour: number;
}

export interface LlmSection {
    requests5m: number;
    errors5m: number;
    successRate5m: number;
    avgDurationMs5m: number;
}

export interface ManagedLlmSection {
    total: number;
    running: number;
    healthy: number;
}

export interface EnrichmentSection {
    running: number;
    failedLastHour: number;
    deadLetterCount: number;
}

export interface HangfireSection {
    enqueued: number;
    failed: number;
}

export interface ResourcesSection {
    backendCpuPercent: number;
    backendMemoryBytes: number;
    stackCpuPercent: number;
    stackMemoryBytes: number;
    unhealthyContainerCount: number | null;
}

export interface SidebarSystemStatus {
    collectedAtUtc: string;
    health: SystemHealthLevel;
    healthReason: string | null;
    scrapers: ScrapersSection | null;
    llm: LlmSection | null;
    managedLlm: ManagedLlmSection | null;
    enrichment: EnrichmentSection | null;
    hangfire: HangfireSection | null;
    resources: ResourcesSection | null;
}
