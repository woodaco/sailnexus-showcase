import {
	Boxes,
	Image,
	MessageSquare,
	Wrench,
	type Icon as LucideIcon
} from '@lucide/svelte';
import type { Component } from 'svelte';

export type ModelTypeKey = 'TextGeneration' | 'Embedding' | 'Vision' | 'ToolCalling';

export interface EditableRoute {
	id?: number;
	targetType: 'LocalServer' | 'CloudProvider';
	serverId?: number;
	serverName?: string;
	serverUrl?: string;
	serverHealthStatus?: string;
	serverIsEnabled?: boolean;
	providerId?: number;
	providerName?: string;
	providerType?: string;
	providerIsEnabled?: boolean;
	isEnabled: boolean;
	modelId?: string;
}

export interface ModelTypeMeta {
	key: ModelTypeKey;
	label: string;
	fullLabel: string;
	icon: typeof LucideIcon | Component;
	description: string;
	border: string;
	bg: string;
	text: string;
	iconColor: string;
	dotColor: string;
	badgeBg: string;
	dragIndicator: string;
	headerBg: string;
	accentRing: string;
}

export interface ModelOption {
	name: string;
	parameterSize?: string;
	source: 'loaded' | 'configured' | 'discovered';
	/** True when the model's persisted or detected type explicitly includes ToolCalling. */
	toolCapable?: boolean;
}

export const MODEL_TYPES: readonly ModelTypeMeta[] = [
	{
		key: 'TextGeneration',
		label: 'Text / LLM',
		fullLabel: 'Text Generation',
		icon: MessageSquare,
		description: 'Chat, completion, and analysis requests',
		border: 'border-blue-500/30 dark:border-blue-400/25',
		bg: 'bg-blue-500/5 dark:bg-blue-500/10',
		text: 'text-blue-700 dark:text-blue-300',
		iconColor: 'text-blue-500 dark:text-blue-400',
		dotColor: 'bg-blue-500',
		badgeBg: 'bg-blue-500/10 text-blue-700 dark:text-blue-300 border-blue-500/30',
		dragIndicator: 'bg-blue-500',
		headerBg: 'bg-gradient-to-r from-blue-500/12 to-blue-600/5 dark:from-blue-500/15 dark:to-blue-600/8',
		accentRing: 'ring-blue-500/50'
	},
	{
		key: 'Embedding',
		label: 'Embeddings',
		fullLabel: 'Embedding',
		icon: Boxes,
		description: 'Vector embedding and semantic search',
		border: 'border-purple-500/30 dark:border-purple-400/25',
		bg: 'bg-purple-500/5 dark:bg-purple-500/10',
		text: 'text-purple-700 dark:text-purple-300',
		iconColor: 'text-purple-500 dark:text-purple-400',
		dotColor: 'bg-purple-500',
		badgeBg: 'bg-purple-500/10 text-purple-700 dark:text-purple-300 border-purple-500/30',
		dragIndicator: 'bg-purple-500',
		headerBg: 'bg-gradient-to-r from-purple-500/12 to-purple-600/5 dark:from-purple-500/15 dark:to-purple-600/8',
		accentRing: 'ring-purple-500/50'
	},
	{
		key: 'Vision',
		label: 'Vision',
		fullLabel: 'Vision',
		icon: Image,
		description: 'Image analysis and visual understanding',
		border: 'border-emerald-500/30 dark:border-emerald-400/25',
		bg: 'bg-emerald-500/5 dark:bg-emerald-500/10',
		text: 'text-emerald-700 dark:text-emerald-300',
		iconColor: 'text-emerald-500 dark:text-emerald-400',
		dotColor: 'bg-emerald-500',
		badgeBg: 'bg-emerald-500/10 text-emerald-700 dark:text-emerald-300 border-emerald-500/30',
		dragIndicator: 'bg-emerald-500',
		headerBg: 'bg-gradient-to-r from-emerald-500/12 to-emerald-600/5 dark:from-emerald-500/15 dark:to-emerald-600/8',
		accentRing: 'ring-emerald-500/50'
	},
	{
		key: 'ToolCalling',
		label: 'Tool Calling',
		fullLabel: 'Tool Calling',
		icon: Wrench,
		description: 'Function-calling and tool-use requests',
		border: 'border-amber-500/30 dark:border-amber-400/25',
		bg: 'bg-amber-500/5 dark:bg-amber-500/10',
		text: 'text-amber-700 dark:text-amber-300',
		iconColor: 'text-amber-500 dark:text-amber-400',
		dotColor: 'bg-amber-500',
		badgeBg: 'bg-amber-500/10 text-amber-700 dark:text-amber-300 border-amber-500/30',
		dragIndicator: 'bg-amber-500',
		headerBg: 'bg-gradient-to-r from-amber-500/12 to-amber-600/5 dark:from-amber-500/15 dark:to-amber-600/8',
		accentRing: 'ring-amber-500/50'
	}
] as const;

export interface DragState {
	modelType: string;
	sourceIndex: number;
}
