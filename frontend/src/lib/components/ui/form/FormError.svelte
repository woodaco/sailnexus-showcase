<script lang="ts">
	import { cn } from '$lib/utils.js';

	type Props = {
		/** Error message text. When falsy/empty the component renders nothing. */
		message?: string | null | undefined;
		/** Optional id so an associated input can reference it via aria-describedby. */
		id?: string | undefined;
		/** Optional data-testid passthrough. */
		testid?: string | undefined;
		/** Additional class names merged onto the error container. */
		class?: string | undefined;
	};

	let { message, id, testid, class: className }: Props = $props();
</script>

{#if message}
	<p
		{id}
		role="alert"
		aria-live="polite"
		data-testid={testid}
		class={cn('mt-1 text-sm text-red-600 dark:text-red-400', className)}
	>
		{message}
	</p>
{/if}
