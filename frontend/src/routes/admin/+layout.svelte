<script lang="ts">
	import '$lib/styles/admin.css';
	import { onMount } from 'svelte';
	import { browser } from '$app/environment';
	import AdminSidebar from '$lib/components/admin/AdminSidebar.svelte';
	import AdminHeader from '$lib/components/admin/AdminHeader.svelte';
	import AdminCommandPalette from '$lib/components/admin/AdminCommandPalette.svelte';
	import { Compass } from '@lucide/svelte';

	interface Props {
		children: import('svelte').Snippet;
	}

	let { children }: Props = $props();

	let sidebarOpen = $state(false);
	let sidebarCollapsed = $state(false);

	// The app-wide `app.css` pins html and body to `height: 100%` (with
	// `body { display: flex; flex-direction: column; overflow: hidden auto }`)
	// for FOUC protection on short marketing pages. That makes long admin
	// pages unscrollable because body is height-locked to the viewport. While
	// the admin shell is mounted, add a body class that releases those
	// constraints so the window scrolls naturally; remove it on unmount.
	onMount(() => {
		if (!browser) return;
		document.body.classList.add('admin-shell-mounted');
		return () => {
			document.body.classList.remove('admin-shell-mounted');
		};
	});
</script>

<svelte:head>
	<title>Command Bridge — SailNexus</title>
</svelte:head>

<AdminCommandPalette />

<div class="admin-shell flex min-h-svh w-full bg-slate-950 text-cyan-100">
	<AdminSidebar bind:open={sidebarOpen} bind:collapsed={sidebarCollapsed} />

	<div class="flex min-h-svh min-w-0 flex-1 flex-col">
		<AdminHeader
			onToggleSidebar={() => (sidebarOpen = !sidebarOpen)}
			onToggleCollapse={() => (sidebarCollapsed = !sidebarCollapsed)}
			{sidebarCollapsed}
		/>

		<main id="admin-main" class="min-w-0 flex-1 px-4 py-4 sm:px-6 sm:py-6 lg:px-8 lg:py-8">
			{@render children()}
		</main>

		<footer class="border-t border-cyan-400/10 bg-slate-950/60">
			<div
				class="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-3 px-4 py-4 sm:px-6"
			>
				<div class="flex items-center gap-2 text-xs text-cyan-300/60">
					<Compass class="h-4 w-4 text-cyan-400" />
					<span>© {new Date().getFullYear()} SailNexus Command Bridge</span>
				</div>
				<div class="flex items-center gap-4 text-xs text-cyan-300/60">
					<a href="/app/help" class="hover:text-cyan-200">Help</a>
					<a href="/app/privacy" class="hover:text-cyan-200">Privacy</a>
					<a href="/app/terms" class="hover:text-cyan-200">Terms</a>
				</div>
			</div>
		</footer>
	</div>
</div>
