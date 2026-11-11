<script lang="ts">
	import { AdminPage } from '$lib/components/admin/shell';
	import LlmActivityDashboard from '$lib/components/llm-activity/LlmActivityDashboard.svelte';
</script>

<svelte:head>
	<title>Live LLM activity — SailNexus</title>
</svelte:head>

<AdminPage
	title="Live LLM activity"
	description="Real-time per-request LLM lifecycle across every server"
>
	<div class="-mt-2 flex min-h-[60svh] flex-col">
		<LlmActivityDashboard />
	</div>
</AdminPage>
