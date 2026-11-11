<script lang="ts">
	import { AdminPage } from '$lib/components/admin/shell';
	import { tabsForParent } from '$lib/components/admin/sidebar/adminMenuConfig';
	import type { Snippet } from 'svelte';

	interface Props {
		children: Snippet;
	}

	let { children }: Props = $props();

	const tabs = tabsForParent('Audit & logs');
</script>

<svelte:head>
	<title>Audit & logs — SailNexus</title>
</svelte:head>

<AdminPage
	title="Audit & logs"
	description="System activity monitoring and AI request tracking"
	{tabs}
>
	{@render children()}
</AdminPage>
