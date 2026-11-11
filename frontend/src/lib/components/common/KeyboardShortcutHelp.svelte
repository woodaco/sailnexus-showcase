<script lang="ts">
	/**
	 * Global keyboard shortcut help dialog.
	 *
	 * Mounted once in /app/+layout.svelte. Listens at the window level
	 * for the `?` key (Shift+/ on US layouts) and opens a dialog
	 * enumerating the app-wide shortcuts.
	 *
	 * The handler ignores keypresses originating from text inputs,
	 * textareas, contenteditable regions, and select boxes so that typing
	 * a literal `?` into a field doesn't pop the dialog.
	 */
	import { onMount } from 'svelte';
	import * as Dialog from '$lib/components/ui/dialog';

	let open = $state(false);

	interface Shortcut {
		keys: string[];
		description: string;
	}

	const shortcuts: Shortcut[] = [
		{ keys: ['?'], description: 'Show this keyboard shortcut help' },
		{ keys: ['Esc'], description: 'Close dialogs and popovers' },
		{ keys: ['/'], description: 'Focus the global search' },
		{ keys: ['g', 'h'], description: 'Go to home / dashboard' },
		{ keys: ['g', 'b'], description: 'Go to boats' },
		{ keys: ['g', 'a'], description: 'Go to atlas' },
		{ keys: ['g', 'j'], description: 'Go to journey timeline' },
		{ keys: ['g', 's'], description: 'Go to settings' }
	];

	function isEditableTarget(target: EventTarget | null): boolean {
		if (!(target instanceof HTMLElement)) return false;
		const tag = target.tagName;
		if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return true;
		if (target.isContentEditable) return true;
		return false;
	}

	function handleKeydown(event: KeyboardEvent) {
		// `?` is Shift+/ on US layouts. Some layouts deliver it as `?`
		// directly with no shift modifier, so we accept either.
		if (event.key !== '?') return;
		if (event.ctrlKey || event.metaKey || event.altKey) return;
		if (isEditableTarget(event.target)) return;

		event.preventDefault();
		open = !open;
	}

	onMount(() => {
		window.addEventListener('keydown', handleKeydown);
		return () => window.removeEventListener('keydown', handleKeydown);
	});
</script>

<Dialog.Root bind:open>
	<Dialog.Content class="sm:max-w-md">
		<Dialog.Header>
			<Dialog.Title>Keyboard shortcuts</Dialog.Title>
			<Dialog.Description>
				Press <kbd class="rounded border px-1 text-xs">?</kbd> any time to toggle this dialog.
			</Dialog.Description>
		</Dialog.Header>

		<ul class="mt-2 space-y-2">
			{#each shortcuts as shortcut (shortcut.description)}
				<li class="flex items-center justify-between gap-4 text-sm">
					<span class="text-muted-foreground">{shortcut.description}</span>
					<span class="flex items-center gap-1">
						{#each shortcut.keys as key, i (i)}
							{#if i > 0}
								<span class="text-muted-foreground text-xs">then</span>
							{/if}
							<kbd
								class="rounded border bg-muted px-2 py-0.5 font-mono text-xs shadow-sm"
							>
								{key}
							</kbd>
						{/each}
					</span>
				</li>
			{/each}
		</ul>
	</Dialog.Content>
</Dialog.Root>
