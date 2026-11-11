<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import SubsectionHeader from '$lib/components/ui/subsection-header.svelte';
	import { Link } from '@lucide/svelte';
	import type { ServiceUrlConfiguration } from '$lib/types/serviceUrlConfiguration';

	type ConnStatus = 'unknown' | 'connected' | 'failed';

	interface Props {
		serviceUrlConfig: ServiceUrlConfiguration;
		savingServiceUrls: boolean;
		qdrantStatus: ConnStatus;
		flareSolverrStatus: ConnStatus;
		redisStatus: ConnStatus;
		testingQdrant: boolean;
		testingFlareSolverr: boolean;
		testingRedis: boolean;
		onSave: () => void;
		onReset: () => void;
		onTestQdrant: () => void;
		onTestFlareSolverr: () => void;
		onTestRedis: () => void;
	}

	let {
		serviceUrlConfig = $bindable(),
		savingServiceUrls,
		qdrantStatus,
		flareSolverrStatus,
		redisStatus,
		testingQdrant,
		testingFlareSolverr,
		testingRedis,
		onSave,
		onReset,
		onTestQdrant,
		onTestFlareSolverr,
		onTestRedis
	}: Props = $props();
</script>

<ConfigSection
	id="service-urls"
	title="Service URLs"
	description="External service URLs and connectivity"
	number={7}
	color="sunset"
	icon={Link}
>
	{#snippet headerActions()}
		<Button variant="outline" onclick={onReset} disabled={savingServiceUrls} size="sm">
			Reset
		</Button>
		<Button onclick={onSave} disabled={savingServiceUrls} size="sm">
			{savingServiceUrls ? 'Saving...' : 'Save'}
		</Button>
	{/snippet}

	<div class="space-y-6">
		<SubsectionHeader title="Qdrant Vector Database" color="sunset" />
		<div class="flex items-center justify-between mb-2">
			<Label class="text-xs">Enable Qdrant</Label>
			<Switch bind:checked={serviceUrlConfig.qdrantEnabled} />
		</div>
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Internal URL (Python/Docker)</Label>
				<Input bind:value={serviceUrlConfig.qdrantUrl} placeholder="http://qdrant:6333" />
				<p class="text-xs text-muted-foreground">Used by Python service in Docker</p>
			</div>
			<div class="space-y-2">
				<Label>External URL (ASP.NET/Host)</Label>
				<Input bind:value={serviceUrlConfig.qdrantUrlExternal} placeholder="http://localhost:6333" />
				<p class="text-xs text-muted-foreground">Used by ASP.NET for health checks</p>
			</div>
		</div>
		<div class="flex items-center gap-4">
			<Button variant="outline" onclick={onTestQdrant} disabled={testingQdrant} size="sm">
				{testingQdrant ? 'Testing...' : 'Test Connection'}
			</Button>
			{#if qdrantStatus === 'connected'}
				<span class="text-sm text-green-600 flex items-center gap-1">
					<svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M5 13l4 4L19 7" />
					</svg>
					Connected
				</span>
			{:else if qdrantStatus === 'failed'}
				<span class="text-sm text-red-600 flex items-center gap-1">
					<svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M6 18L18 6M6 6l12 12" />
					</svg>
					Connection Failed
				</span>
			{/if}
		</div>

		<SubsectionHeader title="FlareSolverr (Cloudflare Bypass)" color="sunset" />
		<div class="flex items-center justify-between mb-2">
			<Label class="text-xs">Enable FlareSolverr</Label>
			<Switch bind:checked={serviceUrlConfig.flareSolverrEnabled} />
		</div>
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Internal URL (Python/Docker)</Label>
				<Input bind:value={serviceUrlConfig.flareSolverrUrl} placeholder="http://flaresolverr:8191" />
				<p class="text-xs text-muted-foreground">Used by Python service in Docker</p>
			</div>
			<div class="space-y-2">
				<Label>External URL (ASP.NET/Host)</Label>
				<Input bind:value={serviceUrlConfig.flareSolverrUrlExternal} placeholder="http://localhost:8191" />
				<p class="text-xs text-muted-foreground">Used by ASP.NET for health checks</p>
			</div>
		</div>
		<div class="flex items-center gap-4">
			<Button variant="outline" onclick={onTestFlareSolverr} disabled={testingFlareSolverr} size="sm">
				{testingFlareSolverr ? 'Testing...' : 'Test Connection'}
			</Button>
			{#if flareSolverrStatus === 'connected'}
				<span class="text-sm text-green-600 flex items-center gap-1">
					<svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M5 13l4 4L19 7" />
					</svg>
					Connected
				</span>
			{:else if flareSolverrStatus === 'failed'}
				<span class="text-sm text-red-600 flex items-center gap-1">
					<svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M6 18L18 6M6 6l12 12" />
					</svg>
					Connection Failed
				</span>
			{/if}
		</div>

		<SubsectionHeader title="Backend Service (for Python callbacks)" color="sunset" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Backend URL</Label>
				<Input bind:value={serviceUrlConfig.backendUrl} placeholder="http://host.docker.internal:7107" />
				<p class="text-xs text-muted-foreground">URL Python uses to callback to ASP.NET</p>
			</div>
		</div>

		<SubsectionHeader title="Redis Cache" color="sunset" />
		<div class="flex items-center justify-between mb-2">
			<Label class="text-xs">Enable Redis</Label>
			<Switch bind:checked={serviceUrlConfig.redisEnabled} />
		</div>
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Internal URL (Python/Docker)</Label>
				<Input bind:value={serviceUrlConfig.redisUrl} placeholder="redis://redis:6379" />
				<p class="text-xs text-muted-foreground">Used by Python service in Docker (password comes from secrets/env)</p>
			</div>
			<div class="space-y-2">
				<Label>External URL (ASP.NET/Host)</Label>
				<Input bind:value={serviceUrlConfig.redisUrlExternal} placeholder="redis://localhost:6379" />
				<p class="text-xs text-muted-foreground">Used by ASP.NET for health checks (password comes from secrets/env)</p>
			</div>
		</div>
		<div class="flex items-center gap-4">
			<Button variant="outline" onclick={onTestRedis} disabled={testingRedis} size="sm">
				{testingRedis ? 'Testing...' : 'Test Connection'}
			</Button>
			{#if redisStatus === 'connected'}
				<span class="text-sm text-green-600 flex items-center gap-1">
					<svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M5 13l4 4L19 7" />
					</svg>
					Connected
				</span>
			{:else if redisStatus === 'failed'}
				<span class="text-sm text-red-600 flex items-center gap-1">
					<svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M6 18L18 6M6 6l12 12" />
					</svg>
					Connection Failed
				</span>
			{/if}
		</div>

		<SubsectionHeader title="Timeout Settings" color="sunset" />
		<div class="grid grid-cols-2 gap-4">
			<div class="space-y-2">
				<Label>Connection Timeout (seconds)</Label>
				<Input type="number" bind:value={serviceUrlConfig.connectionTimeoutSeconds} />
			</div>
			<div class="space-y-2">
				<Label>Read Timeout (seconds)</Label>
				<Input type="number" bind:value={serviceUrlConfig.readTimeoutSeconds} />
			</div>
		</div>

		{#if serviceUrlConfig.updatedAt}
			<div class="text-xs text-muted-foreground">
				Last updated: {new Date(serviceUrlConfig.updatedAt).toLocaleString()}
			</div>
		{/if}
	</div>
</ConfigSection>
