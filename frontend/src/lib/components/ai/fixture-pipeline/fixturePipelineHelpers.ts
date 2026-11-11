import { formatDateTime } from '$lib/utils/dateUtils';
import type { PipelineStatus } from '$lib/types/fixturePipeline';

export function getStatusColor(status: PipelineStatus): string {
	switch (status) {
		case 'idle': return 'bg-gray-500/20 text-gray-400 border-gray-500/30';
		case 'capturing':
		case 'extracting': return 'bg-blue-500/20 text-blue-400 border-blue-500/30';
		case 'cancelling': return 'bg-yellow-500/20 text-yellow-400 border-yellow-500/30';
		case 'cancelled': return 'bg-yellow-500/20 text-yellow-400 border-yellow-500/30';
		case 'complete': return 'bg-green-500/20 text-green-400 border-green-500/30';
		case 'error': return 'bg-red-500/20 text-red-400 border-red-500/30';
		default: return 'bg-gray-500/20 text-gray-400 border-gray-500/30';
	}
}

export function getRunStatusColor(status: string): string {
	switch (status) {
		case 'complete': return 'bg-green-500/20 text-green-400 border-green-500/30';
		case 'error': return 'bg-red-500/20 text-red-400 border-red-500/30';
		case 'cancelled': return 'bg-yellow-500/20 text-yellow-400 border-yellow-500/30';
		default: return 'bg-gray-500/20 text-gray-400 border-gray-500/30';
	}
}

export function getRunTypeLabel(type: string): string {
	switch (type) {
		case 'capture': return 'Capture';
		case 'extract': return 'Extract';
		case 'full': return 'Full Run';
		case 'auto': return 'Auto';
		case 'cancel': return 'Cancel';
		default: return type;
	}
}

export function formatDuration(seconds: number): string {
	if (seconds < 60) return `${Math.round(seconds)}s`;
	if (seconds < 3600) return `${Math.floor(seconds / 60)}m ${Math.round(seconds % 60)}s`;
	return `${Math.floor(seconds / 3600)}h ${Math.floor((seconds % 3600) / 60)}m`;
}

export const formatPipelineDate = (iso: string | null | undefined): string =>
	iso ? formatDateTime(iso) : 'Never';
