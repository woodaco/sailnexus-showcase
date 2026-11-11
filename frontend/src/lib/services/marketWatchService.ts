import {
	apiService,
	AlertSubscriptionKind,
	type AlertSubscription,
	type CreateAlertSubscriptionRequest,
	type MarketWatchCriteria,
	type MarketWatchSegmentDto
} from '$lib/services/apiService';

export interface CreateMarketWatchInput {
	segmentKey: string;
	priceMovementThresholdPct: number;
	inventoryMovementThresholdPct: number;
	aggregationWindow: '30d' | '90d';
	name?: string;
}

/**
 * List the known market segments so the MarketWatch picker can show real
 * options. Backend endpoint returns segments that have a trend row in the
 * last 30 days.
 */
export async function listMarketSegments(options?: {
	search?: string;
	skip?: number;
	take?: number;
}): Promise<MarketWatchSegmentDto[]> {
	const params = new URLSearchParams();
	if (options?.search) params.set('search', options.search);
	if (options?.skip !== undefined) params.set('skip', String(options.skip));
	if (options?.take !== undefined) params.set('take', String(options.take));
	const qs = params.toString();
	const path = qs ? `/api/market/segments?${qs}` : '/api/market/segments';

	const response = await apiService.get<MarketWatchSegmentDto[]>(path);
	return response?.data ?? [];
}

/**
 * Create a MarketWatch subscription targeting the given segment + window.
 */
export async function createMarketWatchSubscription(
	input: CreateMarketWatchInput
): Promise<AlertSubscription> {
	const criteria: MarketWatchCriteria = {
		target: { $type: 'segment', segmentKey: input.segmentKey },
		priceMovementThresholdPct: input.priceMovementThresholdPct,
		inventoryMovementThresholdPct: input.inventoryMovementThresholdPct,
		aggregationWindow: input.aggregationWindow
	};

	const request: CreateAlertSubscriptionRequest = {
		kind: AlertSubscriptionKind.MarketWatch,
		name: input.name ?? `Market watch: ${input.segmentKey}`,
		criteria: criteria as unknown as Record<string, unknown>
	};

	const response = await apiService.createAlertSubscription(request);
	if (!response.success || !response.data) {
		throw new Error(response.message ?? 'Failed to create MarketWatch subscription');
	}
	return response.data;
}
