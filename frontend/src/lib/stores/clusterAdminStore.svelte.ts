import {
	activateAnalysis,
	compareAnalyses,
	discardAnalysis,
	getCluster,
	getClusterHealth,
	getClusterInsights,
	getClusterLineage,
	getClusterMembers,
	getClusterOverview,
	getClusterQuality,
	listAnalyses,
	listClusters,
	listMaintenanceRuns,
	markClusterItemOutlier,
	mergeCluster,
	moveClusterItems,
	recomputeClusterCentroid,
	relabelCluster,
	runReconcile,
	runReindex,
	splitCluster,
	suggestClusterLabel,
	type ClusterLabelSuggestionsResponse,
	type MaintenanceRunDto,
	type MoveItemsResult,
	type RelabelRequest,
	type ResyncResult,
	type SplitRequest,
	type SplitResult
} from '$lib/services/clusterAdminService';
import type {
	AnalysisDiffDto,
	AnalysisSummaryDto,
	ClusterDetailDto,
	ClusterHealthDto,
	ClusterInsightsDto,
	ClusterLineageDto,
	ClusterListQuery,
	ClusterMemberDto,
	ClusterOverviewDto,
	ClusterQualityDto,
	ClusterSummaryDto,
	MemberListQuery,
	PagedClusterResult
} from '$lib/types/clusterAdmin';
import { defaultClusterListQuery, defaultMemberListQuery } from '$lib/types/clusterAdmin';
import { logger } from '$lib/utils/logger';
import { signalrService } from '$lib/services/signalrService.svelte';
import { SemanticIntelligenceHubMethods } from '$lib/constants/signalr';
import * as signalR from '@microsoft/signalr';

const log = logger.scoped('ClusterAdminStore');

interface AsyncSlot<T> {
	data: T | null;
	loading: boolean;
	error: string | null;
}

function emptySlot<T>(): AsyncSlot<T> {
	return { data: null, loading: false, error: null };
}

interface ReclusterProgress {
	analysisId: string;
	percent: number;
	stage: string;
	message: string | null;
	finishedClusters: number | null;
	finishedSilhouette: number | null;
	startedAt: number;
	finishedAt: number | null;
}

interface ClusterAdminState {
	overview: AsyncSlot<ClusterOverviewDto>;
	list: AsyncSlot<PagedClusterResult<ClusterSummaryDto>> & { query: ClusterListQuery };
	detailKey: string | null;
	detail: AsyncSlot<ClusterDetailDto>;
	members: AsyncSlot<PagedClusterResult<ClusterMemberDto>> & { query: MemberListQuery };
	quality: AsyncSlot<ClusterQualityDto>;
	lineage: AsyncSlot<ClusterLineageDto>;
	insights: AsyncSlot<ClusterInsightsDto>;
	health: AsyncSlot<ClusterHealthDto>;
	analyses: AsyncSlot<PagedClusterResult<AnalysisSummaryDto>>;
	maintenanceRuns: AsyncSlot<MaintenanceRunDto[]>;
	maintenanceInFlight: boolean;
	reclusterProgress: ReclusterProgress | null;
}

class ClusterAdminStore {
	state = $state<ClusterAdminState>({
		overview: emptySlot(),
		list: { ...emptySlot(), query: defaultClusterListQuery() },
		detailKey: null,
		detail: emptySlot(),
		members: { ...emptySlot(), query: defaultMemberListQuery() },
		quality: emptySlot(),
		lineage: emptySlot(),
		insights: emptySlot(),
		health: emptySlot(),
		analyses: emptySlot(),
		maintenanceRuns: emptySlot(),
		maintenanceInFlight: false,
		reclusterProgress: null
	});

	private signalrInitialized = false;

	async loadOverview(): Promise<void> {
		await this.fetchInto(this.state.overview, () => getClusterOverview(), 'overview');
	}

	async loadList(query: Partial<ClusterListQuery> = {}): Promise<void> {
		this.state.list.query = { ...this.state.list.query, ...query };
		await this.fetchInto(this.state.list, () => listClusters(this.state.list.query), 'list');
	}

	async loadDetail(clusterKey: string): Promise<void> {
		this.state.detailKey = clusterKey;
		await this.fetchInto(this.state.detail, () => getCluster(clusterKey), 'detail');
	}

	async loadMembers(
		clusterKey: string,
		query: Partial<MemberListQuery> = {}
	): Promise<void> {
		this.state.members.query = { ...this.state.members.query, ...query };
		await this.fetchInto(
			this.state.members,
			() => getClusterMembers(clusterKey, this.state.members.query),
			'members'
		);
	}

	async loadQuality(clusterKey: string): Promise<void> {
		await this.fetchInto(this.state.quality, () => getClusterQuality(clusterKey), 'quality');
	}

	async loadLineage(clusterKey: string): Promise<void> {
		await this.fetchInto(this.state.lineage, () => getClusterLineage(clusterKey), 'lineage');
	}

	async loadInsights(clusterKey: string): Promise<void> {
		await this.fetchInto(this.state.insights, () => getClusterInsights(clusterKey), 'insights');
	}

	async loadHealth(): Promise<void> {
		await this.fetchInto(this.state.health, () => getClusterHealth(), 'health');
	}

	async loadAnalyses(page = 1, pageSize = 20): Promise<void> {
		await this.fetchInto(this.state.analyses, () => listAnalyses(page, pageSize), 'analyses');
	}

	async loadMaintenanceRuns(limit = 25): Promise<void> {
		await this.fetchInto(
			this.state.maintenanceRuns,
			() => listMaintenanceRuns(limit),
			'maintenanceRuns'
		);
	}

	async runReconcile(notes?: string): Promise<MaintenanceRunDto> {
		this.state.maintenanceInFlight = true;
		try {
			const run = await runReconcile(notes);
			// Refresh the runs list + health card so the new run + updated
			// LastReconcileAt land in the UI without a manual reload.
			await Promise.all([this.loadMaintenanceRuns(), this.loadHealth()]);
			return run;
		} finally {
			this.state.maintenanceInFlight = false;
		}
	}

	async runReindex(scope: 'stale' | 'all', notes?: string): Promise<MaintenanceRunDto> {
		this.state.maintenanceInFlight = true;
		try {
			const run = await runReindex(scope, notes);
			await Promise.all([this.loadMaintenanceRuns(), this.loadHealth()]);
			return run;
		} finally {
			this.state.maintenanceInFlight = false;
		}
	}

	async activateAnalysis(analysisId: number): Promise<void> {
		await activateAnalysis(analysisId);
		await Promise.all([this.loadAnalyses(), this.loadOverview()]);
	}

	async discardAnalysis(analysisId: number): Promise<void> {
		await discardAnalysis(analysisId);
		await this.loadAnalyses();
	}

	async compareAnalyses(fromAnalysisId: number, toAnalysisId: number): Promise<AnalysisDiffDto> {
		return compareAnalyses(fromAnalysisId, toAnalysisId);
	}

	async suggestLabel(clusterKey: string): Promise<ClusterLabelSuggestionsResponse> {
		return suggestClusterLabel(clusterKey);
	}

	async split(clusterKey: string, request: SplitRequest): Promise<SplitResult> {
		const result = await splitCluster(clusterKey, request);
		// The source cluster is now gone; force a list refresh so the new
		// sub-cluster rows appear and the source disappears.
		await this.loadList();
		return result;
	}

	async recomputeCentroid(clusterKey: string): Promise<ResyncResult> {
		return recomputeClusterCentroid(clusterKey);
	}

	async mergeInto(sourceKey: string, intoClusterKey: string): Promise<void> {
		const survivor = await mergeCluster(sourceKey, intoClusterKey);
		this.state.detail.data = survivor;
		this.state.detailKey = survivor.summary.key;
		if (this.state.list.data) {
			this.state.list.data.items = this.state.list.data.items
				.filter((c) => c.key !== sourceKey)
				.map((c) =>
					c.key === survivor.summary.key
						? { ...c, size: survivor.summary.size }
						: c
				);
		}
	}

	async moveItems(
		sourceKey: string,
		itemIds: number[],
		targetClusterKey: string
	): Promise<MoveItemsResult> {
		const result = await moveClusterItems(sourceKey, itemIds, targetClusterKey);
		// Refresh the affected views.
		if (this.state.detailKey === sourceKey) {
			await Promise.all([
				this.loadDetail(sourceKey),
				this.loadMembers(sourceKey)
			]);
		}
		if (this.state.list.data) {
			this.state.list.data.items = this.state.list.data.items.map((c) => {
				if (c.key === sourceKey) return { ...c, size: result.sourceSizeAfter };
				if (c.key === targetClusterKey) return { ...c, size: result.targetSizeAfter };
				return c;
			});
		}
		return result;
	}

	async markItemOutlier(
		clusterKey: string,
		itemId: number,
		isOutlier: boolean
	): Promise<void> {
		await markClusterItemOutlier(clusterKey, itemId, isOutlier);
		const members = this.state.members.data;
		if (members) {
			const idx = members.items.findIndex((m) => m.id === itemId);
			if (idx >= 0) {
				members.items[idx] = { ...members.items[idx], isOutlier };
			}
		}
	}

	async relabel(clusterKey: string, request: RelabelRequest): Promise<void> {
		const updated = await relabelCluster(clusterKey, request);
		this.state.detail.data = updated;
		// Optimistically update the row in the browse list so admins see the
		// new label without reloading.
		if (this.state.list.data) {
			const idx = this.state.list.data.items.findIndex((c) => c.key === clusterKey);
			if (idx >= 0) {
				this.state.list.data.items[idx] = {
					...this.state.list.data.items[idx],
					label: updated.summary.label
				};
			}
		}
	}

	resetDetail(): void {
		this.state.detailKey = null;
		this.state.detail = emptySlot();
		this.state.members = { ...emptySlot(), query: defaultMemberListQuery() };
		this.state.quality = emptySlot();
		this.state.lineage = emptySlot();
		this.state.insights = emptySlot();
	}

	/**
	 * Subscribe the SemanticIntelligence hub to ClusterAdmin events and
	 * patch local progress state. Idempotent — calling twice is a no-op.
	 */
	initSignalRBridge(): void {
		if (this.signalrInitialized) return;
		this.signalrInitialized = true;
		const conn = signalrService.semanticIntelligenceConnection;
		if (!conn) return;

		conn.on(SemanticIntelligenceHubMethods.ClusteringStarted, (data: {
			analysisId: string;
			algorithm: string;
			triggeredByUserId: string | null;
			startedAt: string;
		}) => {
			this.state.reclusterProgress = {
				analysisId: data.analysisId,
				percent: 0,
				stage: 'started',
				message: `Algorithm: ${data.algorithm}`,
				finishedClusters: null,
				finishedSilhouette: null,
				startedAt: Date.now(),
				finishedAt: null
			};
		});

		conn.on(SemanticIntelligenceHubMethods.ClusteringProgress, (data: {
			analysisId: string;
			percent: number;
			stage: string;
			message: string | null;
		}) => {
			const current = this.state.reclusterProgress;
			if (current && current.analysisId !== data.analysisId) return;
			this.state.reclusterProgress = {
				analysisId: data.analysisId,
				percent: data.percent,
				stage: data.stage,
				message: data.message,
				finishedClusters: null,
				finishedSilhouette: null,
				startedAt: current?.startedAt ?? Date.now(),
				finishedAt: null
			};
		});

		conn.on(SemanticIntelligenceHubMethods.ClusteringFinished, (data: {
			analysisId: string;
			clusterCount: number;
			averageSilhouette: number | null;
			durationMs: number;
		}) => {
			this.state.reclusterProgress = {
				analysisId: data.analysisId,
				percent: 100,
				stage: 'finished',
				message: `${data.clusterCount} clusters in ${(data.durationMs / 1000).toFixed(1)}s`,
				finishedClusters: data.clusterCount,
				finishedSilhouette: data.averageSilhouette,
				startedAt: this.state.reclusterProgress?.startedAt ?? Date.now(),
				finishedAt: Date.now()
			};
			// Auto-refresh the overview so the new active analysis appears.
			void this.loadOverview();
			void this.loadAnalyses();
		});

		conn.on(SemanticIntelligenceHubMethods.ClusterChanged, (data: { clusterKey?: string }) => {
			// Refresh the list so labels/sizes update.
			if (this.state.list.data) void this.loadList();
			// Also refresh the detail if the affected cluster is the one
			// being viewed, so concurrent edits don't leave stale state.
			if (
				this.state.detailKey
				&& data?.clusterKey === this.state.detailKey
				&& this.state.detail.data
			) {
				void this.loadDetail(this.state.detailKey);
				void this.loadMembers(this.state.detailKey);
			}
		});

		// Join group when the connection is up (or as soon as it transitions).
		const tryJoin = async () => {
			if (conn.state === signalR.HubConnectionState.Connected) {
				try {
					await conn.invoke(SemanticIntelligenceHubMethods.SubscribeToClusterAdmin);
				} catch (err) {
					log.error('SubscribeToClusterAdmin failed', { err });
				}
			}
		};
		void tryJoin();
		conn.onreconnected(() => { void tryJoin(); });
	}

	dismissProgress(): void {
		this.state.reclusterProgress = null;
	}

	private async fetchInto<T>(
		slot: AsyncSlot<T>,
		fetcher: () => Promise<T>,
		label: string
	): Promise<void> {
		slot.loading = true;
		slot.error = null;
		try {
			slot.data = await fetcher();
		} catch (err) {
			const msg = err instanceof Error ? err.message : `Failed to load ${label}`;
			slot.error = msg;
			log.error(`${label} load failed`, { err });
		} finally {
			slot.loading = false;
		}
	}
}

export const clusterAdminStore = new ClusterAdminStore();
