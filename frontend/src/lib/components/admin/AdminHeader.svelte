<script lang="ts">
	import { authStore } from '$lib/stores/authStore.svelte';
	import { goto } from '$app/navigation';
	import {
		UserCircleIcon,
		Menu,
		Moon,
		PanelLeftClose,
		PanelLeftOpen,
		LogOut,
		Settings,
		Sun,
		Lock,
		ChevronDown,
		Search
	} from '@lucide/svelte';
	import { mode, toggleMode } from 'mode-watcher';
	import NotificationDropdown from '$lib/components/common/NotificationDropdown.svelte';
	import LlmGlobalIndicator from '$lib/components/llm-activity/LlmGlobalIndicator.svelte';

	let themeTimer: ReturnType<typeof setTimeout> | null = null;

	/**
	 * Theme toggle with the same View-Transitions-API crossfade the marketing
	 * shell uses. Falls back to a soft full-screen overlay fade when the API
	 * isn't available so the flip never looks like a hard cut.
	 */
	function handleThemeToggle() {
		if (typeof document === 'undefined') return;
		if (themeTimer) clearTimeout(themeTimer);

		const html = document.documentElement;
		const goingToDark = mode.current !== 'dark';

		if (document.startViewTransition) {
			html.classList.add('theme-transitioning');
			const transition = document.startViewTransition(() => {
				toggleMode();
			});
			transition.finished.then(() => {
				setTimeout(() => html.classList.remove('theme-transitioning'), 400);
			});
		} else {
			html.classList.add('theme-transitioning');
			const overlay = document.createElement('div');
			overlay.className = 'theme-switch-overlay';
			overlay.style.cssText = `
				position: fixed; inset: 0; z-index: 99999;
				pointer-events: none;
				background: ${goingToDark ? 'hsl(229 84% 5%)' : 'hsl(214 32% 96%)'};
				opacity: 0;
				transition: opacity 400ms ease;
			`;
			document.body.appendChild(overlay);

			requestAnimationFrame(() => {
				overlay.style.opacity = '0.6';
				setTimeout(() => {
					toggleMode();
					setTimeout(() => {
						overlay.style.opacity = '0';
						overlay.addEventListener('transitionend', () => overlay.remove());
						setTimeout(() => overlay.remove(), 500);
					}, 100);
				}, 300);
			});
		}

		themeTimer = setTimeout(() => {
			html.classList.remove('theme-transitioning');
		}, 1200);
	}

	interface Props {
		/** Open the mobile off-canvas sidebar. */
		onToggleSidebar?: () => void;
		/** Collapse / expand the persistent sidebar at md+. */
		onToggleCollapse?: () => void;
		sidebarCollapsed?: boolean;
	}

	let { onToggleSidebar, onToggleCollapse, sidebarCollapsed = false }: Props = $props();

	let showUserMenu = $state(false);
	let userMenuRef = $state<HTMLDivElement>();

	// Modifier hint shown in the Cmd-K trigger; cosmetic only — the palette
	// component handles the actual key event and accepts both Cmd+K (mac) and
	// Ctrl+K (everyone else).
	const cmdLabel = $derived(
		typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform) ? '⌘K' : 'Ctrl+K'
	);

	function openCommandPalette() {
		if (typeof window === 'undefined') return;
		window.dispatchEvent(new CustomEvent('admin:open-command-palette'));
	}

	$effect(() => {
		if (!showUserMenu) return;
		const handler = (event: MouseEvent) => {
			if (userMenuRef && !userMenuRef.contains(event.target as Node)) {
				showUserMenu = false;
			}
		};
		document.addEventListener('mousedown', handler);
		return () => document.removeEventListener('mousedown', handler);
	});

	const user = $derived(authStore.user);

	async function logout() {
		await authStore.logout();
		goto('/');
	}
</script>

<header
	class="sticky top-0 z-30 flex items-center gap-2 border-b border-cyan-400/15 bg-slate-950/85 px-3 py-2.5 backdrop-blur sm:gap-3 sm:px-4"
>
	<!-- Mobile hamburger (off-canvas open) -->
	<button
		type="button"
		class="inline-flex h-9 w-9 items-center justify-center rounded-md text-cyan-200 hover:bg-cyan-400/10 md:hidden"
		aria-label="Open navigation"
		onclick={onToggleSidebar}
	>
		<Menu class="h-5 w-5" />
	</button>

	<!-- Desktop collapse toggle -->
	<button
		type="button"
		class="hidden h-9 w-9 items-center justify-center rounded-md text-cyan-200 hover:bg-cyan-400/10 md:inline-flex"
		aria-label={sidebarCollapsed ? 'Expand sidebar' : 'Collapse sidebar'}
		onclick={onToggleCollapse}
	>
		{#if sidebarCollapsed}
			<PanelLeftOpen class="h-5 w-5" />
		{:else}
			<PanelLeftClose class="h-5 w-5" />
		{/if}
	</button>

	<div class="min-w-0 flex-1">
		<div class="flex items-center gap-2">
			<span
				class="inline-flex items-center gap-1 rounded-full border border-cyan-400/30 bg-cyan-400/10 px-2 py-0.5 text-[10px] font-bold uppercase tracking-[0.14em] text-cyan-200"
				aria-label="Admin mode"
			>
				<span class="h-1.5 w-1.5 rounded-full bg-cyan-300"></span>
				ADMIN
			</span>
		</div>
	</div>

	<div class="flex items-center gap-1 sm:gap-2">
		<button
			type="button"
			class="hidden items-center gap-2 rounded-md border border-cyan-400/20 bg-slate-900/50 px-2.5 py-1 text-xs text-cyan-300/80 transition-colors hover:border-cyan-400/40 hover:bg-cyan-400/10 hover:text-cyan-100 md:inline-flex"
			onclick={openCommandPalette}
			aria-label="Open admin command palette"
			data-testid="admin-cmdk-button"
		>
			<Search class="h-3.5 w-3.5" aria-hidden="true" />
			<span>Jump to…</span>
			<kbd class="rounded border border-cyan-400/15 bg-slate-950 px-1 text-[10px] font-mono text-cyan-300/70"
				>{cmdLabel}</kbd>
		</button>

		<LlmGlobalIndicator />

		<button
			type="button"
			class="inline-flex h-9 w-9 items-center justify-center rounded-md text-cyan-200 hover:bg-cyan-400/10"
			onclick={handleThemeToggle}
			aria-label={mode.current === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'}
			title={mode.current === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'}
			data-testid="admin-theme-toggle"
		>
			{#if mode.current === 'dark'}
				<Sun class="h-4.5 w-4.5" aria-hidden="true" />
			{:else}
				<Moon class="h-4.5 w-4.5" aria-hidden="true" />
			{/if}
		</button>

		<NotificationDropdown />

		<div class="relative" bind:this={userMenuRef}>
			<button
				type="button"
				class="inline-flex items-center gap-2 rounded-md px-1.5 py-1 text-sm text-cyan-100 hover:bg-cyan-400/10"
				onclick={() => (showUserMenu = !showUserMenu)}
				aria-haspopup="menu"
				aria-expanded={showUserMenu}
				aria-label="User menu"
			>
				<UserCircleIcon class="h-7 w-7" />
				<span class="hidden text-left md:block">
					<span class="block text-sm font-medium leading-tight text-cyan-100">
						{user?.firstName ?? ''} {user?.lastName ?? ''}
					</span>
					<span class="block text-[11px] leading-tight text-cyan-300/70">
						{user?.roles?.[0] ?? ''}
					</span>
				</span>
				<ChevronDown class="hidden h-4 w-4 md:block" />
			</button>

			{#if showUserMenu}
				<div
					role="menu"
					class="absolute right-0 top-full z-40 mt-2 w-56 overflow-hidden rounded-lg border border-cyan-400/20 bg-slate-900/95 shadow-xl backdrop-blur"
				>
					<div class="border-b border-cyan-400/15 px-4 py-3">
						<p class="truncate text-sm font-medium text-cyan-100">{user?.email}</p>
						<p class="truncate text-xs text-cyan-300/70">
							{user?.roles?.join(', ') ?? ''}
						</p>
					</div>
					<div class="py-1">
						<a
							href="/app/dashboard"
							class="flex items-center gap-2 px-4 py-2 text-sm text-cyan-100 hover:bg-cyan-400/10"
							role="menuitem"
						>
							<Settings class="h-4 w-4" />
							Exit admin
						</a>
						<a
							href="/app/settings"
							class="flex items-center gap-2 px-4 py-2 text-sm text-cyan-100 hover:bg-cyan-400/10"
							role="menuitem"
						>
							<Settings class="h-4 w-4" />
							Profile settings
						</a>
						<a
							href="/app/settings#security"
							class="flex items-center gap-2 px-4 py-2 text-sm text-cyan-100 hover:bg-cyan-400/10"
							role="menuitem"
						>
							<Lock class="h-4 w-4" />
							Change password
						</a>
					</div>
					<div class="border-t border-cyan-400/15 py-1">
						<button
							type="button"
							class="flex w-full items-center gap-2 px-4 py-2 text-sm text-rose-300 hover:bg-rose-500/10"
							onclick={logout}
							role="menuitem"
						>
							<LogOut class="h-4 w-4" />
							Sign out
						</button>
					</div>
				</div>
			{/if}
		</div>
	</div>
</header>
