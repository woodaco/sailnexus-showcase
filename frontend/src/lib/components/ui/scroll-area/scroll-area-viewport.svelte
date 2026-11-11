<script lang="ts">
	import { ScrollArea } from 'bits-ui';

	type $$Props = Omit<ScrollArea.ViewportProps, 'ref'>;

	let { class: className, children, ...restProps }: $$Props = $props();
</script>

<ScrollArea.Viewport {...restProps} class="h-full w-full {className || ''}">
	{#if children}
		{@render children()}
	{/if}
</ScrollArea.Viewport>