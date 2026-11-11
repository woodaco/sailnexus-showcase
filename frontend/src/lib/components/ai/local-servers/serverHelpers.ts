/**
 * Pure helpers for local LLM server management.
 * Extracted from LocalServersTab.svelte (now LocalServersDashboard.svelte).
 */

import {
	MessageSquare,
	Boxes,
	Image,
	Wrench,
	HelpCircle,
	CheckCircle,
	AlertTriangle,
	XCircle,
	Clock
} from '@lucide/svelte';
import type {
	LlmModelType,
	LlmModelTypeFlag,
	LlmModelListMode,
	LlmServerHealthStatus
} from '$lib/types/llmServer';

export const MODEL_TYPE_FLAGS: { key: LlmModelTypeFlag; label: string; icon: typeof MessageSquare; color: string }[] = [
	{ key: 'TextGeneration', label: 'Text / LLM', icon: MessageSquare, color: 'text-blue-600 dark:text-blue-400' },
	{ key: 'Embedding', label: 'Embedding', icon: Boxes, color: 'text-purple-600 dark:text-purple-400' },
	{ key: 'Vision', label: 'Vision', icon: Image, color: 'text-emerald-600 dark:text-emerald-400' },
	{ key: 'ToolCalling', label: 'Tool Calling', icon: Wrench, color: 'text-amber-600 dark:text-amber-400' }
];

export function inferModelTypeFromName(modelName: string): LlmModelType {
	const lower = modelName.toLowerCase();
	const base = lower.includes(':') ? lower.split(':')[0] : lower;
	if (lower.includes('embed') || lower.includes('nomic') || lower.includes('e5') || lower.includes('bge')) {
		return 'Embedding';
	}
	if (
		lower.includes('llava') ||
		lower.includes('bakllava') ||
		lower.includes('moondream') ||
		lower.includes('vision') ||
		lower.includes('ocr') ||
		lower.includes('multimodal')
	) {
		return 'TextGeneration, Vision';
	}
	const visionFamilies = [
		'gemma-4', 'gemma4',
		'gemma-3', 'gemma3',
		'qwen3.5',
		'ministral-3', 'ministral3',
		'pixtral',
		'devstral-small-2', 'devstral-2',
		'phi-3-vision', 'phi-4-vision',
		'glm-4.6v', 'glm-4.5v',
		'internvl', 'cogvlm', 'molmo',
		'minicpm-v', 'minicpm_v',
		'omnicoder'
	];
	if (visionFamilies.some((f) => base.startsWith(f) || base.includes(f))) {
		return 'TextGeneration, Vision';
	}
	const segments = base.split(/[-_/.]/);
	if (segments.includes('vl')) {
		return 'TextGeneration, Vision';
	}
	return 'TextGeneration';
}

export function parseModelTypeFlags(typeString: LlmModelType): Set<LlmModelTypeFlag> {
	if (!typeString || typeString === 'Unknown' || (typeString as string) === '0') return new Set();
	return new Set(
		typeString
			.split(',')
			.map((t) => t.trim())
			.filter((t) => t && t !== 'Unknown') as LlmModelTypeFlag[]
	);
}

export function buildModelTypeString(flags: Set<LlmModelTypeFlag>): string {
	if (flags.size === 0) return 'Unknown';
	return Array.from(flags).join(', ');
}

export function getModelTypeBadgeLabel(typeString: LlmModelType): string {
	const flags = parseModelTypeFlags(typeString);
	if (flags.size === 0) return '?';
	const labels: string[] = [];
	if (flags.has('TextGeneration')) labels.push('LLM');
	if (flags.has('Embedding')) labels.push('Embed');
	if (flags.has('Vision')) labels.push('Vision');
	if (flags.has('ToolCalling')) labels.push('Tools');
	return labels.join(' · ');
}

export function getModelTypeBadgeColor(typeString: LlmModelType): string {
	const flags = parseModelTypeFlags(typeString);
	if (flags.size === 0) return 'border-gray-400/50 text-gray-500 dark:text-gray-400 bg-gray-100/50 dark:bg-gray-800/50';
	if (flags.size > 1) return 'border-amber-400/50 text-amber-700 dark:text-amber-300 bg-amber-50/50 dark:bg-amber-900/30';
	if (flags.has('TextGeneration')) return 'border-blue-400/50 text-blue-700 dark:text-blue-300 bg-blue-50/50 dark:bg-blue-900/30';
	if (flags.has('Embedding')) return 'border-purple-400/50 text-purple-700 dark:text-purple-300 bg-purple-50/50 dark:bg-purple-900/30';
	if (flags.has('Vision')) return 'border-emerald-400/50 text-emerald-700 dark:text-emerald-300 bg-emerald-50/50 dark:bg-emerald-900/30';
	if (flags.has('ToolCalling')) return 'border-amber-400/50 text-amber-700 dark:text-amber-300 bg-amber-50/50 dark:bg-amber-900/30';
	return 'border-gray-400/50 text-gray-500 dark:text-gray-400 bg-gray-100/50 dark:bg-gray-800/50';
}

export function getModelTypeBadgeIcons(typeString: LlmModelType): (typeof MessageSquare)[] {
	const flags = parseModelTypeFlags(typeString);
	if (flags.size === 0) return [HelpCircle];
	const icons: (typeof MessageSquare)[] = [];
	if (flags.has('TextGeneration')) icons.push(MessageSquare);
	if (flags.has('Embedding')) icons.push(Boxes);
	if (flags.has('Vision')) icons.push(Image);
	if (flags.has('ToolCalling')) icons.push(Wrench);
	return icons;
}

export function getListModeColor(listMode: LlmModelListMode): string {
	switch (listMode) {
		case 'Whitelist':
			return 'bg-green-100 dark:bg-green-900/50 text-green-800 dark:text-green-200 border-green-200 dark:border-green-700';
		case 'Blacklist':
			return 'bg-red-100 dark:bg-red-900/50 text-red-800 dark:text-red-200 border-red-200 dark:border-red-700';
		default:
			return 'bg-gray-100 dark:bg-gray-800 text-gray-800 dark:text-gray-200 border-gray-200 dark:border-gray-600';
	}
}

export function getHealthStatusColor(status: LlmServerHealthStatus): string {
	switch (status) {
		case 'Healthy':
			return 'bg-green-100 dark:bg-green-900/50 text-green-800 dark:text-green-200 border-green-200 dark:border-green-700';
		case 'Degraded':
			return 'bg-yellow-100 dark:bg-yellow-900/50 text-yellow-800 dark:text-yellow-200 border-yellow-200 dark:border-yellow-700';
		case 'Unhealthy':
		case 'Offline':
			return 'bg-red-100 dark:bg-red-900/50 text-red-800 dark:text-red-200 border-red-200 dark:border-red-700';
		case 'Maintenance':
			return 'bg-blue-100 dark:bg-blue-900/50 text-blue-800 dark:text-blue-200 border-blue-200 dark:border-blue-700';
		default:
			return 'bg-gray-100 dark:bg-gray-800 text-gray-800 dark:text-gray-200 border-gray-200 dark:border-gray-600';
	}
}

export function getHealthStatusIcon(status: LlmServerHealthStatus) {
	switch (status) {
		case 'Healthy':
			return CheckCircle;
		case 'Degraded':
			return AlertTriangle;
		case 'Unhealthy':
		case 'Offline':
			return XCircle;
		case 'Maintenance':
			return Wrench;
		default:
			return Clock;
	}
}

export function formatNumber(num?: number, decimals = 0): string {
	if (num === undefined || num === null) return '-';
	return num.toFixed(decimals);
}

export function formatPercentDirect(num?: number): string {
	if (num === undefined || num === null) return '-';
	return `${num.toFixed(1)}%`;
}

export function formatMs(num?: number): string {
	if (num === undefined || num === null) return '-';
	if (num < 1000) return `${num.toFixed(0)}ms`;
	return `${(num / 1000).toFixed(2)}s`;
}
