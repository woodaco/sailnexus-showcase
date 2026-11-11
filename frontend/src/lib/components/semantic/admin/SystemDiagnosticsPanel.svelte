<script lang="ts">
	import { onMount } from 'svelte';
	import * as Card from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Button } from '$lib/components/ui/button';
	import { semanticStore } from '$lib/stores/semanticStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import {
		Server,
		Database,
		CheckCircle,
		XCircle,
		RefreshCw,
		Trash2,
		Wrench,
		Loader2,
		Zap
	} from '@lucide/svelte';

	let pythonTestResult = $state<{ connected: boolean; details?: Record<string, unknown> } | null>(null);
	let pythonTesting = $state(false);
	let maintenanceRunning = $state(false);
	let validating = $state(false);
	let validationResult = $state<boolean | null>(null);

	onMount(() => {
		loadDiagnostics();
	});

	async function loadDiagnostics() {
		await semanticStore.loadDiagnostics();
	}

	async function testPythonService() {
		pythonTesting = true;
		pythonTestResult = null;
		pythonTestResult = await semanticStore.testPythonService();
		pythonTesting = false;

		if (pythonTestResult.connected) {
			notifications.add({
				title: 'Connection Successful',
				message: 'Python service is responding',
				type: 'success'
			});
		} else {
			notifications.add({
				title: 'Connection Failed',
				message: 'Python service is not responding',
				type: 'error'
			});
		}
	}

	async function runMaintenance() {
		maintenanceRunning = true;
		const success = await semanticStore.runMaintenance();
		maintenanceRunning = false;

		if (success) {
			notifications.add({
				title: 'Maintenance Complete',
				message: 'System maintenance completed successfully',
				type: 'success'
			});
			await loadDiagnostics();
		} else {
			notifications.add({
				title: 'Maintenance Failed',
				message: semanticStore.error || 'Maintenance operation failed',
				type: 'error'
			});
		}
	}

	async function validateSetup() {
		validating = true;
		validationResult = await semanticStore.validateSetup();
		validating = false;

		if (validationResult) {
			notifications.add({
				title: 'Validation Passed',
				message: 'Semantic intelligence system is properly configured',
				type: 'success'
			});
		} else {
			notifications.add({
				title: 'Validation Issues',
				message: 'Some components may not be properly configured',
				type: 'warning'
			});
		}
	}
</script>

<div class="space-y-4">
	<!-- Diagnostics Cards -->
	{#if semanticStore.diagnostics}
		<div class="grid grid-cols-2 md:grid-cols-4 gap-3">
			<Card.Root class={semanticStore.diagnostics.overallHealth ? 'border-green-200' : 'border-red-200'}>
				<Card.Content class="py-3">
					<div class="flex items-center gap-2">
						{#if semanticStore.diagnostics.overallHealth}
							<CheckCircle class="w-6 h-6 text-green-600" />
						{:else}
							<XCircle class="w-6 h-6 text-red-600" />
						{/if}
						<div>
							<p class="font-medium text-sm">System Health</p>
							<p class="text-xs text-muted-foreground">
								{semanticStore.diagnostics.overallHealth ? 'Healthy' : 'Issues'}
							</p>
						</div>
					</div>
				</Card.Content>
			</Card.Root>

			<Card.Root>
				<Card.Content class="py-3">
					<div class="flex items-center gap-2">
						<Server class="w-6 h-6 text-blue-600" />
						<div>
							<p class="font-medium text-sm">{semanticStore.diagnostics.healthyComponents}/{semanticStore.diagnostics.componentCount}</p>
							<p class="text-xs text-muted-foreground">Components</p>
						</div>
					</div>
				</Card.Content>
			</Card.Root>

			<Card.Root class={semanticStore.diagnostics.databaseConnection ? 'border-green-200' : 'border-red-200'}>
				<Card.Content class="py-3">
					<div class="flex items-center gap-2">
						<Database class="w-6 h-6 {semanticStore.diagnostics.databaseConnection ? 'text-green-600' : 'text-red-600'}" />
						<div>
							<p class="font-medium text-sm">Database</p>
							<p class="text-xs text-muted-foreground">
								{semanticStore.diagnostics.databaseConnection ? 'Connected' : 'Offline'}
							</p>
						</div>
					</div>
				</Card.Content>
			</Card.Root>

			<Card.Root>
				<Card.Content class="py-3">
					<div class="flex items-center gap-2">
						<Zap class="w-6 h-6 text-purple-600" />
						<div>
							<p class="font-medium text-sm">Cache</p>
							<p class="text-xs text-muted-foreground">{semanticStore.diagnostics.cacheStatus}</p>
						</div>
					</div>
				</Card.Content>
			</Card.Root>
		</div>
	{:else}
		<div class="text-center py-4">
			<Button variant="outline" size="sm" onclick={loadDiagnostics} disabled={semanticStore.loading.diagnostics}>
				{#if semanticStore.loading.diagnostics}
					<Loader2 class="w-4 h-4 mr-2 animate-spin" />
				{:else}
					<RefreshCw class="w-4 h-4 mr-2" />
				{/if}
				Load Diagnostics
			</Button>
		</div>
	{/if}

	<!-- Action Buttons -->
	<div class="grid grid-cols-1 md:grid-cols-3 gap-3">
		<!-- Python Service Test -->
		<Card.Root>
			<Card.Content class="py-3">
				<div class="flex items-center justify-between mb-2">
					<div class="flex items-center gap-2">
						<Server class="w-4 h-4 text-orange-600" />
						<span class="font-medium text-sm">Python Service</span>
					</div>
					{#if pythonTestResult !== null}
						<Badge variant={pythonTestResult.connected ? 'default' : 'destructive'} class="text-xs">
							{pythonTestResult.connected ? 'OK' : 'Offline'}
						</Badge>
					{/if}
				</div>
				<Button
					variant="outline"
					size="sm"
					class="w-full"
					onclick={testPythonService}
					disabled={pythonTesting}
				>
					{#if pythonTesting}
						<Loader2 class="w-4 h-4 mr-2 animate-spin" />
						Testing...
					{:else}
						<Zap class="w-4 h-4 mr-2" />
						Test Connection
					{/if}
				</Button>
			</Card.Content>
		</Card.Root>

		<!-- Validation -->
		<Card.Root>
			<Card.Content class="py-3">
				<div class="flex items-center justify-between mb-2">
					<div class="flex items-center gap-2">
						<CheckCircle class="w-4 h-4 text-green-600" />
						<span class="font-medium text-sm">Setup Validation</span>
					</div>
					{#if validationResult !== null}
						<Badge variant={validationResult ? 'default' : 'secondary'} class="text-xs">
							{validationResult ? 'Valid' : 'Issues'}
						</Badge>
					{/if}
				</div>
				<Button
					variant="outline"
					size="sm"
					class="w-full"
					onclick={validateSetup}
					disabled={validating}
				>
					{#if validating}
						<Loader2 class="w-4 h-4 mr-2 animate-spin" />
						Validating...
					{:else}
						<CheckCircle class="w-4 h-4 mr-2" />
						Validate Setup
					{/if}
				</Button>
			</Card.Content>
		</Card.Root>

		<!-- Maintenance -->
		<Card.Root class="border-orange-200 bg-orange-50/30">
			<Card.Content class="py-3">
				<div class="flex items-center justify-between mb-2">
					<div class="flex items-center gap-2">
						<Wrench class="w-4 h-4 text-orange-600" />
						<span class="font-medium text-sm">Maintenance</span>
					</div>
				</div>
				<Button
					variant="outline"
					size="sm"
					class="w-full"
					onclick={runMaintenance}
					disabled={maintenanceRunning}
				>
					{#if maintenanceRunning}
						<Loader2 class="w-4 h-4 mr-2 animate-spin" />
						Running...
					{:else}
						<Trash2 class="w-4 h-4 mr-2" />
						Run Cleanup
					{/if}
				</Button>
			</Card.Content>
		</Card.Root>
	</div>

	<!-- Refresh -->
	<div class="flex justify-end">
		<Button variant="ghost" size="sm" onclick={loadDiagnostics} disabled={semanticStore.loading.diagnostics}>
			<RefreshCw class="w-4 h-4 mr-2 {semanticStore.loading.diagnostics ? 'animate-spin' : ''}" />
			Refresh
		</Button>
	</div>
</div>
