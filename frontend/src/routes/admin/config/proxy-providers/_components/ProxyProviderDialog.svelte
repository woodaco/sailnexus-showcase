<script lang="ts">
	import * as Dialog from '$lib/components/ui/dialog';
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import * as Select from '$lib/components/ui/select';
	import { Lock, Server, Globe, RotateCw, Clock } from '@lucide/svelte';
	import {
		PROXY_PROVIDER_TYPES,
		PROXY_SESSION_TYPES,
		PROXY_PROTOCOLS
	} from '$lib/types/proxyProviderConfiguration';
	import type { CreateProxyProviderConfigurationRequest } from '$lib/types/proxyProviderConfiguration';

	interface Props {
		open: boolean;
		mode: 'create' | 'edit';
		formData: CreateProxyProviderConfigurationRequest;
		saving: boolean;
		onProviderTypeChange: (value: string) => void;
		onSave: () => void;
	}
	let {
		open = $bindable(),
		mode,
		formData = $bindable(),
		saving,
		onProviderTypeChange,
		onSave
	}: Props = $props();
</script>

<Dialog.Root bind:open>
	<Dialog.Content class="max-w-2xl max-h-[90vh] overflow-y-auto">
		<Dialog.Header>
			<Dialog.Title>
				{mode === 'create' ? 'Add Proxy Provider' : 'Edit Proxy Provider'}
			</Dialog.Title>
			<Dialog.Description>
				Configure proxy provider credentials and settings for web scraping.
			</Dialog.Description>
		</Dialog.Header>

		<div class="space-y-6 py-4">
			<!-- Basic Info -->
			<div class="space-y-4">
				<h4 class="font-medium">Basic Information</h4>
				<div class="grid grid-cols-2 gap-4">
					<div class="space-y-2">
						<Label>Provider Type</Label>
						<Select.Root type="single" value={formData.providerType} onValueChange={(v) => onProviderTypeChange(v)}>
							<Select.Trigger>
								<span>{PROXY_PROVIDER_TYPES.find((p) => p.value === formData.providerType)?.label || 'Select provider...'}</span>
							</Select.Trigger>
							<Select.Content>
								{#each PROXY_PROVIDER_TYPES as provider}
									<Select.Item value={provider.value}>{provider.label}</Select.Item>
								{/each}
							</Select.Content>
						</Select.Root>
					</div>
					<div class="space-y-2">
						<Label>Name</Label>
						<Input bind:value={formData.name} placeholder="My IPRoyal Proxy" />
					</div>
				</div>
				<div class="flex items-center justify-between">
					<div>
						<Label>Enabled</Label>
						<p class="text-xs text-muted-foreground">Provider will be used for scraping</p>
					</div>
					<Switch bind:checked={formData.isEnabled} />
				</div>
			</div>

			<!-- Credentials Info -->
			<div class="space-y-4">
				<h4 class="font-medium flex items-center gap-2">
					<Lock class="w-4 h-4" />
					Credentials
				</h4>
				<div class="p-4 bg-blue-50 dark:bg-blue-900/20 border border-blue-200 dark:border-blue-800 rounded-lg">
					<p class="text-sm text-blue-800 dark:text-blue-200">
						<strong>Credentials are stored in your .env file</strong>
					</p>
					<p class="text-xs text-blue-600 dark:text-blue-400 mt-2">
						Set the following environment variables for this provider:
					</p>
					<code class="block mt-2 p-2 bg-blue-100 dark:bg-blue-900 rounded text-xs font-mono">
						ProxyProviders__{formData.providerType}__Username=your_username<br />
						ProxyProviders__{formData.providerType}__Password=your_password
					</code>
					<p class="text-xs text-muted-foreground mt-2">
						Secrets are stored securely in environment variables, not in the database.
					</p>
				</div>
				<div class="space-y-2">
					<Label>Credentials Config Key (Optional)</Label>
					<Input bind:value={formData.credentialsConfigKey} placeholder="ProxyProviders:{formData.providerType}" />
					<p class="text-xs text-muted-foreground">
						Leave empty to use default path based on provider type
					</p>
				</div>
			</div>

			<!-- Endpoint Configuration -->
			<div class="space-y-4">
				<h4 class="font-medium flex items-center gap-2">
					<Server class="w-4 h-4" />
					Endpoint Configuration
				</h4>
				<div class="grid grid-cols-3 gap-4">
					<div class="space-y-2">
						<Label>Proxy Host</Label>
						<Input bind:value={formData.proxyHost} placeholder="proxy.example.com" />
					</div>
					<div class="space-y-2">
						<Label>Port</Label>
						<Input type="number" bind:value={formData.proxyPort} />
					</div>
					<div class="space-y-2">
						<Label>Protocol</Label>
						<Select.Root type="single" bind:value={formData.protocol}>
							<Select.Trigger>
								<span>{(formData.protocol ?? 'http').toUpperCase()}</span>
							</Select.Trigger>
							<Select.Content>
								{#each PROXY_PROTOCOLS as protocol}
									<Select.Item value={protocol.value}>{protocol.label}</Select.Item>
								{/each}
							</Select.Content>
						</Select.Root>
					</div>
				</div>
			</div>

			<!-- Geo-Targeting -->
			<div class="space-y-4">
				<h4 class="font-medium flex items-center gap-2">
					<Globe class="w-4 h-4" />
					Geo-Targeting (Optional)
				</h4>
				<div class="grid grid-cols-3 gap-4">
					<div class="space-y-2">
						<Label>Country Code</Label>
						<Input bind:value={formData.country} placeholder="us" />
						<p class="text-xs text-muted-foreground">e.g., us, gb, de</p>
					</div>
					<div class="space-y-2">
						<Label>City</Label>
						<Input bind:value={formData.city} placeholder="New York" />
					</div>
					<div class="space-y-2">
						<Label>State</Label>
						<Input bind:value={formData.state} placeholder="NY" />
					</div>
				</div>
			</div>

			<!-- Session Settings -->
			<div class="space-y-4">
				<h4 class="font-medium flex items-center gap-2">
					<RotateCw class="w-4 h-4" />
					Session Settings
				</h4>
				<div class="grid grid-cols-2 gap-4">
					<div class="space-y-2">
						<Label>Session Type</Label>
						<Select.Root type="single" bind:value={formData.sessionType}>
							<Select.Trigger>
								<span>{PROXY_SESSION_TYPES.find((s) => s.value === formData.sessionType)?.label || 'Select...'}</span>
							</Select.Trigger>
							<Select.Content>
								{#each PROXY_SESSION_TYPES as sessionType}
									<Select.Item value={sessionType.value}>
										{sessionType.label} - {sessionType.description}
									</Select.Item>
								{/each}
							</Select.Content>
						</Select.Root>
					</div>
					{#if formData.sessionType === 'sticky'}
						<div class="space-y-2">
							<Label>Session Duration (minutes)</Label>
							<Input type="number" min="1" max="60" bind:value={formData.sessionDurationMinutes} />
						</div>
					{/if}
				</div>
				<div class="flex gap-6">
					<div class="flex items-center gap-2">
						<Switch bind:checked={formData.useResidential} />
						<Label>Residential</Label>
					</div>
					<div class="flex items-center gap-2">
						<Switch bind:checked={formData.useDatacenter} />
						<Label>Datacenter</Label>
					</div>
					<div class="flex items-center gap-2">
						<Switch bind:checked={formData.useMobile} />
						<Label>Mobile</Label>
					</div>
				</div>
			</div>

			<!-- Rate Limiting -->
			<div class="space-y-4">
				<h4 class="font-medium flex items-center gap-2">
					<Clock class="w-4 h-4" />
					Rate Limiting
				</h4>
				<div class="grid grid-cols-3 gap-4">
					<div class="space-y-2">
						<Label>Max Requests/Min</Label>
						<Input type="number" min="0" bind:value={formData.maxRequestsPerMinute} />
						<p class="text-xs text-muted-foreground">0 = unlimited</p>
					</div>
					<div class="space-y-2">
						<Label>Max Connections</Label>
						<Input type="number" min="1" max="1000" bind:value={formData.maxConcurrentConnections} />
					</div>
					<div class="space-y-2">
						<Label>Timeout (seconds)</Label>
						<Input type="number" min="1" max="300" bind:value={formData.connectionTimeoutSeconds} />
					</div>
				</div>
			</div>
		</div>

		<Dialog.Footer>
			<Button variant="outline" onclick={() => (open = false)}>Cancel</Button>
			<Button onclick={onSave} disabled={saving}>
				{saving ? 'Saving...' : mode === 'create' ? 'Create Provider' : 'Save Changes'}
			</Button>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>
