<script lang="ts">
	import { AdminTabStrip } from '$lib/components/admin/shell';
	import { tabsForParent } from '$lib/components/admin/sidebar/adminMenuConfig';
	import type { Snippet } from 'svelte';

	interface Props {
		children: Snippet;
	}

	let { children }: Props = $props();

	const subTabs = tabsForParent('Extracted');
</script>

<div class="space-y-4">
	<AdminTabStrip tabs={subTabs} ariaLabel="Extracted item type" size="sub" />
	{@render children()}
</div>
