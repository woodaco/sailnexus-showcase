<script lang="ts">
	import { goto } from '$app/navigation';
	import { onMount } from 'svelte';

	// Fallback redirect in case +page.ts redirect doesn't fire (e.g., client-side nav)
	onMount(() => {
		goto('/app/dashboard', { replaceState: true });
	});
</script>

<div class="flex items-center justify-center min-h-screen">
	<div class="animate-spin rounded-full h-32 w-32 border-b-2 border-ocean-600"></div>
</div>
