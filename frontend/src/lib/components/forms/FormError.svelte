<script lang="ts">
	/**
	 * Single, canonical inline form error / validation message.
	 *
	 * Use as the target of an `aria-describedby` from the related input
	 * so screen readers announce the message when focus enters the field.
	 *
	 * Example:
	 *   <input aria-invalid={!!error} aria-describedby="email-error" />
	 *   <FormError id="email-error" message={error} />
	 */
	interface Props {
		/** DOM id — must match the input's `aria-describedby`. */
		id: string;
		/** Message to display. When empty/null/undefined, nothing renders. */
		message?: string | null;
		/**
		 * ARIA role. `alert` is appropriate for errors that appear in
		 * response to a submit attempt; `status` for softer, async
		 * validation. Defaults to `alert`.
		 */
		role?: 'alert' | 'status';
	}

	let { id, message, role = 'alert' }: Props = $props();
</script>

{#if message}
	<p
		{id}
		{role}
		aria-live={role === 'alert' ? 'assertive' : 'polite'}
		class="mt-1 text-sm text-red-600 dark:text-red-400"
	>
		{message}
	</p>
{/if}
