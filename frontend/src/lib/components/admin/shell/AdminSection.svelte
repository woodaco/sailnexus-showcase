<script lang="ts">
	import type { Snippet } from 'svelte';

	interface Props {
		title?: string;
		description?: string;
		/** Right-aligned header actions */
		actions?: Snippet;
		/** Optional footer rendered below the body */
		footer?: Snippet;
		/** Remove the inner padding (for tables that bring their own) */
		flush?: boolean;
		class?: string;
		/** Optional test id attached to the outer <section> */
		testid?: string;
		'data-testid'?: string;
		children: Snippet;
	}

	let {
		title,
		description,
		actions,
		footer,
		flush = false,
		class: klass = '',
		testid,
		'data-testid': dataTestId,
		children
	}: Props = $props();

	const sectionTestId = $derived(testid ?? dataTestId);
</script>

<section
	class="admin-section overflow-hidden rounded-xl border border-cyan-400/15 bg-slate-900/50 shadow-sm {klass}"
	data-testid={sectionTestId}
>
	{#if title || description || actions}
		<header
			class="flex flex-wrap items-start justify-between gap-3 border-b border-cyan-400/10 px-4 py-3 sm:px-5 sm:py-4"
		>
			<div class="min-w-0 flex-1">
				{#if title}
					<h2 class="text-base font-semibold text-cyan-100">{title}</h2>
				{/if}
				{#if description}
					<p class="mt-0.5 text-sm text-cyan-300/60">{description}</p>
				{/if}
			</div>
			{#if actions}
				<div class="flex items-center gap-2">{@render actions()}</div>
			{/if}
		</header>
	{/if}

	<div class={flush ? '' : 'px-4 py-4 sm:px-5 sm:py-5'}>
		{@render children()}
	</div>

	{#if footer}
		<div class="border-t border-cyan-400/10 px-4 py-3 sm:px-5">{@render footer()}</div>
	{/if}
</section>
