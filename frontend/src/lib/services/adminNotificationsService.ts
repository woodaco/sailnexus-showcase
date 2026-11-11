import { apiService } from '$lib/services/apiService';

export interface ChannelStatus {
	configured: boolean;
	provider: string;
	detail?: string | null;
}

export interface NotificationsStatus {
	email: ChannelStatus;
	sms: ChannelStatus;
	webPush: ChannelStatus;
}

export interface TestSendResult {
	success: boolean;
	message: string;
}

const BASE = '/api/admin/notifications';

export async function getNotificationsStatus(): Promise<NotificationsStatus> {
	const response = await apiService.get<NotificationsStatus>(`${BASE}/status`);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to load notifications status');
	}
	return response.data;
}

export async function sendTestEmail(to?: string): Promise<TestSendResult> {
	const response = await apiService.post<TestSendResult>(`${BASE}/test-email`, to ? { to } : {});
	if (response.data) return response.data;
	throw new Error(response.error || 'Test email request failed');
}

export async function sendTestSms(to?: string): Promise<TestSendResult> {
	const response = await apiService.post<TestSendResult>(`${BASE}/test-sms`, to ? { to } : {});
	if (response.data) return response.data;
	throw new Error(response.error || 'Test SMS request failed');
}
