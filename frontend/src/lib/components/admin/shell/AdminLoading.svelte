<script lang="ts">
	import { Loader2 } from '@lucide/svelte';

	interface Props {
		label?: string;
		compact?: boolean;
	}

	let { label = 'Loading…', compact = false }: Props = $props();
</script>

<div
	class="flex items-center justify-center gap-2 text-cyan-300/70 {compact ? 'py-3' : 'py-10'}"
	role="status"
	aria-live="polite"
>
	<Loader2 class="h-4 w-4 animate-spin text-cyan-300" aria-hidden="true" />
	<span class="text-sm">{label}</span>
</div>
