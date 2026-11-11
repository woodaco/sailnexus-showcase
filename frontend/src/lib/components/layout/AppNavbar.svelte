<script lang="ts">
	import { onMount } from 'svelte';
	import { page } from '$app/stores';
	import { afterNavigate } from '$app/navigation';
	import { logger } from '$lib/utils/logger';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { boatStore } from '$lib/stores/boatStore.svelte';

	const log = logger.scoped('AppNavbar');
	import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
	import NotificationDropdown from '$lib/components/common/NotificationDropdown.svelte';
	import UserMenu from '$lib/components/common/UserMenu.svelte';
	import { Button } from '$lib/components/ui/button';
	import {
		Sailboat, Search, TrendingUp, GitCompare, Heart, Bell, BookOpen,
		Home, Menu, X, Cog, Zap, LayoutDashboard, Compass, Route, Layers
	} from '@lucide/svelte';
	import BrowseDropdown, { type BrowseItem } from './BrowseDropdown.svelte';
	import MobileNavSheet, { type MobileNavSection } from './MobileNavSheet.svelte';

	let { scrolled = false }: { scrolled?: boolean } = $props();

	let showMobileMenu = $state(false);
	let browseOpen = $state(false);
	let mobileSheetOpen = $state(false);

	// Close dropdown on navigation
	afterNavigate(() => {
		browseOpen = false;
		showMobileMenu = false;
		mobileSheetOpen = false;
	});

	// Subscription state
	let usage = $derived(subscriptionStore.usage);

	// Admin access check
	let hasAdminAccess = $derived(authStore.isAdmin());

	// Admins always have AI access; hide the Pro badge while usage is still loading
	// (don't flash it before the API responds), and respect the server flag once loaded.
	let canUseAI = $derived(hasAdminAccess || !usage || usage.canUseAI);

	// Browse dropdown items
	const browseItems: BrowseItem[] = [
		{ href: '/app/boats', label: 'Browse Boats', icon: Sailboat, description: 'Explore all boats in our database' },
		{ href: '/app/boat-listings', label: 'Search Listings', icon: Search, description: 'Search and filter boat listings' },
		{ href: '/app/globe', label: 'Globe Explorer', icon: Compass, description: 'View boats on an interactive 3D globe' }
	];

	// Mobile nav sections
	const mobileNavSections = $derived.by<MobileNavSection[]>(() => {
		const sections: MobileNavSection[] = [
			{
				title: 'Main',
				items: [
					{ href: '/app/dashboard', label: 'Dashboard', icon: LayoutDashboard }
				]
			},
			{
				title: 'Browse',
				items: [
					{ href: '/app/boats', label: 'Browse Boats', icon: Sailboat },
					{ href: '/app/boat-listings', label: 'Search Listings', icon: Search },
					{ href: '/app/globe', label: 'Globe Explorer', icon: Compass }
				]
			},
			{
				title: 'Tools',
				items: [
					{ href: '/app/voyage', label: 'The Voyage', icon: Route },
					{ href: '/app/market-map', label: 'Market Map', icon: Layers, requiresAI: true },
					{ href: '/app/analytics', label: 'Analytics', icon: TrendingUp, requiresAI: true },
					{ href: '/app/comparison', label: 'Compare', icon: GitCompare },
					{ href: '/app/favorites', label: 'Favorites', icon: Heart },
					{ href: '/app/alerts', label: 'Alerts', icon: Bell },
					{ href: '/app/atlas', label: 'Sailing Atlas', icon: BookOpen }
				]
			}
		];

		if (hasAdminAccess) {
			sections.push({
				title: 'Command Bridge',
				items: [
					{ href: '/admin', label: 'Command Bridge', icon: Cog }
				]
			});
		}

		return sections;
	});

	function isActiveRoute(href: string): boolean {
		return $page.url.pathname === href || $page.url.pathname.startsWith(href + '/');
	}

	// Favorites badge data — the navbar badge is a quick-glance total only.
	// The detailed listings-vs-models breakdown lives on the dashboard stats
	// card and the /app/favorites page. Duplicating it in the navbar makes
	// the chrome feel cluttered, so here we just sum both types.
	let favListingCount = $derived(boatStore.favoriteBoats.length);
	let favModelCount = $derived(boatStore.favoriteBoatModels.length);
	let favCount = $derived(favListingCount + favModelCount);
	let favUsed = $derived(subscriptionStore.usage?.favoritesUsed ?? favListingCount);
	let favMax = $derived(subscriptionStore.usage?.maxFavorites ?? -1);
	// Quota only covers listings (backend UserFavorites), so the warning state
	// triggers off the listings count, not the combined total.
	let nearFavLimit = $derived(favMax > 0 && favUsed >= favMax * 0.9);

	// Plain-text breakdown for the title attribute so assistive tech and
	// hover-tooltip users can see what the number is composed of, without
	// adding a custom popover to the navbar.
	let favTitle = $derived(
		favCount === 0
			? 'No favorites yet'
			: favListingCount > 0 && favModelCount > 0
				? `${favListingCount} listing${favListingCount === 1 ? '' : 's'}, ${favModelCount} boat model${favModelCount === 1 ? '' : 's'}`
				: favListingCount > 0
					? `${favListingCount} listing${favListingCount === 1 ? '' : 's'}`
					: `${favModelCount} boat model${favModelCount === 1 ? '' : 's'}`
	);

	// Hydrate both favorite sets once on mount so the navbar shows accurate
	// counts on any /app route (not just pages that happen to load them).
	// The navbar lives in the root layout and persists across navigations, so
	// this fires exactly once per session.
	onMount(() => {
		if (authStore.isAuthenticated) {
			boatStore.loadFavorites().catch((err) => log.debug('loadFavorites failed during navbar hydration', { error: err }));
			boatStore.loadFavoriteBoatModels().catch((err) => log.debug('loadFavoriteBoatModels failed during navbar hydration', { error: err }));
		}
	});
</script>

<nav class="sticky top-0 z-[var(--z-sticky)] bg-card/90 dark:bg-neutral-900/95 backdrop-blur-xl border-b border-border dark:border-cyan-400/30 transition-all duration-300 {scrolled ? 'nav-scrolled shadow-depth-2' : 'nav-expanded'}" style="view-transition-name: app-navbar;">
	<div class="container-wide">
		<div class="flex justify-between items-center transition-all duration-300 {scrolled ? 'nav-height-compact' : 'nav-height'}">
			<!-- Logo and main nav -->
			<div class="flex items-center">
				<!-- Logo -->
				<div class="flex-shrink-0 flex items-center mr-6">
					<a href="/app" class="flex items-center space-x-3 group nav-logo">
						<div class="relative">
							<div class="absolute inset-0 bg-ocean-500 rounded-xl blur-xl opacity-20 group-hover:opacity-30 transition-opacity"></div>
							<div class="relative p-2 bg-gradient-to-br from-ocean-500 to-aqua-600 rounded-xl shadow-ocean group-hover:shadow-ocean-lg transition-all duration-300 group-hover:scale-105 group-hover:rotate-[-3deg]">
								<Sailboat class="w-7 h-7 text-white" />
							</div>
						</div>
						<div class="hidden sm:block">
							<span class="text-xl font-bold text-gradient font-display">SailNexus</span>
							<p class="text-xs text-neutral-500 dark:text-neutral-400">Find your perfect vessel</p>
						</div>
					</a>
				</div>

				<!-- Desktop Navigation -->
				<nav class="hidden lg:flex items-center space-x-1" aria-label="Main navigation">
					<!-- Dashboard -->
					<a
						href="/app/dashboard"
						class="nav-item {isActiveRoute('/app/dashboard') ? 'nav-item-active' : ''}"
					>
						<Home class="w-4 h-4" />
						<span>Dashboard</span>
						{#if isActiveRoute('/app/dashboard')}
							<div class="nav-active-bar"></div>
						{/if}
					</a>

					<!-- Browse - dropdown -->
					<BrowseDropdown
						items={browseItems}
						open={browseOpen}
						{isActiveRoute}
						onToggle={() => browseOpen = !browseOpen}
						onClose={() => browseOpen = false}
					/>

					<!-- Analytics -->
					<a
						href="/app/analytics"
						class="nav-item {isActiveRoute('/app/analytics') ? 'nav-item-active' : ''}"
					>
						<TrendingUp class="w-4 h-4" />
						<span>Analytics</span>
						{#if !canUseAI}
							<span class="inline-flex items-center gap-0.5 px-1.5 py-0.5 rounded-full text-[10px] font-medium bg-purple-900/40 text-purple-400">
								<Zap class="h-2.5 w-2.5" />
								Pro
							</span>
						{/if}
						{#if isActiveRoute('/app/analytics')}
							<div class="nav-active-bar"></div>
						{/if}
					</a>

					<!-- Voyage - the user's journey timeline experience -->
					<a
						href="/app/voyage"
						class="nav-item {isActiveRoute('/app/voyage') ? 'nav-item-active' : ''}"
						data-testid="nav-voyage"
					>
						<Route class="w-4 h-4" />
						<span>Voyage</span>
						{#if isActiveRoute('/app/voyage')}
							<div class="nav-active-bar"></div>
						{/if}
					</a>

					<!-- Compare - text + icon (restored) -->
					<a
						href="/app/comparison"
						class="nav-item {isActiveRoute('/app/comparison') ? 'nav-item-active' : ''}"
					>
						<GitCompare class="w-4 h-4" />
						<span>Compare</span>
						{#if isActiveRoute('/app/comparison')}
							<div class="nav-active-bar"></div>
						{/if}
					</a>

					<!-- Favorites - text + icon with badge. Badge is a single total
					     count across listings AND boat models. The per-type breakdown
					     lives on the dashboard stats card and the Favorites page — we
					     deliberately don't repeat it here. Native title attribute
					     exposes the breakdown on hover without adding popover chrome. -->
					<a
						href="/app/favorites"
						title={favTitle}
						class="nav-item {isActiveRoute('/app/favorites') ? 'nav-item-active' : ''}"
					>
						<span class="relative inline-flex">
							<Heart class="w-4 h-4" />
							{#if favCount > 0}
								<span
									data-testid="favorites-count"
									class="absolute -top-1.5 -right-2.5 inline-flex items-center justify-center px-1 py-0.5 text-[10px] font-semibold leading-none rounded-full min-w-[1rem] tabular-nums {nearFavLimit ? 'bg-amber-500 text-white' : 'bg-coral-500 text-white'}"
								>
									{favCount}
								</span>
							{/if}
						</span>
						<span>Favorites</span>
						{#if isActiveRoute('/app/favorites')}
							<div class="nav-active-bar"></div>
						{/if}
					</a>

					<!-- Alerts - text + icon (restored) -->
					<a
						href="/app/alerts"
						class="nav-item {isActiveRoute('/app/alerts') ? 'nav-item-active' : ''}"
					>
						<Bell class="w-4 h-4" />
						<span>Alerts</span>
						{#if isActiveRoute('/app/alerts')}
							<div class="nav-active-bar"></div>
						{/if}
					</a>

					<!-- Atlas - the sailing knowledge codex -->
					<a
						href="/app/atlas"
						class="nav-item {isActiveRoute('/app/atlas') ? 'nav-item-active' : ''}"
					>
						<BookOpen class="w-4 h-4" />
						<span>Atlas</span>
						{#if isActiveRoute('/app/atlas')}
							<div class="nav-active-bar"></div>
						{/if}
					</a>

					<!-- Market Map - buyer-first segmentation view (formerly Semantic Clustering) -->
					<a
						href="/app/market-map"
						class="nav-item {isActiveRoute('/app/market-map') ? 'nav-item-active' : ''}"
						data-testid="nav-market-map"
					>
						<Layers class="w-4 h-4" />
						<span>Market Map</span>
						{#if isActiveRoute('/app/market-map')}
							<div class="nav-active-bar"></div>
						{/if}
					</a>

					<!-- Admin - icon only, no tooltip portal -->
					{#if hasAdminAccess}
						<a
							href="/admin"
							class="nav-icon-btn {isActiveRoute('/admin') ? 'nav-icon-btn-active' : ''}"
							aria-label="Admin panel"
							title="Admin"
						>
							<Cog class="w-4 h-4" />
							{#if isActiveRoute('/admin')}
								<div class="nav-active-bar"></div>
							{/if}
						</a>
					{/if}
				</nav>
			</div>

			<!-- Right side actions -->
			<div class="flex items-center space-x-2">
				<Button class="hidden md:flex" variant="ghost" size="sm" onclick={() => { window.location.href = '/app/boat-listings'; }}>
					<Search class="w-4 h-4 mr-2" /> Ctrl+K
				</Button>

				<NotificationDropdown />
				<UserMenu />

				<!-- Mobile menu button -->
				<Button
					onclick={() => { showMobileMenu = !showMobileMenu; mobileSheetOpen = !mobileSheetOpen; }}
					variant="ghost"
					size="icon"
					class="lg:hidden"
					aria-label={showMobileMenu ? 'Close navigation menu' : 'Open navigation menu'}
					aria-haspopup="menu"
					aria-expanded={showMobileMenu}
					data-testid="header-mobile-menu-button"
				>
					{#if showMobileMenu}
						<X class="w-5 h-5" />
					{:else}
						<Menu class="w-5 h-5" />
					{/if}
				</Button>
			</div>
		</div>

		<!-- Mobile Navigation -->
		{#if showMobileMenu}
			<MobileNavSheet
				sections={mobileNavSections}
				{canUseAI}
				{favCount}
				{nearFavLimit}
				{isActiveRoute}
				onNavigate={() => { showMobileMenu = false; mobileSheetOpen = false; }}
			/>
		{/if}
	</div>
</nav>

<!-- Click outside to close mobile menu -->
{#if showMobileMenu}
	<div
		class="fixed inset-0 z-40"
		onclick={() => { showMobileMenu = false; mobileSheetOpen = false; }}
		onkeydown={(e) => { if (e.key === 'Escape') { showMobileMenu = false; mobileSheetOpen = false; }}}
		role="button"
		tabindex="0"
		aria-label="Close menu"
	></div>
{/if}

<style>
	/* Nav height - direct class application fixes scroll compression */
	.nav-height {
		height: 5rem;
	}

	.nav-height-compact {
		height: 4rem;
	}

	.nav-scrolled {
		border-bottom-color: rgba(209, 213, 219, 0.8);
	}

	:global(.dark) .nav-scrolled {
		border-bottom-color: rgba(6, 182, 212, 0.4);
	}

	/* Nav item base - text + icon links */
	.nav-item {
		position: relative;
		display: flex;
		align-items: center;
		gap: 0.375rem;
		padding: 0.5rem 0.875rem;
		border-radius: 0.5rem;
		font-size: 0.875rem;
		font-weight: 500;
		color: var(--color-neutral-600);
		transition: all 0.2s ease;
		cursor: pointer;
		background: transparent;
		border: none;
		text-decoration: none;
		white-space: nowrap;
	}

	:global(.dark) .nav-item {
		color: var(--color-neutral-300);
	}

	/* Icon transition for scale on hover */
	.nav-item :global(svg) {
		transition: transform 0.2s ease;
	}

	.nav-item:hover {
		color: var(--color-ocean-600);
		background: radial-gradient(ellipse at bottom center, rgba(59, 130, 246, 0.08) 0%, transparent 70%);
	}

	:global(.dark) .nav-item:hover {
		color: var(--color-ocean-300);
	}

	.nav-item:hover :global(svg) {
		transform: scale(1.1);
	}

	.nav-item-active {
		color: var(--color-ocean-600);
		background: rgba(59, 130, 246, 0.08);
	}

	:global(.dark) .nav-item-active {
		color: var(--color-ocean-400);
	}

	/* Nav icon button - icon-only (Admin only) */
	.nav-icon-btn {
		position: relative;
		display: flex;
		align-items: center;
		justify-content: center;
		width: 2.25rem;
		height: 2.25rem;
		border-radius: 0.5rem;
		color: var(--color-neutral-500);
		transition: all 0.2s ease;
		text-decoration: none;
	}

	:global(.dark) .nav-icon-btn {
		color: var(--color-neutral-400);
	}

	.nav-icon-btn :global(svg) {
		transition: transform 0.2s ease;
	}

	.nav-icon-btn:hover {
		color: var(--color-ocean-600);
		background: rgba(59, 130, 246, 0.08);
	}

	:global(.dark) .nav-icon-btn:hover {
		color: var(--color-ocean-400);
	}

	.nav-icon-btn:hover :global(svg) {
		transform: scale(1.1);
	}

	.nav-icon-btn-active {
		color: var(--color-ocean-600);
		background: rgba(59, 130, 246, 0.1);
	}

	:global(.dark) .nav-icon-btn-active {
		color: var(--color-ocean-400);
	}

	/* Active indicator - full width, 3px, with diffuse glow */
	.nav-active-bar {
		position: absolute;
		bottom: 0;
		left: 0;
		width: 100%;
		height: 3px;
		border-radius: 1.5px;
		background: linear-gradient(90deg,
			var(--color-ocean-400),
			var(--color-aqua-400),
			var(--color-ocean-400)
		);
		background-size: 200% 100%;
		animation: wave-shimmer 2s linear infinite;
		box-shadow: 0 4px 12px rgba(56, 189, 248, 0.35);
	}

	/* Logo hover - boat rock */
	.nav-logo:hover :global(.relative.p-2) {
		animation: boat-rock 0.6s ease-in-out;
	}

	/* Animations are defined in app.css */
</style>
