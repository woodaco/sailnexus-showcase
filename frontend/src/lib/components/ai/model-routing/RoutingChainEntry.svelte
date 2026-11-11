<script lang="ts">
	import {
		AlertTriangle,
		Cloud,
		GripVertical,
		RefreshCw,
		Server,
		ShieldAlert,
		ToggleLeft,
		ToggleRight,
		Trash2
	} from '@lucide/svelte';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import type { LlmProviderModel } from '$lib/types/llmProvider';
	import type { EditableRoute, ModelOption, ModelTypeMeta } from './modelRoutingTypes';
	import { getHealthDot } from './modelRoutingHelpers';

	interface Props {
		mt: ModelTypeMeta;
		route: EditableRoute;
		idx: number;
		isBlacklisted: boolean;
		isDragOver: boolean;
		serverModels: ModelOption[];
		serverHealthy: boolean;
		providerModels: LlmProviderModel[];
		onDragStart: (e: DragEvent, index: number) => void;
		onDragEnd: (e: DragEvent) => void;
		onDragOver: (e: DragEvent, index: number) => void;
		onDragLeave: () => void;
		onDrop: (e: DragEvent, index: number) => void;
		onSetModel: (index: number, modelId: string | undefined) => void;
		onRefreshDiscovery: () => void;
		onToggleEnabled: (index: number) => void;
		onRemove: (index: number) => void;
	}

	let {
		mt,
		route,
		idx,
		isBlacklisted,
		isDragOver,
		serverModels,
		serverHealthy,
		providerModels,
		onDragStart,
		onDragEnd,
		onDragOver,
		onDragLeave,
		onDrop,
		onSetModel,
		onRefreshDiscovery,
		onToggleEnabled,
		onRemove
	}: Props = $props();
</script>

<div
	draggable="true"
	ondragstart={(e) => onDragStart(e, idx)}
	ondragend={onDragEnd}
	ondragover={(e) => onDragOver(e, idx)}
	ondragleave={onDragLeave}
	ondrop={(e) => onDrop(e, idx)}
	role="listitem"
	class="group flex items-center gap-1.5 py-2 px-2.5 rounded-lg
		bg-background/80 dark:bg-background/50
		border border-border/40
		hover:border-border/70 hover:bg-background
		transition-all cursor-grab active:cursor-grabbing
		{!route.isEnabled ? 'opacity-40' : ''}
		{isBlacklisted ? 'border-amber-500/50 bg-amber-500/5' : ''}
		{isDragOver ? 'ring-2 ' + mt.accentRing : ''}"
>
	<!-- Drag handle -->
	<div class="flex-shrink-0 text-muted-foreground/30 group-hover:text-muted-foreground/60 transition-colors cursor-grab">
		<GripVertical class="h-3.5 w-3.5" />
	</div>

	<!-- Priority badge -->
	<div class="flex-shrink-0 w-5 h-5 rounded-md bg-muted/60 flex items-center justify-center">
		<span class="text-[9px] font-bold text-muted-foreground">{idx + 1}</span>
	</div>

	<!-- Server/Provider info -->
	<div class="flex-1 min-w-0">
		<div class="flex items-center gap-1.5">
			{#if route.targetType === 'LocalServer'}
				<span class="h-2 w-2 rounded-full flex-shrink-0 {getHealthDot(route.serverHealthStatus)}" title={route.serverHealthStatus ?? 'Unknown'}></span>
				<Server class="h-3.5 w-3.5 flex-shrink-0 text-muted-foreground" />
				<span class="text-xs font-medium truncate" title={route.serverName}>
					{route.serverName ?? `Server #${route.serverId}`}
				</span>
				{#if !route.serverIsEnabled}
					<Badge variant="outline" class="text-[8px] px-1 py-0 h-3.5 text-muted-foreground border-muted">
						disabled
					</Badge>
				{/if}
			{:else}
				<span class="h-2 w-2 rounded-full flex-shrink-0 bg-sky-500"></span>
				<Cloud class="h-3.5 w-3.5 flex-shrink-0 text-sky-500" />
				<span class="text-xs font-medium truncate" title={route.providerName}>
					{route.providerName ?? `Provider #${route.providerId}`}
				</span>
				{#if route.providerType}
					<Badge variant="outline" class="text-[8px] px-1 py-0 h-3.5 text-sky-600 dark:text-sky-400 border-sky-500/30">
						{route.providerType}
					</Badge>
				{/if}
			{/if}
		</div>
		{#if route.targetType === 'LocalServer'}
			<div class="pl-[26px] mt-1 flex items-start gap-1">
				<select
					class="flex-1 text-xs bg-muted/40 border border-border/40 rounded px-1.5 py-0.5
						text-foreground focus:outline-none focus:ring-1 focus:ring-ring cursor-pointer"
					value={route.modelId ?? ''}
					onchange={(e) => onSetModel(idx, (e.target as HTMLSelectElement).value || undefined)}
				>
					{#if serverModels.length === 0}
						{#if serverHealthy}
							<option value="" disabled>Discovering models…</option>
						{:else}
							<option value="" disabled>No models detected — server offline?</option>
						{/if}
						{#if route.modelId}
							<option value={route.modelId}>{route.modelId} (saved)</option>
						{/if}
					{:else}
						<option value="" disabled>Select a model…</option>
						{#if route.modelId && !serverModels.some((m) => m.name === route.modelId)}
							<option value={route.modelId}>{route.modelId} (saved)</option>
						{/if}
						{#each serverModels as m}
							<option value={m.name}>{m.name}{m.parameterSize ? ` (${m.parameterSize})` : ''}{mt.key === 'ToolCalling' && m.toolCapable ? ' · tool-capable' : ''}</option>
						{/each}
					{/if}
				</select>
				<button
					type="button"
					onclick={onRefreshDiscovery}
					title="Refresh model discovery"
					class="flex-shrink-0 h-5 w-5 rounded border border-border/40 bg-muted/40
						hover:bg-muted/70 text-muted-foreground hover:text-foreground
						flex items-center justify-center transition-colors"
				>
					<RefreshCw class="h-2.5 w-2.5" />
				</button>
			</div>
			{#if route.modelId && serverModels.length > 0 && !serverModels.some((m) => m.name === route.modelId)}
				<div class="flex items-center gap-1 pl-[26px] mt-0.5">
					<AlertTriangle class="h-2.5 w-2.5 text-amber-500" />
					<span class="text-[9px] text-amber-600 dark:text-amber-400">Saved model not currently loaded</span>
				</div>
			{/if}
		{:else if route.targetType === 'CloudProvider'}
			<div class="pl-[26px] mt-1">
				{#if providerModels.length > 0}
					<select
						class="w-full text-xs bg-muted/40 border border-border/40 rounded px-1.5 py-0.5
							text-foreground focus:outline-none focus:ring-1 focus:ring-ring cursor-pointer"
						value={route.modelId ?? ''}
						onchange={(e) => onSetModel(idx, (e.target as HTMLSelectElement).value || undefined)}
					>
						<option value="" disabled>Select a model...</option>
						{#if route.modelId && !providerModels.some((m) => m.modelId === route.modelId)}
							<option value={route.modelId}>{route.modelId} (saved)</option>
						{/if}
						{#each providerModels as m}
							<option value={m.modelId}>{m.displayName || m.modelId}</option>
						{/each}
					</select>
				{:else}
					<input
						type="text"
						class="w-full text-xs bg-muted/40 border border-border/40 rounded px-1.5 py-0.5
							text-foreground focus:outline-none focus:ring-1 focus:ring-ring
							placeholder:text-muted-foreground/50"
						value={route.modelId ?? ''}
						placeholder="Enter model ID..."
						onchange={(e) => onSetModel(idx, (e.target as HTMLInputElement).value.trim() || undefined)}
					/>
				{/if}
			</div>
		{/if}
		{#if isBlacklisted}
			<div class="flex items-center gap-1 pl-[26px] mt-0.5">
				<ShieldAlert class="h-2.5 w-2.5 text-amber-500" />
				<span class="text-[9px] text-amber-600 dark:text-amber-400">Blacklisted — will be skipped</span>
			</div>
		{/if}
	</div>

	<!-- Actions (visible on hover) -->
	<div class="flex items-center gap-1.5 flex-shrink-0 opacity-0 group-hover:opacity-100 transition-opacity">
		<button
			type="button"
			onclick={() => onToggleEnabled(idx)}
			class="p-1 rounded-md hover:bg-muted/80 transition-colors"
			title={route.isEnabled ? 'Disable this entry' : 'Enable this entry'}
		>
			{#if route.isEnabled}
				<ToggleRight class="h-4 w-4 text-green-500" />
			{:else}
				<ToggleLeft class="h-4 w-4 text-muted-foreground" />
			{/if}
		</button>
		<button
			type="button"
			onclick={() => onRemove(idx)}
			class="p-1 rounded-md hover:bg-destructive/10 text-muted-foreground hover:text-destructive transition-colors"
			title="Remove from chain"
		>
			<Trash2 class="h-3.5 w-3.5" />
		</button>
	</div>
</div>
