<script lang="ts">
	import { getContext } from 'svelte';
	import PerformanceTab from '../components/PerformanceTab.svelte';
	import { ADMIN_SYSTEM_CONTEXT, type AdminSystemContext } from '../context';

	const ctx = getContext<AdminSystemContext>(ADMIN_SYSTEM_CONTEXT);
</script>

<PerformanceTab systemMetrics={ctx.systemMetrics} />
