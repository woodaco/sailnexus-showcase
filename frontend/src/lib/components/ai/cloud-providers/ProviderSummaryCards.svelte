<script lang="ts">
	import { Card, CardContent } from '$lib/components/ui/card';
	import { Cloud, Activity, Star } from '@lucide/svelte';

	interface Props {
		totalProviders: number;
		enabledProviders: number;
		defaultProvider: string;
	}

	let { totalProviders, enabledProviders, defaultProvider }: Props = $props();
</script>

<div class="grid grid-cols-3 gap-4">
	<Card>
		<CardContent class="pt-6">
			<div class="flex items-center gap-3">
				<div class="p-2 bg-blue-100 dark:bg-blue-900/30 rounded-lg">
					<Cloud class="h-5 w-5 text-blue-600 dark:text-blue-400" />
				</div>
				<div>
					<p class="text-sm text-muted-foreground">Total Providers</p>
					<p class="text-2xl font-bold">{totalProviders}</p>
				</div>
			</div>
		</CardContent>
	</Card>
	<Card>
		<CardContent class="pt-6">
			<div class="flex items-center gap-3">
				<div class="p-2 bg-green-100 dark:bg-green-900/30 rounded-lg">
					<Activity class="h-5 w-5 text-green-600 dark:text-green-400" />
				</div>
				<div>
					<p class="text-sm text-muted-foreground">Enabled</p>
					<p class="text-2xl font-bold">{enabledProviders} / {totalProviders}</p>
				</div>
			</div>
		</CardContent>
	</Card>
	<Card>
		<CardContent class="pt-6">
			<div class="flex items-center gap-3">
				<div class="p-2 bg-yellow-100 dark:bg-yellow-900/30 rounded-lg">
					<Star class="h-5 w-5 text-yellow-600 dark:text-yellow-400" />
				</div>
				<div>
					<p class="text-sm text-muted-foreground">Default Provider</p>
					<p class="text-2xl font-bold truncate">{defaultProvider}</p>
				</div>
			</div>
		</CardContent>
	</Card>
</div>
