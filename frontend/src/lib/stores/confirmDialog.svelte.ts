/**
 * Shared imperative confirm/prompt dialog (W10-12).
 *
 * Replaces `window.confirm()` / `window.prompt()` across the SPA. Both feel
 * out of place against the rest of the styled UI and they steal focus from
 * the browser; the rest of the app uses bits-ui dialogs.
 *
 * Mount {@link SharedConfirmDialog} once at the root layout (already wired)
 * and call {@link showConfirm} / {@link showPrompt} anywhere — the call
 * returns a Promise that resolves once the user picks an option.
 */

export type ConfirmDialogVariant = 'default' | 'destructive';

export interface ConfirmDialogOptions {
	title: string;
	message: string;
	confirmLabel?: string;
	cancelLabel?: string;
	variant?: ConfirmDialogVariant;
}

export interface PromptDialogOptions extends ConfirmDialogOptions {
	placeholder?: string;
	initialValue?: string;
	inputLabel?: string;
}

type ConfirmResolution = (result: boolean) => void;
type PromptResolution = (result: string | null) => void;

interface ConfirmDialogStoreState {
	open: boolean;
	mode: 'confirm' | 'prompt';
	options: ConfirmDialogOptions | PromptDialogOptions;
	value: string;
}

function createConfirmDialogStore() {
	let state = $state<ConfirmDialogStoreState>({
		open: false,
		mode: 'confirm',
		options: { title: '', message: '' },
		value: ''
	});

	let pendingResolve: ConfirmResolution | PromptResolution | null = null;

	function open(
		mode: 'confirm' | 'prompt',
		options: ConfirmDialogOptions | PromptDialogOptions,
		initialValue: string
	) {
		state.mode = mode;
		state.options = options;
		state.value = initialValue;
		state.open = true;
	}

	function showConfirm(options: ConfirmDialogOptions): Promise<boolean> {
		return new Promise<boolean>((resolve) => {
			pendingResolve = resolve as ConfirmResolution;
			open('confirm', options, '');
		});
	}

	function showPrompt(options: PromptDialogOptions): Promise<string | null> {
		return new Promise<string | null>((resolve) => {
			pendingResolve = resolve as PromptResolution;
			open('prompt', options, options.initialValue ?? '');
		});
	}

	function resolve(result: boolean | string | null) {
		const r = pendingResolve;
		pendingResolve = null;
		state.open = false;
		if (!r) return;
		if (state.mode === 'confirm') {
			(r as ConfirmResolution)(Boolean(result));
		} else {
			(r as PromptResolution)(result as string | null);
		}
	}

	return {
		get open() {
			return state.open;
		},
		get mode() {
			return state.mode;
		},
		get options() {
			return state.options;
		},
		get value() {
			return state.value;
		},
		set value(v: string) {
			state.value = v;
		},
		showConfirm,
		showPrompt,
		resolve
	};
}

export const confirmDialogStore = createConfirmDialogStore();

/** Convenience re-exports for call sites that don't need the whole store. */
export function showConfirm(options: ConfirmDialogOptions): Promise<boolean> {
	return confirmDialogStore.showConfirm(options);
}

export function showPrompt(options: PromptDialogOptions): Promise<string | null> {
	return confirmDialogStore.showPrompt(options);
}
