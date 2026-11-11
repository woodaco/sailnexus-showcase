<script lang="ts">
	import { AdminPage } from '$lib/components/admin/shell';
	import { tabsForParent } from '$lib/components/admin/sidebar/adminMenuConfig';
	import type { Snippet } from 'svelte';

	interface Props {
		children: Snippet;
	}

	let { children }: Props = $props();

	// Drives the Jobs / DLQ tab strip from the single admin menu config. See
	// `adminMenuConfig.ts` — the Enrichment item's `children` are the source
	// of truth for both the sidebar entry and these in-page tabs.
	const tabs = tabsForParent('Enrichment');
</script>

<svelte:head>
	<title>Boat enrichment — SailNexus</title>
</svelte:head>

<AdminPage
	title="Boat enrichment"
	description="Monitor and moderate enrichment jobs. Replay dead-lettered runs."
	{tabs}
>
	{@render children()}
</AdminPage>
