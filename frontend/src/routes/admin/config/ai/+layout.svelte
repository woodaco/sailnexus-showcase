<script lang="ts">
	import { AdminPage } from '$lib/components/admin/shell';
	import { tabsForParent } from '$lib/components/admin/sidebar/adminMenuConfig';
	import type { Snippet } from 'svelte';

	interface Props {
		children: Snippet;
	}

	let { children }: Props = $props();

	const tabs = tabsForParent('AI configuration');
</script>

<svelte:head>
	<title>AI configuration — SailNexus</title>
</svelte:head>

<AdminPage
	title="AI configuration"
	description="LLM servers, providers, models, costs, semantic clustering"
	{tabs}
>
	<div data-testid="admin-ai-config-page" class="min-w-0 max-w-full">
		{@render children()}
	</div>
</AdminPage>
