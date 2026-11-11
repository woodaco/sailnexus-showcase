/**
 * CSV export helpers for the Alerts page.
 * Two-section CSV: subscriptions + match history.
 */
import type { AlertSubscription } from '$lib/services/apiService';
import { notificationManagementStore } from '$lib/stores/notificationManagementStore.svelte';

export function formatCsvCell(value: unknown): string {
    if (value === null || value === undefined) return '';
    const str = typeof value === 'string' ? value : String(value);
    return `"${str.replace(/"/g, '""')}"`;
}

export interface AlertExportResult {
    subscriptionRowCount: number;
    historyRowCount: number;
}

/**
 * Build & download the subscriptions/history CSV.
 * Returns row counts so the caller can drive the toast text.
 * Returns null when both sections are empty (caller shows "Nothing to export").
 */
export function exportAlertSubscriptionsCsv(
    allAlerts: AlertSubscription[]
): AlertExportResult | null {
    const subHeaders = ['Alert Name', 'Kind', 'Status', 'Match Count', 'Last Matched', 'Created'];
    const subRows = allAlerts.map((alert) => {
        const isPaused = alert.pausedUntil && new Date(alert.pausedUntil).getTime() > Date.now();
        return [
            alert.name || alert.kindLabel || '',
            alert.kindLabel,
            isPaused ? 'Paused' : 'Active',
            alert.matchCount,
            alert.lastMatchedAt ? new Date(alert.lastMatchedAt).toLocaleDateString() : '',
            alert.createdAt ? new Date(alert.createdAt).toLocaleDateString() : ''
        ];
    });

    const history = notificationManagementStore.alertHistory ?? [];
    const historyHeaders = [
        'Alert Name',
        'Triggered At',
        'Reason',
        'Matching Boats',
        'Boat IDs',
        'Price Drop',
        'Price Drop %',
        'Notification Sent',
        'Channels'
    ];
    const historyRows = history.map((h) => [
        h.alertName || '',
        h.triggeredAt ? new Date(h.triggeredAt).toLocaleString() : '',
        h.triggerReason || '',
        h.matchingBoatCount ?? 0,
        (h.matchingBoatIds ?? []).join(' '),
        h.priceDropAmount != null ? h.priceDropAmount : '',
        h.priceDropPercentage != null ? h.priceDropPercentage : '',
        h.notificationSent ? 'yes' : 'no',
        (h.notificationChannels ?? []).join(' ')
    ]);

    if (subRows.length === 0 && historyRows.length === 0) {
        return null;
    }

    const sections: string[] = [];
    sections.push('# Alert Subscriptions');
    sections.push(subHeaders.map(formatCsvCell).join(','));
    for (const row of subRows) {
        sections.push(row.map(formatCsvCell).join(','));
    }
    sections.push('');
    sections.push('# Match History');
    sections.push(historyHeaders.map(formatCsvCell).join(','));
    if (historyRows.length === 0) {
        sections.push(
            formatCsvCell(
                'No trigger history available — match history will populate as your alerts fire.'
            )
        );
    } else {
        for (const row of historyRows) {
            sections.push(row.map(formatCsvCell).join(','));
        }
    }

    const csvContent = sections.join('\n');
    const blob = new Blob([csvContent], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `alert-subscriptions-${new Date().toISOString().split('T')[0]}.csv`;
    a.click();
    URL.revokeObjectURL(url);

    return { subscriptionRowCount: subRows.length, historyRowCount: historyRows.length };
}
