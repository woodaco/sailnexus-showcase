<script lang="ts">
	import { pageEntrance } from '$lib/actions/pageEntrance';
	import { logger } from '$lib/utils/logger';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import {
		apiService,
		AlertSubscriptionKind,
		type BoatListingComparisonAnalysis,
		type SemanticSimilarityResponse
	} from '$lib/services/apiService';
	import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
	import { goto } from '$app/navigation';
	import { page } from '$app/stores';
	import { onMount } from 'svelte';
	import { fly } from 'svelte/transition';
	import type { BoatListing, Boat } from '$lib/types/boat';
	import ModelComparisonMatrix from '$lib/components/boats/ModelComparisonMatrix.svelte';
	import SpecRadarChart from '$lib/components/comparison/SpecRadarChart.svelte';
	import ReplaceBoatDialog from '$lib/components/comparison/ReplaceBoatDialog.svelte';
	import * as Tabs from '$lib/components/ui/tabs';
	import * as Tooltip from '$lib/components/ui/tooltip';
	import * as Card from '$lib/components/ui/card';
	import { Compass } from '@lucide/svelte';

	import HeroHeader from './sections/HeroHeader.svelte';
	import EmptyState from './sections/EmptyState.svelte';
	import ModelComparisonView from './sections/ModelComparisonView.svelte';
	import BoatCardGrid from './sections/BoatCardGrid.svelte';
	import SemanticSimilarityCard from './sections/SemanticSimilarityCard.svelte';
	import ComparisonTable from './sections/ComparisonTable.svelte';
	import AIAnalysisCard from './sections/AIAnalysisCard.svelte';
	import LightboxDialog from './sections/LightboxDialog.svelte';

	// State
	let comparisonBoats = $derived(boatStore.comparisonBoats as BoatListing[]);
	let comparisonModels = $derived(boatStore.comparisonBoatModels as Boat[]);
	let activeMode = $state<'listings' | 'models'>('listings');
	let comparisonAnalysis = $state<BoatListingComparisonAnalysis | null>(null);
	let analysisError = $state<string | null>(null);
	let isLoadingAnalysis = $state(false);
	let mounted = $state(false);
	let expandedSections = $state<Set<string>>(new Set(['basic', 'dimensions', 'engine', 'construction', 'accommodations', 'performance']));

	// Image lightbox state
	let lightboxOpen = $state(false);
	let lightboxBoat = $state<BoatListing | null>(null);

	// Replace-boat dialog state
	let replaceDialogOpen = $state(false);
	let replaceTargetBoat = $state<BoatListing | null>(null);

	// Semantic similarity state
	let semanticSimilarity = $state<SemanticSimilarityResponse | null>(null);
	let isLoadingSimilarity = $state(false);
	let similarityError = $state<string | null>(null);

	// Bulk watch
	let isWatchingAll = $state(false);

	const MAX_COMPARISON_BOATS = 3;

	function openReplaceDialog(boat: BoatListing) {
		replaceTargetBoat = boat;
		replaceDialogOpen = true;
	}

	function handleReplaceSelected(replacement: BoatListing) {
		const target = replaceTargetBoat;
		if (!target) return;
		if (target.id === replacement.id) return;
		boatStore.removeFromComparison(target.id);
		boatStore.addToComparison(replacement);
		replaceTargetBoat = null;
	}

	async function watchAllComparedBoats() {
		if (comparisonBoats.length === 0) return;

		isWatchingAll = true;
		try {
			const boatLabels = comparisonBoats
				.slice(0, 2)
				.map(b => `${b.year ?? ''} ${b.make ?? ''} ${b.model ?? ''}`.trim())
				.filter(Boolean);
			const extra = comparisonBoats.length > 2 ? ` +${comparisonBoats.length - 2}` : '';
			const groupName = boatLabels.length > 0
				? `Shortlist: ${boatLabels.join(' / ')}${extra}`
				: `Shortlist (${comparisonBoats.length} boats)`;

			const results = await Promise.allSettled(
				comparisonBoats.map((b) =>
					apiService.createAlertSubscription({
						kind: AlertSubscriptionKind.BoatWatch,
						name: `${b.year ?? ''} ${b.make ?? ''} ${b.model ?? ''}`.trim() || groupName,
						criteria: {
							boatListingId: b.id,
							basisPrice: b.price ?? undefined,
							watchAnyPriceChange: true,
							mode: 'default'
						},
						preferencesOverride: { email: true, push: true }
					})
				)
			);

			results.forEach((r, idx) => {
				const boat = comparisonBoats[idx];
				const label = `${boat.year ?? ''} ${boat.make ?? ''} ${boat.model ?? ''}`.trim()
					|| `Boat #${boat.id}`;
				if (r.status === 'fulfilled' && r.value.success) {
					notifications.add({
						type: 'success',
						title: 'Alert created',
						message: label,
						duration: 3500
					});
				} else {
					const reason = r.status === 'rejected'
						? (r.reason instanceof Error ? r.reason.message : 'Failed')
						: (r.value.error ?? 'Already watched or failed');
					notifications.add({
						type: 'warning',
						title: 'Alert skipped',
						message: `${label}: ${reason}`,
						duration: 3500
					});
				}
			});

			const successCount = results.filter(
				(r) => r.status === 'fulfilled' && r.value.success
			).length;
			const failCount = comparisonBoats.length - successCount;

			if (successCount > 0) {
				const plural = successCount === 1 ? '' : 's';
				notifications.add({
					type: 'success',
					title: `Created ${successCount} price-drop alert${plural}`,
					message:
						failCount > 0
							? `One alert per boat — ${failCount} already had an active alert and were skipped.`
							: 'One alert per boat — we\'ll notify you on any price drop.',
					duration: 6000,
					action: {
						label: 'View Alerts',
						handler: () => goto('/app/alerts')
					}
				});
			} else {
				notifications.add({
					type: 'error',
					title: 'Could not create alerts',
					message: 'Failed to create watch alerts for the comparison set'
				});
			}
		} catch (err) {
			logger.error('Failed to bulk watch compared boats', err);
			notifications.add({
				type: 'error',
				title: 'Could not create alerts',
				message: err instanceof Error ? err.message : 'Unexpected error'
			});
		} finally {
			isWatchingAll = false;
		}
	}

	// URL <-> store sync. Deep-links like /app/comparison?ids=12,34,56 hydrate
	// the comparison tray from the URL; subsequent add/remove pushes update
	// the URL so the back button + share-link flow work. `isSyncingFromUrl`
	// suppresses the URL writeback while we're applying URL state to the
	// store (otherwise the effect would push back the same ids it just read,
	// stomping on history).
	let isSyncingFromUrl = $state(false);

	async function hydrateFromUrl() {
		const idsParam = $page.url.searchParams.get('ids');
		if (!idsParam) return;
		const requested = idsParam
			.split(',')
			.map((s) => parseInt(s.trim(), 10))
			.filter((n) => Number.isFinite(n) && n > 0)
			.slice(0, MAX_COMPARISON_BOATS);
		if (requested.length === 0) return;

		const existing = new Set(boatStore.comparisonBoats.map((b) => b.id));
		const missing = requested.filter((id) => !existing.has(id));
		if (missing.length === 0) return;

		isSyncingFromUrl = true;
		try {
			const fetched = await Promise.allSettled(
				missing.map((id) => apiService.getBoatListing(id))
			);
			for (const result of fetched) {
				if (result.status !== 'fulfilled') continue;
				const r = result.value;
				if (r.success && r.data) {
					boatStore.addToComparison(r.data);
				}
			}
		} finally {
			isSyncingFromUrl = false;
		}
	}

	function syncIdsToUrl(ids: number[]) {
		if (isSyncingFromUrl) return;
		if (typeof window === 'undefined') return;
		const url = new URL(window.location.href);
		if (ids.length > 0) {
			url.searchParams.set('ids', ids.join(','));
		} else {
			url.searchParams.delete('ids');
		}
		const target = url.pathname + (url.search ? url.search : '') + url.hash;
		// goto with replaceState=false would push history on every toggle.
		// Use replaceState so each tray change updates the URL in-place and
		// only deep-link navigations (forward/back) create history entries.
		void goto(target, { replaceState: true, keepFocus: true, noScroll: true });
	}

	$effect(() => {
		if (!mounted) return;
		const ids = comparisonBoats.map((b) => b.id);
		syncIdsToUrl(ids);
	});

	onMount(async () => {
		await hydrateFromUrl();
		mounted = true;
		subscriptionStore.fetchStatus();
		boatStore.loadFavorites();

		const listingOverflow = boatStore.comparisonBoats.length - MAX_COMPARISON_BOATS;
		if (listingOverflow > 0) {
			const dropped = boatStore.comparisonBoats.slice(MAX_COMPARISON_BOATS);
			for (const extra of dropped) {
				boatStore.removeFromComparison(extra.id);
			}
			notifications.add({
				type: 'info',
				title: 'Comparison limited to 3 boats',
				message: `Removed ${listingOverflow} extra boat${listingOverflow === 1 ? '' : 's'} from your comparison. You can compare up to ${MAX_COMPARISON_BOATS} boats at a time.`,
				duration: 6000
			});
		}

		const modelOverflow = boatStore.comparisonBoatModels.length - MAX_COMPARISON_BOATS;
		if (modelOverflow > 0) {
			const droppedModels = boatStore.comparisonBoatModels.slice(MAX_COMPARISON_BOATS);
			for (const extra of droppedModels) {
				boatStore.removeFromBoatModelComparison(extra.id);
			}
			notifications.add({
				type: 'info',
				title: 'Model comparison limited to 3',
				message: `Removed ${modelOverflow} extra model${modelOverflow === 1 ? '' : 's'} from your comparison. You can compare up to ${MAX_COMPARISON_BOATS} models at a time.`,
				duration: 6000
			});
		}
	});

	$effect(() => {
		const hasListings = comparisonBoats.length > 0;
		const hasModels = comparisonModels.length > 0;
		if (hasModels && !hasListings) activeMode = 'models';
		else if (hasListings && !hasModels) activeMode = 'listings';
	});

	$effect(() => {
		const boats = comparisonBoats;
		if (boats.length === 2 && mounted && subscriptionStore.isPro) {
			loadSemanticSimilarity(boats[0].id, boats[1].id);
		} else {
			semanticSimilarity = null;
			similarityError = null;
		}
	});

	async function loadSemanticSimilarity(boatId1: number, boatId2: number) {
		isLoadingSimilarity = true;
		similarityError = null;
		try {
			const response = await apiService.getSemanticSimilarity(boatId1, boatId2);
			if (response.success && response.data) {
				semanticSimilarity = response.data;
			} else {
				similarityError = response.error || 'Unable to compute similarity';
			}
		} catch (err) {
			similarityError = err instanceof Error ? err.message : 'Failed to load similarity';
			logger.warn('Failed to load semantic similarity', { error: similarityError });
		} finally {
			isLoadingSimilarity = false;
		}
	}

	$effect(() => {
		const count = comparisonBoats.length;
		// Track isPro so the analysis (re)loads once subscription status resolves.
		const isPro = subscriptionStore.isPro;
		if (count >= 2 && mounted && isPro) {
			loadComparisonAnalysis();
		} else if (count < 2) {
			comparisonAnalysis = null;
			analysisError = null;
		}
	});

	// Real LLM-authored comparison narrative. The endpoint is Pro-gated, so we
	// only call it for Pro members; non-Pro users see an upgrade prompt in the
	// card. There is no fabricated client-side fallback — on failure the card
	// surfaces an honest error/retry state.
	async function loadComparisonAnalysis() {
		if (comparisonBoats.length < 2) return;
		if (!subscriptionStore.isPro) {
			comparisonAnalysis = null;
			analysisError = null;
			return;
		}

		isLoadingAnalysis = true;
		analysisError = null;
		try {
			const ids = comparisonBoats.map(boat => boat.id);
			const response = await apiService.getListingComparisonAnalysis(ids);

			if (response.success && response.data) {
				comparisonAnalysis = response.data;
			} else {
				comparisonAnalysis = null;
				analysisError = response.error || 'Unable to generate AI analysis.';
			}
		} catch (error) {
			comparisonAnalysis = null;
			analysisError = error instanceof Error ? error.message : 'Unable to generate AI analysis.';
			logger.error('Failed to load comparison analysis:', error);
		} finally {
			isLoadingAnalysis = false;
		}
	}

	function removeFromComparison(boatId: number) {
		boatStore.removeFromComparison(boatId);
	}

	function isFavorited(boatId: number): boolean {
		return boatStore.favoriteBoats.includes(boatId.toString());
	}

	async function toggleFavorite(boatId: number) {
		await boatStore.toggleFavorite(boatId);
	}

	function clearComparison() {
		boatStore.clearComparison();
		comparisonAnalysis = null;
		analysisError = null;
	}

	async function refreshAnalysis() {
		if (comparisonBoats.length >= 2) {
			await loadComparisonAnalysis();
		}
	}

	function openLightbox(boat: BoatListing) {
		lightboxBoat = boat;
		lightboxOpen = true;
	}

	function toggleSection(section: string) {
		const newSet = new Set(expandedSections);
		if (newSet.has(section)) {
			newSet.delete(section);
		} else {
			newSet.add(section);
		}
		expandedSections = newSet;
	}

	function exportPdf() {
		window.print();
	}

	function handleClear() {
		if (activeMode === 'listings') {
			clearComparison();
		} else {
			boatStore.clearBoatModelComparison();
		}
	}
</script>

<svelte:head>
	<title>Compare Boats — SailNexus</title>
	<meta name="description" content="Compare sailboat specifications, prices, and features side by side." />
</svelte:head>

<Tooltip.Provider>
<div class="w-full min-h-screen bg-gradient-to-br from-slate-50 via-indigo-50 to-purple-50 dark:from-slate-900 dark:via-slate-800 dark:to-indigo-950" data-testid="comparison-page" use:pageEntrance>
	<HeroHeader
		{comparisonBoats}
		{comparisonModels}
		{activeMode}
		{isLoadingAnalysis}
		{isWatchingAll}
		onWatchAll={watchAllComparedBoats}
		onRefresh={refreshAnalysis}
		onExportPdf={exportPdf}
		onClear={handleClear}
	/>

	<div class="container-wide py-8">
		{#if comparisonBoats.length > 0 || comparisonModels.length > 0}
			<Tabs.Root value={activeMode} onValueChange={(v) => { activeMode = v as 'listings' | 'models'; }}>
				<Tabs.List class="mb-6">
					<Tabs.Trigger value="listings" disabled={comparisonBoats.length === 0}>
						Listings ({comparisonBoats.length})
					</Tabs.Trigger>
					<Tabs.Trigger value="models" disabled={comparisonModels.length === 0}>
						Models ({comparisonModels.length})
					</Tabs.Trigger>
				</Tabs.List>
			</Tabs.Root>
		{/if}

		{#if comparisonBoats.length === 0 && comparisonModels.length === 0}
			<EmptyState />
		{:else if activeMode === 'models'}
			<ModelComparisonView
				{comparisonModels}
				onRemove={(id) => boatStore.removeFromBoatModelComparison(id)}
				onClear={() => boatStore.clearBoatModelComparison()}
			/>
		{:else}
			<BoatCardGrid
				{comparisonBoats}
				{isFavorited}
				onToggleFavorite={toggleFavorite}
				onRemove={removeFromComparison}
				onOpenLightbox={openLightbox}
				onOpenReplace={openReplaceDialog}
			/>

			{#if comparisonBoats.length === 2 && subscriptionStore.isPro}
				<SemanticSimilarityCard
					{comparisonBoats}
					{semanticSimilarity}
					{isLoadingSimilarity}
					{similarityError}
				/>
			{/if}

			{#if comparisonBoats.length >= 2}
				<div class="mb-8" in:fly={{ y: 20, duration: 400, delay: 175 }} data-testid="spec-radar-chart">
					<Card.Root class="overflow-hidden">
						<Card.Header class="bg-gradient-to-r from-cyan-50 to-blue-50 dark:from-cyan-900/20 dark:to-blue-900/20 border-b border-neutral-200 dark:border-neutral-700">
							<Card.Title class="flex items-center gap-2">
								<Compass class="w-5 h-5 text-cyan-600 dark:text-cyan-400" />
								Visual Spec Comparison
							</Card.Title>
						</Card.Header>
						<Card.Content class="p-6">
							<SpecRadarChart boats={comparisonBoats} height={380} />
						</Card.Content>
					</Card.Root>
				</div>
			{/if}

			<ComparisonTable
				{comparisonBoats}
				{expandedSections}
				onToggleSection={toggleSection}
			/>

			{#if comparisonBoats.length >= 2}
				<AIAnalysisCard
					{comparisonBoats}
					{comparisonAnalysis}
					{analysisError}
					{isLoadingAnalysis}
					isPro={subscriptionStore.isPro}
					onRefresh={refreshAnalysis}
					onLoad={loadComparisonAnalysis}
				/>
			{/if}
		{/if}
	</div>
</div>
</Tooltip.Provider>

<ReplaceBoatDialog
	open={replaceDialogOpen}
	currentBoat={replaceTargetBoat}
	excludeIds={comparisonBoats.map((b) => b.id)}
	onSelect={handleReplaceSelected}
	onOpenChange={(v) => { replaceDialogOpen = v; if (!v) replaceTargetBoat = null; }}
/>

<LightboxDialog
	bind:open={lightboxOpen}
	boat={lightboxBoat}
	onOpenChange={(v) => { if (!v) lightboxBoat = null; }}
/>

<style>
	/* Print styles for PDF export */
	@media print {
		:global(nav),
		:global(.sidebar),
		:global(footer),
		:global([data-testid="clear-all-btn"]),
		:global([data-testid="export-pdf-btn"]),
		:global([data-testid="add-comparison-btn"]),
		:global(.print\\:hidden) {
			display: none !important;
		}

		:global(body) {
			background: white !important;
		}

		:global([data-testid="comparison-table"]) {
			width: 100% !important;
			break-inside: avoid;
		}

		:global([data-testid="comparison-boat"]) {
			break-inside: avoid;
			border: 1px solid #e5e7eb !important;
			box-shadow: none !important;
		}

		:global([data-testid="spec-radar-chart"]) {
			break-before: page;
		}

		:global(*) {
			transform: none !important;
			transition: none !important;
		}

		:global(img) {
			max-width: 100% !important;
			break-inside: avoid;
		}
	}
</style>
