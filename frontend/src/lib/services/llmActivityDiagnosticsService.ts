/**
 * Frontend client for `/api/llm/activity/diagnostics`.
 *
 * Backs both the diagnostic overlay on `/admin/llm/activity` and the
 * DLQ admin page at `/admin/llm/activity/dlq`. All endpoints are
 * admin-only — the page guards take care of routing, this service
 * just calls the JSON API.
 */

import { apiService } from './apiService';
import type { ApiResponse } from './apiService';

export interface DiagnosticsConsumer {
	name: string;
	pendingCount: number;
	idleMs: number | null;
}

export interface DiagnosticsStream {
	length: number;
	dlqLength: number;
	pendingTotal: number;
	oldestPendingMs: number | null;
	consumers: DiagnosticsConsumer[];
}

export interface DiagnosticsState {
	serverSlotCount: number;
	inflightCount: number;
	recentRingCount: number;
	idempotencyWindowCount: number;
	completionLogCount: number;
	topologyCount: number;
}

export interface DiagnosticsConsumerProbe {
	consumerName: string;
	mainLoopRunning: boolean;
	lastTopologySeedAtUtc: string | null;
	lastTopologyServerCount: number;
	rollupPendingCount: number;
	lastHousekeepingError: string | null;
}

export interface DiagnosticsHub {
	allSubscribers: number;
	serverSubscribers: number;
	callerSubscribers: number;
	anySubscribers: boolean;
}

export interface DiagnosticsDlqEntry {
	streamId: string;
	eventId: string | null;
	kind: string | null;
	occurredAt: string | null;
	reason: string | null;
}

export interface LlmActivityDiagnostics {
	stream: DiagnosticsStream;
	state: DiagnosticsState;
	consumer: DiagnosticsConsumerProbe;
	hub: DiagnosticsHub;
	dlqTail: DiagnosticsDlqEntry[];
	asOfUtc: string;
}

export interface SynthEnvelopeRequest {
	kind: string;
	eventId?: string;
	requestId?: string;
	serverId?: number;
	occurredAt?: string;
	payload?: Record<string, unknown>;
}

export const llmActivityDiagnosticsService = {
	async get(): Promise<ApiResponse<LlmActivityDiagnostics>> {
		return apiService.get<LlmActivityDiagnostics>('/api/llm/activity/diagnostics');
	},

	async replayDlq(streamId: string): Promise<ApiResponse<{ replayed: boolean; streamId: string }>> {
		return apiService.post(
			`/api/llm/activity/diagnostics/dlq/${encodeURIComponent(streamId)}/replay`,
			{}
		);
	},

	async dropDlq(streamId: string): Promise<ApiResponse<void>> {
		return apiService.delete(`/api/llm/activity/diagnostics/dlq/${encodeURIComponent(streamId)}`);
	},

	async synth(req: SynthEnvelopeRequest): Promise<ApiResponse<{ streamId: string; eventId: string }>> {
		return apiService.post('/api/llm/activity/diagnostics/synth', req);
	},

	/**
	 * Fire a complete queued → started → completed lifecycle. Useful from
	 * the overlay "Inject lifecycle" button to prove the full pipeline.
	 */
	async synthLifecycle(serverId: number, caller = 'Diagnostics.Probe'): Promise<{ requestId: string; ok: boolean }> {
		const requestId = `synth-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
		const queue = await this.synth({
			kind: 'request_queued',
			requestId,
			serverId,
			payload: { caller, op: 'generate', capability: 'completion', priority: 'normal', model_hint: 'synth' }
		});
		if (!queue.success) return { requestId, ok: false };
		const started = await this.synth({
			kind: 'request_started',
			requestId,
			serverId,
			payload: { model: 'synth-model', prompt_preview: '(synthetic)' }
		});
		if (!started.success) return { requestId, ok: false };
		const completed = await this.synth({
			kind: 'request_completed',
			requestId,
			serverId,
			payload: {
				success: true,
				total_ms: 250,
				queue_wait_ms: 5,
				prompt_tokens: 12,
				completion_tokens: 8,
				total_tokens: 20,
				caller
			}
		});
		return { requestId, ok: completed.success };
	}
};
