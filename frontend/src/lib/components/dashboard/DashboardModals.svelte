<script lang="ts">
	/**
	 * Delete-confirm + share-link modals for the dashboard coordinator.
	 * Pure presentational; coordinator owns the open state and callbacks.
	 */
	import Modal from '$lib/components/ui/Modal.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import { Trash2, Copy } from '@lucide/svelte';

	interface Props {
		showDeleteConfirm: boolean;
		deletingSearchName: string;
		onDeleteConfirm: () => void;
		onDeleteCancel: () => void;
		showShareModal: boolean;
		shareSearchUrl: string;
		shareSearchName: string;
		onShareCopy: () => void;
		onShareClose: () => void;
	}

	let {
		showDeleteConfirm = $bindable(),
		deletingSearchName,
		onDeleteConfirm,
		onDeleteCancel,
		showShareModal = $bindable(),
		shareSearchUrl,
		shareSearchName,
		onShareCopy,
		onShareClose
	}: Props = $props();
</script>

<!-- Delete Confirmation Modal -->
<Modal bind:open={showDeleteConfirm} title="Delete Saved Search" size="sm" onclose={onDeleteCancel}>
	{#snippet children()}
		<div class="text-center py-4">
			<div
				class="w-16 h-16 mx-auto mb-4 rounded-full bg-red-100 dark:bg-red-900/30 flex items-center justify-center"
			>
				<Trash2 class="w-8 h-8 text-red-600 dark:text-red-400" />
			</div>
			<h4 class="text-lg font-semibold text-neutral-900 dark:text-white mb-2">
				Delete "{deletingSearchName}"?
			</h4>
			<p class="text-neutral-600 dark:text-neutral-400">
				This action cannot be undone. Your saved search and notification preferences will be
				permanently removed.
			</p>
		</div>
	{/snippet}

	{#snippet footer()}
		<Button variant="ghost" onclick={onDeleteCancel}>Cancel</Button>
		<Button
			variant="destructive"
			onclick={onDeleteConfirm}
			class="bg-red-600 hover:bg-red-700 text-white"
		>
			<Trash2 class="w-4 h-4 mr-2" />
			Delete Search
		</Button>
	{/snippet}
</Modal>

<!-- Share Search Modal -->
<Modal bind:open={showShareModal} title="Share Search" size="sm" onclose={onShareClose}>
	{#snippet children()}
		<div class="py-4">
			<p class="text-sm text-neutral-600 dark:text-neutral-400 mb-4">
				Share the link below to let others use the same search criteria as "{shareSearchName}".
			</p>
			<div class="flex items-center gap-2">
				<input
					type="text"
					readonly
					value={shareSearchUrl}
					data-testid="share-url-input"
					class="flex-1 input text-sm"
				/>
				<Button variant="primary" size="sm" onclick={onShareCopy} data-testid="copy-share-url-btn">
					<Copy class="w-4 h-4 mr-1" />
					Copy
				</Button>
			</div>
		</div>
	{/snippet}
</Modal>
