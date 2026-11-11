<script lang="ts">
	import { cn } from "$lib/utils.js";
	import type { Snippet } from "svelte";

	interface Props {
		class?: string;
		placeholder?: string;
		children?: Snippet<[{ label: string }]>;
		label?: string;
		[key: string]: unknown;
	}

	let { class: className, placeholder, children, label, ...restProps }: Props = $props();
</script>

<div
	data-slot="select-value"
	class={cn("text-sm", className)}
	{...restProps}
>
	{#if children}
		{@render children({ label: label || "" })}
	{:else}
		{label || placeholder || ""}
	{/if}
</div>