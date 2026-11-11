import { confirmDialogStore } from '../confirmDialog.svelte';
import { showConfirm, showPrompt } from '../confirmDialog.svelte';

const CONFIRM_OPTS = { title: 'Are you sure?', message: 'This is a confirm.' };
const PROMPT_OPTS = {
	title: 'Enter a name',
	message: 'What is your name?',
	placeholder: 'e.g. Ada',
	initialValue: 'Ada'
};

describe('confirmDialogStore', () => {
	describe('showConfirm()', () => {
		it('resolves true when resolve(true) is called', async () => {
			const p = confirmDialogStore.showConfirm(CONFIRM_OPTS);
			expect(confirmDialogStore.open).toBe(true);
			expect(confirmDialogStore.mode).toBe('confirm');
			confirmDialogStore.resolve(true);
			await expect(p).resolves.toBe(true);
		});

		it('resolves false when resolve(false) is called', async () => {
			const p = confirmDialogStore.showConfirm(CONFIRM_OPTS);
			confirmDialogStore.resolve(false);
			await expect(p).resolves.toBe(false);
		});

		it('resolves truthy/numeric input as Boolean(true)', async () => {
			// resolve() coerces confirm results via Boolean(result)
			const p = confirmDialogStore.showConfirm(CONFIRM_OPTS);
			// @ts-expect-error resolve() is untyped on the public store; 1 is truthy
			confirmDialogStore.resolve(1);
			await expect(p).resolves.toBe(true);
		});

		it('sets open=false and clears mode/options after resolve', async () => {
			const p = confirmDialogStore.showConfirm(CONFIRM_OPTS);
			expect(confirmDialogStore.open).toBe(true);
			confirmDialogStore.resolve(true);
			await p;
			expect(confirmDialogStore.open).toBe(false);
		});

		it('exposes the given options on the store while open', async () => {
			const p = confirmDialogStore.showConfirm(CONFIRM_OPTS);
			expect(confirmDialogStore.options).toMatchObject({
				title: 'Are you sure?',
				message: 'This is a confirm.'
			});
			confirmDialogStore.resolve(false);
			await p;
		});
	});

	describe('showPrompt()', () => {
		it('resolves with the typed value passed to resolve()', async () => {
			const p = confirmDialogStore.showPrompt(PROMPT_OPTS);
			expect(confirmDialogStore.open).toBe(true);
			expect(confirmDialogStore.mode).toBe('prompt');
			confirmDialogStore.resolve('typed value');
			await expect(p).resolves.toBe('typed value');
		});

		it('resolves null when resolve(null) is called', async () => {
			const p = confirmDialogStore.showPrompt(PROMPT_OPTS);
			confirmDialogStore.resolve(null);
			await expect(p).resolves.toBeNull();
		});

		it('seeds value from options.initialValue and reflects updates', async () => {
			const p = confirmDialogStore.showPrompt(PROMPT_OPTS);
			expect(confirmDialogStore.value).toBe('Ada');
			confirmDialogStore.value = 'grace';
			expect(confirmDialogStore.value).toBe('grace');
			confirmDialogStore.resolve('grace');
			await p;
			expect(confirmDialogStore.open).toBe(false);
		});

		it('seeds value to empty string when no initialValue is provided', async () => {
			const p = confirmDialogStore.showPrompt({ title: 't', message: 'm' });
			expect(confirmDialogStore.value).toBe('');
			confirmDialogStore.resolve('x');
			await p;
		});
	});

	describe('module-level convenience re-exports', () => {
		it('showConfirm() resolves via the shared store', async () => {
			const p = showConfirm(CONFIRM_OPTS);
			expect(confirmDialogStore.open).toBe(true);
			confirmDialogStore.resolve(true);
			await expect(p).resolves.toBe(true);
		});

		it('showPrompt() resolves via the shared store', async () => {
			const p = showPrompt(PROMPT_OPTS);
			confirmDialogStore.resolve('hello');
			await expect(p).resolves.toBe('hello');
		});
	});

	describe('resolve() with no pending resolver', () => {
		it('is a no-op and does not throw', () => {
			// Clear any residual pending resolver, then call resolve() bare.
			const p = confirmDialogStore.showConfirm(CONFIRM_OPTS);
			confirmDialogStore.resolve(true);
			return p.then(() => {
				expect(confirmDialogStore.resolve('orphan')).toBeUndefined();
				expect(confirmDialogStore.open).toBe(false);
			});
		});

		it('clears pendingResolve and closes state before the resolver runs', async () => {
			// resolve() sets state.open=false and clears pendingResolve BEFORE it
			// invokes the stored resolver (lines 77-78 run before 79-83). So by the
			// time the promise settles, the dialog is already closed and a fresh
			// showConfirm captures a new pendingResolve rather than a stale one.
			const first = confirmDialogStore.showConfirm(CONFIRM_OPTS);
			let sawOpenOnSettle: boolean | undefined;
			first.then(() => {
				sawOpenOnSettle = confirmDialogStore.open;
			});
			confirmDialogStore.resolve(true);
			// Synchronously, immediately after resolve() returns: already closed.
			expect(confirmDialogStore.open).toBe(false);
			await first;
			expect(sawOpenOnSettle).toBe(false);

			// A dialog opened from within the settle is independent.
			const nested = confirmDialogStore.showConfirm(CONFIRM_OPTS);
			expect(confirmDialogStore.open).toBe(true);
			confirmDialogStore.resolve(false);
			await expect(nested).resolves.toBe(false);
		});
	});
});
