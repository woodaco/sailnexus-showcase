<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { page } from '$app/stores';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { ChevronDown, Search, X } from '@lucide/svelte';
	import { onMount, untrack } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import { onPoll } from '$lib/utils/pollingManager';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { ScraperHubMethods } from '$lib/constants/signalr';
	import AdminSidebarBrand from './sidebar/AdminSidebarBrand.svelte';
	import AdminSidebarSystemStatus from './sidebar/AdminSidebarSystemStatus.svelte';
	import type { SidebarSystemStatus } from '$lib/types/adminSystemStatus';
	import {
		buildAdminMenuGroups,
		flattenMenuItems,
		type AdminMenuGroup,
		type AdminMenuItem
	} from './sidebar/adminMenuConfig';

	interface Props {
		/** Mobile off-canvas open state. */
		open?: boolean;
		/** Desktop collapsed (icon-only) state. */
		collapsed?: boolean;
	}

	let { open = $bindable(false), collapsed = $bindable(false) }: Props = $props();

	const currentPath = $derived($page.url.pathname);
	const user = $derived(authStore.user);

	let pendingCount = $state(0);
	let systemStatus = $state<SidebarSystemStatus | null>(null);
	let systemStatusLoading = $state(true);

	let groups = $state<AdminMenuGroup[]>(buildAdminMenuGroups());
	let expanded = $state<Record<string, boolean>>({});
	let groupOpen = $state<Record<string, boolean>>({});
	let search = $state('');

	const GROUP_LS_KEY = 'admin-sidebar-groups-v1';

	function isItemActive(item: AdminMenuItem): boolean {
		if (item.href) {
			if (item.exact ? currentPath === item.href : currentPath.startsWith(item.href)) return true;
		}
		return !!item.children?.some((c) =>
			c.href && (c.exact ? currentPath === c.href : currentPath.startsWith(c.href))
		);
	}

	function groupContainsActive(group: AdminMenuGroup): boolean {
		return group.items.some(isItemActive);
	}

	onMount(() => {
		// Restore group expansion from localStorage so the user's last
		// open/closed state survives navigation and reloads. First-load
		// fallback: only the group containing the active route opens —
		// every other group collapses to reduce visual noise.
		let restored: Record<string, boolean> | null = null;
		try {
			const raw = localStorage.getItem(GROUP_LS_KEY);
			if (raw) restored = JSON.parse(raw) as Record<string, boolean>;
		} catch {
			restored = null;
		}

		const gOpen: Record<string, boolean> = {};
		for (const g of groups) {
			if (restored && Object.prototype.hasOwnProperty.call(restored, g.label)) {
				gOpen[g.label] = restored[g.label];
			} else {
				gOpen[g.label] = groupContainsActive(g);
			}
		}
		// Overview always stays open — it's a single-item group that costs
		// nothing visually and orients the user.
		gOpen['Overview'] = true;
		groupOpen = gOpen;

		// Auto-expand item-level children for parents of the active route
		// only. `defaultOpen` was removed from the config in favor of this
		// "open only what's relevant" behavior.
		const open: Record<string, boolean> = {};
		for (const g of groups) {
			for (const item of g.items) {
				const childIsActive = item.children?.some(
					(c) => c.href && currentPath.startsWith(c.href)
				);
				if (childIsActive) open[item.name] = true;
			}
		}
		expanded = open;

		loadPendingCount();
		loadSystemStatus();
		const unsubscribe = onPoll('medium', () => {
			loadPendingCount();
			loadSystemStatus();
		});

		// Live push from SidebarSystemStatusBroadcaster — every 10s on
		// MonitoringGroup. Falls back to the poll above if SignalR is
		// down or hasn't reconnected yet.
		const handler = (payload: SidebarSystemStatus) => {
			systemStatus = payload;
			systemStatusLoading = false;
		};
		const conn = signalrService.scraperConnection;
		conn?.on(ScraperHubMethods.SidebarSystemStatusUpdate, handler);

		return () => {
			unsubscribe();
			conn?.off(ScraperHubMethods.SidebarSystemStatusUpdate, handler);
		};
	});

	function toggleGroup(label: string) {
		const next = !(groupOpen[label] ?? false);
		groupOpen[label] = next;
		try {
			localStorage.setItem(GROUP_LS_KEY, JSON.stringify(groupOpen));
		} catch {
			// Storage may be disabled (private mode) — non-fatal.
		}
	}

	// Scroll-edge affordance — gradient masks on the nav top/bottom indicate
	// that more groups exist above/below the visible area when the content
	// overflows. Without this, the sidebar looks like a fixed list with no
	// hint that you can scroll past 9 groups on a short viewport.
	let navEl = $state<HTMLElement | null>(null);
	let canScrollUp = $state(false);
	let canScrollDown = $state(false);

	function updateNavScrollEdges() {
		const el = navEl;
		if (!el) {
			canScrollUp = false;
			canScrollDown = false;
			return;
		}
		canScrollUp = el.scrollTop > 2;
		canScrollDown = el.scrollTop + el.clientHeight < el.scrollHeight - 2;
	}

	$effect(() => {
		// Recompute when filter changes the list, when groups expand, when
		// collapsed mode flips. Reading these values registers reactivity.
		void filteredGroups.length;
		void Object.values(groupOpen);
		void Object.values(expanded);
		void collapsed;
		void search;
		void untrack(() => {
			queueMicrotask(updateNavScrollEdges);
		});
	});

	onMount(() => {
		updateNavScrollEdges();
		const ro =
			typeof ResizeObserver !== 'undefined' ? new ResizeObserver(updateNavScrollEdges) : null;
		if (navEl && ro) ro.observe(navEl);
		window.addEventListener('resize', updateNavScrollEdges);
		return () => {
			ro?.disconnect();
			window.removeEventListener('resize', updateNavScrollEdges);
		};
	});

	// Close mobile drawer when route changes.
	$effect(() => {
		void currentPath;
		untrack(() => {
			if (open) open = false;
		});
	});

	// ESC closes mobile drawer.
	$effect(() => {
		if (!open) return;
		const handler = (e: KeyboardEvent) => {
			if (e.key === 'Escape') open = false;
		};
		window.addEventListener('keydown', handler);
		return () => window.removeEventListener('keydown', handler);
	});

	// Scroll lock while mobile drawer is open. In the admin shell, html is
	// the scroll container (admin.css releases body.overflow with
	// !important), so lock html — body would be a no-op.
	$effect(() => {
		if (typeof document === 'undefined') return;
		if (open) {
			const el = document.documentElement;
			const prev = el.style.overflow;
			el.style.overflow = 'hidden';
			return () => {
				el.style.overflow = prev;
			};
		}
	});

	async function loadPendingCount() {
		try {
			const response = await apiService.getPendingSubmissions(1, 1);
			if (response.success && response.data) {
				pendingCount = response.data.totalCount || 0;
			}
		} catch (err) {
			logger.error('Failed to load pending count:', err);
		}
	}

	async function loadSystemStatus() {
		try {
			const response = await apiService.getAdminSystemStatusSidebar();
			if (response.success && response.data) {
				systemStatus = response.data;
			}
		} catch (err) {
			logger.error('Failed to load system status:', err);
		} finally {
			systemStatusLoading = false;
		}
	}

	function hasRequiredRole(requiredRoles?: string[]): boolean {
		if (!requiredRoles) return true;
		if (!user || !Array.isArray(user.roles)) return false;
		return user.roles.some((role: string) => requiredRoles.includes(role));
	}

	function isActiveRoute(href?: string, exact = false): boolean {
		if (!href) return false;
		return exact ? currentPath === href : currentPath.startsWith(href);
	}

	function badgeFor(item: AdminMenuItem): number | null {
		if (item.href === '/admin/moderation' && pendingCount > 0) return pendingCount;
		return null;
	}

	function matchesSearch(item: AdminMenuItem): boolean {
		if (!search.trim()) return true;
		const q = search.trim().toLowerCase();
		if (item.name.toLowerCase().includes(q)) return true;
		if (item.children?.some((c) => c.name.toLowerCase().includes(q))) return true;
		return false;
	}

	const filteredGroups = $derived(
		groups
			.filter((g) => hasRequiredRole(g.requiresRole))
			.map((g) => ({
				...g,
				items: g.items
					.filter((i) => hasRequiredRole(i.requiresRole))
					// Hide items whose destination route hasn't shipped yet
					// (Phase 4 work). The command palette will surface them
					// separately as "coming soon".
					.filter((i) => !i.pending)
					.filter(matchesSearch)
					.map((i) =>
						i.children
							? {
									...i,
									children: i.children
										.filter((c) => !c.pending)
										.filter((c) =>
											search.trim()
												? c.name
														.toLowerCase()
														.includes(search.trim().toLowerCase()) ||
													i.name
														.toLowerCase()
														.includes(search.trim().toLowerCase())
												: true
										)
								}
							: i
					)
			}))
			.filter((g) => g.items.length > 0)
	);
</script>

<!-- Mobile backdrop -->
{#if open}
	<button
		type="button"
		aria-label="Close navigation"
		class="fixed inset-0 z-40 bg-black/60 backdrop-blur-sm md:hidden"
		onclick={() => (open = false)}
	></button>
{/if}

<aside
	id="admin-sidebar"
	aria-label="Admin navigation"
	data-open={open}
	data-collapsed={collapsed}
	class="admin-sidebar flex flex-col border-r border-cyan-400/20 bg-slate-950/95 text-cyan-100 backdrop-blur"
>
	<div class="flex items-center justify-between px-3 pt-3 md:pt-4">
		<AdminSidebarBrand {collapsed} />
		<button
			type="button"
			class="md:hidden inline-flex h-8 w-8 items-center justify-center rounded-md text-cyan-200 hover:bg-cyan-400/10"
			aria-label="Close navigation"
			onclick={() => (open = false)}
		>
			<X class="h-5 w-5" />
		</button>
	</div>

	{#if !collapsed}
		<div class="px-3 pt-3">
			<div class="relative">
				<Search
					class="pointer-events-none absolute left-2 top-1/2 h-4 w-4 -translate-y-1/2 text-cyan-300/60"
				/>
				<input
					type="search"
					bind:value={search}
					placeholder="Search admin…"
					aria-label="Search admin navigation"
					class="w-full rounded-md border border-cyan-400/20 bg-slate-900/60 py-1.5 pl-8 pr-2 text-sm text-cyan-100 placeholder-cyan-300/40 focus:border-cyan-400/60 focus:outline-none focus:ring-1 focus:ring-cyan-400/60"
				/>
			</div>
		</div>
	{/if}

	<div
		class="admin-sidebar-nav-wrapper relative flex-1 min-h-0"
		class:nav-mask-top={canScrollUp}
		class:nav-mask-bottom={canScrollDown}
	>
	<nav
		bind:this={navEl}
		class="h-full overflow-y-auto px-2 py-3 custom-scrollbar"
		aria-label="Admin sections"
		onscroll={updateNavScrollEdges}
	>
		{#each filteredGroups as group (group.label)}
			{@const gOpen = collapsed || !!search.trim() || (groupOpen[group.label] ?? false)}
			<div class="mt-2 first:mt-0">
				{#if !collapsed}
					<button
						type="button"
						class="flex w-full items-center justify-between gap-2 rounded px-2 pb-1 pt-1 text-[10px] font-semibold uppercase tracking-[0.14em] text-cyan-300/60 hover:bg-cyan-400/5 hover:text-cyan-200 focus:outline-none focus:ring-1 focus:ring-cyan-400/40"
						aria-expanded={gOpen}
						aria-controls={`admin-group-${group.label.replace(/\s+/g, '-').toLowerCase()}`}
						onclick={() => toggleGroup(group.label)}
					>
						<span>{group.label}</span>
						<ChevronDown
							class="h-3 w-3 transition-transform {gOpen ? '' : '-rotate-90'}"
							aria-hidden="true"
						/>
					</button>
				{/if}
				{#if gOpen}
				<ul
					id={`admin-group-${group.label.replace(/\s+/g, '-').toLowerCase()}`}
					class="space-y-0.5"
				>
					{#each group.items as item (item.name)}
						{@const Icon = item.icon}
						{@const active = isActiveRoute(item.href, item.exact)}
						{@const badge = badgeFor(item)}
						<li>
							{#if item.children && !item.href}
								<button
									type="button"
									class="group flex w-full items-center gap-3 rounded-md px-2 py-2 text-sm text-cyan-200 hover:bg-cyan-400/10 focus:bg-cyan-400/10 focus:outline-none"
									aria-expanded={expanded[item.name] ?? false}
									aria-label={collapsed ? item.name : undefined}
									onclick={() =>
										(expanded[item.name] = !(expanded[item.name] ?? false))}
								>
									{#if Icon}
										<Icon class="h-5 w-5 flex-shrink-0" />
									{/if}
									{#if !collapsed}
										<span class="flex-1 text-left">{item.name}</span>
										<ChevronDown
											class="h-4 w-4 transition-transform {expanded[item.name]
												? ''
												: '-rotate-90'}"
										/>
									{/if}
								</button>
								{#if !collapsed && (expanded[item.name] || search.trim())}
									<ul class="ml-7 mt-0.5 space-y-0.5 border-l border-cyan-400/10 pl-2">
										{#each item.children as child (child.href)}
											{@const cActive = isActiveRoute(child.href, child.exact)}
											<li>
												<a
													href={child.href}
													class="block rounded-md px-2 py-1.5 text-sm transition-colors
													{cActive
														? 'bg-cyan-400/15 text-cyan-100'
														: 'text-cyan-300/80 hover:bg-cyan-400/10 hover:text-cyan-100'}"
													aria-current={cActive ? 'page' : undefined}
												>
													{child.name}
												</a>
											</li>
										{/each}
									</ul>
								{/if}
							{:else}
								<a
									href={item.href}
									class="relative flex items-center gap-3 rounded-md px-2 py-2 text-sm transition-colors
									{active
										? 'bg-cyan-400/15 text-cyan-100'
										: 'text-cyan-200 hover:bg-cyan-400/10'}"
									aria-current={active ? 'page' : undefined}
									aria-label={collapsed ? item.name : undefined}
								>
									{#if Icon}
										<Icon class="h-5 w-5 flex-shrink-0" />
									{/if}
									{#if !collapsed}
										<span class="flex-1 truncate">{item.name}</span>
										{#if badge !== null}
											<span
												class="ml-auto inline-flex min-w-[1.25rem] items-center justify-center rounded-full bg-coral-500 px-1.5 text-[10px] font-bold text-white"
											>
												{badge > 99 ? '99+' : badge}
											</span>
										{/if}
									{:else if badge !== null}
										<span
											class="absolute -right-0.5 -top-0.5 inline-flex h-4 min-w-[1rem] items-center justify-center rounded-full bg-coral-500 px-1 text-[9px] font-bold text-white"
										>
											{badge > 9 ? '9+' : badge}
										</span>
									{/if}
								</a>
							{/if}
						</li>
					{/each}
				</ul>
				{/if}
			</div>
		{/each}

		{#if filteredGroups.length === 0}
			<p class="px-2 py-4 text-sm text-cyan-300/60">No matches.</p>
		{/if}
	</nav>
	</div>

	{#if !collapsed}
		<div class="hidden md:block border-t border-cyan-400/10">
			<AdminSidebarSystemStatus
				loading={systemStatusLoading}
				data={systemStatus}
			/>
		</div>
	{/if}
</aside>

<style>
	.custom-scrollbar::-webkit-scrollbar {
		width: 4px;
	}
	.custom-scrollbar::-webkit-scrollbar-track {
		background: transparent;
	}
	.custom-scrollbar::-webkit-scrollbar-thumb {
		background: rgba(107, 114, 128, 0.5);
		border-radius: 2px;
	}
	.custom-scrollbar::-webkit-scrollbar-thumb:hover {
		background: rgba(107, 114, 128, 0.7);
	}

	/* Soft gradient masks at the top + bottom of the nav so the user can
	   see at a glance that more groups exist above / below the visible area.
	   The pseudo-elements sit on top of the scroll container, ignore pointer
	   events, and fade in only when `nav-mask-top` / `nav-mask-bottom` are
	   present (set by the script based on scroll position). */
	.admin-sidebar-nav-wrapper::before,
	.admin-sidebar-nav-wrapper::after {
		content: '';
		position: absolute;
		left: 0;
		right: 0;
		height: 1.5rem;
		pointer-events: none;
		opacity: 0;
		transition: opacity 150ms ease-out;
		z-index: 2;
	}
	.admin-sidebar-nav-wrapper::before {
		top: 0;
		background: linear-gradient(to bottom, rgb(2 6 23 / 0.95) 0%, rgb(2 6 23 / 0) 100%);
	}
	.admin-sidebar-nav-wrapper::after {
		bottom: 0;
		background: linear-gradient(to top, rgb(2 6 23 / 0.95) 0%, rgb(2 6 23 / 0) 100%);
	}
	.admin-sidebar-nav-wrapper.nav-mask-top::before {
		opacity: 1;
	}
	.admin-sidebar-nav-wrapper.nav-mask-bottom::after {
		opacity: 1;
	}

	/* Mobile (<md): off-canvas drawer */
	.admin-sidebar {
		position: fixed;
		top: 0;
		bottom: 0;
		left: 0;
		width: 18rem;
		z-index: 50;
		transform: translateX(-100%);
		transition: transform 200ms ease-out, width 200ms ease-out;
		will-change: transform;
	}
	.admin-sidebar[data-open='true'] {
		transform: translateX(0);
		box-shadow: 0 25px 50px -12px rgb(0 0 0 / 0.75);
	}

	/* Tablet+ (>=md): in-flow, sticky to the top of the viewport */
	@media (min-width: 768px) {
		.admin-sidebar {
			position: sticky;
			top: 0;
			height: 100svh;
			width: 16rem;
			transform: none !important;
			box-shadow: none;
			flex-shrink: 0;
		}
		.admin-sidebar[data-collapsed='true'] {
			width: 4rem;
		}
	}
</style>
