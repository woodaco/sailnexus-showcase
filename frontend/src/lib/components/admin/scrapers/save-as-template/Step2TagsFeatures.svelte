<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Separator } from '$lib/components/ui/separator';
	import { Tag, FileCode, CheckCircle, Plus, X } from '@lucide/svelte';
	import { PRESET_TAGS, PRESET_FEATURES } from './parameter-extractor';

	interface Props {
		tags: string[];
		newTag: string;
		supportedFeatures: string[];
		newFeature: string;
	}

	let {
		tags = $bindable(),
		newTag = $bindable(),
		supportedFeatures = $bindable(),
		newFeature = $bindable()
	}: Props = $props();

	function addTag(tag: string) {
		if (tag.trim() && !tags.includes(tag.trim())) {
			tags = [...tags, tag.trim()];
		}
		newTag = '';
	}

	function removeTag(tag: string) {
		tags = tags.filter((t) => t !== tag);
	}

	function addFeature(feature: string) {
		if (feature.trim() && !supportedFeatures.includes(feature.trim())) {
			supportedFeatures = [...supportedFeatures, feature.trim()];
		}
		newFeature = '';
	}

	function removeFeature(feature: string) {
		supportedFeatures = supportedFeatures.filter((f) => f !== feature);
	}
</script>

<div class="space-y-6">
	<Card>
		<CardHeader>
			<CardTitle class="flex items-center gap-2">
				<Tag class="h-5 w-5" />
				Tags
			</CardTitle>
		</CardHeader>
		<CardContent class="space-y-4">
			<div class="flex flex-wrap gap-2">
				{#each tags as tag}
					<Badge variant="secondary" class="flex items-center gap-1">
						{tag}
						<button type="button" onclick={() => removeTag(tag)} class="hover:text-red-500">
							<X class="h-3 w-3" />
						</button>
					</Badge>
				{/each}
			</div>

			<div class="flex gap-2">
				<Input
					bind:value={newTag}
					placeholder="Add custom tag..."
					class="flex-1"
					onkeydown={(e: KeyboardEvent) => {
						if (e.key === 'Enter') {
							e.preventDefault();
							addTag(newTag);
						}
					}}
				/>
				<Button variant="outline" onclick={() => addTag(newTag)}>
					<Plus class="h-4 w-4" />
				</Button>
			</div>

			<Separator />

			<div>
				<p class="text-sm text-muted-foreground mb-2">Quick add:</p>
				<div class="flex flex-wrap gap-2">
					{#each PRESET_TAGS as tag}
						{#if !tags.includes(tag)}
							<Button variant="outline" size="sm" onclick={() => addTag(tag)}>
								{tag}
							</Button>
						{/if}
					{/each}
				</div>
			</div>
		</CardContent>
	</Card>

	<Card>
		<CardHeader>
			<CardTitle class="flex items-center gap-2">
				<FileCode class="h-5 w-5" />
				Supported Features
			</CardTitle>
		</CardHeader>
		<CardContent class="space-y-4">
			<div class="flex flex-wrap gap-2">
				{#each supportedFeatures as feature}
					<Badge variant="default" class="flex items-center gap-1">
						<CheckCircle class="h-3 w-3" />
						{feature}
						<button type="button" onclick={() => removeFeature(feature)} class="hover:text-red-500">
							<X class="h-3 w-3" />
						</button>
					</Badge>
				{/each}
			</div>

			<div class="flex gap-2">
				<Input
					bind:value={newFeature}
					placeholder="Add custom feature..."
					class="flex-1"
					onkeydown={(e: KeyboardEvent) => {
						if (e.key === 'Enter') {
							e.preventDefault();
							addFeature(newFeature);
						}
					}}
				/>
				<Button variant="outline" onclick={() => addFeature(newFeature)}>
					<Plus class="h-4 w-4" />
				</Button>
			</div>

			<Separator />

			<div>
				<p class="text-sm text-muted-foreground mb-2">Quick add:</p>
				<div class="flex flex-wrap gap-2">
					{#each PRESET_FEATURES as feature}
						{#if !supportedFeatures.includes(feature)}
							<Button variant="outline" size="sm" onclick={() => addFeature(feature)}>
								{feature}
							</Button>
						{/if}
					{/each}
				</div>
			</div>
		</CardContent>
	</Card>
</div>
