<script lang="ts">
	import * as AlertDialog from '$lib/components/ui/alert-dialog';
	import {
		confirmDialogStore,
		type PromptDialogOptions
	} from '$lib/stores/confirmDialog.svelte';

	// W10-12: mounted once at the root layout. Imperative API lives in
	// $lib/stores/confirmDialog.svelte.ts; call showConfirm() or showPrompt()
	// from anywhere instead of window.confirm()/window.prompt().

	const isPrompt = $derived(confirmDialogStore.mode === 'prompt');
	const promptOptions = $derived(
		isPrompt ? (confirmDialogStore.options as PromptDialogOptions) : null
	);
	const confirmLabel = $derived(confirmDialogStore.options.confirmLabel ?? 'Confirm');
	const cancelLabel = $derived(confirmDialogStore.options.cancelLabel ?? 'Cancel');
	const isDestructive = $derived(confirmDialogStore.options.variant === 'destructive');

	function handleConfirm() {
		if (isPrompt) {
			confirmDialogStore.resolve(confirmDialogStore.value);
		} else {
			confirmDialogStore.resolve(true);
		}
	}

	function handleCancel() {
		if (isPrompt) {
			confirmDialogStore.resolve(null);
		} else {
			confirmDialogStore.resolve(false);
		}
	}

	function handleKeydown(event: KeyboardEvent) {
		if (!isPrompt) return;
		if (event.key === 'Enter') {
			event.preventDefault();
			handleConfirm();
		}
	}
</script>

<AlertDialog.Root
	open={confirmDialogStore.open}
	onOpenChange={(open: boolean) => {
		if (!open && confirmDialogStore.open) handleCancel();
	}}
>
	<AlertDialog.Content data-testid="shared-confirm-dialog">
		<AlertDialog.Header>
			<AlertDialog.Title>{confirmDialogStore.options.title}</AlertDialog.Title>
			<AlertDialog.Description>{confirmDialogStore.options.message}</AlertDialog.Description>
		</AlertDialog.Header>

		{#if isPrompt && promptOptions}
			<div class="py-2">
				{#if promptOptions.inputLabel}
					<label for="shared-prompt-input" class="mb-1 block text-sm text-cyan-200/80">
						{promptOptions.inputLabel}
					</label>
				{/if}
				<input
					id="shared-prompt-input"
					type="text"
					value={confirmDialogStore.value}
					oninput={(e) => (confirmDialogStore.value = (e.currentTarget as HTMLInputElement).value)}
					placeholder={promptOptions.placeholder ?? ''}
					onkeydown={handleKeydown}
					autocomplete="off"
					data-testid="shared-prompt-input"
					class="w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-2 text-sm text-cyan-100 placeholder-cyan-300/30 focus:border-cyan-400/60 focus:outline-none"
				/>
			</div>
		{/if}

		<AlertDialog.Footer>
			<AlertDialog.Cancel onclick={handleCancel} data-testid="shared-confirm-cancel">
				{cancelLabel}
			</AlertDialog.Cancel>
			<AlertDialog.Action
				onclick={handleConfirm}
				data-testid="shared-confirm-action"
				class={isDestructive
					? 'bg-destructive text-destructive-foreground hover:bg-destructive/90'
					: ''}
			>
				{confirmLabel}
			</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
