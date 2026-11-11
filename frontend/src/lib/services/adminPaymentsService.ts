import { apiService } from '$lib/services/apiService';

export interface PaymentsStatus {
	configured: boolean;
	mode: 'live' | 'test' | 'disabled';
}

export interface AdminInvoice {
	id: string;
	number?: string | null;
	customerEmail?: string | null;
	status: string;
	amountDueCents: number;
	amountPaidCents: number;
	currency?: string | null;
	created: string;
	paidAt?: string | null;
	hostedInvoiceUrl?: string | null;
	invoicePdf?: string | null;
	attemptCount: number;
}

export interface AdminFailedCharge {
	id: string;
	customerEmail?: string | null;
	amountCents: number;
	currency?: string | null;
	created: string;
	failureCode?: string | null;
	failureMessage?: string | null;
	paymentIntentId?: string | null;
	receiptUrl?: string | null;
}

const BASE = '/api/admin/payments';

export async function getPaymentsStatus(): Promise<PaymentsStatus> {
	const response = await apiService.get<PaymentsStatus>(`${BASE}/status`);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to load payments status');
	}
	return response.data;
}

export async function listInvoices(opts?: {
	status?: string;
	limit?: number;
}): Promise<AdminInvoice[]> {
	const query = new URLSearchParams();
	if (opts?.status) query.set('status', opts.status);
	if (opts?.limit) query.set('limit', String(opts.limit));
	const url = query.toString() ? `${BASE}/invoices?${query.toString()}` : `${BASE}/invoices`;
	const response = await apiService.get<AdminInvoice[]>(url);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to load invoices');
	}
	return response.data;
}

export async function listFailedCharges(limit?: number): Promise<AdminFailedCharge[]> {
	const url = limit ? `${BASE}/failed?limit=${limit}` : `${BASE}/failed`;
	const response = await apiService.get<AdminFailedCharge[]>(url);
	if (!response.success || !response.data) {
		throw new Error(response.error || 'Failed to load failed charges');
	}
	return response.data;
}

export function formatMoney(cents: number, currency?: string | null): string {
	const cur = (currency || 'usd').toUpperCase();
	try {
		return new Intl.NumberFormat('en-US', {
			style: 'currency',
			currency: cur
		}).format(cents / 100);
	} catch {
		return `${cur} ${(cents / 100).toFixed(2)}`;
	}
}
