<script lang="ts">
	import { Tabs as TabsPrimitive } from "bits-ui";
	import { cn } from "$lib/utils.js";

	let {
		ref = $bindable(null),
		value = $bindable(""),
		class: className,
		onValueChange,
		...restProps
	}: TabsPrimitive.RootProps & { onValueChange?: (value: string) => void } = $props();

	function handleValueChange(newValue: string) {
		onValueChange?.(newValue);
	}
</script>

<TabsPrimitive.Root
	bind:ref
	bind:value
	onValueChange={handleValueChange}
	data-slot="tabs"
	class={cn("flex flex-col gap-2 min-w-0", className)}
	{...restProps}
/>
