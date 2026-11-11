<script lang="ts">
	import * as Dialog from '$lib/components/ui/dialog';
	import * as Button from '$lib/components/ui/button';
	import { formatPrice } from '$lib/utils/boat';
	import { Eye, Sailboat } from '@lucide/svelte';
	import type { BoatListing } from '$lib/types/boat';

	interface Props {
		open: boolean;
		boat: BoatListing | null;
		onOpenChange: (v: boolean) => void;
	}

	let { open = $bindable(), boat, onOpenChange }: Props = $props();
</script>

<Dialog.Root bind:open onOpenChange={(v) => { onOpenChange(v); }}>
	<Dialog.Content class="sm:max-w-4xl">
		<Dialog.Header>
			<Dialog.Title>
				{#if boat}
					{boat.year} {boat.make} {boat.model}
				{/if}
			</Dialog.Title>
		</Dialog.Header>

		{#if boat}
			<div class="relative aspect-[16/10] overflow-hidden rounded-lg bg-neutral-100 dark:bg-neutral-900">
				{#if boat.mainImageUrl}
					<img
						src={boat.mainImageUrl}
						alt={boat.title || ''}
						class="w-full h-full object-contain"
					/>
				{:else}
					<div class="w-full h-full flex items-center justify-center">
						<Sailboat class="w-24 h-24 text-neutral-300 dark:text-neutral-600" />
					</div>
				{/if}
			</div>

			<div class="flex items-center justify-between mt-4">
				<div>
					<p class="font-semibold text-neutral-900 dark:text-white">{formatPrice(boat.price)}</p>
					<p class="text-sm text-neutral-500">{boat.city}, {boat.state}</p>
				</div>
				<div class="flex gap-2">
					<Button.Root href="/app/boat-listings/{boat.id}" variant="default">
						<Eye class="w-4 h-4 mr-2" />
						View Full Details
					</Button.Root>
					<Button.Root onclick={() => (open = false)} variant="outline">
						Close
					</Button.Root>
				</div>
			</div>
		{/if}
	</Dialog.Content>
</Dialog.Root>
