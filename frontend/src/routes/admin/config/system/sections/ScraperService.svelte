<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import * as Select from '$lib/components/ui/select';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import SubsectionHeader from '$lib/components/ui/subsection-header.svelte';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Server, ExternalLink } from '@lucide/svelte';
	import type { ScraperServiceConfiguration } from '$lib/types/scraperServiceConfiguration';
	import type { ProxyProviderConfiguration } from '$lib/types/proxyProviderConfiguration';

	interface Props {
		scraperServiceConfig: ScraperServiceConfiguration;
		availableProxyProviders: ProxyProviderConfiguration[];
		savingScraperService: boolean;
		onSave: () => void;
		onReset: () => void;
		onProxyProviderChange: (providerType: string) => void;
	}

	let {
		scraperServiceConfig = $bindable(),
		availableProxyProviders,
		savingScraperService,
		onSave,
		onReset,
		onProxyProviderChange
	}: Props = $props();
</script>

<ConfigSection
	id="scraper-service"
	title="Scraper Service"
	description="Python scraper service connection and behavior"
	number={3}
	color="emerald"
	icon={Server}
>
	{#snippet headerActions()}
		<Button variant="outline" onclick={onReset} disabled={savingScraperService} size="sm">
			Reset
		</Button>
		<Button onclick={onSave} disabled={savingScraperService} size="sm">
			{savingScraperService ? 'Saving...' : 'Save'}
		</Button>
	{/snippet}

	<div class="space-y-6">
		<SubsectionHeader title="Service Connection" color="emerald" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Python Service URL</Label>
				<Input bind:value={scraperServiceConfig.pythonServiceUrl} placeholder="http://localhost" />
			</div>
			<div class="space-y-2">
				<Label>Python Service Port</Label>
				<Input type="number" bind:value={scraperServiceConfig.pythonServicePort} />
			</div>
		</div>

		<SubsectionHeader title="Request Handling" color="emerald" />
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Delay Between Requests (ms)</Label>
				<Input type="number" bind:value={scraperServiceConfig.delayBetweenRequests} />
			</div>
			<div class="space-y-2">
				<Label>Request Timeout (ms)</Label>
				<Input type="number" bind:value={scraperServiceConfig.requestTimeout} />
			</div>
			<div class="space-y-2">
				<Label>Retry Attempts</Label>
				<Input type="number" bind:value={scraperServiceConfig.retryAttempts} />
			</div>
		</div>

		<SubsectionHeader title="Scraping Limits" color="emerald" />
		<div class="grid grid-cols-3 gap-4">
			<div class="space-y-2">
				<Label>Max Pages Per Scraper</Label>
				<Input type="number" bind:value={scraperServiceConfig.maxPagesPerScraper} />
			</div>
			<div class="space-y-2">
				<Label>Max Depth</Label>
				<Input type="number" bind:value={scraperServiceConfig.maxDepth} />
			</div>
			<div class="space-y-2">
				<Label>Max Listings To Process</Label>
				<Input type="number" bind:value={scraperServiceConfig.maxListingsToProcess} />
			</div>
		</div>

		<SubsectionHeader title="Content Filtering" color="emerald" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Score Threshold</Label>
				<Input type="number" step="0.1" min="0" max="1" bind:value={scraperServiceConfig.scoreThreshold} />
			</div>
			<div class="space-y-2">
				<Label>Relevance Threshold</Label>
				<Input type="number" step="0.1" min="0" max="1" bind:value={scraperServiceConfig.relevanceThreshold} />
			</div>
		</div>

		<SubsectionHeader title="Browser Behavior" color="emerald" />
		<div class="grid grid-cols-2 gap-4">
			<div class="flex items-center justify-between">
				<div>
					<Label>Simulate User</Label>
					<p class="text-xs text-muted-foreground">Simulate human browsing behavior</p>
				</div>
				<Switch bind:checked={scraperServiceConfig.simulateUser} />
			</div>
			<div class="flex items-center justify-between">
				<div>
					<Label>Headless</Label>
					<p class="text-xs text-muted-foreground">Run browser without UI</p>
				</div>
				<Switch bind:checked={scraperServiceConfig.headless} />
			</div>
			<div class="flex items-center justify-between">
				<div>
					<Label>Respect Robots.txt</Label>
					<p class="text-xs text-muted-foreground">Follow robots.txt rules</p>
				</div>
				<Switch bind:checked={scraperServiceConfig.respectRobotsTxt} />
			</div>
			<div class="flex items-center justify-between">
				<div>
					<Label>Enable Session Persistence</Label>
					<p class="text-xs text-muted-foreground">Persist browser sessions</p>
				</div>
				<Switch bind:checked={scraperServiceConfig.enableSessionPersistence} />
			</div>
		</div>
		<div class="space-y-2">
			<Label>User Agent</Label>
			<Input bind:value={scraperServiceConfig.userAgent} placeholder="Mozilla/5.0..." />
		</div>

		<SubsectionHeader title="Proxy Configuration" color="emerald" />
		<div class="grid grid-cols-3 gap-4">
			<div class="flex items-center justify-between">
				<div>
					<Label>Enable Proxies</Label>
					<p class="text-xs text-muted-foreground">Route requests through proxy servers</p>
				</div>
				<Switch bind:checked={scraperServiceConfig.enableProxies} />
			</div>
			<div class="space-y-2">
				<Label>Proxy Provider</Label>
				{#if availableProxyProviders.length > 0}
					<Select.Root type="single" value={scraperServiceConfig.proxyProvider} onValueChange={(v) => v && onProxyProviderChange(v)}>
						<Select.Trigger class={!scraperServiceConfig.enableProxies ? 'opacity-50' : ''}>
							<span>{scraperServiceConfig.proxyProvider || 'Select provider...'}</span>
						</Select.Trigger>
						<Select.Content>
							{#each availableProxyProviders.filter(p => p.isEnabled) as provider}
								<Select.Item value={provider.providerType}>
									<div class="flex items-center justify-between gap-4">
										<span>{provider.name}</span>
										<span class="text-xs text-muted-foreground">{provider.providerType}</span>
									</div>
								</Select.Item>
							{/each}
						</Select.Content>
					</Select.Root>
					<div class="flex items-center gap-2">
						<p class="text-xs text-muted-foreground">Configure providers in</p>
						<a href="/admin/config/proxy-providers" class="text-xs text-primary hover:underline flex items-center gap-1">
							Proxy Providers <ExternalLink class="h-3 w-3" />
						</a>
					</div>
				{:else}
					<Input bind:value={scraperServiceConfig.proxyProvider} placeholder="e.g., iproyal" disabled={!scraperServiceConfig.enableProxies} />
					<p class="text-xs text-muted-foreground">
						No proxy providers configured.
						<a href="/admin/config/proxy-providers" class="text-primary hover:underline">Add providers</a>
					</p>
				{/if}
			</div>
			<div class="space-y-2">
				<Label>Proxy Endpoint</Label>
				<Input
					bind:value={scraperServiceConfig.proxyEndpoint}
					placeholder="hostname:port"
					disabled={!scraperServiceConfig.enableProxies}
					class={!scraperServiceConfig.enableProxies ? 'opacity-50' : ''}
				/>
				<p class="text-xs text-muted-foreground">Auto-populated from selected provider (editable)</p>
			</div>
		</div>

		{#if scraperServiceConfig.enableProxies && availableProxyProviders.length > 0}
			{@const selectedProvider = availableProxyProviders.find(p => p.providerType.toLowerCase() === scraperServiceConfig.proxyProvider?.toLowerCase())}
			{#if selectedProvider}
				<div class="mt-4 p-4 bg-muted/50 rounded-lg">
					<div class="flex items-center justify-between mb-2">
						<h4 class="font-medium text-sm">Active Proxy: {selectedProvider.name}</h4>
						<Badge variant={selectedProvider.isEnabled ? 'default' : 'secondary'}>
							{selectedProvider.isEnabled ? 'Enabled' : 'Disabled'}
						</Badge>
					</div>
					<div class="grid grid-cols-4 gap-4 text-sm">
						<div>
							<span class="text-muted-foreground">Session Type:</span>
							<span class="ml-1 font-medium">{selectedProvider.sessionType}</span>
						</div>
						<div>
							<span class="text-muted-foreground">Country:</span>
							<span class="ml-1 font-medium">{selectedProvider.country || 'Any'}</span>
						</div>
						<div>
							<span class="text-muted-foreground">Total Requests:</span>
							<span class="ml-1 font-medium">{selectedProvider.totalRequests?.toLocaleString() ?? 0}</span>
						</div>
						<div>
							<span class="text-muted-foreground">Success Rate:</span>
							<span class="ml-1 font-medium">{((selectedProvider.successRate ?? 0) * 100).toFixed(1)}%</span>
						</div>
					</div>
				</div>
			{/if}
		{/if}

		{#if scraperServiceConfig.updatedAt}
			<div class="text-xs text-muted-foreground">
				Last updated: {new Date(scraperServiceConfig.updatedAt).toLocaleString()}
			</div>
		{/if}
	</div>
</ConfigSection>
