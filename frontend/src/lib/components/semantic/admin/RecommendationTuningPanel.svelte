<script lang="ts">
	import { Label } from '$lib/components/ui/label';
	import { Input } from '$lib/components/ui/input';
	import { Button } from '$lib/components/ui/button';
	import * as Card from '$lib/components/ui/card';
	import { semanticStore, type SemanticConfiguration } from '$lib/stores/semanticStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { Sparkles, Users, Target, Loader2 } from '@lucide/svelte';

	let localConfig = $state<Partial<SemanticConfiguration>>({
		recommendationMaxItems: 10,
		recommendationPersonalizationWeight: 0.5
	});

	// Sync with store
	$effect(() => {
		if (semanticStore.configuration) {
			localConfig = { ...semanticStore.configuration };
		}
	});

	async function saveChanges() {
		await semanticStore.updateConfiguration(localConfig);
		if (!semanticStore.error) {
			notifications.add({
				title: 'Success',
				message: 'Recommendation settings saved',
				type: 'success'
			});
		} else {
			notifications.add({
				title: 'Error',
				message: semanticStore.error,
				type: 'error'
			});
		}
	}

	// Global stats from dashboard
	let globalStats = $derived.by(() => {
		if (semanticStore.dashboard?.recommendationStats) {
			return semanticStore.dashboard.recommendationStats;
		}
		return null;
	});
</script>

<div class="space-y-6">
	<!-- Max Recommendations -->
	<div class="space-y-2">
		<Label class="text-base">Maximum Recommendations</Label>
		<div class="flex items-center gap-4">
			<Input
				type="number"
				min="5"
				max="50"
				bind:value={localConfig.recommendationMaxItems}
				class="w-32"
			/>
			<span class="text-sm text-muted-foreground">recommendations per request</span>
		</div>
		<p class="text-xs text-muted-foreground">
			Number of recommendations to generate for each user request
		</p>
	</div>

	<!-- Personalization Weight -->
	<div class="space-y-3">
		<div class="flex items-center justify-between">
			<Label class="text-base">Personalization Weight</Label>
			<span class="text-sm font-medium">{((localConfig.recommendationPersonalizationWeight || 0.5) * 100).toFixed(0)}%</span>
		</div>
		<input
			type="range"
			min="0"
			max="1"
			step="0.1"
			bind:value={localConfig.recommendationPersonalizationWeight}
			class="w-full h-2 bg-muted rounded-lg appearance-none cursor-pointer"
		/>
		<div class="flex justify-between text-xs text-muted-foreground">
			<span>General (popular items)</span>
			<span>Personalized (user preferences)</span>
		</div>
	</div>

	<!-- Weight Visualization -->
	<Card.Root class="bg-muted/30">
		<Card.Content class="py-4">
			<div class="space-y-3">
				<div class="flex items-center justify-between text-sm">
					<span class="flex items-center gap-2">
						<Target class="w-4 h-4 text-blue-500" />
						Similarity Score
					</span>
					<span class="font-medium">{((1 - (localConfig.recommendationPersonalizationWeight || 0.5)) * 40 + 30).toFixed(0)}%</span>
				</div>
				<div class="flex items-center justify-between text-sm">
					<span class="flex items-center gap-2">
						<Users class="w-4 h-4 text-green-500" />
						User Preferences
					</span>
					<span class="font-medium">{((localConfig.recommendationPersonalizationWeight || 0.5) * 40 + 30).toFixed(0)}%</span>
				</div>
				<div class="flex items-center justify-between text-sm">
					<span class="flex items-center gap-2">
						<Sparkles class="w-4 h-4 text-purple-500" />
						Market Factors
					</span>
					<span class="font-medium">30%</span>
				</div>
			</div>
		</Card.Content>
	</Card.Root>

	<!-- Global Statistics -->
	{#if globalStats}
		<div class="grid grid-cols-3 gap-4">
			<Card.Root>
				<Card.Content class="py-4 text-center">
					<p class="text-2xl font-bold">{globalStats!.totalRecommendations}</p>
					<p class="text-xs text-muted-foreground">Total Generated</p>
				</Card.Content>
			</Card.Root>
			<Card.Root>
				<Card.Content class="py-4 text-center">
					<p class="text-2xl font-bold">{globalStats!.uniqueUsers}</p>
					<p class="text-xs text-muted-foreground">Unique Users</p>
				</Card.Content>
			</Card.Root>
			<Card.Root>
				<Card.Content class="py-4 text-center">
					<p class="text-2xl font-bold">{(globalStats!.clickThroughRate * 100).toFixed(1)}%</p>
					<p class="text-xs text-muted-foreground">Click Rate</p>
				</Card.Content>
			</Card.Root>
		</div>
	{/if}

	<!-- Save Button -->
	<div class="flex justify-end pt-4 border-t">
		<Button onclick={saveChanges} disabled={semanticStore.loading.configuration}>
			{#if semanticStore.loading.configuration}
				<Loader2 class="w-4 h-4 mr-2 animate-spin" />
			{/if}
			Save Configuration
		</Button>
	</div>
</div>
