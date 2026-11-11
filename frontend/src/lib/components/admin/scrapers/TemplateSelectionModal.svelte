<script lang="ts">
	import { onMount } from 'svelte';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Input } from '$lib/components/ui/input';
	import * as Select from '$lib/components/ui/select';
	import * as Dialog from '$lib/components/ui/dialog';
	import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
	import * as Tabs from '$lib/components/ui/tabs';
	import { Search, Star, Clock, Users, TrendingUp, Eye, BookOpen } from '@lucide/svelte';
	import { scraperTemplateStore, TemplateDifficultyLevel, type ScraperTemplate } from '$lib/stores/scraperTemplateStore.svelte';

	interface Props {
		isOpen: boolean;
		onSelect: (template: ScraperTemplate) => void;
		onClose: () => void;
	}

	let { isOpen = $bindable(), onSelect, onClose }: Props = $props();

	let searchQuery = $state('');
	let selectedDifficulty = $state<TemplateDifficultyLevel | ''>('');
	let activeTab = $state('browse');

	const templates = $derived(scraperTemplateStore.templates);
	const builtInTemplates = $derived(scraperTemplateStore.builtInTemplates);
	const searchResult = $derived(scraperTemplateStore.searchResult);
	const isLoading = $derived(scraperTemplateStore.isLoading);

	$effect(() => {
		if (isOpen) {
			handleSearch();
			scraperTemplateStore.loadBuiltInTemplates();
		}
	});

	function handleSearch() {
		scraperTemplateStore.searchTemplates({
			query: searchQuery || undefined,
			difficultyLevel: selectedDifficulty || undefined,
			page: 1,
			pageSize: 20
		});
	}

	function handleTemplateSelect(template: ScraperTemplate) {
		onSelect(template);
		onClose();
	}

	function getDifficultyBadgeVariant(difficulty: TemplateDifficultyLevel): 'default' | 'secondary' | 'destructive' | 'outline' {
		switch (difficulty) {
			case TemplateDifficultyLevel.Beginner:
				return 'default';
			case TemplateDifficultyLevel.Intermediate:
				return 'secondary';
			case TemplateDifficultyLevel.Advanced:
				return 'outline';
			case TemplateDifficultyLevel.Expert:
				return 'destructive';
			default:
				return 'outline';
		}
	}

	function formatLastUsed(dateString?: string): string {
		if (!dateString) return 'Never used';
		const date = new Date(dateString);
		const now = new Date();
		const diffTime = now.getTime() - date.getTime();
		const diffDays = Math.ceil(diffTime / (1000 * 60 * 60 * 24));
		
		if (diffDays < 1) return 'Today';
		if (diffDays === 1) return 'Yesterday';
		if (diffDays < 7) return `${diffDays} days ago`;
		if (diffDays < 30) return `${Math.ceil(diffDays / 7)} weeks ago`;
		return `${Math.ceil(diffDays / 30)} months ago`;
	}

	onMount(() => {
		if (isOpen) {
			handleSearch();
		}
	});
</script>

<Dialog.Root open={isOpen} onOpenChange={(open: boolean) => {
	isOpen = open;
	if (!open) onClose();
}}>
	<Dialog.Content class="max-w-6xl max-h-[90vh] overflow-hidden flex flex-col">
		<Dialog.Header>
			<Dialog.Title class="text-2xl font-bold">Choose Scraper Template</Dialog.Title>
		</Dialog.Header>

		<div class="flex-1 overflow-hidden flex flex-col">
			<Tabs.Root bind:value={activeTab} class="flex-1 flex flex-col">
				<Tabs.List class="grid w-full grid-cols-3 mb-4">
					<Tabs.Trigger value="browse">Browse Templates</Tabs.Trigger>
					<Tabs.Trigger value="builtin">Built-in Templates</Tabs.Trigger>
					<Tabs.Trigger value="recent">Recently Used</Tabs.Trigger>
				</Tabs.List>

				<Tabs.Content value="browse" class="flex-1 flex flex-col space-y-4">
					<!-- Search and Filters -->
					<div class="flex flex-wrap gap-4 p-4 bg-gray-50 rounded-lg">
						<div class="flex-1 min-w-60">
							<div class="relative">
								<Search class="absolute left-3 top-1/2 transform -translate-y-1/2 h-4 w-4 text-gray-400" />
								<Input
									bind:value={searchQuery}
									placeholder="Search templates..."
									class="pl-10"
									onkeydown={(e: KeyboardEvent) => {
										if (e.key === 'Enter') {
											handleSearch();
										}
									}}
								/>
							</div>
						</div>
						

						<Select.Root bind:value={selectedDifficulty} type="single">
							<Select.Trigger class="w-48">
								<span>{selectedDifficulty || 'All Difficulties'}</span>
							</Select.Trigger>
							<Select.Content>
								<Select.Item value="">All Difficulties</Select.Item>
								<Select.Item value="Beginner">Beginner</Select.Item>
								<Select.Item value="Intermediate">Intermediate</Select.Item>
								<Select.Item value="Advanced">Advanced</Select.Item>
								<Select.Item value="Expert">Expert</Select.Item>
							</Select.Content>
						</Select.Root>

						<Button onclick={handleSearch} variant="outline">
							<Search class="h-4 w-4 mr-2" />
							Search
						</Button>
					</div>

					<!-- Templates Grid -->
					<div class="flex-1 overflow-y-auto">
						{#if isLoading}
							<div class="flex items-center justify-center h-32">
								<div class="animate-spin rounded-full h-8 w-8 border-b-2 border-blue-600"></div>
							</div>
						{:else if templates.length === 0}
							<div class="text-center py-12">
								<p class="text-gray-500">No templates found. Try adjusting your search criteria.</p>
							</div>
						{:else}
							<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
								{#each templates as template (template.id)}
									<Card class="cursor-pointer hover:shadow-lg transition-shadow border-2 hover:border-blue-300"
										onclick={() => handleTemplateSelect(template)}>
										<CardHeader class="pb-3">
											<div class="flex items-start justify-between">
												<div class="flex-1">
													<CardTitle class="text-lg font-semibold">{template.name}</CardTitle>
													<CardDescription class="text-sm mt-1">{template.description}</CardDescription>
												</div>
												{#if template.isBuiltIn}
													<Badge variant="secondary" class="ml-2">
														<Star class="h-3 w-3 mr-1" />
														Built-in
													</Badge>
												{/if}
											</div>
											
											<div class="flex flex-wrap gap-2 mt-3">
												<Badge variant={getDifficultyBadgeVariant(template.difficultyLevel)}>
													{template.difficultyLevel}
												</Badge>
												{#if template.version}
													<Badge variant="outline">v{template.version}</Badge>
												{/if}
											</div>
										</CardHeader>

										<CardContent class="pt-0">
											<!-- Features -->
											{#if template.supportedFeatures.length > 0}
												<div class="mb-3">
													<p class="text-xs font-medium text-gray-600 mb-1">Features:</p>
													<div class="flex flex-wrap gap-1">
														{#each template.supportedFeatures.slice(0, 3) as feature}
															<Badge variant="outline" class="text-xs">{feature}</Badge>
														{/each}
														{#if template.supportedFeatures.length > 3}
															<Badge variant="outline" class="text-xs">+{template.supportedFeatures.length - 3} more</Badge>
														{/if}
													</div>
												</div>
											{/if}

											<!-- Usage Stats -->
											{#if template.usageStats}
												<div class="grid grid-cols-2 gap-2 text-xs text-gray-600">
													<div class="flex items-center">
														<Users class="h-3 w-3 mr-1" />
														{template.usageStats.usageCount} uses
													</div>
													<div class="flex items-center">
														<TrendingUp class="h-3 w-3 mr-1" />
														{Math.round(template.usageStats.averageSuccessRate * 100)}% success
													</div>
													<div class="flex items-center col-span-2">
														<Clock class="h-3 w-3 mr-1" />
														{formatLastUsed(template.usageStats.lastUsed)}
													</div>
												</div>
											{/if}

											<!-- Parameters Summary -->
											<div class="mt-3 pt-3 border-t">
												<p class="text-xs text-gray-600">
													{template.parameters.filter((p) => p.isRequired).length} required, 
													{template.parameters.filter((p) => !p.isRequired).length} optional parameters
												</p>
											</div>

											<!-- Action Buttons -->
											<div class="flex gap-2 mt-3">
												{#if template.previewUrl}
													<Button variant="ghost" size="sm" class="flex-1">
														<Eye class="h-3 w-3 mr-1" />
														Preview
													</Button>
												{/if}
												{#if template.documentationUrl}
													<Button variant="ghost" size="sm" class="flex-1">
														<BookOpen class="h-3 w-3 mr-1" />
														Docs
													</Button>
												{/if}
											</div>
										</CardContent>
									</Card>
								{/each}
							</div>

							<!-- Pagination -->
							{#if searchResult && searchResult.totalPages > 1}
								<div class="flex justify-center mt-6">
									<div class="flex gap-2">
										{#each Array(searchResult.totalPages) as _, i}
											<Button
												variant={searchResult.page === i + 1 ? 'default' : 'outline'}
												size="sm"
												onclick={() => {
													scraperTemplateStore.searchTemplates({ 
														...scraperTemplateStore.searchFilters,
														page: i + 1 
													});
												}}
											>
												{i + 1}
											</Button>
										{/each}
									</div>
								</div>
							{/if}
						{/if}
					</div>
				</Tabs.Content>

				<Tabs.Content value="builtin" class="flex-1 overflow-y-auto">
					<div class="space-y-4">
						<div class="bg-blue-50 border border-blue-200 rounded-lg p-4">
							<h3 class="font-semibold text-blue-900 mb-2">Built-in Templates</h3>
							<p class="text-sm text-blue-700">
								These templates are maintained by the system and provide reliable configurations for popular scraping targets.
							</p>
						</div>

						{#if builtInTemplates.length === 0}
							<div class="text-center py-12">
								<p class="text-gray-500">No built-in templates available.</p>
							</div>
						{:else}
							<div class="grid grid-cols-1 md:grid-cols-2 gap-4">
								{#each builtInTemplates as template (template.id)}
									<Card class="cursor-pointer hover:shadow-lg transition-shadow border-2 hover:border-blue-300"
										onclick={() => handleTemplateSelect(template)}>
										<CardHeader>
											<div class="flex items-start justify-between">
												<div>
													<CardTitle class="flex items-center gap-2">
														<Star class="h-4 w-4 text-yellow-500" />
														{template.name}
													</CardTitle>
													<CardDescription class="mt-1">{template.description}</CardDescription>
												</div>
												<Badge variant={getDifficultyBadgeVariant(template.difficultyLevel)}>
													{template.difficultyLevel}
												</Badge>
											</div>
										</CardHeader>

										<CardContent>
											<div class="space-y-3">
												<div class="flex items-center gap-2 text-sm text-gray-600">
													{#if template.version}
														<Badge variant="outline">v{template.version}</Badge>
													{/if}
												</div>

												{#if template.supportedFeatures.length > 0}
													<div>
														<p class="text-xs font-medium text-gray-600 mb-1">Features:</p>
														<div class="flex flex-wrap gap-1">
															{#each template.supportedFeatures as feature}
																<Badge variant="outline" class="text-xs">{feature}</Badge>
															{/each}
														</div>
													</div>
												{/if}

												<div class="text-xs text-gray-600">
													{template.parameters.filter((p) => p.isRequired).length} required parameters
												</div>
											</div>
										</CardContent>
									</Card>
								{/each}
							</div>
						{/if}
					</div>
				</Tabs.Content>

				<Tabs.Content value="recent" class="flex-1 overflow-y-auto">
					<div class="space-y-4">
						<div class="bg-gray-50 border border-gray-200 rounded-lg p-4">
							<h3 class="font-semibold text-gray-900 mb-2">Recently Used Templates</h3>
							<p class="text-sm text-gray-600">
								Templates you've used recently, sorted by last usage.
							</p>
						</div>

						<!-- This would show recently used templates - for now showing placeholder -->
						<div class="text-center py-12">
							<Clock class="h-12 w-12 text-gray-400 mx-auto mb-4" />
							<p class="text-gray-500">No recently used templates yet.</p>
							<p class="text-sm text-gray-400">Templates you use will appear here for quick access.</p>
						</div>
					</div>
				</Tabs.Content>
			</Tabs.Root>
		</div>

		<Dialog.Footer>
			<Button variant="outline" onclick={onClose}>Cancel</Button>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>