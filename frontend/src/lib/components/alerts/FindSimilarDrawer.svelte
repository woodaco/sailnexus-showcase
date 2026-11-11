<script lang="ts">
	import { Sparkles, X, Loader2, Heart, Bell, ExternalLink, Anchor, MapPin } from '@lucide/svelte';
	import * as Sheet from '$lib/components/ui/sheet';
	import * as Button from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import apiService from '$lib/services/apiService';
	import { AlertSubscriptionKind } from '$lib/services/apiService';
	import type { BoatListing } from '$lib/types/boat';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { formatPrice } from '$lib/utils/boat';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('FindSimilarDrawer');
	import { fade } from 'svelte/transition';

	interface Props {
		/** Controls drawer visibility - bind to this from parent */
		open: boolean;
		/** Source boat ID we're finding similar boats for */
		boatId: number;
		/** Display title for the source boat (drawer header + CTA copy) */
		boatTitle: string;
		/** Whether the user has Pro — gates the "Keep finding similar" background subscription */
		isPro?: boolean;
		/** Does the user already have a SimilarToBoat alert for this boat? Controls the CTA state */
		existingAlertId?: number | null;
		/** Pre-loaded similar boats from the parent — skips the initial fetch when provided */
		initialData?: BoatListing[] | null;
		/** Close handler - parent flips its open state */
		onClose?: () => void;
		/** Notification when the user toggles the background alert on or off */
		onAlertChange?: (active: boolean, alertId: number | null) => void;
	}

	let {
		open = $bindable(),
		boatId,
		boatTitle,
		isPro = false,
		existingAlertId = null,
		initialData = null,
		onClose,
		onAlertChange
	}: Props = $props();

	let loading = $state(false);
	let error = $state<string | null>(null);
	let similarBoats = $state<BoatListing[]>([]);

	// Background-alert opt-in state. Starts from the existingAlertId prop so
	// the toggle reflects the server truth on first open.
	let alertActive = $state(false);
	let alertId = $state<number | null>(null);
	let alertTogglePending = $state(false);

	$effect(() => {
		alertActive = existingAlertId != null;
		alertId = existingAlertId;
	});

	// Fetch similar boats whenever the drawer opens for a new boat.
	$effect(() => {
		if (open && boatId) {
			loadSimilar();
		}
	});

	async function loadSimilar() {
		if (initialData && initialData.length > 0) {
			similarBoats = initialData;
			return;
		}
		loading = true;
		error = null;
		similarBoats = [];
		try {
			const response = await apiService.getSimilarBoats(boatId);
			if (response.success && response.data) {
				similarBoats = response.data.items ?? [];
				if (similarBoats.length === 0) {
					error = 'No similar boats found yet. Try again later as more listings get indexed.';
				}
			} else {
				error = response.error || 'Unable to load similar boats right now.';
			}
		} catch (err) {
			log.error('Failed to fetch similar boats', err);
			error = 'Something went wrong fetching similar boats.';
		} finally {
			loading = false;
		}
	}

	async function toggleBackgroundAlert() {
		if (alertTogglePending) return;

		if (!isPro && !alertActive) {
			notifications.add({
				type: 'warning',
				title: 'Pro Feature',
				message: 'Upgrade to Pro to automatically track similar boats as new listings appear.',
				duration: 5000,
				action: {
					label: 'Upgrade',
					handler: () => {
						window.location.href = '/app/subscription';
					}
				}
			});
			return;
		}

		alertTogglePending = true;
		try {
			if (alertActive && alertId != null) {
				const response = await apiService.deleteAlertSubscription(alertId);
				if (response.success) {
					alertActive = false;
					alertId = null;
					notifications.add({
						type: 'info',
						title: 'Tracking Stopped',
						message: `You will no longer receive alerts for boats similar to ${boatTitle}.`,
						duration: 3000
					});
					onAlertChange?.(false, null);
				} else {
					throw new Error('Failed to remove similar alert');
				}
			} else {
				const response = await apiService.createAlertSubscription({
					kind: AlertSubscriptionKind.SimilarBoatWatch,
					name: `Similar to ${boatTitle}`,
					criteria: {
						seed: { '$type': 'single', boatListingId: boatId },
						similarityThreshold: 0.7
					},
					preferencesOverride: { email: true, push: true }
				});
				if (response.success && response.data) {
					alertActive = true;
					alertId = response.data.id;
					notifications.add({
						type: 'success',
						title: 'Tracking Enabled',
						message: `We'll notify you when new boats similar to ${boatTitle} are listed.`,
						duration: 3000
					});
					onAlertChange?.(true, response.data.id);
				} else {
					throw new Error('Failed to create similar alert');
				}
			}
		} catch (err) {
			log.error('Similar-boats alert toggle failed', err);
			notifications.add({
				type: 'error',
				title: 'Error',
				message: alertActive
					? 'Could not remove the tracking alert.'
					: 'Could not create the tracking alert.',
				duration: 5000
			});
		} finally {
			alertTogglePending = false;
		}
	}

	function handleClose() {
		open = false;
		onClose?.();
	}

	function formatLocation(boat: BoatListing): string {
		return [boat.city, boat.state].filter(Boolean).join(', ');
	}

	function openBoat(b: BoatListing, e: MouseEvent) {
		// Let middle-click / cmd-click fall through to browser default
		if (e.metaKey || e.ctrlKey || e.button === 1) return;
		e.preventDefault();
		window.location.href = `/app/boat-listings/${b.id}`;
	}
</script>

<Sheet.Root bind:open>
	<Sheet.Content side="right" class="w-full sm:max-w-2xl p-0 flex flex-col">
		<!-- Header -->
		<div class="flex-shrink-0 border-b border-border bg-gradient-to-r from-purple-50 via-indigo-50 to-purple-50 dark:from-purple-950/40 dark:via-indigo-950/40 dark:to-purple-950/40 px-6 py-5">
			<div class="flex items-start justify-between gap-4">
				<div class="min-w-0">
					<div class="flex items-center gap-2 text-sm font-semibold text-purple-600 dark:text-purple-400 uppercase tracking-wider">
						<Sparkles class="w-4 h-4" />
						Similar boats
					</div>
					<h2 class="text-xl font-bold text-neutral-900 dark:text-white mt-1 truncate">
						{boatTitle}
					</h2>
					<p class="text-sm text-neutral-600 dark:text-neutral-400 mt-0.5">
						Embedding-based matches across the market
					</p>
				</div>
				<button
					type="button"
					onclick={handleClose}
					class="flex-shrink-0 p-1.5 rounded-lg text-neutral-500 hover:bg-white/60 dark:hover:bg-neutral-800 hover:text-neutral-900 dark:hover:text-white transition-colors"
					aria-label="Close drawer"
				>
					<X class="w-5 h-5" />
				</button>
			</div>
		</div>

		<!-- Body (scrollable) -->
		<div class="flex-1 overflow-y-auto">
			{#if loading}
				<div class="flex flex-col items-center justify-center h-full py-20 text-neutral-500">
					<Loader2 class="w-8 h-8 animate-spin mb-3" />
					<p class="text-sm">Finding similar boats…</p>
				</div>
			{:else if error}
				<div class="flex flex-col items-center justify-center py-20 px-6 text-center">
					<div class="w-14 h-14 rounded-full bg-neutral-100 dark:bg-neutral-800 flex items-center justify-center mb-4">
						<Anchor class="w-7 h-7 text-neutral-400" />
					</div>
					<p class="text-sm text-neutral-600 dark:text-neutral-400 max-w-sm">{error}</p>
					<Button.Root variant="outline" size="sm" class="mt-4" onclick={loadSimilar}>
						Try again
					</Button.Root>
				</div>
			{:else}
				<div class="p-4 sm:p-6">
					<p class="text-xs text-neutral-500 dark:text-neutral-400 mb-4">
						Showing {similarBoats.length} matches ranked by semantic similarity
					</p>
					<div class="grid grid-cols-1 gap-3">
						{#each similarBoats as boat (boat.id)}
							<a
								href="/app/boat-listings/{boat.id}"
								onclick={(e) => openBoat(boat, e)}
								class="group flex gap-4 p-3 bg-card dark:bg-neutral-900/40 border border-border dark:border-neutral-800 rounded-xl hover:border-purple-300 dark:hover:border-purple-700 hover:shadow-depth-2 transition-all"
								in:fade={{ duration: 200 }}
							>
								<!-- Thumbnail -->
								<div class="flex-shrink-0 w-24 h-24 rounded-lg overflow-hidden bg-gradient-to-br from-ocean-100 to-aqua-100 dark:from-ocean-900 dark:to-aqua-900">
									{#if boat.mainImageUrl}
										<img
											src={boat.mainImageUrl}
											alt={`${boat.year ?? ''} ${boat.make ?? ''} ${boat.model ?? ''}`.trim()}
											class="w-full h-full object-cover group-hover:scale-105 transition-transform duration-500"
										/>
									{:else}
										<div class="w-full h-full flex items-center justify-center">
											<Anchor class="w-8 h-8 text-ocean-400" />
										</div>
									{/if}
								</div>

								<!-- Details -->
								<div class="flex-1 min-w-0">
									<h4 class="font-semibold text-neutral-900 dark:text-white truncate group-hover:text-purple-600 dark:group-hover:text-purple-400 transition-colors">
										{boat.year ?? ''} {boat.make ?? ''} {boat.model ?? ''}
									</h4>
									<div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400 mt-1">
										{#if boat.lengthOverall}
											<span>{boat.lengthOverall}ft</span>
										{/if}
										{#if formatLocation(boat)}
											<span>•</span>
											<span class="flex items-center gap-1 truncate">
												<MapPin class="w-3 h-3 flex-shrink-0" />
												{formatLocation(boat)}
											</span>
										{/if}
									</div>
									<div class="flex items-center justify-between mt-2">
										<p class="text-base font-bold text-ocean-600 dark:text-ocean-400">
											{boat.price ? formatPrice(boat.price) : 'Price on request'}
										</p>
										<ExternalLink class="w-4 h-4 text-neutral-400 group-hover:text-purple-600 dark:group-hover:text-purple-400 transition-colors" />
									</div>
								</div>
							</a>
						{/each}
					</div>
				</div>
			{/if}
		</div>

		<!-- Footer: background-alert opt-in -->
		<div class="flex-shrink-0 border-t border-border bg-neutral-50 dark:bg-neutral-900/60 px-6 py-4">
			<div class="flex items-center justify-between gap-4">
				<div class="min-w-0">
					<div class="flex items-center gap-2">
						<Bell class="w-4 h-4 text-purple-600 dark:text-purple-400 flex-shrink-0" />
						<p class="text-sm font-semibold text-neutral-900 dark:text-white">
							Keep finding similar
						</p>
						{#if !isPro}
							<Badge variant="secondary" class="text-[10px] px-1.5 py-0">Pro</Badge>
						{/if}
					</div>
					<p class="text-xs text-neutral-500 dark:text-neutral-400 mt-0.5">
						Get notified when new boats like this one hit the market
					</p>
				</div>
				<Button.Root
					variant={alertActive ? 'default' : 'outline'}
					size="sm"
					disabled={alertTogglePending}
					onclick={toggleBackgroundAlert}
					class={alertActive
						? 'bg-purple-600 hover:bg-purple-700 text-white border-purple-600'
						: ''}
				>
					{#if alertTogglePending}
						<Loader2 class="w-4 h-4 mr-1.5 animate-spin" />
						{alertActive ? 'Removing…' : 'Enabling…'}
					{:else if alertActive}
						<Heart class="w-4 h-4 mr-1.5 fill-current" />
						Tracking
					{:else}
						<Bell class="w-4 h-4 mr-1.5" />
						Enable
					{/if}
				</Button.Root>
			</div>
		</div>
	</Sheet.Content>
</Sheet.Root>
