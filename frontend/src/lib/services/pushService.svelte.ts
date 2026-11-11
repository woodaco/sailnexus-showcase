import apiService from './apiService';
import { logger } from '$lib/utils/logger';

const log = logger.scoped('pushService');

/**
 * Web Push (VAPID / RFC 8030) subscription helper. Wraps the browser's
 * ServiceWorkerRegistration + PushManager APIs and the /api/push backend.
 *
 * The service itself is stateless; consumers call getStatus() to render the
 * current subscribe state.
 */
export interface PushStatus {
	supported: boolean;
	permission: NotificationPermission | 'unsupported';
	subscribed: boolean;
	enabledOnServer: boolean;
}

export interface VapidPublicKeyResponse {
	publicKey: string;
	enabled: boolean;
}

export interface PushSubscriptionResponse {
	id: number;
	endpoint: string;
	userAgent?: string | null;
	createdAt: string;
	lastSeenAt: string;
	isActive: boolean;
}

const SW_URL = '/sw.js';
const SW_SCOPE = '/';

function isSupported(): boolean {
	return (
		typeof window !== 'undefined' &&
		'serviceWorker' in navigator &&
		'PushManager' in window &&
		'Notification' in window
	);
}

function getPermission(): NotificationPermission | 'unsupported' {
	if (!isSupported()) return 'unsupported';
	return Notification.permission;
}

async function requestPermission(): Promise<NotificationPermission | 'unsupported'> {
	if (!isSupported()) return 'unsupported';
	return await Notification.requestPermission();
}

/** base64url-encoded VAPID key → Uint8Array expected by PushManager.subscribe. */
function urlBase64ToUint8Array(base64: string): Uint8Array {
	const padding = '='.repeat((4 - (base64.length % 4)) % 4);
	const normalized = (base64 + padding).replace(/-/g, '+').replace(/_/g, '/');
	const raw = atob(normalized);
	const output = new Uint8Array(raw.length);
	for (let i = 0; i < raw.length; i++) output[i] = raw.charCodeAt(i);
	return output;
}

function bufferToBase64Url(buffer: ArrayBuffer | null): string {
	if (!buffer) return '';
	const bytes = new Uint8Array(buffer);
	let binary = '';
	for (let i = 0; i < bytes.byteLength; i++) binary += String.fromCharCode(bytes[i]);
	return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/g, '');
}

async function registerSW(): Promise<ServiceWorkerRegistration> {
	const existing = await navigator.serviceWorker.getRegistration(SW_SCOPE);
	if (existing) return existing;
	return await navigator.serviceWorker.register(SW_URL, { scope: SW_SCOPE });
}

async function getStatus(): Promise<PushStatus> {
	if (!isSupported()) {
		return { supported: false, permission: 'unsupported', subscribed: false, enabledOnServer: false };
	}

	let enabledOnServer = false;
	try {
		const keyResp = await apiService.get<VapidPublicKeyResponse>('/api/push/public-key');
		enabledOnServer = !!keyResp?.data?.enabled;
	} catch (err) {
		log.warn('Could not fetch push public-key (treating as disabled)', { error: err });
		enabledOnServer = false;
	}

	let subscribed = false;
	try {
		const reg = await navigator.serviceWorker.getRegistration(SW_SCOPE);
		if (reg) {
			const existing = await reg.pushManager.getSubscription();
			subscribed = !!existing;
		}
	} catch (err) {
		log.warn('Could not read existing push subscription (treating as none)', { error: err });
		subscribed = false;
	}

	return {
		supported: true,
		permission: Notification.permission,
		subscribed,
		enabledOnServer
	};
}

async function subscribe(): Promise<PushSubscriptionResponse> {
	if (!isSupported()) throw new Error('Web Push is not supported in this browser.');

	// 1. Ensure notification permission.
	if (Notification.permission === 'default') {
		const permission = await Notification.requestPermission();
		if (permission !== 'granted') throw new Error('Notification permission denied.');
	} else if (Notification.permission !== 'granted') {
		throw new Error('Notification permission denied.');
	}

	// 2. Fetch VAPID public key.
	const keyResp = await apiService.get<VapidPublicKeyResponse>('/api/push/public-key');
	const publicKey = keyResp?.data?.publicKey;
	if (!publicKey || !keyResp?.data?.enabled) {
		throw new Error('Push notifications are not enabled on this server.');
	}

	// 3. Register service worker + subscribe.
	const registration = await registerSW();
	await navigator.serviceWorker.ready;

	let subscription = await registration.pushManager.getSubscription();
	if (!subscription) {
		// Cast to BufferSource — TypeScript's DOM types expect an ArrayBuffer-backed
		// view but the widened Uint8Array<ArrayBufferLike> return type from
		// lib.es2023 does not unify. Browsers accept either.
		subscription = await registration.pushManager.subscribe({
			userVisibleOnly: true,
			applicationServerKey: urlBase64ToUint8Array(publicKey) as unknown as BufferSource
		});
	}

	// 4. POST to backend.
	const keys = subscription.toJSON().keys || {};
	const payload = {
		endpoint: subscription.endpoint,
		keys: {
			p256dh: (keys as Record<string, string>).p256dh || bufferToBase64Url(subscription.getKey('p256dh')),
			auth: (keys as Record<string, string>).auth || bufferToBase64Url(subscription.getKey('auth'))
		}
	};

	const resp = await apiService.post<PushSubscriptionResponse>('/api/push/subscribe', payload);
	if (!resp?.data) throw new Error('Server rejected the push subscription.');
	return resp.data;
}

async function unsubscribe(): Promise<void> {
	if (!isSupported()) return;
	const registration = await navigator.serviceWorker.getRegistration(SW_SCOPE);
	if (!registration) return;
	const subscription = await registration.pushManager.getSubscription();
	if (!subscription) return;

	try {
		await apiService.delete('/api/push/unsubscribe', {
			body: JSON.stringify({ endpoint: subscription.endpoint }),
			headers: { 'Content-Type': 'application/json' }
		});
	} finally {
		await subscription.unsubscribe();
	}
}

async function sendTest(): Promise<unknown> {
	const resp = await apiService.post('/api/push/test', {});
	return resp?.data;
}

export const pushService = {
	isSupported,
	getPermission,
	requestPermission,
	getStatus,
	subscribe,
	unsubscribe,
	sendTest
};

export default pushService;
