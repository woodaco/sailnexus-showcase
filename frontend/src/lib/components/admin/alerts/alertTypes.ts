export type AlertSeverity = 'Critical' | 'High' | 'Medium' | 'Low' | 'Info';
export type AlertSource = 'backend' | 'system' | 'scraper' | 'data';

export interface ActiveAlert {
	alertId: number;
	alertName: string;
	scraperName: string;
	alertType: string;
	message: string;
	severity: AlertSeverity;
	triggeredAt: string;
	source: AlertSource;
}

export interface HealthComponent {
	name: string;
	status: 'Healthy' | 'Warning' | 'Unhealthy';
	message?: string;
	responseTime?: number;
}

export interface SystemHealth {
	status: string;
	timestamp: string;
	components: HealthComponent[];
}

export interface ScraperHealthIssue {
	scraperId: number;
	scraperName: string;
	issue: string;
	severity: 'Critical' | 'High' | 'Medium' | 'Low';
	details: string;
}

export interface SeverityStyles {
	bg: string;
	border: string;
	text: string;
	icon: string;
	badge: string;
}

export function getSeverityStyles(severity: string): SeverityStyles {
	switch (severity) {
		case 'Critical':
			return {
				bg: 'bg-gradient-to-r from-red-600/20 to-red-500/20',
				border: 'border-red-500/50',
				text: 'text-red-300',
				icon: 'text-red-400 animate-pulse',
				badge: 'bg-red-600 text-red-100'
			};
		case 'High':
			return {
				bg: 'bg-gradient-to-r from-orange-600/20 to-amber-500/20',
				border: 'border-orange-500/50',
				text: 'text-orange-300',
				icon: 'text-orange-400 animate-pulse',
				badge: 'bg-orange-600 text-orange-100'
			};
		case 'Medium':
			return {
				bg: 'bg-gradient-to-r from-yellow-600/20 to-amber-500/20',
				border: 'border-yellow-500/40',
				text: 'text-yellow-300',
				icon: 'text-yellow-400',
				badge: 'bg-yellow-600 text-yellow-100'
			};
		default:
			return {
				bg: 'bg-gradient-to-r from-blue-600/20 to-cyan-500/20',
				border: 'border-blue-500/40',
				text: 'text-blue-300',
				icon: 'text-blue-400',
				badge: 'bg-blue-600 text-blue-100'
			};
	}
}

export function getAlertIcon(severity: string): string {
	switch (severity) {
		case 'Critical':
			return 'M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-2.5L13.732 4c-.77-.833-1.732-.833-2.464 0L4.35 16.5c-.77.833.192 2.5 1.732 2.5z';
		case 'High':
			return 'M12 9v3.75m-9.303 3.376c-.866 1.5.217 3.374 2.018 3.374h14.57c1.8 0 2.883-1.874 2.017-3.374L13.018 3.376c-.866-1.5-3.032-1.5-3.898 0L2.697 16.126zM12 15.75h.007v.008H12v-.008z';
		case 'Medium':
			return 'M12 9v3.75m9-.75a9 9 0 11-18 0 9 9 0 0118 0zm-9 3.75h.008v.008H12v-.008z';
		default:
			return 'M13 16h-1v-4h-1m1-4h.01M21 12a9 9 0 11-18 0 9 9 0 0118 0z';
	}
}

export function formatAlertTime(dateString: string): string {
	const date = new Date(dateString);
	const now = new Date();
	const diffInMinutes = Math.floor((now.getTime() - date.getTime()) / (1000 * 60));

	if (diffInMinutes < 1) return 'Just now';
	if (diffInMinutes < 60) return `${diffInMinutes}m ago`;
	if (diffInMinutes < 1440) return `${Math.floor(diffInMinutes / 60)}h ago`;
	return `${Math.floor(diffInMinutes / 1440)}d ago`;
}

export function getHealthStatusColor(status: string): string {
	switch (status) {
		case 'Healthy':
			return 'text-emerald-400';
		case 'Warning':
			return 'text-yellow-400';
		case 'Unhealthy':
			return 'text-red-400';
		default:
			return 'text-slate-400';
	}
}

export function getSourceLabel(source: string): string {
	switch (source) {
		case 'backend':
			return 'Alert Rule';
		case 'system':
			return 'System';
		case 'scraper':
			return 'Scraper';
		case 'data':
			return 'Data Quality';
		default:
			return 'Unknown';
	}
}
