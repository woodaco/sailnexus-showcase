<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as Select from '$lib/components/ui/select';
	import { BarChart3, RefreshCw, PieChart, Cloud, Server } from '@lucide/svelte';
	import { formatCurrency, formatTokenCount } from '$lib/types/llmUsage';
	import type { ProviderUsageSummary } from '$lib/types/llmUsage';

	interface Props {
		loading: boolean;
		sortedProviders: ProviderUsageSummary[];
		hasCloudUsage: boolean;
		hasLocalUsage: boolean;
		maxProviderCost: number;
		providerSortBy: 'cost' | 'requests' | 'tokens';
		providerSortDesc: boolean;
		onSortByChange: (v: 'cost' | 'requests' | 'tokens') => void;
		onSortDirectionToggle: () => void;
	}

	let {
		loading,
		sortedProviders,
		hasCloudUsage,
		hasLocalUsage,
		maxProviderCost,
		providerSortBy,
		providerSortDesc,
		onSortByChange,
		onSortDirectionToggle
	}: Props = $props();

	function getProviderTypeColor(providerType: string): string {
		switch (providerType) {
			case 'OpenAI':
				return 'bg-green-500';
			case 'Anthropic':
				return 'bg-orange-500';
			case 'AzureOpenAI':
				return 'bg-blue-500';
			case 'Local':
				return 'bg-purple-500';
			default:
				return 'bg-gray-500';
		}
	}
</script>

<Card>
	<CardHeader>
		<div class="flex items-center justify-between">
			<CardTitle class="text-lg flex items-center gap-2">
				<BarChart3 class="h-5 w-5" />
				Cost by Provider
			</CardTitle>
			<div class="flex items-center gap-2">
				<span class="text-sm text-muted-foreground">Sort by:</span>
				<Select.Root type="single" value={providerSortBy} onValueChange={(v) => v && onSortByChange(v as 'cost' | 'requests' | 'tokens')}>
					<Select.Trigger class="w-28 h-8">
						{providerSortBy === 'cost' ? 'Cost' : providerSortBy === 'requests' ? 'Requests' : 'Tokens'}
					</Select.Trigger>
					<Select.Content>
						<Select.Item value="cost">Cost</Select.Item>
						<Select.Item value="requests">Requests</Select.Item>
						<Select.Item value="tokens">Tokens</Select.Item>
					</Select.Content>
				</Select.Root>
				<Button
					variant="ghost"
					size="sm"
					class="h-8 w-8 p-0"
					onclick={onSortDirectionToggle}
				>
					{providerSortDesc ? '↓' : '↑'}
				</Button>
			</div>
		</div>
	</CardHeader>
	<CardContent>
		{#if loading}
			<div class="py-8 text-center">
				<RefreshCw class="h-8 w-8 animate-spin mx-auto text-muted-foreground" />
				<p class="mt-4 text-muted-foreground">Loading usage data...</p>
			</div>
		{:else if sortedProviders.length === 0}
			<div class="py-8 text-center">
				<PieChart class="h-12 w-12 mx-auto text-muted-foreground" />
				<p class="mt-4 text-muted-foreground">No usage data available for this period</p>
				<p class="text-sm text-muted-foreground">Usage records will appear here once LLM requests are made</p>
			</div>
		{:else}
			<div class="space-y-3">
				{#if hasCloudUsage && hasLocalUsage}
					<div class="mb-2">
						<h3 class="text-base font-semibold flex items-center gap-2">
							<Cloud class="h-4 w-4 text-blue-500" />
							Cloud Providers
						</h3>
						<p class="text-xs text-muted-foreground">Usage incurs API costs</p>
					</div>
				{/if}

				{#each sortedProviders.filter(p => p.providerType !== 'Local') as provider}
					{@const costPercent = maxProviderCost > 0 ? (provider.totalCost / maxProviderCost) * 100 : 0}
					<div class="p-4 border rounded-lg hover:bg-muted/30 transition-colors">
						<div class="flex items-center justify-between mb-2">
							<div class="flex items-center gap-2">
								<div class="w-3 h-3 rounded-full {getProviderTypeColor(provider.providerType)}"></div>
								<span class="font-medium">{provider.providerName}</span>
								<Badge variant="outline" class="text-xs">{provider.providerType}</Badge>
							</div>
							<span class="text-lg font-bold">{formatCurrency(provider.totalCost, 4)}</span>
						</div>
						<div class="h-2 bg-muted rounded-full overflow-hidden mb-3">
							<div
								class="h-full {getProviderTypeColor(provider.providerType)} transition-all duration-500"
								style="width: {costPercent}%"
							></div>
						</div>
						<div class="grid grid-cols-4 gap-4 text-sm">
							<div>
								<p class="text-muted-foreground">Requests</p>
								<p class="font-medium">{provider.totalRequests.toLocaleString()}</p>
							</div>
							<div>
								<p class="text-muted-foreground">Success Rate</p>
								<p class="font-medium {provider.successRate >= 95 ? 'text-green-600' : provider.successRate >= 80 ? 'text-yellow-600' : 'text-red-600'}">
									{provider.successRate.toFixed(1)}%
								</p>
							</div>
							<div>
								<p class="text-muted-foreground">Input Tokens</p>
								<p class="font-medium">{formatTokenCount(provider.totalPromptTokens)}</p>
							</div>
							<div>
								<p class="text-muted-foreground">Output Tokens</p>
								<p class="font-medium">{formatTokenCount(provider.totalCompletionTokens)}</p>
							</div>
						</div>
					</div>
				{/each}

				{#if hasLocalUsage}
					{#if hasCloudUsage}
						<div class="mb-2 mt-6">
							<h3 class="text-base font-semibold flex items-center gap-2">
								<Server class="h-4 w-4 text-purple-500" />
								Local Servers
							</h3>
							<p class="text-xs text-muted-foreground">Free local inference - no API costs</p>
						</div>
					{/if}

					{#each sortedProviders.filter(p => p.providerType === 'Local') as provider}
						<div class="p-4 border rounded-lg hover:bg-muted/30 transition-colors border-purple-500/20">
							<div class="flex items-center justify-between mb-2">
								<div class="flex items-center gap-2">
									<div class="w-3 h-3 rounded-full {getProviderTypeColor(provider.providerType)}"></div>
									<span class="font-medium">{provider.providerName}</span>
									<Badge variant="outline" class="text-xs">{provider.providerType}</Badge>
									<Badge variant="secondary" class="text-xs bg-purple-100 dark:bg-purple-900/30 text-purple-700 dark:text-purple-300">Free</Badge>
								</div>
								<span class="text-lg font-medium text-muted-foreground">$0.00</span>
							</div>
							<div class="grid grid-cols-4 gap-4 text-sm">
								<div>
									<p class="text-muted-foreground">Requests</p>
									<p class="font-medium">{provider.totalRequests.toLocaleString()}</p>
								</div>
								<div>
									<p class="text-muted-foreground">Avg Latency</p>
									<p class="font-medium">{provider.averageDurationMs.toFixed(0)}ms</p>
								</div>
								<div>
									<p class="text-muted-foreground">Total Tokens</p>
									<p class="font-medium">{formatTokenCount(provider.totalTokens)}</p>
								</div>
								<div>
									<p class="text-muted-foreground">Success Rate</p>
									<p class="font-medium {provider.successRate >= 95 ? 'text-green-600' : provider.successRate >= 80 ? 'text-yellow-600' : 'text-red-600'}">
										{provider.successRate.toFixed(1)}%
									</p>
								</div>
							</div>
						</div>
					{/each}
				{/if}
			</div>
		{/if}
	</CardContent>
</Card>
