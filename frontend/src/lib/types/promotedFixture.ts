// Types for the Promoted Fixtures admin panel.
// Mirrors DTOs/Fixtures/*.cs on the backend and the SignalR event shapes
// broadcast from ScraperHub (see Constants/SignalRMethods.cs — Fixtures class).

export type PromotedFixtureStatus = 0 | 1 | 2 | 3;

export const PromotedFixtureStatus = {
    Pending: 0 as PromotedFixtureStatus,
    Captured: 1 as PromotedFixtureStatus,
    Failed: 2 as PromotedFixtureStatus,
    Invalidated: 3 as PromotedFixtureStatus
} as const;

export function statusLabel(status: PromotedFixtureStatus): string {
    switch (status) {
        case 0: return 'Pending';
        case 1: return 'Captured';
        case 2: return 'Failed';
        case 3: return 'Invalidated';
        default: return 'Unknown';
    }
}

export function statusColor(status: PromotedFixtureStatus): string {
    switch (status) {
        case 0: return 'bg-yellow-100 text-yellow-700';
        case 1: return 'bg-green-100 text-green-700';
        case 2: return 'bg-red-100 text-red-700';
        case 3: return 'bg-gray-100 text-gray-700';
        default: return 'bg-gray-100 text-gray-700';
    }
}

export interface PromotedFixture {
    id: number;
    boatListingId: number | null;
    extractionCaptureId: number | null;
    extractionReviewId: number | null;
    site: string;
    fixtureName: string;
    sourceUrl: string;
    status: PromotedFixtureStatus;
    htmlSizeBytes: number;
    promotedAt: string;
    promotedByUserId: number | null;
    invalidatedAt: string | null;
    invalidationReason: string | null;
    lastCaptureError: string | null;
    createdAt: string;
    updatedAt: string;
}

// SignalR event payloads — method names:
//   FixturePromotionQueued
//   FixturePromotionComplete
//   FixturePromotionInvalidated
export interface FixturePromotionQueuedEvent {
    promotedFixtureId: number;
    boatListingId: number;
    site: string;
    fixtureName: string;
    queuedAt: string;
}

export interface FixturePromotionCompleteEvent {
    promotedFixtureId: number;
    status: 'captured' | 'failed';
    timestamp: string;
}

export interface FixturePromotionInvalidatedEvent {
    promotedFixtureId: number;
    reason: string;
    timestamp: string;
}
