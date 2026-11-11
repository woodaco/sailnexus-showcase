/**
 * Live LLM activity store.
 *
 * Subscribes to /llmActivityHub. Hydrates from /api/llm/activity/snapshot
 * on connect, then applies every ActivityEvent that flows through the hub.
 * On disconnect/reconnect it calls /api/llm/activity/replay to fill the gap.
 *
 * Exposes:
 *   - servers              Map<serverId, ServerActivity>
 *   - inflight             Map<requestId, InflightRequest>
 *   - recent               ring buffer of the last 200 events
 *   - aggregates           60 s rolling totals (active, queue depth, tps, …)
 *   - connected            hub connection state
 *   - lastEventAt          ms-since-epoch of the most recent applied event
 *   - authFailed           true if snapshot fetch / hub start returned 401/403
 *
 * Consumers:
 *   - LlmGlobalIndicator   (top-bar HUD)
 *   - /admin/llm/activity  (full activity dashboard)
 *
 * Admin-only — the hub itself enforces auth, but start() is also a no-op
 * for non-admins so non-admin code can call it without caring.
 */

import * as signalR from '@microsoft/signalr';
import { SvelteMap } from 'svelte/reactivity';
import { authStore } from '$lib/stores/authStore.svelte';
import { apiService } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';
import {
	HubPaths,
	LlmActivityEventKinds,
	LlmActivityHubMethods,
	type LlmActivityEventKind
} from '$lib/constants/signalr';

const log = {
	debug: (msg: string, ctx?: unknown) =>
		logger.debug(`[llmActivity] ${msg}`, ctx as Record<string, unknown> | undefined),
	info: (msg: string, ctx?: unknown) =>
		logger.info(`[llmActivity] ${msg}`, ctx as Record<string, unknown> | undefined),
	warn: (msg: string, ctx?: unknown) =>
		logger.warn(`[llmActivity] ${msg}`, ctx as Record<string, unknown> | undefined),
	error: (msg: string, ctx?: unknown) =>
		logger.error(`[llmActivity] ${msg}`, ctx as Record<string, unknown> | undefined)
};

// ── wire types (mirror C# DTOs) ─────────────────────────────────────

export interface ActivityEvent<TPayload = unknown> {
	version: string;
	eventId: string;
	timestampNs: number;
	occurredAt: string;
	kind: LlmActivityEventKind;
	serverId: number | null;
	requestId: string | null;
	payload: TPayload;
}

export interface ServerDescriptor {
	serverId: number;
	name: string;
	url: string;
	serverType: string;
	loadedModels: string | null;
}

export interface InflightRequest {
	requestId: string;
	serverId: number | null;
	caller: string | null;
	op: string | null;
	capability: string | null;
	priority: string | null;
	model: string | null;
	promptPreview: string | null;
	queuedAtUtc: string;
	startedAtUtc: string | null;
	firstTokenAtUtc: string | null;
	outputTokens: number;
	thinkingTokens: number;
	lastTpsInst: number;
}

export interface ServerActivity {
	serverId: number;
	name: string;
	loadedModels: string | null;
	health: string;
	queueDepth: number;
	activeCount: number;
	cpuPct: number | null;
	memPct: number | null;
	gpuPct: number | null;
	vramMb: number | null;
	circuitOpen: boolean;
	inflight: InflightRequest[];
	recent: ActivityEvent[];
}

export interface ActivityAggregates {
	activeRequests: number;
	queueDepth: number;
	tokensPerSecond: number;
	requestsLast60s: number;
	failuresLast60s: number;
	asOfUtc: string;
}

export interface ActivityTopology {
	servers: ServerDescriptor[];
	aggregates: ActivityAggregates;
	asOfUtc: string;
}

export interface ActivitySnapshot {
	servers: ServerActivity[];
	allInflight: InflightRequest[];
	recentEvents: ActivityEvent[];
	aggregates: ActivityAggregates;
	asOfUtc: string;
}

// ── constants ───────────────────────────────────────────────────────

const RECENT_RING_SIZE = 200;
const PER_SERVER_RING_SIZE = 50;

function emptyAggregates(): ActivityAggregates {
	return {
		activeRequests: 0,
		queueDepth: 0,
		tokensPerSecond: 0,
		requestsLast60s: 0,
		failuresLast60s: 0,
		asOfUtc: new Date(0).toISOString()
	};
}

// ── store ───────────────────────────────────────────────────────────

function createLlmActivityStore() {
	// SvelteMap (not $state(new Map())) — only SvelteMap proxies .set/.delete/.clear
	// mutations so $derived consumers reading .size, .get(k), or iterating .keys()/
	// .values() actually re-run when the Map changes. The plain-Map form ships state
	// into the runtime but skips mutation tracking, leaving server cards stuck on
	// the empty state forever.
	const servers = new SvelteMap<number, ServerActivity>();
	const inflight = new SvelteMap<string, InflightRequest>();
	let recent = $state<ActivityEvent[]>([]);
	let aggregates = $state<ActivityAggregates>(emptyAggregates());
	let topology = $state<ServerDescriptor[]>([]);
	let connected = $state<boolean>(false);
	let lastEventAt = $state<number>(0);
	let authFailed = $state<boolean>(false);
	let lastError = $state<string | null>(null);

	let connection: signalR.HubConnection | null = null;
	let starting = false;
	let lastSeenTimestampNs = 0;

	// ── derived ─────────────────────────────────────────────────

	const activeRequestsLive = $derived(inflight.size);
	const totalTpsLive = $derived.by(() => {
		let s = 0;
		for (const r of inflight.values()) s += r.lastTpsInst;
		return s;
	});

	// ── event application ───────────────────────────────────────

	function pushGlobalRing(event: ActivityEvent): void {
		recent = recent.length >= RECENT_RING_SIZE
			? [...recent.slice(recent.length - RECENT_RING_SIZE + 1), event]
			: [...recent, event];
	}

	function getOrCreateServer(serverId: number): ServerActivity {
		let s = servers.get(serverId);
		if (!s) {
			s = {
				serverId,
				name: `server:${serverId}`,
				loadedModels: null,
				health: 'Unknown',
				queueDepth: 0,
				activeCount: 0,
				cpuPct: null,
				memPct: null,
				gpuPct: null,
				vramMb: null,
				circuitOpen: false,
				inflight: [],
				recent: []
			};
			servers.set(serverId, s);
		}
		return s;
	}

	function pushServerRing(serverId: number, event: ActivityEvent): void {
		const s = getOrCreateServer(serverId);
		s.recent = s.recent.length >= PER_SERVER_RING_SIZE
			? [...s.recent.slice(s.recent.length - PER_SERVER_RING_SIZE + 1), event]
			: [...s.recent, event];
		servers.set(serverId, s);
	}

	function syncServerInflight(serverId: number): void {
		const s = servers.get(serverId);
		if (!s) return;
		s.inflight = Array.from(inflight.values()).filter((r) => r.serverId === serverId);
		servers.set(serverId, s);
	}

	function applyEvent(event: ActivityEvent): void {
		lastEventAt = Date.now();
		if (event.timestampNs > lastSeenTimestampNs) lastSeenTimestampNs = event.timestampNs;
		pushGlobalRing(event);
		if (typeof event.serverId === 'number') {
			pushServerRing(event.serverId, event);
		}

		const p = (event.payload ?? {}) as Record<string, unknown>;
		const num = (k: string): number | null => (typeof p[k] === 'number' ? (p[k] as number) : null);
		const str = (k: string): string | null => (typeof p[k] === 'string' ? (p[k] as string) : null);

		switch (event.kind) {
			case LlmActivityEventKinds.RequestQueued: {
				if (!event.requestId) break;
				inflight.set(event.requestId, {
					requestId: event.requestId,
					serverId: event.serverId,
					caller: str('caller'),
					op: str('op'),
					capability: str('capability'),
					priority: str('priority'),
					model: str('model_hint'),
					promptPreview: null,
					queuedAtUtc: event.occurredAt,
					startedAtUtc: null,
					firstTokenAtUtc: null,
					outputTokens: 0,
					thinkingTokens: 0,
					lastTpsInst: 0
				});
				break;
			}
			case LlmActivityEventKinds.RequestChosen: {
				if (!event.requestId) break;
				const r = inflight.get(event.requestId);
				if (r) {
					r.serverId = event.serverId ?? r.serverId;
					inflight.set(event.requestId, r);
				}
				if (typeof event.serverId === 'number') syncServerInflight(event.serverId);
				break;
			}
			case LlmActivityEventKinds.RequestStarted: {
				if (!event.requestId) break;
				const r =
					inflight.get(event.requestId) ?? {
						requestId: event.requestId,
						serverId: event.serverId,
						caller: null,
						op: null,
						capability: null,
						priority: null,
						model: str('model'),
						promptPreview: str('prompt_preview'),
						queuedAtUtc: event.occurredAt,
						startedAtUtc: null,
						firstTokenAtUtc: null,
						outputTokens: 0,
						thinkingTokens: 0,
						lastTpsInst: 0
					};
				r.serverId = event.serverId ?? r.serverId;
				r.model = str('model') ?? r.model;
				r.promptPreview = str('prompt_preview') ?? r.promptPreview;
				r.startedAtUtc = event.occurredAt;
				inflight.set(event.requestId, r);
				if (typeof event.serverId === 'number') {
					const s = getOrCreateServer(event.serverId);
					s.activeCount = Math.max(s.activeCount + 1, 1);
					servers.set(event.serverId, s);
					syncServerInflight(event.serverId);
				}
				break;
			}
			case LlmActivityEventKinds.TokenChunk: {
				if (!event.requestId) break;
				const r = inflight.get(event.requestId);
				if (!r) break;
				const delta = num('delta') ?? 0;
				const phase = str('phase') ?? 'output';
				const tps = num('tps_inst') ?? 0;
				if (phase === 'thinking') r.thinkingTokens += delta;
				else r.outputTokens += delta;
				if (r.firstTokenAtUtc === null) r.firstTokenAtUtc = event.occurredAt;
				r.lastTpsInst = tps;
				inflight.set(event.requestId, r);
				if (typeof r.serverId === 'number') syncServerInflight(r.serverId);
				break;
			}
			case LlmActivityEventKinds.RequestCompleted:
			case LlmActivityEventKinds.RequestFailed:
			case LlmActivityEventKinds.RequestCancelled: {
				if (!event.requestId) break;
				const r = inflight.get(event.requestId);
				inflight.delete(event.requestId);
				const sid = r?.serverId ?? event.serverId;
				if (typeof sid === 'number') {
					const s = getOrCreateServer(sid);
					s.activeCount = Math.max(s.activeCount - 1, 0);
					servers.set(sid, s);
					syncServerInflight(sid);
				}
				break;
			}
			case LlmActivityEventKinds.ServerLoadUpdate: {
				if (typeof event.serverId !== 'number') break;
				const s = getOrCreateServer(event.serverId);
				const qd = num('queue_depth');
				if (qd !== null) s.queueDepth = qd;
				// NOTE: active count is NOT touched here. The server's
				// in-flight set is the single source of truth for it,
				// and ApplyStarted/ApplyCompleted maintain the counter.
				// Health-probe gauges shouldn't clobber lifecycle state.
				s.cpuPct = num('cpu_pct');
				s.memPct = num('mem_pct');
				s.gpuPct = num('gpu_pct');
				s.vramMb = num('vram_mb');
				servers.set(event.serverId, s);
				break;
			}
			case LlmActivityEventKinds.ServerStateChanged: {
				if (typeof event.serverId !== 'number') break;
				const s = getOrCreateServer(event.serverId);
				s.health = str('to') ?? s.health;
				servers.set(event.serverId, s);
				break;
			}
			case LlmActivityEventKinds.CircuitTripped:
			case LlmActivityEventKinds.CircuitClosed: {
				if (typeof event.serverId !== 'number') break;
				const s = getOrCreateServer(event.serverId);
				s.circuitOpen = event.kind === LlmActivityEventKinds.CircuitTripped;
				servers.set(event.serverId, s);
				break;
			}
		}
	}

	function applyTopology(t: ActivityTopology): void {
		topology = t.servers ?? [];
		for (const desc of t.servers ?? []) {
			const s = getOrCreateServer(desc.serverId);
			s.name = desc.name;
			s.loadedModels = desc.loadedModels;
			servers.set(desc.serverId, s);
		}
		if (t.aggregates) aggregates = t.aggregates;
	}

	function applySnapshot(snap: ActivitySnapshot): void {
		servers.clear();
		inflight.clear();
		recent = [];
		lastSeenTimestampNs = 0;
		for (const s of snap.servers) {
			servers.set(s.serverId, s);
			for (const r of s.inflight) inflight.set(r.requestId, r);
		}
		for (const r of snap.allInflight) inflight.set(r.requestId, r);
		recent = snap.recentEvents.slice(-RECENT_RING_SIZE);
		for (const e of recent) {
			if (e.timestampNs > lastSeenTimestampNs) lastSeenTimestampNs = e.timestampNs;
		}
		aggregates = snap.aggregates;
		lastEventAt = Date.now();
	}

	// ── connection ──────────────────────────────────────────────

	async function start(): Promise<() => void> {
		if (typeof window === 'undefined') return () => {};
		if (!authStore.isAdmin?.()) {
			log.debug('non-admin — LLM activity stream not started');
			return () => {};
		}
		if (!authStore.token) {
			authFailed = true;
			lastError = 'no auth token';
			return () => {};
		}
		if (connection || starting) return stop;
		starting = true;
		authFailed = false;
		lastError = null;

		try {
			// Cold-start hydration before live listener attaches.
			const snapResp = await apiService.get<ActivitySnapshot>('/api/llm/activity/snapshot');
			if (snapResp.success && snapResp.data) {
				applySnapshot(snapResp.data);
			} else if (!snapResp.success) {
				const status = (snapResp as { status?: number }).status;
				if (status === 401 || status === 403) {
					authFailed = true;
					lastError = `snapshot ${status}`;
					return () => {};
				}
				lastError = `snapshot fetch failed`;
			}

			const baseUrl = window.location.origin;
			const hub = new signalR.HubConnectionBuilder()
				.withUrl(`${baseUrl}${HubPaths.LlmActivity}`, {
					accessTokenFactory: () => authStore.token || '',
					transport:
						signalR.HttpTransportType.WebSockets |
						signalR.HttpTransportType.ServerSentEvents |
						signalR.HttpTransportType.LongPolling,
					timeout: 15000,
					withCredentials: false
				})
				.withAutomaticReconnect([0, 2000, 10000, 30000])
				.configureLogging(signalR.LogLevel.Critical)
				.build();

			hub.on(LlmActivityHubMethods.ActivityEvent, (evt: ActivityEvent) => {
				try {
					applyEvent(evt);
				} catch (err) {
					log.debug('applyEvent failed', { err });
				}
			});

			hub.on(LlmActivityHubMethods.RoutingTopology, (t: ActivityTopology) => {
				try {
					applyTopology(t);
				} catch (err) {
					log.debug('applyTopology failed', { err });
				}
			});

			hub.on(LlmActivityHubMethods.AggregatesUpdate, (agg: ActivityAggregates) => {
				aggregates = agg;
			});

			hub.onreconnecting(() => {
				connected = false;
			});

			hub.onreconnected(async () => {
				connected = true;
				try {
					await hub.invoke(LlmActivityHubMethods.SubscribeAll);
				} catch (err) {
					log.debug('SubscribeAll after reconnect failed', { err });
				}
				// Fill the gap between drop and reconnect.
				await replayGap();
			});

			hub.onclose(() => {
				connected = false;
			});

			await hub.start();
			connected = true;
			connection = hub;

			try {
				await hub.invoke(LlmActivityHubMethods.SubscribeAll);
			} catch (err) {
				log.debug('SubscribeAll failed', { err });
			}

			log.debug('LLM activity stream started');
		} catch (err) {
			lastError = err instanceof Error ? err.message : 'start failed';
			log.warn('Failed to start LLM activity stream', { err });
		} finally {
			starting = false;
		}

		return stop;
	}

	async function stop(): Promise<void> {
		if (!connection) return;
		try {
			await connection.invoke(LlmActivityHubMethods.UnsubscribeAll).catch(() => {});
			await connection.stop();
		} catch (err) {
			log.debug('LLM activity stream stop failed', { err });
		}
		connection = null;
		connected = false;
	}

	async function replayGap(): Promise<void> {
		if (lastSeenTimestampNs <= 0) return;
		try {
			const resp = await apiService.get<ActivityEvent[]>(
				`/api/llm/activity/replay?sinceMonotonicNs=${lastSeenTimestampNs}&limit=500`
			);
			if (resp.success && Array.isArray(resp.data)) {
				for (const e of resp.data) {
					// applyEvent's idempotency relies on the C# state having
					// already seen the event id — the JS store has its own
					// timestampNs guard via lastSeenTimestampNs to skip
					// already-applied ones. Anything strictly greater than
					// lastSeenTimestampNs is fresh.
					if (e.timestampNs > lastSeenTimestampNs) applyEvent(e);
				}
			}
		} catch (err) {
			log.debug('replayGap failed', { err });
		}
	}

	async function cancelRequest(requestId: string): Promise<{ ok: boolean; error?: string }> {
		try {
			const resp = await apiService.post(
				`/api/llm/activity/cancel/${encodeURIComponent(requestId)}`,
				{}
			);
			if (resp.success) return { ok: true };
			return { ok: false, error: (resp as { error?: string }).error ?? 'cancel failed' };
		} catch (err) {
			log.warn('cancel request failed', { err, requestId });
			return { ok: false, error: err instanceof Error ? err.message : 'cancel failed' };
		}
	}

	async function subscribeServer(serverId: number): Promise<void> {
		if (!connection) return;
		try {
			await connection.invoke(LlmActivityHubMethods.SubscribeServer, serverId);
		} catch (err) {
			log.debug('SubscribeServer failed', { err, serverId });
		}
	}

	async function subscribeCaller(caller: string): Promise<void> {
		if (!connection) return;
		try {
			await connection.invoke(LlmActivityHubMethods.SubscribeCaller, caller);
		} catch (err) {
			log.debug('SubscribeCaller failed', { err, caller });
		}
	}

	return {
		// state
		get servers() {
			return servers;
		},
		get inflight() {
			return inflight;
		},
		get recent() {
			return recent;
		},
		get aggregates() {
			return aggregates;
		},
		get topology() {
			return topology;
		},
		get connected() {
			return connected;
		},
		get lastEventAt() {
			return lastEventAt;
		},
		get authFailed() {
			return authFailed;
		},
		get lastError() {
			return lastError;
		},
		get activeRequestsLive() {
			return activeRequestsLive;
		},
		get totalTpsLive() {
			return totalTpsLive;
		},
		// commands
		start,
		stop,
		cancelRequest,
		subscribeServer,
		subscribeCaller
	};
}

export const llmActivity = createLlmActivityStore();
export type LlmActivityStore = typeof llmActivity;
