<script lang="ts">
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { TrendingUp, Trash2, Plus, AlertCircle, Loader2 } from '@lucide/svelte';
	import {
		parseCriteria,
		AlertSubscriptionKind,
		type AlertSubscription,
		type MarketWatchCriteria,
		type MarketWatchSegmentDto
	} from '$lib/services/apiService';
	import {
		listMarketSegments,
		createMarketWatchSubscription
	} from '$lib/services/marketWatchService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	interface Props {
		alerts: AlertSubscription[];
		canUseProFeatures: boolean;
		onDelete: (alert: AlertSubscription) => void;
		onCreated: () => Promise<void> | void;
	}

	let { alerts, canUseProFeatures, onDelete, onCreated }: Props = $props();

	let showCreate = $state(false);
	let segmentSearch = $state('');
	let segments = $state<MarketWatchSegmentDto[]>([]);
	let loadingSegments = $state(false);
	let selectedSegment = $state<MarketWatchSegmentDto | null>(null);
	let priceThreshold = $state(10);
	let inventoryThreshold = $state(25);
	let window = $state<'30d' | '90d'>('30d');
	let saving = $state(false);

	let debounceTimer: ReturnType<typeof setTimeout> | null = null;

	$effect(() => {
		// React to segmentSearch changes with a small debounce so we don't
		// hammer the segments endpoint on every keystroke.
		const query = segmentSearch;
		if (debounceTimer) clearTimeout(debounceTimer);
		debounceTimer = setTimeout(() => {
			void loadSegments(query);
		}, 250);
	});

	async function loadSegments(query: string) {
		if (!showCreate) return;
		loadingSegments = true;
		try {
			segments = await listMarketSegments({ search: query, take: 20 });
		} catch (err) {
			logger.error('Failed to load market segments', err);
			segments = [];
		} finally {
			loadingSegments = false;
		}
	}

	function openCreate() {
		showCreate = true;
		selectedSegment = null;
		segmentSearch = '';
		priceThreshold = 10;
		inventoryThreshold = 25;
		window = '30d';
		void loadSegments('');
	}

	function cancelCreate() {
		showCreate = false;
		selectedSegment = null;
	}

	async function submit() {
		if (!selectedSegment) {
			notifications.add({
				title: 'Pick a segment',
				message: 'Choose a market segment from the list before saving.',
				type: 'warning'
			});
			return;
		}
		saving = true;
		try {
			await createMarketWatchSubscription({
				segmentKey: selectedSegment.segmentKey,
				priceMovementThresholdPct: priceThreshold,
				inventoryMovementThresholdPct: inventoryThreshold,
				aggregationWindow: window
			});
			notifications.add({
				title: 'Market watch created',
				message: `Watching ${selectedSegment.make} ${selectedSegment.model} on a ${window} window.`,
				type: 'success'
			});
			showCreate = false;
			await onCreated();
		} catch (err) {
			logger.error('Failed to create MarketWatch', err);
			const message = err instanceof Error ? err.message : 'Failed to create market watch';
			notifications.add({ title: 'Error', message, type: 'error' });
		} finally {
			saving = false;
		}
	}

	function describeCriteria(alert: AlertSubscription): string {
		const c = parseCriteria<MarketWatchCriteria>(alert);
		if (!c) return '(criteria unreadable)';
		const segment =
			c.target?.$type === 'segment' && c.target.segmentKey ? c.target.segmentKey : '(no segment)';
		return `${segment} · ${c.aggregationWindow} · ±${c.priceMovementThresholdPct}% price / ±${c.inventoryMovementThresholdPct}% inventory`;
	}
</script>

<Card>
	<CardHeader>
		<div class="flex items-start justify-between gap-4">
			<div class="flex items-center gap-2">
				<TrendingUp class="w-5 h-5 text-primary" />
				<CardTitle>Market watches</CardTitle>
				<Badge variant="outline">{alerts.length}</Badge>
				<Badge variant="default" class="bg-purple-50 text-purple-700 border-purple-200">Pro</Badge>
			</div>
			<Button
				size="sm"
				variant="outline"
				onclick={openCreate}
				disabled={showCreate || !canUseProFeatures}
			>
				<Plus class="w-4 h-4 mr-1" />
				New market watch
			</Button>
		</div>
	</CardHeader>
	<CardContent>
		{#if !canUseProFeatures}
			<div class="rounded-md border border-purple-200 bg-purple-50 p-3 text-sm text-purple-700 flex items-start gap-2">
				<AlertCircle class="w-4 h-4 mt-0.5 flex-shrink-0" />
				<div>
					Market watches require a Pro subscription. Upgrade to follow segment-level price and
					inventory shifts.
				</div>
			</div>
		{/if}

		{#if showCreate}
			<div class="mt-2 rounded-md border bg-muted/30 p-4 space-y-4">
				<div>
					<Label for="market-segment-search">Segment</Label>
					<Input
						id="market-segment-search"
						value={segmentSearch}
						oninput={(e) => (segmentSearch = (e.target as HTMLInputElement).value)}
						placeholder="Search by make or model — e.g. Beneteau"
					/>
					<div class="mt-2 max-h-60 overflow-y-auto border rounded-md bg-background">
						{#if loadingSegments}
							<div class="p-3 text-sm text-muted-foreground flex items-center gap-2">
								<Loader2 class="w-4 h-4 animate-spin" />
								Loading segments…
							</div>
						{:else if segments.length === 0}
							<p class="p-3 text-sm text-muted-foreground">
								No segments yet. The market trend job runs every 3 hours; come back after
								it's seeded data for your search.
							</p>
						{:else}
							<ul class="divide-y">
								{#each segments as segment (segment.segmentKey)}
									<li>
										<button
											type="button"
											class="w-full text-left p-3 hover:bg-muted/50 flex items-start justify-between gap-3 {selectedSegment?.segmentKey ===
											segment.segmentKey
												? 'bg-primary/5'
												: ''}"
											onclick={() => (selectedSegment = segment)}
										>
											<div>
												<div class="text-sm font-medium">
													{segment.make}
													{segment.model}
													{#if segment.lengthRange}
														<span class="text-muted-foreground"> · {segment.lengthRange}</span>
													{/if}
												</div>
												<div class="text-xs text-muted-foreground">
													{segment.region ?? 'No region'} · {segment.activeListingCount} active
													listing{segment.activeListingCount === 1 ? '' : 's'}
												</div>
											</div>
											{#if selectedSegment?.segmentKey === segment.segmentKey}
												<Badge variant="default" class="bg-primary text-primary-foreground">Selected</Badge>
											{/if}
										</button>
									</li>
								{/each}
							</ul>
						{/if}
					</div>
				</div>

				<div class="grid grid-cols-1 md:grid-cols-3 gap-4">
					<div>
						<Label for="market-window">Window</Label>
						<select
							id="market-window"
							class="mt-1 w-full px-3 py-2 border rounded-md bg-background text-sm"
							value={window}
							onchange={(e) => (window = (e.currentTarget as HTMLSelectElement).value as '30d' | '90d')}
						>
							<option value="30d">30 days</option>
							<option value="90d">90 days</option>
						</select>
					</div>
					<div>
						<Label for="market-price-threshold">Price move (±%)</Label>
						<Input
							id="market-price-threshold"
							type="number"
							min="1"
							max="50"
							step="0.5"
							value={String(priceThreshold)}
							oninput={(e) =>
								(priceThreshold = Number((e.target as HTMLInputElement).value) || 0)}
						/>
					</div>
					<div>
						<Label for="market-inv-threshold">Inventory move (±%)</Label>
						<Input
							id="market-inv-threshold"
							type="number"
							min="1"
							max="80"
							step="1"
							value={String(inventoryThreshold)}
							oninput={(e) =>
								(inventoryThreshold = Number((e.target as HTMLInputElement).value) || 0)}
						/>
					</div>
				</div>

				<div class="flex justify-end gap-2">
					<Button variant="ghost" onclick={cancelCreate} disabled={saving}>Cancel</Button>
					<Button onclick={submit} disabled={saving || !selectedSegment}>
						{saving ? 'Creating…' : 'Create market watch'}
					</Button>
				</div>
			</div>
		{/if}

		{#if alerts.length > 0}
			<ul class="mt-4 divide-y border-t">
				{#each alerts as alert (alert.id)}
					<li class="py-3 flex items-start justify-between gap-3">
						<div class="flex-1 min-w-0">
							<div class="font-medium text-sm">{alert.name ?? '(unnamed market watch)'}</div>
							<div class="text-xs text-muted-foreground font-mono break-all">
								{describeCriteria(alert)}
							</div>
							{#if !alert.isActive}
								<Badge variant="outline" class="mt-1">Paused</Badge>
							{/if}
						</div>
						<Button variant="ghost" size="sm" onclick={() => onDelete(alert)}>
							<Trash2 class="w-4 h-4" />
						</Button>
					</li>
				{/each}
			</ul>
		{:else if !showCreate}
			<p class="text-sm text-muted-foreground mt-3">
				No market watches yet. Create one to be notified when a segment's prices or inventory shift.
			</p>
		{/if}
	</CardContent>
</Card>
