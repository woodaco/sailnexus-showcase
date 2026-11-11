<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount, setContext } from 'svelte';
	import { Clock, RefreshCw } from '@lucide/svelte';
	import { apiService } from '$lib/services/apiService';
	import * as extractionReviewService from '$lib/services/extractionReviewService';
	import { Button } from '$lib/components/ui/button';
	import { Badge } from '$lib/components/ui/badge';
	import { AdminPage } from '$lib/components/admin/shell';
	import { tabsForParent } from '$lib/components/admin/sidebar/adminMenuConfig';
	import ModerationStatsCards from './sections/ModerationStatsCards.svelte';
	import { ADMIN_MODERATION_CONTEXT, type AdminModerationContext } from './context';
	import type { Snippet } from 'svelte';

	interface Props {
		children: Snippet;
	}

	let { children }: Props = $props();

	const tabs = tabsForParent('Moderation');

	let userListingsCount = $state(0);
	let userBoatsCount = $state(0);
	let extractedListingsCount = $state(0);
	let extractedBoatsCount = $state(0);
	let refreshing = $state(false);

	let totalPendingCount = $derived(
		userListingsCount + userBoatsCount + extractedListingsCount + extractedBoatsCount
	);

	async function refreshCounts() {
		refreshing = true;
		try {
			const [userListingsRes, userBoatsRes, extractedListingsRes, extractedBoatsRes] = await Promise.all([
				apiService.getPendingSubmissions(1, 1, true, false),
				apiService.getPendingSubmissions(1, 1, false, false),
				extractionReviewService.getPendingReviews({ status: 'Pending', page: 1, pageSize: 1 }),
				apiService.getPendingSubmissions(1, 1, false, true)
			]);
			userListingsCount = userListingsRes.data?.totalCount || 0;
			userBoatsCount = userBoatsRes.data?.totalCount || 0;
			extractedListingsCount = extractedListingsRes.totalCount || 0;
			extractedBoatsCount = extractedBoatsRes.data?.totalCount || 0;
		} catch (err) {
			logger.error('Error loading submission counts:', err);
		} finally {
			refreshing = false;
		}
	}

	onMount(refreshCounts);

	const ctx: AdminModerationContext = {
		get userListingsCount() {
			return userListingsCount;
		},
		get userBoatsCount() {
			return userBoatsCount;
		},
		get extractedListingsCount() {
			return extractedListingsCount;
		},
		get extractedBoatsCount() {
			return extractedBoatsCount;
		},
		get anyLoading() {
			return refreshing;
		},
		adjustUserListings: (delta) => {
			userListingsCount = Math.max(0, userListingsCount + delta);
		},
		adjustUserBoats: (delta) => {
			userBoatsCount = Math.max(0, userBoatsCount + delta);
		},
		adjustExtractedListings: (delta) => {
			extractedListingsCount = Math.max(0, extractedListingsCount + delta);
		},
		adjustExtractedBoats: (delta) => {
			extractedBoatsCount = Math.max(0, extractedBoatsCount + delta);
		},
		refreshCounts
	};
	setContext(ADMIN_MODERATION_CONTEXT, ctx);
</script>

<svelte:head>
	<title>Moderation queue — SailNexus</title>
</svelte:head>

<AdminPage
	title="Moderation queue"
	description="Review and approve all pending content"
	{tabs}
>
	{#snippet actions()}
		<Badge variant="outline" class="border-cyan-400/30 text-cyan-100">
			<Clock class="w-3 h-3 mr-1" />
			{totalPendingCount} pending
		</Badge>
		<Button variant="outline" onclick={refreshCounts} disabled={refreshing}>
			<RefreshCw class="w-4 h-4 sm:mr-2 {refreshing ? 'animate-spin' : ''}" />
			<span class="hidden sm:inline">Refresh</span>
		</Button>
	{/snippet}

	<div class="space-y-6">
		<ModerationStatsCards
			{userListingsCount}
			{userBoatsCount}
			{extractedListingsCount}
			{extractedBoatsCount}
		/>

		{@render children()}
	</div>
</AdminPage>
