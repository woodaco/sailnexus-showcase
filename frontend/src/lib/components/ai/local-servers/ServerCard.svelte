<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle, CardDescription } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import {
		RefreshCw,
		Server,
		Activity,
		Trash2,
		Edit,
		Play,
		Wrench,
		Clock,
		Gauge
	} from '@lucide/svelte';
	import { formatDate as formatDateUtil } from '$lib/utils/dateUtils';
	import type {
		LlmServer,
		LlmServerModelConfig,
		LlmModelType,
		LlmModelTypeFlag
	} from '$lib/types/llmServer';
	import type { LlmConfiguration } from '$lib/types/llmConfiguration';
	import {
		getHealthStatusColor,
		getHealthStatusIcon,
		formatNumber,
		formatPercentDirect,
		formatMs
	} from './serverHelpers';
	import ModelConfigSection from './ModelConfigSection.svelte';

	interface Props {
		server: LlmServer;
		llmConfig: LlmConfiguration | null;
		testingServerId: number | null;
		togglingMaintenanceId: number | null;
		syncingModelsServerId: number | null;
		updatingListModeServerId: number | null;
		updatingModelConfigId: number | null;
		deletingModelConfigId: number | null;
		addingModelName: string | null;
		openTuningKey: string | null;
		onTestConnection: (server: LlmServer) => void;
		onToggleMaintenance: (server: LlmServer) => void;
		onOpenEdit: (server: LlmServer) => void;
		onOpenDelete: (server: LlmServer) => void;
		onSyncModels: (serverId: number) => void;
		onUpdateListMode: (serverId: number, useWhitelist: boolean, useBlacklist: boolean) => void;
		onQuickAddModel: (serverId: number, modelName: string) => void;
		onToggleModelTypeFlag: (serverId: number, configId: number, currentTypeString: LlmModelType, flag: LlmModelTypeFlag) => void;
		onUpdateModelConfig: (serverId: number, configId: number, updates: Partial<LlmServerModelConfig>) => void;
		onDeleteModelConfig: (serverId: number, configId: number) => void;
		onToggleTuning: (serverId: number, configId: number) => void;
		onCloseTuning: () => void;
		onModelTuned: (serverId: number, updated: LlmServerModelConfig) => void;
	}

	let {
		server,
		llmConfig,
		testingServerId,
		togglingMaintenanceId,
		syncingModelsServerId,
		updatingListModeServerId,
		updatingModelConfigId,
		deletingModelConfigId,
		addingModelName,
		openTuningKey,
		onTestConnection,
		onToggleMaintenance,
		onOpenEdit,
		onOpenDelete,
		onSyncModels,
		onUpdateListMode,
		onQuickAddModel,
		onToggleModelTypeFlag,
		onUpdateModelConfig,
		onDeleteModelConfig,
		onToggleTuning,
		onCloseTuning,
		onModelTuned
	}: Props = $props();

	const formatDate = (dateString?: string) =>
		dateString
			? formatDateUtil(dateString, { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' })
			: 'Never';

	let StatusIcon = $derived(getHealthStatusIcon(server.healthStatus));
</script>

<Card class="relative">
	<CardHeader class="pb-2">
		<div class="flex items-start justify-between">
			<div class="flex items-center gap-3">
				<div class="p-2 rounded-lg {server.operatorEnabled ? 'bg-primary/10' : 'bg-muted'}">
					<Server class="h-5 w-5 {server.operatorEnabled ? 'text-primary' : 'text-muted-foreground'}" />
				</div>
				<div>
					<CardTitle class="text-lg flex items-center gap-2">
						{server.name}
						{#if server.serverType && server.serverType !== 'OpenAICompatible'}
							<Badge variant="secondary" class="text-xs">{server.serverType === 'LMStudio' ? 'LM Studio' : server.serverType === 'VLLM' ? 'vLLM' : server.serverType}</Badge>
						{/if}
						{#if !server.operatorEnabled}
							<Badge variant="outline" class="text-xs">Admin disabled</Badge>
						{:else if !server.isEnabled}
							<Badge variant="outline" class="text-xs text-amber-400 border-amber-400/40">System offline</Badge>
						{/if}
					</CardTitle>
					<CardDescription class="font-mono text-xs">{server.url}</CardDescription>
				</div>
			</div>
			<div class="flex items-center gap-2">
				<Badge class={getHealthStatusColor(server.healthStatus)}>
					<StatusIcon class="h-3 w-3 mr-1" />
					{server.healthStatus}
				</Badge>
			</div>
		</div>
	</CardHeader>
	<CardContent>
		<div class="grid grid-cols-2 md:grid-cols-4 lg:grid-cols-6 gap-4 mb-4">
			<div class="space-y-1">
				<p class="text-xs text-muted-foreground flex items-center gap-1">
					<Gauge class="h-3 w-3" />
					Load Score
				</p>
				<p class="text-sm font-medium">{formatNumber(server.loadScore, 2)}</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground flex items-center gap-1">
					<Clock class="h-3 w-3" />
					Response Time
				</p>
				<p class="text-sm font-medium">{formatMs(server.lastResponseTimeMs)}</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground flex items-center gap-1">
					<Activity class="h-3 w-3" />
					Success Rate
				</p>
				<p class="text-sm font-medium {server.successRate >= 95 ? 'text-green-600' : server.successRate >= 80 ? 'text-yellow-600' : 'text-red-600'}">
					{formatPercentDirect(server.successRate)}
				</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Active / Max</p>
				<p class="text-sm font-medium">{server.currentActiveRequests ?? 0} / {server.maxConcurrentRequests ?? 0}</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Queue Depth</p>
				<p class="text-sm font-medium">{server.currentQueueDepth ?? 0}</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Priority / Weight</p>
				<p class="text-sm font-medium">{server.priority ?? 0} / {server.weight ?? 0}</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Context Window</p>
				{#if server.serverType === 'Ollama'}
					<p class="text-sm font-medium">Per-request</p>
					<p class="text-xs text-muted-foreground">Set per model in the Tune panel</p>
				{:else if server.detectedContextWindow}
					<p class="text-sm font-medium">{server.detectedContextWindow.toLocaleString()}</p>
					<p class="text-xs text-muted-foreground">
						launch-fixed ({server.contextWindowSource ?? 'detected'})
					</p>
				{:else}
					<p class="text-sm text-muted-foreground">Not detected</p>
				{/if}
			</div>
		</div>

		<div class="grid grid-cols-2 md:grid-cols-4 lg:grid-cols-6 gap-4 mb-4 pt-4 border-t">
			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Total Requests</p>
				<p class="text-sm font-medium">{(server.totalRequestsProcessed ?? 0).toLocaleString()}</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Successful</p>
				<p class="text-sm font-medium text-green-600">{(server.totalSuccessfulRequests ?? 0).toLocaleString()}</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Failed</p>
				<p class="text-sm font-medium text-red-600">{(server.totalFailedRequests ?? 0).toLocaleString()}</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Consecutive Failures</p>
				<p class="text-sm font-medium {(server.consecutiveFailures ?? 0) > 0 ? 'text-red-600' : ''}">{server.consecutiveFailures ?? 0}</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Avg Response</p>
				<p class="text-sm font-medium">{formatMs(server.averageResponseTimeMs)}</p>
			</div>

			<div class="space-y-1">
				<p class="text-xs text-muted-foreground">Last Check</p>
				<p class="text-sm font-medium">{formatDate(server.lastHealthCheck)}</p>
			</div>
		</div>

		{#if server.lastCpuPercent !== undefined || server.lastMemoryPercent !== undefined || server.lastGpuMemoryPercent !== undefined}
			<div class="grid grid-cols-3 gap-4 mb-4 pt-4 border-t">
				{#if server.lastCpuPercent !== undefined}
					<div class="space-y-1">
						<p class="text-xs text-muted-foreground">CPU Usage</p>
						<div class="flex items-center gap-2">
							<div class="flex-1 h-2 bg-muted rounded-full overflow-hidden">
								<div class="h-full bg-blue-500 rounded-full" style="width: {server.lastCpuPercent}%"></div>
							</div>
							<span class="text-sm font-medium">{formatNumber(server.lastCpuPercent, 1)}%</span>
						</div>
					</div>
				{/if}
				{#if server.lastMemoryPercent !== undefined}
					<div class="space-y-1">
						<p class="text-xs text-muted-foreground">Memory Usage</p>
						<div class="flex items-center gap-2">
							<div class="flex-1 h-2 bg-muted rounded-full overflow-hidden">
								<div class="h-full bg-purple-500 rounded-full" style="width: {server.lastMemoryPercent}%"></div>
							</div>
							<span class="text-sm font-medium">{formatNumber(server.lastMemoryPercent, 1)}%</span>
						</div>
					</div>
				{/if}
				{#if server.lastGpuMemoryPercent !== undefined}
					<div class="space-y-1">
						<p class="text-xs text-muted-foreground">GPU Memory</p>
						<div class="flex items-center gap-2">
							<div class="flex-1 h-2 bg-muted rounded-full overflow-hidden">
								<div class="h-full bg-green-500 rounded-full" style="width: {server.lastGpuMemoryPercent}%"></div>
							</div>
							<span class="text-sm font-medium">{formatNumber(server.lastGpuMemoryPercent, 1)}%</span>
						</div>
					</div>
				{/if}
			</div>
		{/if}

		{#if server.tags}
			<div class="pt-4 border-t mb-4">
				<p class="text-xs text-muted-foreground mb-2">Tags</p>
				<div class="flex flex-wrap gap-1">
					{#each server.tags.split(',').filter((t) => t.trim()) as tag}
						<Badge variant="secondary" class="text-xs">{tag.trim()}</Badge>
					{/each}
				</div>
			</div>
		{/if}

		<ModelConfigSection
			{server}
			{llmConfig}
			{syncingModelsServerId}
			{updatingListModeServerId}
			{updatingModelConfigId}
			{deletingModelConfigId}
			{addingModelName}
			{openTuningKey}
			{onSyncModels}
			{onUpdateListMode}
			{onQuickAddModel}
			{onToggleModelTypeFlag}
			{onUpdateModelConfig}
			{onDeleteModelConfig}
			{onToggleTuning}
			{onCloseTuning}
			{onModelTuned}
		/>

		<div class="flex items-center justify-between pt-4 border-t">
			<div class="text-xs text-muted-foreground">
				Created: {formatDate(server.createdAt)}
				{#if server.updatedAt}
					| Updated: {formatDate(server.updatedAt)}
				{/if}
			</div>
			<div class="flex gap-2">
				<Button variant="outline" size="sm" onclick={() => onTestConnection(server)} disabled={testingServerId === server.id}>
					{#if testingServerId === server.id}
						<RefreshCw class="h-4 w-4 mr-1 animate-spin" />
						Testing...
					{:else}
						<Play class="h-4 w-4 mr-1" />
						Test
					{/if}
				</Button>
				<Button variant="outline" size="sm" onclick={() => onToggleMaintenance(server)} disabled={togglingMaintenanceId === server.id}>
					{#if togglingMaintenanceId === server.id}
						<RefreshCw class="h-4 w-4 mr-1 animate-spin" />
					{:else if server.healthStatus === 'Maintenance'}
						<Play class="h-4 w-4 mr-1" />
						Resume
					{:else}
						<Wrench class="h-4 w-4 mr-1" />
						Maintenance
					{/if}
				</Button>
				<Button variant="outline" size="sm" onclick={() => onOpenEdit(server)}>
					<Edit class="h-4 w-4 mr-1" />
					Edit
				</Button>
				<Button variant="destructive" size="sm" onclick={() => onOpenDelete(server)}>
					<Trash2 class="h-4 w-4" />
				</Button>
			</div>
		</div>
	</CardContent>
</Card>
