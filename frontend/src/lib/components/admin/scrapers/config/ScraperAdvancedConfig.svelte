<script lang="ts">
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Button } from '$lib/components/ui';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Slider } from '$lib/components/ui/slider';
	import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '$lib/components/ui/select';
	import {
		Compass, Target, Telescope, Activity, Map,
		Anchor, Globe, Database, Plus, Minus,
		Settings, Play, Download, FileJson
	} from '@lucide/svelte';

	import type { ScraperConfiguration } from '$lib/types/scraper';

	let {
		config,
		section = 'discovery',
		urlPatterns,
		excludePatterns,
		keywords,
		targetDomains,
		scoreThreshold,
		relevanceThreshold,
		urlFieldsString,
		excludedTagsString,
		pythonServiceConnected,
		validationComplete,
		testingConfig,
		onAddToArray,
		onRemoveFromArray,
		onSyncArrays,
		onCheckConnection,
		onTestConfiguration,
		onExportConfiguration,
		onToggleJsonPreview
	}: {
		config: ScraperConfiguration;
		section?: 'discovery' | 'domain' | 'advanced';
		urlPatterns: string[];
		excludePatterns: string[];
		keywords: string[];
		targetDomains: string[];
		scoreThreshold: number[];
		relevanceThreshold: number[];
		urlFieldsString: string;
		excludedTagsString: string;
		pythonServiceConnected: boolean;
		validationComplete: boolean;
		testingConfig: boolean;
		onAddToArray: (arrayName: 'urlPatterns' | 'excludePatterns' | 'keywords' | 'targetDomains') => void;
		onRemoveFromArray: (arrayName: 'urlPatterns' | 'excludePatterns' | 'keywords' | 'targetDomains', index: number) => void;
		onSyncArrays: () => void;
		onCheckConnection: () => void;
		onTestConfiguration: () => void;
		onExportConfiguration: () => void;
		onToggleJsonPreview: () => void;
	} = $props();
</script>

{#if section === 'discovery'}
	<!-- Discovery Tab Content -->
	<div class="space-y-6">
		<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
			<!-- Crawling Strategy -->
			<div class="space-y-4">
				<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
					<Compass class="w-5 h-5" />
					<span>Crawling Strategy</span>
				</h3>

				<div class="space-y-4">
					<div>
						<Label class="text-sm font-medium flex items-center space-x-2">
							<Map class="w-4 h-4 text-ocean-400" />
							<span>Strategy Type</span>
						</Label>
						<Select type="single" value={config.discoveryConfig!.strategy} onValueChange={(v: string) => config.discoveryConfig!.strategy = v}>
							<SelectTrigger class="border-ocean-600/50 focus:border-ocean-400 mt-2">
								<SelectValue placeholder="Select crawling strategy" />
							</SelectTrigger>
							<SelectContent>
								<SelectItem value="best_first">Best First (Intelligent)</SelectItem>
								<SelectItem value="breadth_first">Breadth First</SelectItem>
								<SelectItem value="depth_first">Depth First</SelectItem>
							</SelectContent>
						</Select>
					</div>

					<div class="grid grid-cols-2 gap-4">
						<div>
							<Label class="text-sm font-medium">Max Depth</Label>
							<Input
								type="number"
								bind:value={config.discoveryConfig!.max_depth}
								class="border-ocean-600/50 focus:border-ocean-400 mt-2"
							/>
						</div>
						<div>
							<Label class="text-sm font-medium">Max Pages</Label>
							<Input
								type="number"
								bind:value={config.discoveryConfig!.max_pages}
								class="border-ocean-600/50 focus:border-ocean-400 mt-2"
							/>
						</div>
					</div>

					<div>
						<Label class="text-sm font-medium">Max Listings to Process</Label>
						<Input
							type="number"
							bind:value={config.discoveryConfig!.max_listings_to_process}
							class="border-ocean-600/50 focus:border-ocean-400 mt-2"
						/>
					</div>
				</div>
			</div>

			<!-- URL Patterns & Filters -->
			<div class="space-y-4">
				<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
					<Target class="w-5 h-5" />
					<span>URL Patterns</span>
				</h3>

				<!-- URL Include Patterns -->
				<div class="space-y-2">
					<div class="flex items-center justify-between">
						<Label class="text-sm font-medium text-green-400">Include Patterns</Label>
						<Button
							variant="outline"
							size="sm"
							onclick={() => onAddToArray('urlPatterns')}
							aria-label="Add include URL pattern"
							class="border-green-400/50 hover:border-green-400 text-green-400"
						>
							<Plus class="w-4 h-4" />
						</Button>
					</div>
					<div class="space-y-2">
						{#each urlPatterns as _pattern, index}
							<div class="flex items-center space-x-2">
								<Input
									bind:value={urlPatterns[index]}
									placeholder="e.g., *boat*, /sailboat/*, https://example.com/boats/*"
									class="border-ocean-600/50 focus:border-ocean-400"
									onblur={() => onSyncArrays()}
								/>
								<Button
									variant="outline"
									size="sm"
									onclick={() => onRemoveFromArray('urlPatterns', index)}
									aria-label="Remove include URL pattern"
									class="border-red-400/50 hover:border-red-400 text-red-400"
								>
									<Minus class="w-4 h-4" />
								</Button>
							</div>
						{/each}
					</div>
				</div>

				<!-- URL Exclude Patterns -->
				<div class="space-y-2">
					<div class="flex items-center justify-between">
						<Label class="text-sm font-medium text-red-400">Exclude Patterns</Label>
						<Button
							variant="outline"
							size="sm"
							onclick={() => onAddToArray('excludePatterns')}
							aria-label="Add exclude URL pattern"
							class="border-red-400/50 hover:border-red-400 text-red-400"
						>
							<Plus class="w-4 h-4" />
						</Button>
					</div>
					<div class="space-y-2">
						{#each excludePatterns as _pattern, index}
							<div class="flex items-center space-x-2">
								<Input
									bind:value={excludePatterns[index]}
									placeholder="e.g., /search*, /filter*, /admin*"
									class="border-ocean-600/50 focus:border-ocean-400"
									onblur={() => onSyncArrays()}
								/>
								<Button
									variant="outline"
									size="sm"
									onclick={() => onRemoveFromArray('excludePatterns', index)}
									aria-label="Remove exclude URL pattern"
									class="border-red-400/50 hover:border-red-400 text-red-400"
								>
									<Minus class="w-4 h-4" />
								</Button>
							</div>
						{/each}
					</div>
				</div>
			</div>
		</div>

		<!-- Keywords & Content Query -->
		<div class="space-y-4">
			<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
				<Telescope class="w-5 h-5" />
				<span>Content Discovery</span>
			</h3>

			<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
				<!-- Keywords -->
				<div class="space-y-2">
					<div class="flex items-center justify-between">
						<Label class="text-sm font-medium text-cyan-400">Keywords</Label>
						<Button
							variant="outline"
							size="sm"
							onclick={() => onAddToArray('keywords')}
							aria-label="Add keyword"
							class="border-cyan-400/50 hover:border-cyan-400 text-cyan-400"
						>
							<Plus class="w-4 h-4" />
						</Button>
					</div>
					<div class="space-y-2">
						{#each keywords as _keyword, index}
							<div class="flex items-center space-x-2">
								<Input
									bind:value={keywords[index]}
									placeholder="e.g., sailboat, yacht, marine"
									class="border-ocean-600/50 focus:border-ocean-400"
									onblur={() => onSyncArrays()}
								/>
								<Button
									variant="outline"
									size="sm"
									onclick={() => onRemoveFromArray('keywords', index)}
									aria-label="Remove keyword"
									class="border-red-400/50 hover:border-red-400 text-red-400"
								>
									<Minus class="w-4 h-4" />
								</Button>
							</div>
						{/each}
					</div>
				</div>

				<!-- Content Query -->
				<div class="space-y-2">
					<Label class="text-sm font-medium text-cyan-400">Content Query</Label>
					<Textarea
						bind:value={config.discoveryConfig!.content_query}
						placeholder="sailboat yacht boat listing specifications for sale"
						rows={4}
						class="border-ocean-600/50 focus:border-ocean-400 resize-none"
					/>
				</div>
			</div>
		</div>

		<!-- Thresholds & Scoring -->
		<div class="space-y-4">
			<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
				<Activity class="w-5 h-5" />
				<span>Quality Thresholds</span>
			</h3>

			<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
				<div class="space-y-4">
					<div>
						<div class="flex items-center justify-between mb-2">
							<Label class="text-sm font-medium">Score Threshold</Label>
							<span class="text-xs text-muted-foreground">{scoreThreshold[0]}</span>
						</div>
						<Slider
							type="single"
							value={scoreThreshold[0]}
							onValueChange={(v: number) => {scoreThreshold[0] = v; onSyncArrays();}}
							min={0.1}
							max={1.0}
							step={0.05}
							class="w-full"
						/>
					</div>
					<div>
						<div class="flex items-center justify-between mb-2">
							<Label class="text-sm font-medium">Relevance Threshold</Label>
							<span class="text-xs text-muted-foreground">{relevanceThreshold[0]}</span>
						</div>
						<Slider
							type="single"
							value={relevanceThreshold[0]}
							onValueChange={(v: number) => {relevanceThreshold[0] = v; onSyncArrays();}}
							min={0.1}
							max={1.0}
							step={0.05}
							class="w-full"
						/>
					</div>
				</div>
			</div>
		</div>
	</div>
{:else if section === 'domain'}
	<!-- Domain Tab Content -->
	<div class="space-y-6">
		<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
			<!-- Domain Configuration -->
			<div class="space-y-4">
				<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
					<Anchor class="w-5 h-5" />
					<span>Domain Settings</span>
				</h3>

				<div class="space-y-4">
					<div>
						<Label class="text-sm font-medium">Domain Name</Label>
						<Input
							bind:value={config.domainConfig!.name}
							placeholder="Boat Specifications Site"
							class="border-ocean-600/50 focus:border-ocean-400 mt-2"
						/>
					</div>

					<div>
						<Label class="text-sm font-medium">Enhanced Data Type</Label>
						<Select type="single" value={config.domainConfig!.enhanced_data_type} onValueChange={(v: string) => config.domainConfig!.enhanced_data_type = v}>
							<SelectTrigger class="border-ocean-600/50 focus:border-ocean-400 mt-2">
								<SelectValue placeholder="Select enhanced data type" />
							</SelectTrigger>
							<SelectContent>
								<SelectItem value="boat_specifications">Boat Specifications</SelectItem>
								<SelectItem value="boat_listings">Boat Listings</SelectItem>
								<SelectItem value="boat_discovery">Boat Discovery</SelectItem>
								<SelectItem value="generic">Generic</SelectItem>
							</SelectContent>
						</Select>
					</div>
				</div>
			</div>

			<!-- Target Domains -->
			<div class="space-y-4">
				<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
					<Globe class="w-5 h-5" />
					<span>Target Domains</span>
				</h3>

				<div class="space-y-2">
					<div class="flex items-center justify-between">
						<Label class="text-sm font-medium text-blue-400">Domain List</Label>
						<Button
							variant="outline"
							size="sm"
							onclick={() => onAddToArray('targetDomains')}
							aria-label="Add target domain"
							class="border-blue-400/50 hover:border-blue-400 text-blue-400"
						>
							<Plus class="w-4 h-4" />
						</Button>
					</div>
					<div class="space-y-2">
						{#each targetDomains as _domain, index}
							<div class="flex items-center space-x-2">
								<Input
									bind:value={targetDomains[index]}
									placeholder="e.g., sailboatdata.com, yachtworld.com"
									class="border-ocean-600/50 focus:border-ocean-400"
									onblur={() => onSyncArrays()}
								/>
								<Button
									variant="outline"
									size="sm"
									onclick={() => onRemoveFromArray('targetDomains', index)}
									aria-label="Remove target domain"
									class="border-red-400/50 hover:border-red-400 text-red-400"
								>
									<Minus class="w-4 h-4" />
								</Button>
							</div>
						{/each}
					</div>
				</div>
			</div>
		</div>

		<!-- Data Extraction Configuration -->
		<div class="space-y-4">
			<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
				<Database class="w-5 h-5" />
				<span>Data Extraction</span>
			</h3>

			<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
				<div>
					<Label class="text-sm font-medium">Data Array Key</Label>
					<Input
						bind:value={config.extractionConfig!.data_array_key}
						placeholder="boats"
						class="border-ocean-600/50 focus:border-ocean-400 mt-2"
					/>
					<p class="text-xs text-muted-foreground mt-1">
						Key name for the main data array in JSON responses
					</p>
				</div>

				<div>
					<Label class="text-sm font-medium">URL Fields (comma-separated)</Label>
					<Input
						bind:value={urlFieldsString}
						placeholder="detail_url, url, link, href"
						class="border-ocean-600/50 focus:border-ocean-400 mt-2"
						onblur={() => onSyncArrays()}
					/>
					<p class="text-xs text-muted-foreground mt-1">
						Field names that contain URLs for detailed extraction
					</p>
				</div>
			</div>
		</div>
	</div>
{:else}
	<!-- Advanced Tab Content -->
	<div class="space-y-6">
		<div class="space-y-4">
			<h3 class="text-lg font-medium text-ocean-300 flex items-center space-x-2">
				<Settings class="w-5 h-5" />
				<span>Advanced Options</span>
			</h3>

			<div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
				<div class="space-y-4">
					<h4 class="text-md font-medium text-cyan-400">System Status</h4>

					<div class="space-y-2">
						<div class="flex items-center justify-between p-2 rounded border border-ocean-600/30">
							<span class="text-sm">Python Service</span>
							<Badge variant={pythonServiceConnected ? "default" : "destructive"}>
								{pythonServiceConnected ? 'Connected' : 'Disconnected'}
							</Badge>
						</div>

						<div class="flex items-center justify-between p-2 rounded border border-ocean-600/30">
							<span class="text-sm">URL Validation</span>
							<Badge variant={validationComplete ? "default" : "secondary"}>
								{validationComplete ? 'Validated' : 'Pending'}
							</Badge>
						</div>
					</div>

					<div class="pt-4 space-y-2">
						<Button
							variant="outline"
							onclick={onCheckConnection}
							class="w-full border-ocean-400/50 hover:border-ocean-400 text-ocean-400"
						>
							<Activity class="w-4 h-4 mr-2" />
							Test Connection
						</Button>

						<Button
							variant="outline"
							onclick={onTestConfiguration}
							disabled={!pythonServiceConnected || testingConfig}
							class="w-full border-green-400/50 hover:border-green-400 text-green-400 disabled:opacity-50"
						>
							{#if testingConfig}
								<Activity class="w-4 h-4 mr-2 animate-spin" />
								Testing...
							{:else}
								<Play class="w-4 h-4 mr-2" />
								Dry Run Test
							{/if}
						</Button>
					</div>
				</div>

				<div class="space-y-4">
					<h4 class="text-md font-medium text-cyan-400">Configuration</h4>

					<div class="space-y-2">
						<Label class="text-sm font-medium">Excluded Tags</Label>
						<Textarea
							bind:value={excludedTagsString}
							placeholder="nav, footer, aside, script, style"
							rows={3}
							class="border-ocean-600/50 focus:border-ocean-400 resize-none text-xs"
							onblur={() => onSyncArrays()}
						/>
					</div>

					<div class="pt-4 space-y-2">
						<Button
							variant="outline"
							onclick={onExportConfiguration}
							class="w-full border-purple-400/50 hover:border-purple-400 text-purple-400"
						>
							<Download class="w-4 h-4 mr-2" />
							Export JSON Config
						</Button>

						<Button
							variant="outline"
							onclick={onToggleJsonPreview}
							class="w-full border-cyan-400/50 hover:border-cyan-400 text-cyan-400"
						>
							<FileJson class="w-4 h-4 mr-2" />
							View JSON Preview
						</Button>
					</div>
				</div>
			</div>
		</div>
	</div>
{/if}
