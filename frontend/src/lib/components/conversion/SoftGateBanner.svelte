<script lang="ts">
	import { fly } from 'svelte/transition';
	import { Heart, X } from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';

	interface Props {
		viewedListingsCount: number;
		onDismiss: () => void;
	}

	let { viewedListingsCount, onDismiss }: Props = $props();
</script>

<div
	class="fixed bottom-0 left-0 right-0 z-50 bg-ocean-600 dark:bg-gradient-to-r dark:from-ocean-800 dark:via-aqua-800 dark:to-coral-800 text-white shadow-2xl"
	transition:fly={{ y: 100, duration: 300 }}
>
	<div class="container-wide py-4">
		<div class="flex flex-col sm:flex-row items-center justify-between gap-4">
			<div class="flex items-center gap-3">
				<div class="w-12 h-12 bg-white/20 rounded-xl flex items-center justify-center backdrop-blur-sm">
					<Heart class="w-6 h-6 text-white" />
				</div>
				<div>
					<h3 class="font-semibold text-lg">You've browsed {viewedListingsCount} boats!</h3>
					<p class="text-white/80 text-sm">Save your favorites and get notified of price drops.</p>
				</div>
			</div>
			<div class="flex items-center gap-3">
				<Button href="/register" class="bg-white text-ocean-700 hover:bg-ocean-50 font-semibold">
					Create Free Account
				</Button>
				<button type="button" onclick={onDismiss} class="p-2 hover:bg-white/10 rounded-lg transition-colors">
					<X class="w-5 h-5" />
				</button>
			</div>
		</div>
	</div>
</div>
