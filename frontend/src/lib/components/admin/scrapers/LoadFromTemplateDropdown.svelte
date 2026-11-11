<script lang="ts">
	import { onMount } from 'svelte';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as Popover from '$lib/components/ui/popover';
	import * as Command from '$lib/components/ui/command';
	import { Input } from '$lib/components/ui/input';
	import {
		FileCode,
		Search,
		ChevronDown,
		Star,
		Clock,
		TrendingUp,
		CheckCircle,
		Loader2,
		FolderOpen
	} from '@lucide/svelte';
	import {
		scraperTemplateStore,
		TemplateDifficultyLevel,
		type ScraperTemplate
	} from '$lib/stores/scraperTemplateStore.svelte';

	interface Props {
		onSelect: (template: ScraperTemplate) => void;
		disabled?: boolean;
		buttonVariant?: 'default' | 'outline' | 'secondary' | 'ghost';
		buttonSize?: 'default' | 'sm' | 'lg' | 'icon';
		showLabel?: boolean;
	}

	let {
		onSelect,
		disabled = false,
		buttonVariant = 'outline',
		buttonSize = 'default',
		showLabel = true
	}: Props = $props();

	let isOpen = $state(false);
	let searchQuery = $state('');
	let selectedCategory = $state<string | null>(null);

	const templates = $derived(scraperTemplateStore.templates);
	const builtInTemplates = $derived(scraperTemplateStore.builtInTemplates);
	const isLoading = $derived(scraperTemplateStore.isLoading);

	// Group templates by category (using tags)
	const templatesByCategory = $derived.by(() => {
		const all = [...builtInTemplates, ...templates];
		const categories: Record<string, ScraperTemplate[]> = {
			'Built-in': builtInTemplates,
			'Recent': [],
			'All': []
		};

		// Group by first tag or 'Uncategorized'
		all.forEach(template => {
			const tags = template.tags?.split(',').map(t => t.trim()) || [];
			const category = tags[0] || 'Uncategorized';

			if (!categories[category]) {
				categories[category] = [];
			}
			categories[category].push(template);
			categories['All'].push(template);
		});

		return categories;
	});

	const filteredTemplates = $derived.by(() => {
		let filtered = selectedCategory && selectedCategory !== 'All'
			? templatesByCategory[selectedCategory] || []
			: templatesByCategory['All'] || [];

		if (searchQuery.trim()) {
			const query = searchQuery.toLowerCase();
			filtered = filtered.filter(t =>
				t.name.toLowerCase().includes(query) ||
				t.description.toLowerCase().includes(query) ||
				(t.tags && t.tags.toLowerCase().includes(query))
			);
		}

		return filtered;
	});

	const categoryOptions = $derived.by(() => {
		return Object.entries(templatesByCategory)
			.filter(([_, templates]) => templates.length > 0)
			.map(([name, templates]) => ({
				name,
				count: templates.length
			}));
	});

	function handleSelect(template: ScraperTemplate) {
		isOpen = false;
		searchQuery = '';
		selectedCategory = null;
		onSelect(template);
	}

	function getDifficultyColor(level: TemplateDifficultyLevel): string {
		switch (level) {
			case TemplateDifficultyLevel.Beginner:
				return 'bg-green-100 text-green-700 border-green-200';
			case TemplateDifficultyLevel.Intermediate:
				return 'bg-yellow-100 text-yellow-700 border-yellow-200';
			case TemplateDifficultyLevel.Advanced:
				return 'bg-orange-100 text-orange-700 border-orange-200';
			case TemplateDifficultyLevel.Expert:
				return 'bg-red-100 text-red-700 border-red-200';
			default:
				return 'bg-gray-100 text-gray-700 border-gray-200';
		}
	}

	onMount(() => {
		if (templates.length === 0 && builtInTemplates.length === 0) {
			scraperTemplateStore.loadBuiltInTemplates();
			scraperTemplateStore.searchTemplates({ page: 1, pageSize: 50 });
		}
	});
</script>

<Popover.Root bind:open={isOpen}>
	<Popover.Trigger>
		<Button variant={buttonVariant} size={buttonSize} {disabled} class="gap-2">
			<FolderOpen class="h-4 w-4" />
			{#if showLabel}
				Load from Template
			{/if}
			<ChevronDown class="h-4 w-4 opacity-50" />
		</Button>
	</Popover.Trigger>

	<Popover.Content class="w-[500px] p-0" align="start">
		<div class="flex flex-col max-h-[500px]">
			<!-- Header with Search -->
			<div class="p-3 border-b">
				<div class="relative">
					<Search class="absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
					<Input
						bind:value={searchQuery}
						placeholder="Search templates..."
						class="pl-9"
					/>
				</div>
			</div>

			<!-- Category Tabs -->
			<div class="p-2 border-b bg-muted/30">
				<div class="flex flex-wrap gap-1">
					<Button
						variant={selectedCategory === null ? 'secondary' : 'ghost'}
						size="sm"
						onclick={() => selectedCategory = null}
					>
						All
					</Button>
					{#each categoryOptions as category}
						{#if category.name !== 'All'}
							<Button
								variant={selectedCategory === category.name ? 'secondary' : 'ghost'}
								size="sm"
								onclick={() => selectedCategory = category.name}
								class="gap-1"
							>
								{#if category.name === 'Built-in'}
									<Star class="h-3 w-3 text-yellow-500" />
								{/if}
								{category.name}
								<Badge variant="outline" class="ml-1 text-xs">{category.count}</Badge>
							</Button>
						{/if}
					{/each}
				</div>
			</div>

			<!-- Template List -->
			<div class="flex-1 overflow-y-auto">
				{#if isLoading}
					<div class="flex items-center justify-center p-8">
						<Loader2 class="h-6 w-6 animate-spin text-muted-foreground" />
					</div>
				{:else if filteredTemplates.length === 0}
					<div class="text-center p-8 text-muted-foreground">
						<FileCode class="h-8 w-8 mx-auto mb-2 opacity-50" />
						<p class="text-sm">No templates found</p>
						{#if searchQuery}
							<p class="text-xs">Try a different search term</p>
						{/if}
					</div>
				{:else}
					<div class="p-2 space-y-1">
						{#each filteredTemplates as template (template.id)}
							<button type="button"
								class="w-full text-left p-3 rounded-lg hover:bg-muted transition-colors group"
								onclick={() => handleSelect(template)}
							>
								<div class="flex items-start justify-between">
									<div class="flex-1 min-w-0">
										<div class="flex items-center gap-2">
											<span class="font-medium truncate">{template.name}</span>
											{#if template.isBuiltIn}
												<Star class="h-3 w-3 text-yellow-500 flex-shrink-0" />
											{/if}
										</div>
										<p class="text-xs text-muted-foreground line-clamp-2 mt-1">
											{template.description}
										</p>
										<div class="flex items-center gap-2 mt-2">
											<Badge variant="outline" class="text-xs {getDifficultyColor(template.difficultyLevel)}">
												{template.difficultyLevel}
											</Badge>
											<Badge variant="outline" class="text-xs">
												{template.scraperType}
											</Badge>
											{#if template.version}
												<span class="text-xs text-muted-foreground">v{template.version}</span>
											{/if}
										</div>
									</div>
									<CheckCircle class="h-4 w-4 text-green-500 opacity-0 group-hover:opacity-100 transition-opacity flex-shrink-0 ml-2" />
								</div>

								{#if template.usageStats}
									<div class="flex items-center gap-4 mt-2 text-xs text-muted-foreground">
										<span class="flex items-center gap-1">
											<TrendingUp class="h-3 w-3" />
											{template.usageStats.usageCount} uses
										</span>
										<span class="flex items-center gap-1">
											<CheckCircle class="h-3 w-3" />
											{Math.round(template.usageStats.averageSuccessRate * 100)}% success
										</span>
										{#if template.usageStats.lastUsed}
											<span class="flex items-center gap-1">
												<Clock class="h-3 w-3" />
												Last used recently
											</span>
										{/if}
									</div>
								{/if}
							</button>
						{/each}
					</div>
				{/if}
			</div>

			<!-- Footer -->
			<div class="p-3 border-t bg-muted/30">
				<p class="text-xs text-muted-foreground text-center">
					{filteredTemplates.length} template{filteredTemplates.length !== 1 ? 's' : ''} available
				</p>
			</div>
		</div>
	</Popover.Content>
</Popover.Root>
