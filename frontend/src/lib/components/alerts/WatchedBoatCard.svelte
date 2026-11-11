<script lang="ts">
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import { formatPrice } from '$lib/utils/boat';
	import apiService from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('WatchedBoatCard');
	import {
		TrendingDown,
		Edit,
		Trash2,
		Settings,
		CheckCircle,
		PauseCircle,
		CheckSquare,
		Square,
		Anchor,
		Activity,
		Calendar,
		BellOff,
		Volume2,
		VolumeX
	} from '@lucide/svelte';
	import {
		AlertSubscriptionKind,
		parseCriteria,
		type AlertSubscription,
		type BoatWatchCriteria
	} from '$lib/services/apiService';

	interface Props {
		alert: AlertSubscription;
		selected: boolean;
		onToggleSelect: (id: number) => void;
		onEdit: (alert: AlertSubscription) => void;
		onDelete: (alert: AlertSubscription) => void;
		onToggleConfig: (alertId: number) => void;
		onMuteChange?: (alertId: number, mutedUntil: Date | null) => void;
	}

	let { alert, selected, onToggleSelect, onEdit, onDelete, onToggleConfig, onMuteChange }: Props =
		$props();

	let showMuteMenu = $state(false);
	let mutePending = $state(false);

	const MS_PER_DAY = 24 * 60 * 60 * 1000;
	const SNOOZE_1_DAY_MS = MS_PER_DAY;
	const SNOOZE_1_WEEK_MS = 7 * MS_PER_DAY;
	const SNOOZE_30_DAYS_MS = 30 * MS_PER_DAY;

	// Parse criteria once per alert. For BoatWatch / DreamBoatWatch this gives
	// us the basis price, drop thresholds, and mode discriminator. For other
	// kinds we just display the kind label and leave criteria details to the
	// per-Kind editor (not yet built).
	let criteria = $derived(
		alert.kind === AlertSubscriptionKind.BoatWatch
			? parseCriteria<BoatWatchCriteria>(alert)
			: null
	);

	let displayName = $derived(alert.name || alert.kindLabel || 'Alert');

	let basisPrice = $derived(criteria?.basisPrice);
	let priceDropAbs = $derived(criteria?.priceDropAbs);
	let watchAnyPriceChange = $derived(criteria?.watchAnyPriceChange ?? false);

	let alertSummary = $derived.by(() => {
		switch (alert.kind) {
			case AlertSubscriptionKind.BoatWatch:
				if (priceDropAbs && basisPrice) {
					return `Notify when price drops to ${formatPrice(basisPrice - priceDropAbs)}`;
				}
				if (watchAnyPriceChange) {
					return basisPrice
						? `Watching for any price change from ${formatPrice(basisPrice)}`
						: 'Watching for any price change';
				}
				return basisPrice
					? `Watching from ${formatPrice(basisPrice)}`
					: 'Watching this listing';
			case AlertSubscriptionKind.SavedSearchWatch:
				return 'Notify on new matching listings';
			case AlertSubscriptionKind.SimilarBoatWatch:
				return 'Notify on similar listings';
			case AlertSubscriptionKind.DealWatch:
				return 'Notify on great deals';
			case AlertSubscriptionKind.MarketWatch:
				return 'Notify on market changes';
			case AlertSubscriptionKind.DreamBoatWatch:
				return 'Notify on new listings of this model';
			default:
				return alert.kindLabel || 'Watching';
		}
	});

	function formatRelative(dateStr: string | null | undefined): string {
		if (!dateStr) return '—';
		const ts = new Date(dateStr).getTime();
		if (Number.isNaN(ts)) return '—';
		const diffMs = Date.now() - ts;
		if (diffMs < 0) return 'just now';
		const sec = Math.floor(diffMs / 1000);
		if (sec < 60) return 'just now';
		const min = Math.floor(sec / 60);
		if (min < 60) return `${min}m ago`;
		const hr = Math.floor(min / 60);
		if (hr < 24) return `${hr}h ago`;
		const day = Math.floor(hr / 24);
		if (day < 30) return `${day}d ago`;
		const mo = Math.floor(day / 30);
		if (mo < 12) return `${mo}mo ago`;
		const yr = Math.floor(mo / 12);
		return `${yr}y ago`;
	}

	// Pause/resume — the new alert system uses pausedUntil instead of a flat
	// isActive flag. A subscription is "muted" when pausedUntil is in the future.
	let isMuted = $derived.by(() => {
		if (!alert.pausedUntil) return false;
		return new Date(alert.pausedUntil).getTime() > Date.now();
	});
	let muteExpiry = $derived.by(() => (alert.pausedUntil ? new Date(alert.pausedUntil) : null));

	async function muteFor(durationMs: number | null) {
		if (mutePending) return;
		mutePending = true;
		showMuteMenu = false;
		try {
			const mutedUntil = durationMs === null ? null : new Date(Date.now() + durationMs);
			const response = mutedUntil
				? await apiService.pauseAlertSubscription(alert.id, mutedUntil.toISOString())
				: await apiService.resumeAlertSubscription(alert.id);
			if (response.success) {
				notifications.add({
					type: 'success',
					title: mutedUntil ? 'Alert snoozed' : 'Alert resumed',
					message: mutedUntil
						? `"${displayName}" is muted until ${mutedUntil.toLocaleDateString()}.`
						: `"${displayName}" will fire again immediately.`,
					duration: 3000
				});
				onMuteChange?.(alert.id, mutedUntil);
			} else {
				throw new Error('Failed to update mute state');
			}
		} catch (err) {
			log.error('Mute toggle failed', err);
			notifications.add({
				type: 'error',
				title: 'Mute failed',
				message: 'Could not update the snooze setting. Please try again.',
				duration: 4000
			});
		} finally {
			mutePending = false;
		}
	}

	function stop(e: Event) {
		e.preventDefault();
		e.stopPropagation();
	}

	// Boat-specific watch deep-link — when the criteria points at a real boat
	// listing, link the card to the listing page so users can jump straight in.
	let boatHref = $derived(
		criteria?.boatListingId ? `/app/boat-listings/${criteria.boatListingId}` : undefined
	);

	let activityLine = $derived.by(() => {
		const count = alert.matchCount ?? 0;
		if (count === 0) return { text: 'Never matched yet', tone: 'muted' as const };
		const last = formatRelative(alert.lastMatchedAt);
		return {
			text: `Matched ${count}× · Last: ${last}`,
			tone: 'live' as const
		};
	});
</script>

<svelte:element
	this={boatHref ? 'a' : 'div'}
	href={boatHref}
	data-testid="alert-item"
	data-alert-id={alert.id}
	class="block bg-card dark:bg-neutral-900 rounded-xl shadow-depth-1 hover:shadow-depth-2 hover:-translate-y-0.5 transition-all duration-300 border border-border dark:border-neutral-800 overflow-hidden group {boatHref
		? 'cursor-pointer'
		: ''}"
>
	<div class="p-6">
		<div class="flex flex-col lg:flex-row lg:items-start justify-between gap-4">
			<div class="flex-1 min-w-0">
				<div class="flex items-start gap-4">
					<button type="button"
						onclick={(e) => {
							stop(e);
							onToggleSelect(alert.id);
						}}
						class="mt-1 shrink-0"
						aria-label={selected ? `Deselect ${displayName}` : `Select ${displayName}`}
						aria-pressed={selected}
					>
						{#if selected}
							<CheckSquare class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
						{:else}
							<Square class="w-5 h-5 text-neutral-400 hover:text-ocean-500" />
						{/if}
					</button>

					<div
						class="p-3 bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-900 dark:to-aqua-900 rounded-xl group-hover:scale-110 transition-transform flex-shrink-0"
					>
						<TrendingDown class="w-6 h-6 text-ocean-600 dark:text-ocean-400" />
					</div>

					<div class="flex-1 min-w-0">
						<div class="flex items-center gap-3 flex-wrap">
							<h3
								data-testid="boat-name"
								class="text-lg font-semibold text-neutral-900 dark:text-white truncate group-hover:text-ocean-600 dark:group-hover:text-ocean-400 transition-colors"
							>
								{displayName}
							</h3>
							<Badge variant="secondary" class="shrink-0">
								<Anchor class="w-3 h-3 mr-1 inline" />
								{alert.kindLabel}
							</Badge>
							<Badge variant={isMuted ? 'secondary' : 'default'} class="shrink-0">
								<span data-testid="alert-status">
									{#if isMuted}
										<PauseCircle class="w-3 h-3 mr-1 inline" />
										Paused
									{:else}
										<CheckCircle class="w-3 h-3 mr-1 inline" />
										Active
									{/if}
								</span>
							</Badge>
						</div>

						<p data-testid="alert-type" class="text-ocean-600 dark:text-ocean-400 font-medium mt-2">
							{alertSummary}
						</p>
					</div>
				</div>

				<div
					class="flex flex-wrap items-center gap-4 mt-4 text-xs text-neutral-500 dark:text-neutral-400"
				>
					<span
						class="flex items-center gap-1.5 font-medium {activityLine.tone === 'live'
							? 'text-ocean-600 dark:text-ocean-400'
							: 'text-neutral-500 dark:text-neutral-400'}"
						data-testid="alert-activity"
					>
						<Activity class="w-3.5 h-3.5" />
						{activityLine.text}
					</span>

					{#if isMuted && muteExpiry}
						<span
							class="flex items-center gap-1.5 font-medium text-amber-600 dark:text-amber-400"
							data-testid="alert-muted-indicator"
						>
							<BellOff class="w-3.5 h-3.5" />
							Muted until {muteExpiry.toLocaleDateString()}
						</span>
					{/if}

					<span class="flex items-center gap-1">
						<Calendar class="w-3 h-3" />
						Created {formatRelative(alert.createdAt)}
					</span>
				</div>
			</div>

			<div class="flex items-center gap-2 lg:flex-col">
				<div class="relative flex-1 lg:flex-none lg:w-full">
					<Button
						onclick={(e: MouseEvent) => {
							stop(e);
							showMuteMenu = !showMuteMenu;
						}}
						variant="outline"
						size="sm"
						icon={isMuted ? VolumeX : Volume2}
						class="w-full active:scale-[0.97] transition-transform duration-150 {isMuted
							? 'text-amber-600 border-amber-300 dark:text-amber-400 dark:border-amber-700'
							: ''}"
						data-testid="mute-alert-btn"
					>
						<span class="lg:hidden xl:inline">{isMuted ? 'Muted' : 'Snooze'}</span>
					</Button>

					{#if showMuteMenu}
						<div
							class="absolute right-0 top-full mt-1 z-40 bg-card dark:bg-neutral-900 border border-border dark:border-neutral-700 rounded-lg shadow-depth-3 py-1 min-w-[180px]"
							onmouseleave={() => (showMuteMenu = false)}
							role="menu"
							tabindex="-1"
							data-testid="mute-menu"
						>
							{#if isMuted}
								<button
									type="button"
									onclick={(e) => {
										stop(e);
										muteFor(null);
									}}
									disabled={mutePending}
									class="w-full text-left px-3 py-2 text-sm hover:bg-neutral-100 dark:hover:bg-neutral-800 flex items-center gap-2 text-emerald-600 dark:text-emerald-400"
								>
									<Volume2 class="w-4 h-4" />
									Resume alerts now
								</button>
							{:else}
								<button
									type="button"
									onclick={(e) => {
										stop(e);
										muteFor(SNOOZE_1_DAY_MS);
									}}
									disabled={mutePending}
									class="w-full text-left px-3 py-2 text-sm hover:bg-neutral-100 dark:hover:bg-neutral-800 flex items-center gap-2"
								>
									<BellOff class="w-4 h-4 text-neutral-500" />
									Snooze for 1 day
								</button>
								<button
									type="button"
									onclick={(e) => {
										stop(e);
										muteFor(SNOOZE_1_WEEK_MS);
									}}
									disabled={mutePending}
									class="w-full text-left px-3 py-2 text-sm hover:bg-neutral-100 dark:hover:bg-neutral-800 flex items-center gap-2"
								>
									<BellOff class="w-4 h-4 text-neutral-500" />
									Snooze for 1 week
								</button>
								<button
									type="button"
									onclick={(e) => {
										stop(e);
										muteFor(SNOOZE_30_DAYS_MS);
									}}
									disabled={mutePending}
									class="w-full text-left px-3 py-2 text-sm hover:bg-neutral-100 dark:hover:bg-neutral-800 flex items-center gap-2"
								>
									<BellOff class="w-4 h-4 text-neutral-500" />
									Snooze for 30 days
								</button>
							{/if}
						</div>
					{/if}
				</div>

				<Button
					onclick={(e: MouseEvent) => {
						stop(e);
						onToggleConfig(alert.id);
					}}
					variant="outline"
					size="sm"
					icon={Settings}
					class="flex-1 lg:flex-none lg:w-full active:scale-[0.97] transition-transform duration-150"
					data-testid="config-alert-btn"
				>
					<span class="lg:hidden xl:inline">Settings</span>
				</Button>
				<Button
					onclick={(e: MouseEvent) => {
						stop(e);
						onEdit(alert);
					}}
					variant="outline"
					size="sm"
					icon={Edit}
					class="flex-1 lg:flex-none lg:w-full active:scale-[0.97] transition-transform duration-150"
					data-testid="edit-alert-btn"
				>
					<span class="lg:hidden xl:inline">Edit</span>
				</Button>
				<Button
					onclick={(e: MouseEvent) => {
						stop(e);
						onDelete(alert);
					}}
					variant="outline"
					size="sm"
					icon={Trash2}
					class="flex-1 lg:flex-none lg:w-full text-red-500 border-red-200 hover:bg-red-50 dark:border-red-800 dark:hover:bg-red-950 active:scale-[0.97] transition-transform duration-150"
					data-testid="delete-alert-btn"
				>
					<span class="lg:hidden xl:inline">Delete</span>
				</Button>
			</div>
		</div>
	</div>
</svelte:element>
