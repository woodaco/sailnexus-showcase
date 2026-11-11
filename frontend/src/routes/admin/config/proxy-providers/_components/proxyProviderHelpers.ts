import { Globe, Activity, Shield, Server } from '@lucide/svelte';
import type { Component } from 'svelte';
import type { IconProps } from '@lucide/svelte';
import { formatDateTime } from '$lib/utils/dateUtils';

type IconComponent = Component<IconProps>;

export function formatProxyNumber(num: number): string {
	if (num >= 1000000) return (num / 1000000).toFixed(1) + 'M';
	if (num >= 1000) return (num / 1000).toFixed(1) + 'K';
	return num.toString();
}

export const formatProxyDate = (dateStr: string | undefined): string =>
	dateStr ? formatDateTime(dateStr) : 'Never';

export function getProviderIcon(providerType: string): IconComponent {
	switch (providerType.toLowerCase()) {
		case 'iproyal':
			return Globe;
		case 'brightdata':
			return Activity;
		case 'oxylabs':
			return Shield;
		case 'smartproxy':
			return Server;
		default:
			return Globe;
	}
}
