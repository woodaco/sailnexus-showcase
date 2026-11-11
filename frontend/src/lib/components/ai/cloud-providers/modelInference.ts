/**
 * Pure inference helpers for cloud provider models.
 * Extracted from CloudProvidersTab.svelte for reuse and testability.
 */

export function inferCloudModelCapabilities(modelId: string, providerType: string): string[] {
	const lower = modelId.toLowerCase();

	if (lower.includes('embed')) {
		return ['Embeddings'];
	}
	if (lower.startsWith('dall-e')) {
		return ['Vision'];
	}
	if (lower.startsWith('tts-') || lower.startsWith('whisper')) {
		return ['Text'];
	}
	if (lower.startsWith('o1') || lower.startsWith('o3') || lower.startsWith('o4')) {
		return ['Text', 'FunctionCalling', 'JsonMode', 'Streaming'];
	}
	if (lower.startsWith('gpt-4o') || lower.startsWith('chatgpt-4o')) {
		return ['Text', 'Vision', 'FunctionCalling', 'JsonMode', 'Streaming'];
	}
	if (lower.startsWith('gpt-4') || lower.startsWith('gpt-3.5')) {
		return ['Text', 'FunctionCalling', 'JsonMode', 'Streaming'];
	}
	if (providerType === 'Anthropic' || lower.startsWith('claude')) {
		const caps = ['Text', 'FunctionCalling', 'JsonMode', 'Streaming'];
		if (lower.includes('claude-3') || lower.includes('claude-opus-4') || lower.includes('claude-sonnet-4')) {
			caps.splice(1, 0, 'Vision');
		}
		return caps;
	}
	return ['Text', 'Streaming'];
}

export function inferCloudModelDisplayName(modelId: string): string {
	const displayNames: Record<string, string> = {
		'gpt-4o': 'GPT-4o',
		'gpt-4o-mini': 'GPT-4o Mini',
		'gpt-4-turbo': 'GPT-4 Turbo',
		'gpt-4': 'GPT-4',
		'gpt-3.5-turbo': 'GPT-3.5 Turbo',
		'o1-preview': 'o1 Preview',
		'o1-mini': 'o1 Mini',
		'o3-mini': 'o3 Mini',
		'text-embedding-3-large': 'Text Embedding 3 Large',
		'text-embedding-3-small': 'Text Embedding 3 Small',
		'text-embedding-ada-002': 'Ada Embedding v2',
		'dall-e-3': 'DALL-E 3',
		'dall-e-2': 'DALL-E 2',
		'tts-1': 'TTS-1',
		'tts-1-hd': 'TTS-1 HD',
		'whisper-1': 'Whisper',
		'claude-opus-4-20250514': 'Claude Opus 4',
		'claude-sonnet-4-20250514': 'Claude Sonnet 4',
		'claude-sonnet-4-5-20250514': 'Claude Sonnet 4.5',
		'claude-3-5-sonnet-20241022': 'Claude 3.5 Sonnet',
		'claude-3-5-haiku-20241022': 'Claude 3.5 Haiku',
		'claude-3-opus-20240229': 'Claude 3 Opus',
		'claude-3-haiku-20240307': 'Claude 3 Haiku'
	};

	if (displayNames[modelId]) return displayNames[modelId];

	return modelId
		.replace(/-\d{8}$/, '')
		.split('-')
		.map((s) => s.charAt(0).toUpperCase() + s.slice(1))
		.join(' ');
}

export function inferContextWindow(modelId: string, providerType: string): number | undefined {
	const lower = modelId.toLowerCase();
	if (lower.includes('embed') || lower.startsWith('dall-e') || lower.startsWith('tts') || lower.startsWith('whisper')) {
		return undefined;
	}
	if (providerType === 'Anthropic' || lower.startsWith('claude')) return 200000;
	if (lower.startsWith('gpt-4o') || lower.startsWith('chatgpt-4o')) return 128000;
	if (lower.startsWith('gpt-4-turbo')) return 128000;
	if (lower.startsWith('gpt-4')) return 8192;
	if (lower.startsWith('gpt-3.5')) return 16385;
	if (lower.startsWith('o1') || lower.startsWith('o3') || lower.startsWith('o4')) return 200000;
	return undefined;
}

export function inferModelCosts(modelId: string, providerType: string): { input?: number; output?: number } {
	const lower = modelId.toLowerCase();
	void providerType;
	if (lower === 'gpt-4o') return { input: 0.0025, output: 0.01 };
	if (lower === 'gpt-4o-mini') return { input: 0.00015, output: 0.0006 };
	if (lower.startsWith('gpt-4-turbo')) return { input: 0.01, output: 0.03 };
	if (lower === 'gpt-4') return { input: 0.03, output: 0.06 };
	if (lower.startsWith('gpt-3.5')) return { input: 0.0005, output: 0.0015 };
	if (lower === 'text-embedding-3-large') return { input: 0.00013, output: undefined };
	if (lower === 'text-embedding-3-small') return { input: 0.00002, output: undefined };
	if (lower.includes('claude-opus-4') || lower.includes('claude-3-opus')) return { input: 0.015, output: 0.075 };
	if (lower.includes('claude-sonnet-4-5')) return { input: 0.003, output: 0.015 };
	if (lower.includes('claude-sonnet-4') || lower.includes('claude-3-5-sonnet')) return { input: 0.003, output: 0.015 };
	if (lower.includes('claude-3-5-haiku') || lower.includes('claude-3-haiku')) return { input: 0.00025, output: 0.00125 };
	return {};
}

export function inferEmbeddingDimension(modelId: string): number | undefined {
	const lower = modelId.toLowerCase();
	if (lower === 'text-embedding-3-large') return 3072;
	if (lower === 'text-embedding-3-small') return 1536;
	if (lower === 'text-embedding-ada-002') return 1536;
	return undefined;
}

export function getExpectedEnvVar(providerType: string): string {
	switch (providerType) {
		case 'OpenAI':
			return 'OPENAI_API_KEY';
		case 'Anthropic':
			return 'ANTHROPIC_API_KEY';
		case 'AzureOpenAI':
			return 'AZURE_OPENAI_API_KEY';
		case 'OpenAICompatible':
			return '(Custom - set ApiKeyConfigKey)';
		case 'Local':
			return '(Not required)';
		default:
			return '(Unknown)';
	}
}

export function getProviderTypeColor(providerType: string): string {
	switch (providerType) {
		case 'OpenAI':
			return 'bg-green-100 dark:bg-green-900/50 text-green-800 dark:text-green-200 border-green-200 dark:border-green-700';
		case 'Anthropic':
			return 'bg-orange-100 dark:bg-orange-900/50 text-orange-800 dark:text-orange-200 border-orange-200 dark:border-orange-700';
		case 'AzureOpenAI':
			return 'bg-blue-100 dark:bg-blue-900/50 text-blue-800 dark:text-blue-200 border-blue-200 dark:border-blue-700';
		case 'Local':
			return 'bg-purple-100 dark:bg-purple-900/50 text-purple-800 dark:text-purple-200 border-purple-200 dark:border-purple-700';
		default:
			return 'bg-gray-100 dark:bg-gray-800 text-gray-800 dark:text-gray-200 border-gray-200 dark:border-gray-600';
	}
}

export function getCapabilityColor(cap: string): string {
	switch (cap) {
		case 'Text':
			return 'bg-blue-100 dark:bg-blue-900/50 text-blue-800 dark:text-blue-200';
		case 'Vision':
			return 'bg-green-100 dark:bg-green-900/50 text-green-800 dark:text-green-200';
		case 'Embeddings':
			return 'bg-purple-100 dark:bg-purple-900/50 text-purple-800 dark:text-purple-200';
		case 'FunctionCalling':
			return 'bg-amber-100 dark:bg-amber-900/50 text-amber-800 dark:text-amber-200';
		case 'JsonMode':
			return 'bg-cyan-100 dark:bg-cyan-900/50 text-cyan-800 dark:text-cyan-200';
		case 'Streaming':
			return 'bg-pink-100 dark:bg-pink-900/50 text-pink-800 dark:text-pink-200';
		default:
			return 'bg-gray-100 dark:bg-gray-800 text-gray-800 dark:text-gray-200';
	}
}
