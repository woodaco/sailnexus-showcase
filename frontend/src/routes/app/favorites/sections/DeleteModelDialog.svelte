<script lang="ts">
	import * as Dialog from '$lib/components/ui/dialog';
	import * as Button from '$lib/components/ui/button';
	import { AlertTriangle, Anchor, RefreshCw, Trash2 } from '@lucide/svelte';
	import type { FavoriteBoatModelDto } from '$lib/types/boat';

	type Props = {
		open: boolean;
		model: FavoriteBoatModelDto | null;
		isDeleting: boolean;
		onCancel: () => void;
		onConfirm: () => void;
	};

	let { open = $bindable(), model, isDeleting, onCancel, onConfirm }: Props = $props();
</script>

<Dialog.Root bind:open>
	<Dialog.Content class="sm:max-w-lg w-[95vw]">
		<Dialog.Header>
			<Dialog.Title class="flex items-center gap-2 text-red-600">
				<AlertTriangle class="w-5 h-5 flex-shrink-0" />
				<span>Remove from Favorites?</span>
			</Dialog.Title>
			<Dialog.Description class="text-sm">
				Are you sure you want to remove this boat model from your favorites?
			</Dialog.Description>
		</Dialog.Header>

		{#if model}
			<div class="py-4">
				<div class="flex items-start gap-4 p-4 bg-neutral-50 dark:bg-neutral-800 rounded-lg">
					{#if model.primaryImageUrl}
						<img
							src={model.primaryImageUrl}
							alt="{model.make} {model.model}"
							class="w-20 h-20 rounded-lg object-cover flex-shrink-0"
						/>
					{:else}
						<div
							class="w-20 h-20 rounded-lg bg-neutral-200 dark:bg-neutral-700 flex items-center justify-center flex-shrink-0"
						>
							<Anchor class="w-10 h-10 text-neutral-400" />
						</div>
					{/if}
					<div class="flex-1 min-w-0 overflow-hidden">
						<p
							class="font-medium text-neutral-900 dark:text-white text-sm leading-tight line-clamp-2"
						>
							{model.make} {model.model}
						</p>
						<p class="text-sm text-neutral-500 mt-1">
							{#if model.lengthOverall}
								{model.lengthOverall}ft
							{/if}
							{#if model.yearIntroduced}
								• {model.yearIntroduced}{model.yearDiscontinued ? `-${model.yearDiscontinued}` : '+'}
							{/if}
						</p>
						{#if model.listingCount > 0}
							<p class="text-xs text-ocean-600 dark:text-ocean-400 mt-1">
								{model.listingCount} active listing{model.listingCount !== 1 ? 's' : ''}
							</p>
						{/if}
					</div>
				</div>
			</div>
		{/if}

		<Dialog.Footer class="flex gap-3 sm:justify-end">
			<Button.Root
				variant="outline"
				onclick={onCancel}
				disabled={isDeleting}
				class="flex-1 sm:flex-none"
			>
				Cancel
			</Button.Root>
			<Button.Root
				variant="destructive"
				onclick={onConfirm}
				disabled={isDeleting}
				class="bg-red-600 hover:bg-red-700 active:scale-[0.97] flex-1 sm:flex-none"
			>
				{#if isDeleting}
					<RefreshCw class="w-4 h-4 mr-2 animate-spin" />
					Removing...
				{:else}
					<Trash2 class="w-4 h-4 mr-2" />
					Remove
				{/if}
			</Button.Root>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>
