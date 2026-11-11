<script lang="ts">
	import '../base.css';
	import '../app.css';
	// Self-hosted fonts (no external fetch — egress-blocked test envs need this).
	import '@fontsource/inter/300.css';
	import '@fontsource/inter/400.css';
	import '@fontsource/inter/500.css';
	import '@fontsource/inter/600.css';
	import '@fontsource/inter/700.css';
	import '@fontsource/cal-sans/400.css';
	import '@fontsource/merriweather/300.css';
	import '@fontsource/merriweather/400.css';
	import '@fontsource/merriweather/700.css';
	import '@fontsource/jetbrains-mono/400.css';
	import '@fontsource/jetbrains-mono/500.css';
	import { page } from '$app/stores';
	import { goto, onNavigate, beforeNavigate, afterNavigate } from '$app/navigation';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { boatStore } from '$lib/stores/boatStore.svelte';
	import { enumStore } from '$lib/stores/enumStore.svelte';
	import NotificationToast from '$lib/components/common/NotificationToast.svelte';
	import SharedConfirmDialog from '$lib/components/common/SharedConfirmDialog.svelte';
	import NavigationProgress from '$lib/components/layout/NavigationProgress.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { registerPushNotifications } from '$lib/services/pushNotifications';
	import { oceanState } from '$lib/stores/oceanStore.svelte';
	import { onMount } from 'svelte';
	import { browser } from '$app/environment';
	import { quintOut } from 'svelte/easing';
	import { crossfade } from 'svelte/transition';

	// Layout components
	import { ModeWatcher } from "mode-watcher";
	import * as Tooltip from '$lib/components/ui/tooltip';
	import AppNavbar from '$lib/components/layout/AppNavbar.svelte';
	import AppFooter from '$lib/components/layout/AppFooter.svelte';
	import ImpersonationBanner from '$lib/components/admin/users/ImpersonationBanner.svelte';

	let { children }: { children: import('svelte').Snippet } = $props();

	let mounted = $state(false);
	let scrolled = $state(false);
	let hasInitialized = $state(false);

	const [send, receive] = crossfade({
		duration: (d) => Math.sqrt(d * 200),
		fallback(node, params) {
			const style = getComputedStyle(node);
			const transform = style.transform === 'none' ? '' : style.transform;
			return {
				duration: 600,
				easing: quintOut,
				css: (t) => `transform: ${transform} scale(${t}); opacity: ${t}`
			};
		}
	});

	// View Transition API for page crossfades
	onNavigate((navigation) => {
		if (!document.startViewTransition) return;
		return new Promise((resolve) => {
			document.startViewTransition(async () => {
				resolve();
				await navigation.complete;
			});
		});
	});

	// Ocean event sources
	let prevNotifCount = 0;
	let prevFavCount = 0;
	let scrollThrottle = 0;

	// Navigation pulse
	beforeNavigate(() => {
		oceanState.pulse(0.35);
	});

	// Notification pulses — detect new notifications by count change
	$effect(() => {
		const all = notifications.all;
		if (all.length > prevNotifCount && prevNotifCount > 0) {
			const newest = all[all.length - 1];
			const tintMap: Record<string, string> = {
				success: 'rgba(20,184,166,0.25)',
				error: 'rgba(239,68,68,0.25)',
				warning: 'rgba(234,179,8,0.25)',
				info: 'rgba(59,130,246,0.2)',
				boat: 'rgba(59,130,246,0.2)'
			};
			const amountMap: Record<string, number> = {
				success: 0.25, error: 0.3, warning: 0.2, info: 0.15, boat: 0.15
			};
			oceanState.pulse(
				amountMap[newest.type] ?? 0.15,
				tintMap[newest.type]
			);
		}
		prevNotifCount = all.length;
	});

	// Loading state pulse
	$effect(() => {
		if (boatStore.loading) {
			oceanState.pulse(0.2);
		}
	});

	// Favorites change pulse
	$effect(() => {
		const favLen = boatStore.favoriteBoats.length;
		if (prevFavCount > 0 && favLen !== prevFavCount) {
			oceanState.pulse(0.2, 'rgba(236,72,153,0.2)');
		}
		prevFavCount = favLen;
	});

	// Scroll restoration
	const scrollPositions = new Map<string, number>();
	const MAX_SCROLL_ENTRIES = 50;
	const skipScrollRoutes = ['/app/globe'];

	beforeNavigate(({ from }) => {
		if (from?.url?.pathname) {
			scrollPositions.set(from.url.pathname, window.scrollY);
			if (scrollPositions.size > MAX_SCROLL_ENTRIES) {
				const firstKey = scrollPositions.keys().next().value;
				if (firstKey) scrollPositions.delete(firstKey);
			}
		}
	});

	afterNavigate(({ type, to }) => {
		const pathname = to?.url?.pathname ?? '';
		if (skipScrollRoutes.some((r) => pathname.startsWith(r)) || pathname.startsWith('/admin')) {
			return;
		}

		if (type === 'popstate') {
			// Back/forward: restore saved position
			const saved = scrollPositions.get(pathname);
			if (saved != null) {
				requestAnimationFrame(() => window.scrollTo(0, saved));
			}
		} else {
			// Normal navigation: scroll to top
			requestAnimationFrame(() => window.scrollTo(0, 0));
		}
	});

	onMount(() => {
		(async () => {
			try {
				await authStore.initialize();
			} catch {
				// Auth initialization failed - will redirect to login if needed
			}
		})();

		// Expose the notifications store on window for E2E tests so they can
		// assert on toast additions without waiting for DOM mutations (which
		// are susceptible to transition timing and auto-dismiss races).
		if (browser && typeof window !== 'undefined') {
			(window as unknown as { __e2eNotifications?: typeof notifications }).__e2eNotifications = notifications;
		}

		mounted = true;

		if (browser) {
			// Add loaded class immediately to prevent layout shift
			requestAnimationFrame(() => {
				document.body.classList.add('loaded');
			});

			// Add fonts-loaded class when fonts are ready (for typography tweaks)
			document.fonts.ready.then(() => {
				document.body.classList.add('fonts-loaded');
			});
		}

		const handleScroll = () => {
			scrolled = window.scrollY > 10;
			// Throttled scroll energy for ocean
			const now = performance.now();
			if (now - scrollThrottle > 100) {
				scrollThrottle = now;
				oceanState.pulse(0.03);
			}
		};
		window.addEventListener('scroll', handleScroll);

		// No beforeunload handler for SignalR — browser won't await async stop(),
		// and calling it sets wasConnected=false synchronously which kills recovery
		// if the navigation is cancelled. The server handles orphaned connections
		// gracefully via ClientTimeoutInterval (30s keepalive timeout).

		return () => {
			if (browser) {
				// Cleanup is handled by centralized SignalR service
			}
			window.removeEventListener('scroll', handleScroll);
		};
	});

	// Handle redirects and data loading
	$effect(() => {
		if (authStore.isReady) {
			const isAppRoute = $page.url.pathname.startsWith('/app');
			if (isAppRoute && !authStore.isAuthenticated) {
				const target = $page.url.pathname + $page.url.search;
				goto(`/login?redirect=${encodeURIComponent(target)}`);
				return;
			}

			if (authStore.isAuthenticated && !hasInitialized) {
				hasInitialized = true;
				setTimeout(() => boatStore.loadInitialData(), 100);
				// Load shared enum definitions (fire-and-forget, non-blocking)
				enumStore.loadEnums();
				// Register the push service worker + subscribe (fire-and-forget).
				if (browser) {
					registerPushNotifications();
				}
				// SignalR is already handled by authStore.initialize()
			} else if (!authStore.isAuthenticated && hasInitialized) {
				// SignalR cleanup is handled by authStore
				hasInitialized = false; // Reset for next login
			}
		}
	});
</script>

<svelte:head>
	<title>Find Your Perfect Sailboat — SailNexus</title>
	<meta name="description" content="Discover and compare sailboats worldwide with AI-powered insights, comprehensive analytics, and intelligent search." />
	<meta name="viewport" content="width=device-width, initial-scale=1" />
</svelte:head>

<ModeWatcher disableTransitions={false} />

<!-- W10-12: shared confirm/prompt dialog — mounted once, driven by
     $lib/stores/confirmDialog.svelte.ts (showConfirm / showPrompt). -->
<SharedConfirmDialog />

<Tooltip.Provider>
<div class="flex flex-col min-h-screen bg-gradient-to-b from-[hsl(214_25%_92%)] via-[hsl(214_22%_90%)] to-[hsl(214_20%_87%)] dark:from-neutral-950 dark:via-neutral-900 dark:to-neutral-950">

	<a href="#main-content" class="sr-only focus:not-sr-only focus:fixed focus:top-4 focus:left-4 focus:z-[9999] focus:bg-primary focus:text-primary-foreground focus:px-4 focus:py-2 focus:rounded-lg focus:shadow-lg focus:outline-none focus:ring-2 focus:ring-ring focus:ring-offset-2">
		Skip to main content
	</a>

	<NavigationProgress />

	<ImpersonationBanner />

	<!-- App Navbar for authenticated users -->
	{#if authStore.isAuthenticated && $page.url.pathname.startsWith('/app')}
		<AppNavbar {scrolled} />
	{/if}

	<!-- Main Content Area -->
	<main
		id="main-content"
		tabindex="-1"
		class="flex-1 min-w-0 w-full min-h-0 focus:outline-none {$page.url.pathname.startsWith('/admin') ? '' : $page.url.pathname === '/app/globe' || $page.url.pathname.startsWith('/app/atlas/history') || $page.url.pathname.startsWith('/app/atlas/constellation') ? 'overflow-hidden' : 'overflow-y-auto'}"
	>
		{#if authStore.isReady || !$page.url.pathname.startsWith('/app')}
			{@render children()}
		{:else}
			<div class="flex items-center justify-center min-h-screen">
				<div class="animate-spin h-8 w-8 border-2 border-blue-500 border-t-transparent rounded-full"></div>
			</div>
		{/if}
	</main>

	<!-- Footer for app pages (exclude immersive full-screen views) -->
	{#if $page.url.pathname.startsWith('/app') && $page.url.pathname !== '/app/globe' && !$page.url.pathname.startsWith('/app/atlas/history') && !$page.url.pathname.startsWith('/app/atlas/constellation')}
		<AppFooter />
	{/if}

	<!-- Notifications: always mounted so assistive tech has a stable live
	     region to announce into and automation can rely on its presence. -->
	<div
		class="fixed inset-x-0 bottom-0 sm:top-24 sm:right-4 z-[var(--z-toast)] p-4 sm:p-0 flex flex-col items-center sm:items-end space-y-2 pointer-events-none"
		role="region"
		aria-label="Notifications"
		aria-live="polite"
		data-testid="toast-container"
	>
		{#each notifications.all as notification (notification.id)}
			<div class="pointer-events-auto w-full sm:w-auto" in:send={{key: notification.id}} out:receive={{key: notification.id}}>
				<NotificationToast {notification} />
			</div>
		{/each}
	</div>

</div>

<div id="global-loading" class="fixed inset-0 bg-background/80 backdrop-blur-sm items-center justify-center z-modal hidden">
	<div class="text-center">
		<div class="spinner spinner-lg mb-4"></div>
		<p class="text-muted-foreground">Loading...</p>
	</div>
</div>
</Tooltip.Provider>

<style>
	:global(html) { scroll-behavior: smooth; -webkit-tap-highlight-color: transparent; }
	:global(body) { font-family: 'Inter', sans-serif; -webkit-font-smoothing: antialiased; -moz-osx-font-smoothing: grayscale; text-rendering: optimizeLegibility; font-feature-settings: "cv02", "cv03", "cv04", "cv11"; }
	:global(body.fonts-loaded) { visibility: visible !important; opacity: 1 !important; }
	:global(body.loaded) { visibility: visible; opacity: 1; }
	:global(.font-display) { font-family: 'Cal Sans', 'Inter', sans-serif; }
	:global(.font-serif) { font-family: 'Merriweather', Georgia, serif; }
	:global(.font-mono) { font-family: 'JetBrains Mono', Consolas, monospace; }
	:global(:focus-visible) { outline: 2px solid hsl(var(--primary)); outline-offset: 2px; border-radius: 0.375rem; }
	:global(img, video) { max-width: 100%; height: auto; }
    :global(::-webkit-scrollbar) { width: 14px; height: 14px; }
    :global(::-webkit-scrollbar-track) { background: transparent; }
    :global(::-webkit-scrollbar-thumb) { background: hsl(var(--primary) / 0.5); border-radius: 9999px; border: 4px solid transparent; background-clip: padding-box; }
    :global(::-webkit-scrollbar-thumb:hover) { background: hsl(var(--primary) / 0.7); }
    :global(*){ scrollbar-width: thin; scrollbar-color: hsl(var(--primary)) transparent; }
</style>
