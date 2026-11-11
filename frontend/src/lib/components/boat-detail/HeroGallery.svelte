<script lang="ts">
	import type { ListingImage } from '$lib/services/imageService';

	interface Props {
		images: ListingImage[];
		loading?: boolean;
		className?: string;
		onImageChanged?: (data: { index: number; image: ListingImage | null }) => void;
		onImageError?: (data: { index: number; image: ListingImage | null }) => void;
	}

	let {
		images,
		loading = false,
		className = '',
		onImageChanged,
		onImageError
	}: Props = $props();

	let selectedIndex = $state(0);
	let regionEl = $state<HTMLDivElement | null>(null);
	let thumbnailButtons: (HTMLButtonElement | null)[] = $state([]);

	const currentImage = $derived<ListingImage | null>(images?.[selectedIndex] ?? null);
	const total = $derived(images?.length ?? 0);

	$effect(() => {
		// Clamp index when image list changes
		if (selectedIndex >= total) {
			selectedIndex = 0;
		}
	});

	function setIndex(next: number, focusThumb = false) {
		if (total === 0) return;
		const clamped = ((next % total) + total) % total;
		if (clamped === selectedIndex) return;
		selectedIndex = clamped;
		onImageChanged?.({ index: clamped, image: images[clamped] ?? null });
		if (focusThumb) {
			queueMicrotask(() => thumbnailButtons[clamped]?.focus());
		}
	}

	function handleKeydown(event: KeyboardEvent) {
		if (total === 0) return;
		switch (event.key) {
			case 'ArrowLeft':
				event.preventDefault();
				setIndex(selectedIndex - 1, true);
				break;
			case 'ArrowRight':
				event.preventDefault();
				setIndex(selectedIndex + 1, true);
				break;
			case 'Home':
				event.preventDefault();
				setIndex(0, true);
				break;
			case 'End':
				event.preventDefault();
				setIndex(total - 1, true);
				break;
		}
	}

	function handleImageError() {
		onImageError?.({ index: selectedIndex, image: currentImage });
	}

	function imageSrc(img: ListingImage | null): string {
		if (!img) return '';
		return img.processedSizes?.large || img.processedSizes?.medium || img.url;
	}

	function thumbSrc(img: ListingImage): string {
		return img.processedSizes?.thumbnail || img.processedSizes?.small || img.url;
	}
</script>

<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
<!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
<div
	bind:this={regionEl}
	role="region"
	aria-label="Image gallery"
	tabindex="0"
	class="hero-gallery flex h-full w-full flex-col bg-black/5 outline-none focus-visible:ring-2 focus-visible:ring-primary {className}"
	onkeydown={handleKeydown}
>
	<div class="relative flex-1 min-h-0 flex items-center justify-center overflow-hidden">
		{#if loading}
			<div class="text-sm text-muted-foreground">Loading images…</div>
		{:else if total === 0 || !currentImage}
			<div class="text-sm text-muted-foreground">No images available</div>
		{:else}
			<img
				src={imageSrc(currentImage)}
				alt={currentImage.altText || `Image ${selectedIndex + 1} of ${total}`}
				class="max-h-full max-w-full object-contain"
				onerror={handleImageError}
			/>
			<button
				type="button"
				class="absolute left-2 top-1/2 -translate-y-1/2 rounded-full bg-black/50 p-2 text-white hover:bg-black/70 focus-visible:ring-2 focus-visible:ring-primary"
				aria-label="Previous image"
				onclick={() => setIndex(selectedIndex - 1)}
			>
				&#8592;
			</button>
			<button
				type="button"
				class="absolute right-2 top-1/2 -translate-y-1/2 rounded-full bg-black/50 p-2 text-white hover:bg-black/70 focus-visible:ring-2 focus-visible:ring-primary"
				aria-label="Next image"
				onclick={() => setIndex(selectedIndex + 1)}
			>
				&#8594;
			</button>
		{/if}
	</div>

	<!-- Live region announcing the current index -->
	<div class="sr-only" aria-live="polite" aria-atomic="true">
		{#if total > 0}
			Image {selectedIndex + 1} of {total}
		{/if}
	</div>

	{#if total > 1}
		<div class="flex gap-2 overflow-x-auto p-2 bg-background/80">
			{#each images as image, i (image.id)}
				<button
					bind:this={thumbnailButtons[i]}
					type="button"
					aria-label={`Image ${i + 1} of ${total}`}
					aria-current={i === selectedIndex ? 'true' : undefined}
					class="flex-shrink-0 rounded border-2 transition-colors focus-visible:ring-2 focus-visible:ring-primary {i ===
					selectedIndex
						? 'border-primary'
						: 'border-transparent hover:border-muted-foreground'}"
					onclick={() => setIndex(i)}
				>
					<img
						src={thumbSrc(image)}
						alt={image.altText || `Image ${i + 1} of ${total}`}
						class="h-16 w-16 object-cover rounded"
						loading="lazy"
					/>
				</button>
			{/each}
		</div>
	{/if}
</div>

<style>
	.hero-gallery {
		min-height: 0;
	}
</style>
