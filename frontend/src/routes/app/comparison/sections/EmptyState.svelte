<script lang="ts">
	import { scale } from 'svelte/transition';
	import * as Button from '$lib/components/ui/button';
	import { GitCompare, Sailboat, Plus } from '@lucide/svelte';
</script>

<div
	class="flex flex-col items-center justify-center py-20 text-center"
	data-testid="comparison-empty-state"
	in:scale={{ duration: 400, delay: 200 }}
>
	<div class="relative mb-8">
		<div class="w-32 h-32 bg-indigo-100 dark:bg-indigo-900/30 rounded-full flex items-center justify-center">
			<GitCompare class="w-16 h-16 text-indigo-300 dark:text-indigo-700 animate-pulse" />
		</div>
		<div class="absolute -bottom-2 -right-2 w-12 h-12 bg-white dark:bg-neutral-800 rounded-full flex items-center justify-center shadow-lg border-4 border-indigo-100 dark:border-indigo-900">
			<Sailboat class="w-6 h-6 text-indigo-400" />
		</div>
	</div>

	<h3 class="text-2xl font-bold text-neutral-700 dark:text-neutral-300 mb-2">No boats to compare</h3>
	<p class="text-neutral-500 dark:text-neutral-500 mb-8 max-w-md">
		Click the <strong class="text-neutral-700 dark:text-neutral-200">"Add to Comparison"</strong> button on any boat detail card to get started. You can compare up to 3 boats at once.
	</p>

	<div class="flex flex-wrap justify-center gap-4">
		<Button.Root href="/app/recommendations" variant="default" size="lg" class="bg-indigo-600 hover:bg-indigo-700 active:scale-[0.97] transition-transform duration-150">
			<Plus class="w-5 h-5 mr-2" />
			Explore Recommendations
		</Button.Root>
		<Button.Root href="/app/boat-listings" variant="outline" size="lg" class="active:scale-[0.97] transition-transform duration-150">
			<Plus class="w-5 h-5 mr-2" />
			Browse All Listings
		</Button.Root>
	</div>
</div>
