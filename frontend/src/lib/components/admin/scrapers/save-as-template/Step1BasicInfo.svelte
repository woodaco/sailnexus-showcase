<script lang="ts">
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import * as Select from '$lib/components/ui/select';
	import { Separator } from '$lib/components/ui/separator';
	import { Switch } from '$lib/components/ui/switch';
	import { Star, BookOpen, Eye } from '@lucide/svelte';
	import { TemplateDifficultyLevel } from '$lib/stores/scraperTemplateStore.svelte';

	interface Props {
		templateName: string;
		templateDescription: string;
		scraperType: string;
		difficultyLevel: TemplateDifficultyLevel;
		iconUrl: string;
		previewUrl: string;
		documentationUrl: string;
		version: string;
		isActive: boolean;
	}

	let {
		templateName = $bindable(),
		templateDescription = $bindable(),
		scraperType = $bindable(),
		difficultyLevel = $bindable(),
		iconUrl = $bindable(),
		previewUrl = $bindable(),
		documentationUrl = $bindable(),
		version = $bindable(),
		isActive = $bindable()
	}: Props = $props();
</script>

<div class="space-y-6">
	<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
		<div class="space-y-2">
			<Label for="templateName" class="flex items-center gap-1">
				Template Name
				<span class="text-red-500">*</span>
			</Label>
			<Input
				id="templateName"
				bind:value={templateName}
				placeholder="My Scraper Template"
				class="border-purple-200 focus:border-purple-500"
			/>
		</div>

		<div class="space-y-2">
			<Label for="version">Version</Label>
			<Input id="version" bind:value={version} placeholder="1.0.0" />
		</div>
	</div>

	<div class="space-y-2">
		<Label for="templateDescription">Description</Label>
		<Textarea
			id="templateDescription"
			bind:value={templateDescription}
			placeholder="Describe what this template does and when to use it..."
			rows={3}
		/>
	</div>

	<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
		<div class="space-y-2">
			<Label>Scraper Type</Label>
			<Select.Root bind:value={scraperType} type="single">
				<Select.Trigger>
					<span>{scraperType || 'Select type'}</span>
				</Select.Trigger>
				<Select.Content>
					<Select.Item value="crawl4ai">Crawl4AI</Select.Item>
					<Select.Item value="api">API Scraper</Select.Item>
					<Select.Item value="dom">DOM Scraper</Select.Item>
					<Select.Item value="hybrid">Hybrid</Select.Item>
				</Select.Content>
			</Select.Root>
		</div>

		<div class="space-y-2">
			<Label>Difficulty Level</Label>
			<Select.Root bind:value={difficultyLevel} type="single">
				<Select.Trigger>
					<span>{difficultyLevel}</span>
				</Select.Trigger>
				<Select.Content>
					<Select.Item value={TemplateDifficultyLevel.Beginner}>Beginner</Select.Item>
					<Select.Item value={TemplateDifficultyLevel.Intermediate}>Intermediate</Select.Item>
					<Select.Item value={TemplateDifficultyLevel.Advanced}>Advanced</Select.Item>
					<Select.Item value={TemplateDifficultyLevel.Expert}>Expert</Select.Item>
				</Select.Content>
			</Select.Root>
		</div>
	</div>

	<Separator />

	<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
		<div class="space-y-2">
			<Label for="iconUrl" class="flex items-center gap-2">
				<Star class="h-4 w-4" />
				Icon URL (optional)
			</Label>
			<Input id="iconUrl" bind:value={iconUrl} placeholder="https://example.com/icon.png" />
		</div>

		<div class="space-y-2">
			<Label for="previewUrl" class="flex items-center gap-2">
				<Eye class="h-4 w-4" />
				Preview URL (optional)
			</Label>
			<Input id="previewUrl" bind:value={previewUrl} placeholder="https://example.com/preview" />
		</div>
	</div>

	<div class="space-y-2">
		<Label for="documentationUrl" class="flex items-center gap-2">
			<BookOpen class="h-4 w-4" />
			Documentation URL (optional)
		</Label>
		<Input
			id="documentationUrl"
			bind:value={documentationUrl}
			placeholder="https://docs.example.com/template"
		/>
	</div>

	<div class="flex items-center justify-between p-4 bg-muted/50 rounded-lg">
		<div>
			<Label class="text-base font-medium">Active Template</Label>
			<p class="text-sm text-muted-foreground">Make this template available for use</p>
		</div>
		<Switch bind:checked={isActive} />
	</div>
</div>
