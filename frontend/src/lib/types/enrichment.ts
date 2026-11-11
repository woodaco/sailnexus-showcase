// Boat enrichment — type surface matching the rewritten .NET subsystem.
// Mirrors the server-side BoatEnrichmentJobDto / EnrichmentStatsDto contracts.

// The backend serializes these enums as strings (JsonStringEnumConverter),
// so the wire values are the C# member names — keep them in sync here.

export enum EnrichmentScope {
	SingleBoat = 'SingleBoat',
	Listing = 'Listing',
	Model = 'Model',
	Fleet = 'Fleet'
}

export enum EnrichmentStatus {
	Pending = 'Pending',
	Queued = 'Queued',
	Running = 'Running',
	AwaitingCallback = 'AwaitingCallback',
	AwaitingModeration = 'AwaitingModeration',
	Completed = 'Completed',
	Failed = 'Failed',
	DeadLettered = 'DeadLettered',
	Cancelled = 'Cancelled'
}

export enum EnrichmentPriority {
	Low = 'Low',
	Normal = 'Normal',
	High = 'High',
	Critical = 'Critical'
}

export enum EnrichmentStage {
	SpecResolution = 'SpecResolution',
	PerformanceRatios = 'PerformanceRatios',
	Description = 'Description',
	Validation = 'Validation',
	Persistence = 'Persistence'
}

export enum ModerationStatus {
	Pending = 'Pending',
	Approved = 'Approved',
	Rejected = 'Rejected',
	AutoApproved = 'AutoApproved'
}

export interface BoatEnrichmentJobDto {
	id: number;
	scope: EnrichmentScope;
	boatId?: number;
	boatListingId?: number;
	make?: string;
	model?: string;
	year?: number;
	parentJobId?: number;
	status: EnrichmentStatus;
	priority: EnrichmentPriority;
	currentStage?: EnrichmentStage;
	moderation?: ModerationStatus;
	moderatedByUserId?: string;
	moderationNotes?: string;
	createdUtc: string;
	startedUtc?: string;
	completedUtc?: string;
	attemptCount: number;
	maxAttempts: number;
	failureReason?: string;
	isRetryable: boolean;
	selectedMatchId?: number;
	correlationId?: string;
	matchCount: number;
}

export interface StartEnrichmentRunRequest {
	scope: EnrichmentScope;
	make?: string;
	model?: string;
	year?: number;
	boatId?: number;
	boatListingId?: number;
	priority: EnrichmentPriority;
	forceRefresh: boolean;
}

export interface EnrichmentJobFilter {
	scope?: EnrichmentScope;
	status?: EnrichmentStatus;
	moderation?: ModerationStatus;
	boatId?: number;
	boatListingId?: number;
	from?: string;
	to?: string;
	page: number;
	pageSize: number;
}

export interface EnrichmentJobStatusEvent {
	jobId: number;
	scope: EnrichmentScope;
	status: EnrichmentStatus;
	stage?: EnrichmentStage;
	moderation?: ModerationStatus;
	boatId?: number;
	boatListingId?: number;
	failureReason?: string;
	timestampUtc: string;
}

export interface EnrichmentStatsDto {
	from: string;
	to: string;
	totalJobs: number;
	byStatus: Record<EnrichmentStatus, number>;
	byScope: Record<EnrichmentScope, number>;
	successRate: number;
	averageDurationSeconds: number;
	deadLetterCount: number;
}

export type { PagedResult } from './common';

// W4-4 — DLQ viewer slim row. The full job (with matches + moderation notes)
// is fetched on demand via GET /api/boatenrichment/jobs/{id} — the list
// endpoint intentionally elides those fields so it can be polled cheaply.
export interface DlqJobDto {
	id: number;
	scope: EnrichmentScope;
	boatId?: number;
	boatListingId?: number;
	make?: string;
	model?: string;
	year?: number;
	parentJobId?: number;
	priority: EnrichmentPriority;
	currentStage?: EnrichmentStage;
	createdUtc: string;
	startedUtc?: string;
	completedUtc?: string;
	attemptCount: number;
	maxAttempts: number;
	failureReason?: string;
}

export interface DlqReplayResultDto {
	jobId: number;
	status: EnrichmentStatus;
	attemptCount: number;
	message: string;
}

export interface ApproveEnrichmentMatchRequest {
	matchId: number;
	notes?: string;
}

export interface RejectEnrichmentJobRequest {
	reason: string;
}

// Labels for rendering enum values in the admin UI.

export const EnrichmentScopeLabel: Record<EnrichmentScope, string> = {
	[EnrichmentScope.SingleBoat]: 'Single Boat',
	[EnrichmentScope.Listing]: 'Listing',
	[EnrichmentScope.Model]: 'Model',
	[EnrichmentScope.Fleet]: 'Fleet'
};

export const EnrichmentStatusLabel: Record<EnrichmentStatus, string> = {
	[EnrichmentStatus.Pending]: 'Pending',
	[EnrichmentStatus.Queued]: 'Queued',
	[EnrichmentStatus.Running]: 'Running',
	[EnrichmentStatus.AwaitingCallback]: 'Awaiting Callback',
	[EnrichmentStatus.AwaitingModeration]: 'Awaiting Moderation',
	[EnrichmentStatus.Completed]: 'Completed',
	[EnrichmentStatus.Failed]: 'Failed',
	[EnrichmentStatus.DeadLettered]: 'Dead-lettered',
	[EnrichmentStatus.Cancelled]: 'Cancelled'
};

export const EnrichmentPriorityLabel: Record<EnrichmentPriority, string> = {
	[EnrichmentPriority.Low]: 'Low',
	[EnrichmentPriority.Normal]: 'Normal',
	[EnrichmentPriority.High]: 'High',
	[EnrichmentPriority.Critical]: 'Critical'
};

export const EnrichmentStageLabel: Record<EnrichmentStage, string> = {
	[EnrichmentStage.SpecResolution]: 'Spec Resolution',
	[EnrichmentStage.PerformanceRatios]: 'Performance Ratios',
	[EnrichmentStage.Description]: 'Description',
	[EnrichmentStage.Validation]: 'Validation',
	[EnrichmentStage.Persistence]: 'Persistence'
};

export const ModerationStatusLabel: Record<ModerationStatus, string> = {
	[ModerationStatus.Pending]: 'Pending',
	[ModerationStatus.Approved]: 'Approved',
	[ModerationStatus.Rejected]: 'Rejected',
	[ModerationStatus.AutoApproved]: 'Auto-approved'
};

export const ENRICHMENT_STAGE_ORDER: EnrichmentStage[] = [
	EnrichmentStage.SpecResolution,
	EnrichmentStage.PerformanceRatios,
	EnrichmentStage.Description,
	EnrichmentStage.Validation,
	EnrichmentStage.Persistence
];
