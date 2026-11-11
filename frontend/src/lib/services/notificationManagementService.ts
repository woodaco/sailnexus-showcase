/**
 * Pure helpers for notificationManagementStore.
 *
 * Extracted from notificationManagementStore.svelte.ts (Phase F2).
 * Holds the DeviceDto → internal NotificationDevice transform used by the
 * device-list UI.
 *
 * Stateless. Never imports from `../stores/*`.
 */
import type {
	DeviceDto,
} from '../types/notifications';

export interface NotificationDevice extends Partial<DeviceDto> {
	id: number;
	endpoint: string;
	userAgent?: string;
	isActive: boolean;
	lastSeenAt?: string;
	createdAt: string;
}

/**
 * Pass a DeviceDto through to the internal NotificationDevice shape used by
 * the device list UI. The shapes are now identical (PushSubscriptionResponse).
 */
export function dtoToDevice(dto: DeviceDto): NotificationDevice {
	return {
		id: dto.id,
		endpoint: dto.endpoint,
		userAgent: dto.userAgent,
		isActive: dto.isActive,
		lastSeenAt: dto.lastSeenAt,
		createdAt: dto.createdAt,
	};
}

