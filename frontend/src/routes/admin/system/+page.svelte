<script lang="ts">
	import { getContext } from 'svelte';
	import ResourcesTab from './components/ResourcesTab.svelte';
	import { ADMIN_SYSTEM_CONTEXT, type AdminSystemContext } from './context';

	const ctx = getContext<AdminSystemContext>(ADMIN_SYSTEM_CONTEXT);
</script>

<ResourcesTab systemMetrics={ctx.systemMetrics} />
