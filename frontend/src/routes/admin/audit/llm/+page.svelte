<script lang="ts">
	import LlmRequestLogsPanel from '$lib/components/admin/LlmRequestLogsPanel.svelte';
</script>

<LlmRequestLogsPanel
	showHeader={true}
	showStats={true}
	showFilters={true}
	showModelStats={false}
	showErrorDistribution={false}
	cyberTheme={false}
	autoRefresh={true}
/>
