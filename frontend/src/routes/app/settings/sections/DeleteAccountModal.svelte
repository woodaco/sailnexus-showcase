<script lang="ts">
	import Button from '$lib/components/ui/Button.svelte';
	import { AlertTriangle } from '@lucide/svelte';

	type Props = {
		confirmationText: string;
		isDeleting: boolean;
		onCancel: () => void;
		onConfirm: () => void;
	};

	let { confirmationText = $bindable(), isDeleting, onCancel, onConfirm }: Props = $props();
</script>

<div class="fixed inset-0 z-50 flex items-center justify-center" data-testid="delete-account-modal">
	<div
		class="absolute inset-0 bg-black/50 backdrop-blur-sm"
		onclick={onCancel}
		onkeydown={(e) => {
			if (e.key === 'Escape') onCancel();
		}}
		role="button"
		tabindex="-1"
		aria-label="Close modal"
	></div>

	<div class="relative bg-card dark:bg-neutral-900 rounded-xl shadow-2xl max-w-md w-full mx-4 p-6">
		<div class="flex items-center space-x-3 mb-4">
			<div
				class="w-10 h-10 rounded-full bg-red-100 dark:bg-red-900/30 flex items-center justify-center"
			>
				<AlertTriangle class="w-5 h-5 text-red-600 dark:text-red-400" />
			</div>
			<h3 class="text-lg font-semibold text-neutral-900 dark:text-white">Delete Account</h3>
		</div>

		<p class="text-neutral-600 dark:text-neutral-300 mb-4">
			This action is permanent and cannot be undone. All your data, favorites, saved searches, and
			alerts will be removed.
		</p>

		<p class="text-sm text-neutral-700 dark:text-neutral-200 font-medium mb-2">
			Type <span class="font-bold text-red-600 dark:text-red-400">DELETE</span> to confirm:
		</p>

		<input
			type="text"
			bind:value={confirmationText}
			class="w-full px-4 py-2 border border-neutral-300 dark:border-neutral-700 rounded-lg bg-white dark:bg-neutral-800 text-neutral-900 dark:text-white focus:ring-2 focus:ring-red-500 focus:border-transparent mb-4"
			placeholder="Type DELETE here"
			data-testid="delete-confirm-input"
		/>

		<div class="flex space-x-3">
			<Button onclick={onCancel} variant="ghost" class="flex-1" data-testid="cancel-delete-btn">
				Cancel
			</Button>
			<Button
				onclick={onConfirm}
				variant="destructive"
				disabled={confirmationText !== 'DELETE' || isDeleting}
				loading={isDeleting}
				loadingText="Deleting..."
				class="flex-1 active:scale-[0.97] transition-transform duration-150"
				data-testid="confirm-delete-button"
			>
				Delete Account
			</Button>
		</div>
	</div>
</div>
