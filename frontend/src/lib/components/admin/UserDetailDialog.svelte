<script lang="ts">
	import { Dialog, DialogContent, DialogHeader, DialogTitle } from '$lib/components/ui/dialog';
	import { Tabs, TabsList, TabsTrigger, TabsContent } from '$lib/components/ui/tabs';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Eye, Heart, Mail, Calendar, DollarSign, Bell, ExternalLink, Loader2, RefreshCw } from '@lucide/svelte';
	import { formatDateTime } from '$lib/utils/dateUtils';
	import { apiService } from '$lib/services/apiService';
	import { logger } from '$lib/utils/logger';
	import type {
		User,
		AdminUserActivityEntry,
		AdminUserFavorite,
		AdminUserAlert
	} from '$lib/types/user';

	let { open = $bindable(false), user }: { open?: boolean; user: User | null } = $props();

	type TabKey = 'profile' | 'activity' | 'saved' | 'alerts';
	let activeTab = $state<TabKey>('profile');

	// Activity state
	let activity = $state<AdminUserActivityEntry[]>([]);
	let activityPage = $state(1);
	let activityPageSize = 25;
	let activityTotal = $state(0);
	let activityHasMore = $state(false);
	let activityLoading = $state(false);
	let activityLoaded = $state(false);

	// Favorites state
	let favorites = $state<AdminUserFavorite[]>([]);
	let favoritesPage = $state(1);
	let favoritesPageSize = 25;
	let favoritesTotal = $state(0);
	let favoritesLoading = $state(false);
	let favoritesLoaded = $state(false);

	// Alerts state
	let alerts = $state<AdminUserAlert[]>([]);
	let alertsLoading = $state(false);
	let alertsLoaded = $state(false);

	$effect(() => {
		if (open && user) {
			// Reset caches whenever a new user is loaded into the drawer.
			activity = [];
			activityPage = 1;
			activityTotal = 0;
			activityHasMore = false;
			activityLoaded = false;

			favorites = [];
			favoritesPage = 1;
			favoritesTotal = 0;
			favoritesLoaded = false;

			alerts = [];
			alertsLoaded = false;

			activeTab = 'profile';
		}
	});

	// Lazy load each tab the first time it's opened.
	$effect(() => {
		if (!open || !user) return;
		if (activeTab === 'activity' && !activityLoaded && !activityLoading) {
			void loadActivity(1, false);
		}
		if (activeTab === 'saved' && !favoritesLoaded && !favoritesLoading) {
			void loadFavorites(1);
		}
		if (activeTab === 'alerts' && !alertsLoaded && !alertsLoading) {
			void loadAlerts();
		}
	});

	async function loadActivity(page: number, append: boolean) {
		if (!user) return;
		activityLoading = true;
		try {
			const res = await apiService.getUserActivity(user.id, page, activityPageSize);
			if (res.success && res.data) {
				activity = append ? [...activity, ...res.data.items] : res.data.items;
				activityPage = res.data.page;
				activityTotal = res.data.totalCount;
				activityHasMore = res.data.hasMore;
				activityLoaded = true;
			}
		} catch (err) {
			logger.error('Failed to load user activity', err);
		} finally {
			activityLoading = false;
		}
	}

	async function loadMoreActivity() {
		await loadActivity(activityPage + 1, true);
	}

	async function loadFavorites(page: number) {
		if (!user) return;
		favoritesLoading = true;
		try {
			const res = await apiService.getUserFavorites(user.id, page, favoritesPageSize);
			if (res.success && res.data) {
				favorites = res.data.items;
				favoritesPage = res.data.page;
				favoritesTotal = res.data.totalCount;
				favoritesLoaded = true;
			}
		} catch (err) {
			logger.error('Failed to load user favorites', err);
		} finally {
			favoritesLoading = false;
		}
	}

	async function loadAlerts() {
		if (!user) return;
		alertsLoading = true;
		try {
			const res = await apiService.getUserAlerts(user.id);
			if (res.success && res.data) {
				alerts = res.data.items ?? [];
				alertsLoaded = true;
			}
		} catch (err) {
			logger.error('Failed to load user alerts', err);
		} finally {
			alertsLoading = false;
		}
	}

	function eventIcon(eventType: AdminUserActivityEntry['eventType']) {
		switch (eventType) {
			case 'View':
				return Eye;
			case 'Favorite':
				return Heart;
			case 'BrokerInquiry':
				return Mail;
			case 'ShowingRequest':
				return Calendar;
			case 'FinancingInquiry':
				return DollarSign;
			case 'AlertFired':
				return Bell;
			default:
				return Eye;
		}
	}

	function eventAccent(eventType: AdminUserActivityEntry['eventType']) {
		switch (eventType) {
			case 'View':
				return 'text-blue-600 dark:text-blue-400';
			case 'Favorite':
				return 'text-pink-600 dark:text-pink-400';
			case 'BrokerInquiry':
				return 'text-indigo-600 dark:text-indigo-400';
			case 'ShowingRequest':
				return 'text-emerald-600 dark:text-emerald-400';
			case 'FinancingInquiry':
				return 'text-amber-600 dark:text-amber-400';
			case 'AlertFired':
				return 'text-purple-600 dark:text-purple-400';
			default:
				return 'text-gray-600 dark:text-gray-400';
		}
	}

	function alertStatusColor(status: string) {
		switch (status) {
			case 'Active':
				return 'bg-green-100 text-green-800 dark:bg-green-900 dark:text-green-200';
			case 'Paused':
				return 'bg-amber-100 text-amber-800 dark:bg-amber-900 dark:text-amber-200';
			case 'Seed-Pending':
				return 'bg-blue-100 text-blue-800 dark:bg-blue-900 dark:text-blue-200';
			case 'Inactive':
				return 'bg-gray-100 text-gray-800 dark:bg-gray-700 dark:text-gray-200';
			default:
				return 'bg-gray-100 text-gray-800 dark:bg-gray-700 dark:text-gray-200';
		}
	}

	function favoriteStatusColor(status: string) {
		switch (status) {
			case 'Pursuing':
				return 'bg-green-100 text-green-800 dark:bg-green-900 dark:text-green-200';
			case 'Passed':
				return 'bg-gray-100 text-gray-800 dark:bg-gray-700 dark:text-gray-200';
			default: // Watching
				return 'bg-blue-100 text-blue-800 dark:bg-blue-900 dark:text-blue-200';
		}
	}

	function formatPrice(price: number): string {
		if (price >= 1000) return `$${(price / 1000).toFixed(1)}k`;
		return `$${price.toFixed(0)}`;
	}
</script>

<Dialog bind:open>
	<DialogContent class="sm:max-w-3xl max-h-[85vh] overflow-hidden flex flex-col" data-testid="user-detail-dialog">
		<DialogHeader>
			<DialogTitle>
				{#if user}
					<span>{user.firstName} {user.lastName}</span>
					<span class="ml-2 text-sm text-gray-500">{user.email}</span>
				{:else}
					User
				{/if}
			</DialogTitle>
		</DialogHeader>

		{#if user}
			<Tabs value={activeTab} onValueChange={(v) => (activeTab = v as TabKey)} class="flex-1 flex flex-col overflow-hidden">
				<TabsList class="w-full justify-start" data-testid="user-detail-tabs">
					<TabsTrigger value="profile" data-testid="tab-profile">Profile</TabsTrigger>
					<TabsTrigger value="activity" data-testid="tab-activity">Activity</TabsTrigger>
					<TabsTrigger value="saved" data-testid="tab-saved-boats">Saved Boats</TabsTrigger>
					<TabsTrigger value="alerts" data-testid="tab-price-alerts">Price Alerts</TabsTrigger>
				</TabsList>

				<!-- Profile -->
				<TabsContent value="profile" class="overflow-y-auto flex-1 mt-4" data-testid="tab-content-profile">
					<div class="space-y-3 text-sm">
						<div class="grid grid-cols-2 gap-3">
							<div>
								<div class="text-xs uppercase text-gray-500">Name</div>
								<div>{user.firstName} {user.lastName}</div>
							</div>
							<div>
								<div class="text-xs uppercase text-gray-500">Email</div>
								<div>{user.email}</div>
							</div>
							<div>
								<div class="text-xs uppercase text-gray-500">Status</div>
								<div>{user.status}</div>
							</div>
							<div>
								<div class="text-xs uppercase text-gray-500">Roles</div>
								<div class="flex flex-wrap gap-1">
									{#each user.roles as role}
										<Badge>{role}</Badge>
									{/each}
								</div>
							</div>
							<div>
								<div class="text-xs uppercase text-gray-500">Last Login</div>
								<div>{formatDateTime(user.lastLoginDate)}</div>
							</div>
							<div>
								<div class="text-xs uppercase text-gray-500">Created</div>
								<div>{formatDateTime(user.createdDate)}</div>
							</div>
							<div>
								<div class="text-xs uppercase text-gray-500">2FA</div>
								<div>{user.twoFactorEnabled ? 'Enabled' : 'Disabled'}</div>
							</div>
						</div>
					</div>
				</TabsContent>

				<!-- Activity -->
				<TabsContent value="activity" class="overflow-y-auto flex-1 mt-4" data-testid="tab-content-activity">
					{#if activityLoading && activity.length === 0}
						<div class="flex items-center justify-center py-8">
							<Loader2 class="h-5 w-5 animate-spin mr-2" />
							<span class="text-sm text-gray-500">Loading activity…</span>
						</div>
					{:else if activity.length === 0}
						<div class="py-8 text-center text-sm text-gray-500" data-testid="activity-empty">
							No activity recorded for this user yet.
						</div>
					{:else}
						<div class="mb-2 text-xs text-gray-500">
							Showing {activity.length} of {activityTotal} events
						</div>
						<ul class="space-y-2" data-testid="activity-list">
							{#each activity as entry (entry.eventType + '-' + entry.activityId)}
								{@const Icon = eventIcon(entry.eventType)}
								<li
									class="flex items-start gap-3 rounded-md border border-gray-200 dark:border-gray-700 p-3 hover:bg-gray-50 dark:hover:bg-gray-800"
									data-testid="activity-item"
								>
									<Icon class="h-4 w-4 mt-0.5 flex-shrink-0 {eventAccent(entry.eventType)}" />
									<div class="flex-1 min-w-0">
										<div class="font-medium text-sm text-gray-900 dark:text-gray-100">
											{entry.summary}
										</div>
										<div class="text-xs text-gray-500 mt-0.5" data-testid="activity-timestamp">
											{formatDateTime(entry.timestamp)}
										</div>
									</div>
									{#if entry.boatListingId}
										<a
											href="/app/boats/{entry.boatListingId}"
											class="text-xs text-blue-600 dark:text-blue-400 hover:underline flex items-center gap-1"
											target="_blank"
											rel="noopener"
										>
											<ExternalLink class="h-3 w-3" />
										</a>
									{/if}
								</li>
							{/each}
						</ul>

						{#if activityHasMore}
							<div class="mt-3 text-center">
								<Button
									variant="outline"
									size="sm"
									onclick={loadMoreActivity}
									disabled={activityLoading}
									data-testid="activity-load-more"
								>
									{#if activityLoading}
										<Loader2 class="h-4 w-4 mr-2 animate-spin" />
									{/if}
									Load more
								</Button>
							</div>
						{/if}
					{/if}
				</TabsContent>

				<!-- Saved Boats -->
				<TabsContent value="saved" class="overflow-y-auto flex-1 mt-4" data-testid="tab-content-saved">
					{#if favoritesLoading && favorites.length === 0}
						<div class="flex items-center justify-center py-8">
							<Loader2 class="h-5 w-5 animate-spin mr-2" />
							<span class="text-sm text-gray-500">Loading saved boats…</span>
						</div>
					{:else if favorites.length === 0}
						<div class="py-8 text-center text-sm text-gray-500" data-testid="saved-boats-empty">
							This user has not saved any boats yet.
						</div>
					{:else}
						<div class="mb-2 text-xs text-gray-500">
							{favoritesTotal} saved {favoritesTotal === 1 ? 'boat' : 'boats'}
						</div>
						<div class="grid grid-cols-1 sm:grid-cols-2 gap-3" data-testid="saved-boats-list">
							{#each favorites as fav (fav.favoriteId)}
								<div
									class="border border-gray-200 dark:border-gray-700 rounded-md p-3 flex gap-3"
									data-testid="saved-boat-item"
								>
									<div class="w-20 h-20 flex-shrink-0 bg-gray-100 dark:bg-gray-800 rounded overflow-hidden">
										{#if fav.thumbnailUrl}
											<img src={fav.thumbnailUrl} alt="" class="w-full h-full object-cover" />
										{/if}
									</div>
									<div class="flex-1 min-w-0">
										<div class="font-medium text-sm truncate text-gray-900 dark:text-gray-100">
											{fav.year ?? ''} {fav.make ?? ''} {fav.model ?? ''}
										</div>
										<div class="text-sm text-gray-600 dark:text-gray-400">
											{formatPrice(fav.price)}
										</div>
										<div class="mt-1">
											<Badge class={favoriteStatusColor(fav.status)}>{fav.status}</Badge>
										</div>
										<a
											href="/app/boats/{fav.boatListingId}"
											class="text-xs text-blue-600 dark:text-blue-400 hover:underline inline-flex items-center gap-1 mt-1"
											target="_blank"
											rel="noopener"
										>
											<ExternalLink class="h-3 w-3" />
											View listing
										</a>
									</div>
								</div>
							{/each}
						</div>

						{#if favoritesTotal > favoritesPageSize}
							<div class="mt-3 flex items-center justify-center gap-2">
								<Button
									variant="outline"
									size="sm"
									disabled={favoritesPage <= 1 || favoritesLoading}
									onclick={() => loadFavorites(favoritesPage - 1)}
								>
									Prev
								</Button>
								<span class="text-xs text-gray-500">
									Page {favoritesPage} of {Math.max(1, Math.ceil(favoritesTotal / favoritesPageSize))}
								</span>
								<Button
									variant="outline"
									size="sm"
									disabled={favoritesPage * favoritesPageSize >= favoritesTotal || favoritesLoading}
									onclick={() => loadFavorites(favoritesPage + 1)}
								>
									Next
								</Button>
							</div>
						{/if}
					{/if}
				</TabsContent>

				<!-- Price Alerts -->
				<TabsContent value="alerts" class="overflow-y-auto flex-1 mt-4" data-testid="tab-content-alerts">
					{#if alertsLoading && alerts.length === 0}
						<div class="flex items-center justify-center py-8">
							<Loader2 class="h-5 w-5 animate-spin mr-2" />
							<span class="text-sm text-gray-500">Loading alerts…</span>
						</div>
					{:else if alerts.length === 0}
						<div class="py-8 text-center text-sm text-gray-500" data-testid="alerts-empty">
							This user has no alert subscriptions.
						</div>
					{:else}
						<div class="mb-2 flex items-center justify-between">
							<div class="text-xs text-gray-500">
								{alerts.length} {alerts.length === 1 ? 'subscription' : 'subscriptions'}
							</div>
							<Button
								variant="ghost"
								size="sm"
								onclick={loadAlerts}
								disabled={alertsLoading}
								data-testid="alerts-refresh"
							>
								<RefreshCw class="h-3 w-3 {alertsLoading ? 'animate-spin' : ''}" />
							</Button>
						</div>
						<ul class="space-y-2" data-testid="alerts-list">
							{#each alerts as alert (alert.id)}
								<li
									class="flex items-start gap-3 rounded-md border border-gray-200 dark:border-gray-700 p-3"
									data-testid="alert-item"
								>
									<Bell class="h-4 w-4 mt-0.5 flex-shrink-0 text-purple-600 dark:text-purple-400" />
									<div class="flex-1 min-w-0">
										<div class="flex items-center gap-2">
											<div class="font-medium text-sm text-gray-900 dark:text-gray-100">
												{alert.name ?? alert.kindLabel}
											</div>
											<Badge class={alertStatusColor(alert.status)} data-testid="alert-status">
												{alert.status}
											</Badge>
											{#if alert.requiresProTier}
												<Badge class="bg-amber-100 text-amber-800 dark:bg-amber-900 dark:text-amber-200">Pro</Badge>
											{/if}
										</div>
										<div class="text-xs text-gray-500 mt-0.5">
											{alert.criteriaSummary}
										</div>
										<div class="text-xs text-gray-400 mt-0.5">
											{alert.lastMatchedAt
												? `Last fired ${formatDateTime(alert.lastMatchedAt)}`
												: 'Never fired'} · {alert.matchCount} {alert.matchCount === 1 ? 'hit' : 'hits'}
										</div>
									</div>
								</li>
							{/each}
						</ul>
					{/if}
				</TabsContent>
			</Tabs>
		{/if}
	</DialogContent>
</Dialog>
