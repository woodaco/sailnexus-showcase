export interface SystemMetrics {
	service: string;
	overallStatus: string;
	version: string;
	timestamp: string;
	systemResources: {
		cpuPercent: number;
		memoryPercent: number;
		diskPercent: number;
		networkConnections: number;
		uptimeSeconds: number;
	};
	components: {
		database: { status: string; details: string; responseTime?: number };
		flaresolverr: { status: string; details: string; responseTime?: number };
		llm: { status: string; details: string; responseTime?: number };
		scrapers: { status: string; activeRuns: number; details: string };
		apiServer: { status: string; requestsPerMinute: number; averageResponseTime: number };
	};
	performanceStats: {
		totalRequests: number;
		successfulRequests: number;
		failedRequests: number;
		averageResponseTime: number;
		errorRate: number;
	};
}

export interface SystemAlert {
	id: string;
	type: string;
	message: string;
	timestamp: string;
	severity: string;
}

export function formatUptime(seconds: number): string {
	if (!seconds) return '0m';
	const days = Math.floor(seconds / 86400);
	const hours = Math.floor((seconds % 86400) / 3600);
	const minutes = Math.floor((seconds % 3600) / 60);
	if (days > 0) return `${days}d ${hours}h`;
	if (hours > 0) return `${hours}h ${minutes}m`;
	return `${minutes}m`;
}

export function getStatusColor(status: string): string {
	switch (status?.toLowerCase()) {
		case 'healthy':
		case 'online':
		case 'connected':
			return 'text-green-400';
		case 'degraded':
		case 'warning':
			return 'text-yellow-400';
		case 'critical':
		case 'error':
		case 'offline':
			return 'text-red-400';
		default:
			return 'text-gray-400';
	}
}

export function getStatusBg(status: string): string {
	switch (status?.toLowerCase()) {
		case 'healthy':
		case 'online':
		case 'connected':
			return 'bg-green-500/20 border-green-500/30';
		case 'degraded':
		case 'warning':
			return 'bg-yellow-500/20 border-yellow-500/30';
		case 'critical':
		case 'error':
		case 'offline':
			return 'bg-red-500/20 border-red-500/30';
		default:
			return 'bg-gray-500/20 border-gray-500/30';
	}
}

export function getResourceColor(percent: number): string {
	if (percent >= 90) return 'bg-red-500';
	if (percent >= 70) return 'bg-yellow-500';
	return 'bg-green-500';
}

export function getResourceTextColor(percent: number): string {
	if (percent >= 90) return 'text-red-400';
	if (percent >= 70) return 'text-yellow-400';
	return 'text-green-400';
}
