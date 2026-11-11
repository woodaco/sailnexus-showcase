<script lang="ts">
	import * as Dialog from '$lib/components/ui/dialog';
	import * as Button from '$lib/components/ui/button';
	import { AlertTriangle, RefreshCw, Trash2 } from '@lucide/svelte';

	type Props = {
		open: boolean;
		count: number;
		isDeleting: boolean;
		onCancel: () => void;
		onConfirm: () => void;
	};

	let { open = $bindable(), count, isDeleting, onCancel, onConfirm }: Props = $props();
</script>

<Dialog.Root bind:open>
	<Dialog.Content class="sm:max-w-lg w-[95vw]">
		<Dialog.Header>
			<Dialog.Title class="flex items-center gap-2 text-red-600">
				<AlertTriangle class="w-5 h-5 flex-shrink-0" />
				<span>Clear all favorites?</span>
			</Dialog.Title>
			<Dialog.Description class="text-sm">
				Are you sure you want to remove all {count} selected boats from your favorites? This action cannot
				be undone.
			</Dialog.Description>
		</Dialog.Header>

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
