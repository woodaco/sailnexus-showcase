<script lang="ts">
	import { Bell, Plus, Trash2 } from '@lucide/svelte';
	import CollapsibleWidget from './CollapsibleWidget.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import { fly } from 'svelte/transition';
	import {
		AlertSubscriptionKind,
		parseCriteria,
		type AlertSubscription,
		type BoatWatchCriteria
	} from '$lib/services/apiService';

	let {
		priceAlerts,
		formatPrice,
		onCreateAlert,
		onDeletePriceAlert,
		onToggleAlertActive
	}: {
		priceAlerts: AlertSubscription[];
		formatPrice: (price: number) => string;
		onCreateAlert: () => void;
		onDeletePriceAlert: (alertId: number) => void;
		onToggleAlertActive: (alertId: number, isActive: boolean) => void;
	} = $props();
</script>

<CollapsibleWidget
	widgetId="price-alerts"
	testId="price-alerts-widget"
	accentGradient="from-aqua-400 via-emerald-400 to-aqua-400"
	minHeight=""
>
	{#snippet headerContent()}
		<div class="flex items-center justify-between w-full">
			<h3 class="text-xl font-bold text-neutral-900 dark:text-white flex items-center gap-3">
				<div class="w-8 h-8 rounded-lg bg-gradient-to-br from-aqua-100 to-aqua-200
					dark:from-aqua-900 dark:to-aqua-800 flex items-center justify-center">
					<Bell class="w-4 h-4 text-aqua-600 dark:text-aqua-400" />
				</div>
				Active Price Alerts
			</h3>
			<Button onclick={onCreateAlert} variant="secondary" data-testid="create-alert-btn" icon={Plus} iconPosition="left" size="sm" class="mr-2">
				Browse Boats to Watch
			</Button>
		</div>
	{/snippet}

	{#snippet children()}
		<div class="p-6">
		   {#if priceAlerts.length > 0}
			   <div class="space-y-3">
				   {#each (priceAlerts || []).slice(0, 3) as alert, index}
					   {@const boatCriteria = alert.kind === AlertSubscriptionKind.BoatWatch ? parseCriteria<BoatWatchCriteria>(alert) : null}
					   {@const boatId = boatCriteria?.boatListingId}
					   {@const hrefValue = boatId ? `/app/boat-listings/${boatId}` : undefined}
					   {@const active = !alert.pausedUntil || new Date(alert.pausedUntil).getTime() < Date.now()}
					   {@const alertTitle = alert.name || alert.kindLabel || 'Alert'}
					   <svelte:element
						   this={hrefValue ? 'a' : 'div'}
						   href={hrefValue}
						   class="group/alert relative flex items-stretch gap-4 p-4 pl-5
							bg-card dark:bg-neutral-800/50
							rounded-2xl border border-border/60 dark:border-neutral-700/50
							shadow-sm hover:shadow-depth-2 hover:border-aqua-300 dark:hover:border-aqua-600
							hover:scale-[1.01] hover:-translate-y-1
							active:translate-y-0 active:shadow-md
							transition-all duration-400 ease-out block"
						   in:fly={{ y: 20, duration: 400, delay: index * 80 }}>

						   <div class="absolute left-0 top-4 bottom-4 w-1 rounded-full
							   {active
								   ? 'bg-gradient-to-b from-emerald-400 to-emerald-600'
								   : 'bg-neutral-300 dark:bg-neutral-600'}"></div>

						   <div class="w-16 h-16 rounded-xl bg-gradient-to-br from-aqua-100 to-emerald-100 dark:from-aqua-900 dark:to-emerald-900 flex items-center justify-center flex-shrink-0">
							   <Bell class="w-6 h-6 text-aqua-600 dark:text-aqua-400" />
						   </div>

						   <div class="flex-1 min-w-0">
							   <div class="flex items-center gap-2 flex-wrap">
								   <h4 class="font-semibold text-neutral-900 dark:text-white text-base truncate group-hover/alert:text-ocean-600 dark:group-hover/alert:text-ocean-400 transition-colors">
									   {alertTitle}
								   </h4>
								   <span class="shrink-0 text-[10px] font-semibold uppercase tracking-wide px-1.5 py-0.5 rounded bg-ocean-500/15 text-ocean-700 dark:text-ocean-400">
									   {alert.kindLabel}
								   </span>
							   </div>

							   <p class="text-sm text-neutral-500 mt-1">
								   {#if boatCriteria?.priceDropAbs && boatCriteria?.basisPrice}
									   Alert when price drops to <span class="font-medium text-ocean-600">{formatPrice(boatCriteria.basisPrice - boatCriteria.priceDropAbs)}</span>
								   {:else if boatCriteria?.basisPrice}
									   Watching from <span class="font-medium text-ocean-600">{formatPrice(boatCriteria.basisPrice)}</span>
								   {:else if alert.matchCount > 0}
									   Matched {alert.matchCount} time{alert.matchCount === 1 ? '' : 's'}
								   {:else}
									   Waiting for first match
								   {/if}
							   </p>
						   </div>

						   <div class="flex items-center gap-2 flex-shrink-0 self-center">
							   <button type="button"
								   onclick={(e) => { e.preventDefault(); e.stopPropagation(); onToggleAlertActive(alert.id, active); }}
								   class="cursor-pointer"
								   aria-label={active ? 'Pause alert' : 'Resume alert'}
								   title={active ? 'Click to pause' : 'Click to resume'}>
								   {#if active}
									   <span class="flex items-center gap-1.5 px-3 py-1 rounded-full text-xs font-semibold
										   bg-gradient-to-r from-emerald-500 to-emerald-600 text-white
										   shadow shadow-emerald-500/30 hover:from-emerald-600 hover:to-emerald-700 transition-all">
										   <span class="w-1.5 h-1.5 rounded-full bg-white animate-pulse"></span>
										   Active
									   </span>
								   {:else}
									   <span class="px-3 py-1 rounded-full text-xs font-medium
										   bg-neutral-100 dark:bg-neutral-700 text-neutral-500
										   hover:bg-neutral-200 dark:hover:bg-neutral-600 transition-colors">
										   Paused
									   </span>
								   {/if}
							   </button>

							   <button type="button"
								   onclick={(e) => { e.preventDefault(); e.stopPropagation(); onDeletePriceAlert(alert.id); }}
								   class="p-2 rounded-lg text-neutral-400 hover:text-red-500
									   hover:bg-red-50 dark:hover:bg-red-950/30
									   transition-all duration-200 hover:scale-110"
								   aria-label="Delete alert">
								   <Trash2 class="w-4 h-4" />
							   </button>
						   </div>
					   </svelte:element>
				   {/each}
			   </div>
		   {:else}
				<div class="group/empty2 relative flex flex-col items-center justify-center min-h-[280px] p-10
					bg-gradient-to-br from-emerald-100 via-emerald-50 to-aqua-100
					dark:from-neutral-900 dark:via-neutral-900/90 dark:to-neutral-900/80
					rounded-2xl overflow-hidden">
					<div class="absolute -top-20 -right-20 w-48 h-48
						bg-gradient-to-br from-emerald-200/30 to-transparent dark:from-emerald-800/10 rounded-full blur-3xl pointer-events-none"></div>
					<div class="absolute -bottom-20 -left-20 w-48 h-48
						bg-gradient-to-br from-aqua-200/30 to-transparent dark:from-aqua-800/10 rounded-full blur-3xl pointer-events-none"></div>

					<div class="relative mb-6">
						<div class="w-20 h-20 rounded-2xl bg-gradient-to-br from-aqua-400 to-emerald-500
							flex items-center justify-center shadow-ocean-lg
							group-hover/empty2:scale-110 group-hover/empty2:rotate-3 group-hover/empty2:shadow-2xl transition-all duration-300">
							<Bell class="w-10 h-10 text-white group-hover/empty2:drop-shadow-lg transition-all duration-300" />
						</div>
					</div>

					<h4 class="text-xl font-bold text-neutral-800 dark:text-neutral-100 mb-2 relative z-10">
						No active price alerts
					</h4>
					<p class="text-sm text-neutral-600 dark:text-neutral-400 mb-6 max-w-xs text-center leading-relaxed relative z-10">
						Favorite a boat, watch a model, or save a search to start receiving alerts.
					</p>
					<Button onclick={onCreateAlert}
						class="bg-gradient-to-r from-aqua-600 to-emerald-600 hover:from-aqua-500 hover:to-emerald-500
							text-white px-6 py-2.5 font-semibold rounded-xl
							shadow-ocean hover:shadow-ocean-lg hover:scale-105 transition-all duration-300 relative z-10">
						Browse Boats to Watch
					</Button>
				</div>
		   {/if}
		</div>
	{/snippet}
</CollapsibleWidget>
