<script>
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { page } from '$app/stores';
	import * as Tooltip from '$lib/components/ui/tooltip';
	import { userLocationStore } from '$lib/stores/userLocationStore.svelte';
	import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { atlasStore } from '$lib/stores/atlasStore.svelte';
	import UpgradePrompt from '$lib/components/common/UpgradePrompt.svelte';
	import PastDueBanner from '$lib/components/billing/PastDueBanner.svelte';
	import GlossaryFloatingPopup from '$lib/components/atlas/GlossaryFloatingPopup.svelte';
	import KeyboardShortcutHelp from '$lib/components/common/KeyboardShortcutHelp.svelte';

	let { children } = $props();

	// S08 (FIND-101): a failed renewal is visible on every app page, not only on Billing.
	let pastDue = $derived(authStore.isAuthenticated ? subscriptionStore.pastDue : null);
	let pastDuePlanName = $derived(
		pastDue ? subscriptionStore.plans.find((p) => p.id === pastDue.planId)?.name : undefined
	);

	// Initialize user location store for travel estimator and location features
	onMount(() => {
		userLocationStore.initialize();
		// Initialize subscription data when user is authenticated
		if (authStore.isAuthenticated) {
			subscriptionStore.initialize();
		}
		// Warm the sailing atlas glossary so the inline highlighter has
		// data ready on any page that uses <GlossaryText>. One small
		// fetch shared across the whole authenticated app.
		void atlasStore.loadGlossary();
	});

	// W2-6: redirect unauthenticated visitors to /login with a returnUrl.
	// Without this guard a user hitting /app/* with no token sees the
	// "Loading…" sr-only spinner forever (authStore.isReady is true after
	// hydration, but no token means !isAuthenticated, and the layout had
	// no redirect path). Page-level guards on a handful of /app/* routes
	// caught some cases; this closes the rest.
	$effect(() => {
		if (authStore.isReady && !authStore.isAuthenticated) {
			const returnUrl = $page.url.pathname + $page.url.search;
			void goto(`/login?redirect=${encodeURIComponent(returnUrl)}`, { replaceState: true });
		}
	});

	// Re-initialize subscription data when auth state changes.
	// Only triggers when auth state changes AND we have no usage data yet.
	// IMPORTANT: We only check `!subscriptionStore.usage` (not `!currentSubscription`)
	// because subscriptionStore.initialize() calls fetchStatus() and fetchUsage() in
	// parallel. If fetchStatus() completes first and sets currentSubscription, the
	// old guard `!currentSubscription` would become false and prevent this $effect
	// from re-triggering, even though fetchUsage() may not have completed yet.
	// Since usage is the critical dependency for FeatureGate (which blocks AI pages),
	// we must ensure it always gets populated.
	// Also checks !loading.usage and !errors.usage to prevent infinite retries if
	// fetchUsage() fails (which would leave usage null and re-trigger this $effect).
	$effect(() => {
		if (authStore.isAuthenticated && !subscriptionStore.usage
			&& !subscriptionStore.loading.usage && !subscriptionStore.errors.usage) {
			subscriptionStore.initialize();
		}
	});
</script>

<Tooltip.Provider>
	<div class="flex flex-col flex-1">
		<PastDueBanner notice={pastDue} planName={pastDuePlanName} />
		<div class="flex-1">
			{#if authStore.isReady}
				{@render children()}
			{:else}
				<!-- Auth-ready gate: defer rendering protected pages until
				     authStore.initialize() (called from the root layout) finishes
				     hydrating from localStorage. Without this gate, child
				     components (e.g. VoyagePreviewCard) fire authenticated XHRs
				     in their onMount before the auth store's token has been
				     applied to apiService, producing a 401 cascade on first
				     page load after token injection in E2E tests. -->
				<div
					class="flex items-center justify-center min-h-[40vh]"
					data-testid="app-auth-loading"
					aria-busy="true"
					aria-live="polite"
				>
					<span class="sr-only">Loading…</span>
				</div>
			{/if}
		</div>
	</div>
	<!-- Global floating glossary popup — intercepts hover on any
	     .atlas-glossary-link element in the DOM (articles, boat pages,
	     journey events) and shows a rich definition card. -->
	<GlossaryFloatingPopup />
</Tooltip.Provider>

<!-- Subscription limit upgrade modal (shown when user hits plan limits) -->
<UpgradePrompt />

<!-- Global "?" keyboard shortcut help dialog -->
<KeyboardShortcutHelp />