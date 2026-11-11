import { AlertTriangle, CheckCircle, XCircle } from '@lucide/svelte';
import type { LlmServer, DiscoveredModel } from '$lib/types/llmServer';
import type { LlmProvider, LlmProviderModel } from '$lib/types/llmProvider';
import type { ModelOption } from './modelRoutingTypes';

export function getHealthDot(status?: string): string {
	switch (status) {
		case 'Healthy': return 'bg-green-500';
		case 'Degraded': return 'bg-yellow-500';
		case 'Offline':
		case 'Unhealthy': return 'bg-red-500';
		case 'Maintenance': return 'bg-orange-500';
		default: return 'bg-gray-400';
	}
}

export function getHealthColor(status?: string): string {
	switch (status) {
		case 'Healthy': return 'text-green-500';
		case 'Degraded': return 'text-yellow-500';
		case 'Offline':
		case 'Unhealthy': return 'text-red-500';
		case 'Maintenance': return 'text-orange-500';
		default: return 'text-muted-foreground';
	}
}

export function getHealthIcon(status?: string) {
	switch (status) {
		case 'Healthy': return CheckCircle;
		case 'Degraded': return AlertTriangle;
		default: return XCircle;
	}
}

/**
 * Check if a detected type (possibly comma-separated flags) includes the given model type.
 *
 * ToolCalling is treated as a superset of TextGeneration: any model that can
 * generate text is a legitimate candidate for a tool-calling chain, even if
 * the model hasn't been explicitly tagged with the ToolCalling flag.
 */
export function modelMatchesType(detectedType: string | undefined, modelType: string): boolean {
	if (!detectedType) return false;
	if (detectedType === 'Unknown' || detectedType === '0') return true;
	const flags = detectedType.split(',').map((t) => t.trim());
	if (modelType === 'ToolCalling') {
		return flags.includes('ToolCalling') || flags.includes('TextGeneration');
	}
	return flags.includes(modelType);
}

export function isServerBlacklistedForType(
	servers: LlmServer[],
	serverId: number | undefined,
	modelType: string
): boolean {
	if (!serverId) return false;
	const server = servers.find((s) => s.id === serverId);
	if (!server?.useModelBlacklist) return false;
	return (server.modelConfigs ?? []).some(
		(c) => c.isEnabled && c.listMode === 'Blacklist' && modelMatchesType(c.modelType, modelType)
	);
}

export function getModelForServerType(
	discoveredModels: DiscoveredModel[],
	serverId: number | undefined,
	modelType: string
): string | null {
	if (!serverId) return null;
	const models = discoveredModels.filter(
		(m) => m.serverId === serverId && modelMatchesType(m.detectedType, modelType)
	);
	return models.length === 0 ? null : models[0].name;
}

export function getDefaultCloudModel(
	cloudProviders: LlmProvider[],
	providerId: number | undefined,
	modelType: string
): string | null {
	if (!providerId) return null;
	const provider = cloudProviders.find((p) => p.id === providerId);
	if (!provider?.availableModels?.length) return null;

	const models = provider.availableModels.filter((m) => m.isEnabled);
	if (models.length === 0) return null;

	const roleKey =
		modelType === 'TextGeneration' ? 'isDefaultText'
		: modelType === 'Embedding' ? 'isDefaultEmbedding'
		: 'isDefaultVision';
	models.sort((a, b) => a.priority - b.priority);
	const match = models.find((m) => m[roleKey as keyof typeof m]);
	return (match || models[0])?.displayName ?? (match || models[0])?.modelId ?? null;
}

/**
 * Merged model options for a route, drawn from three sources in priority order:
 *   1. `server.modelConfigs` — user-tagged types, persisted (LlmServerModelConfigs)
 *   2. `server.loadedModels` — live names from the health monitor every 30s
 *   3. `discoveredModels` — heuristic classification enrichment (parameter size, family)
 */
export function getModelsForRoute(
	servers: LlmServer[],
	discoveredModels: DiscoveredModel[],
	serverId: number | undefined,
	modelType: string
): ModelOption[] {
	if (!serverId) return [];
	const server = servers.find((s) => s.id === serverId);
	if (!server) return [];

	const byName = new Map<string, ModelOption>();

	// Source 1: configured types
	for (const cfg of server.modelConfigs ?? []) {
		if (!cfg.isEnabled) continue;
		if (!modelMatchesType(cfg.modelType, modelType)) continue;
		const toolCapable = (cfg.modelType ?? '').split(',').map((t) => t.trim()).includes('ToolCalling');
		byName.set(cfg.modelName, { name: cfg.modelName, source: 'configured', toolCapable });
	}

	// Source 2: live loadedModels
	const loaded = (server.loadedModels || '')
		.split(',')
		.map((s) => s.trim())
		.filter((s) => s.length > 0);

	for (const name of loaded) {
		if (byName.has(name)) continue;
		const cfg = (server.modelConfigs ?? []).find((c) => c.modelName === name);
		if (cfg && !modelMatchesType(cfg.modelType, modelType)) continue;
		if (!cfg && modelType !== 'TextGeneration' && modelType !== 'ToolCalling') continue;
		byName.set(name, { name, source: 'loaded' });
	}

	// Source 3: discovered enrichment
	for (const dm of discoveredModels) {
		if (dm.serverId !== serverId) continue;
		if (!modelMatchesType(dm.detectedType, modelType)) continue;
		const toolCapable = (dm.detectedType ?? '').split(',').map((t) => t.trim()).includes('ToolCalling');
		const existing = byName.get(dm.name);
		if (existing) {
			if (dm.parameterSize) existing.parameterSize = dm.parameterSize;
			if (toolCapable) existing.toolCapable = true;
		} else {
			byName.set(dm.name, {
				name: dm.name,
				parameterSize: dm.parameterSize,
				source: 'discovered',
				toolCapable
			});
		}
	}

	return Array.from(byName.values()).sort((a, b) => a.name.localeCompare(b.name));
}

export function getModelsForProvider(
	cloudProviders: LlmProvider[],
	providerId: number | undefined,
	modelType: string
): LlmProviderModel[] {
	if (!providerId) return [];
	const provider = cloudProviders.find((p) => p.id === providerId);
	if (!provider?.availableModels?.length) return [];
	const enabledModels = provider.availableModels.filter((m) => m.isEnabled);
	if (enabledModels.length === 0) return [];
	const capMap: Record<string, string> = {
		TextGeneration: 'text', Embedding: 'embeddings', Vision: 'vision'
	};
	const requiredCap = capMap[modelType] || 'text';
	const filtered = enabledModels.filter((m) =>
		m.capabilities.toLowerCase().includes(requiredCap)
	);
	return filtered.length > 0 ? filtered : enabledModels;
}
