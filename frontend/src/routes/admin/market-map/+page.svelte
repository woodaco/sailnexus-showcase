<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';

	// /admin/market-map → /admin/clusters
	//
	// The cluster admin moved to a multi-tab center at /admin/clusters in the
	// clustering refactor (Slice 10). All recluster controls, segment browse,
	// drill-down, and live progress now live there. Keeping this redirect
	// stub so any inbound bookmarks / external links survive the rename;
	// safe to delete the file after one release cycle.
	onMount(() => {
		goto('/admin/clusters', { replaceState: true });
	});
</script>

<svelte:head>
	<title>Redirecting — Market map → Clusters</title>
	<meta http-equiv="refresh" content="0; url=/admin/clusters" />
</svelte:head>

<div class="flex h-screen items-center justify-center text-cyan-200">
	<p class="text-sm">
		Market map has moved to <a href="/admin/clusters" class="underline">/admin/clusters</a>.
		Redirecting…
	</p>
</div>
