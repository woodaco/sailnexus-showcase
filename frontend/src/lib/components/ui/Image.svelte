<script lang="ts">
	import type { HTMLImgAttributes } from 'svelte/elements';

	type FetchPriority = 'auto' | 'high' | 'low';
	type Loading = 'lazy' | 'eager';

	interface Props extends Omit<HTMLImgAttributes, 'loading' | 'fetchpriority' | 'class'> {
		src: string;
		alt: string;
		aspectRatio?: string;
		loading?: Loading;
		fetchpriority?: FetchPriority;
		fallback?: string;
		class?: string;
		containerClass?: string;
	}

	let {
		src,
		alt,
		aspectRatio,
		loading = 'lazy',
		fetchpriority = 'auto',
		fallback,
		class: className = '',
		containerClass = '',
		...rest
	}: Props = $props();

	let errored = $state(false);
	const currentSrc = $derived(errored && fallback ? fallback : src);

	$effect(() => {
		// Reset error state when src prop changes
		src;
		errored = false;
	});

	function handleError() {
		if (!errored && fallback) {
			errored = true;
		}
	}

	const containerStyle = $derived(aspectRatio ? `aspect-ratio: ${aspectRatio};` : '');
</script>

{#if aspectRatio}
	<div class="sn-image-container {containerClass}" style={containerStyle}>
		<img
			src={currentSrc}
			{alt}
			{loading}
			decoding="async"
			fetchpriority={fetchpriority}
			class={className}
			onerror={handleError}
			{...rest}
		/>
	</div>
{:else}
	<img
		src={currentSrc}
		{alt}
		{loading}
		decoding="async"
		fetchpriority={fetchpriority}
		class={className}
		onerror={handleError}
		{...rest}
	/>
{/if}

<style>
	.sn-image-container {
		display: block;
		position: relative;
		width: 100%;
		overflow: hidden;
	}

	.sn-image-container :global(img) {
		width: 100%;
		height: 100%;
		object-fit: cover;
		display: block;
	}
</style>
