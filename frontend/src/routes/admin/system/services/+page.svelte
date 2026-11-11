<script lang="ts">
	import { getContext } from 'svelte';
	import ServicesTab from '../components/ServicesTab.svelte';
	import { ADMIN_SYSTEM_CONTEXT, type AdminSystemContext } from '../context';

	const ctx = getContext<AdminSystemContext>(ADMIN_SYSTEM_CONTEXT);
</script>

<ServicesTab systemMetrics={ctx.systemMetrics} />
