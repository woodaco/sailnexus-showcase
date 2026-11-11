// Types for extraction review moderation system

export type ReviewStatus = 'Pending' | 'Approved' | 'Rejected' | 'NeedsEdit' | 'AutoApproved';

export interface ExtractionReviewListItem {
    id: number;
    extractionCaptureId: number;
    sourceUrl: string;
    domain: string;
    status: ReviewStatus;
    autoApproved: boolean;
    qualityScore: number;
    qualityLevel: string;
    fieldsEditedCount: number;
    createdAt: string;
    reviewedAt: string | null;
    reviewedByUserName: string | null;
    hasVisualCapture: boolean;
    boatListingId: number | null;
    /** True if this review's approval produced an active promoted fixture. */
    hasPromotedFixture?: boolean;
    /** Active PromotedFixture row id, if any. */
    promotedFixtureId?: number | null;
}

export interface ExtractionReview {
    id: number;
    extractionCaptureId: number;
    boatListingId: number | null;
    status: ReviewStatus;
    reviewedAt: string | null;
    reviewedByUserId: number | null;
    reviewedByUserName: string | null;
    reviewNotes: string | null;
    autoApproved: boolean;
    qualityScore: number;
    qualityLevel: string;
    fieldCorrections: FieldCorrection[];
    flaggedFields: FlaggedField[];
    fieldsEditedCount: number;
    createdAt: string;
    updatedAt: string;
    extractionCapture: ExtractionCaptureMinimal | null;
    domReplayCapture: DomReplayCapture | null;
    hasPromotedFixture?: boolean;
    promotedFixtureId?: number | null;
}

export interface ExtractionCaptureMinimal {
    id: number;
    sourceUrl: string;
    domain: string;
    extractionSuccess: boolean;
    qualityScore: number;
    qualityLevel: string;
    extractedDataJson: string | null;
    capturedAt: string;
}

export interface FieldCorrection {
    fieldName: string;
    originalValue: string | null;
    newValue: string | null;
    editedAt: string;
    reason: string | null;
}

export interface FlaggedField {
    fieldName: string;
    reason: string;
    confidence: number;
}

export interface DomReplayCapture {
    id: number;
    extractionCaptureId: number;
    fullHtmlBase64: string;
    computedStylesBase64: string | null;
    viewportWidth: number;
    viewportHeight: number;
    scrollPositionJson: string | null;
    screenshotBase64: string | null;
    thumbnailBase64: string | null;
    compressionType: string;
    originalSize: number;
    compressedSize: number;
    pageTitle: string | null;
    userAgent: string | null;
    capturedAt: string;
    extractedElements: ExtractedElement[];
}

export interface DomReplayCaptureMinimal {
    id: number;
    extractionCaptureId: number;
    viewportWidth: number;
    viewportHeight: number;
    compressionType: string;
    originalSize: number;
    compressedSize: number;
    pageTitle: string | null;
    capturedAt: string;
    extractedElementCount: number;
    hasScreenshot: boolean;
    hasThumbnail: boolean;
}

export interface ExtractedElement {
    id: number;
    domReplayCaptureId: number;
    xpath: string;
    cssSelector: string | null;
    elementId: string | null;
    boundingBox?: BoundingBox | null;
    fieldName: string;
    extractedValue: string | null;
    confidence: number;
    innerHtml: string | null;
    outerHtml: string | null;
    textContent: string | null;
    extractedAtStage: string;
    stepNumber: number;
    isFlagged: boolean;
    flagReason: string | null;
    wasCorrected: boolean;
    correctedValue: string | null;
}

export interface BoundingBox {
    x: number;
    y: number;
    width: number;
    height: number;
}

export interface ExtractionReviewFilter {
    status?: ReviewStatus;
    qualityLevel?: string;
    domain?: string;
    fromDate?: string;
    toDate?: string;
    page?: number;
    pageSize?: number;
    sortBy?: string;
    sortDescending?: boolean;
}

export interface ExtractionReviewStats {
    totalPending: number;
    totalApproved: number;
    totalRejected: number;
    totalAutoApproved: number;
    totalNeedsEdit: number;
    averageQualityScore: number;
    byQualityLevel: Record<string, number>;
    byDomain: Record<string, number>;
    todayReviewed: number;
    thisWeekReviewed: number;
}

export interface ApproveExtractionRequest {
    reviewNotes?: string;
    fieldCorrections?: FieldCorrection[];
    /** When true, the approved scrape is also promoted into the fixture library. */
    promoteToFixture?: boolean;
}

export interface RejectExtractionRequest {
    reviewNotes: string;
    rejectionCategory?: string;
    affectedFields?: string[];
}

// Rejection reason categories for structured feedback
export type RejectionCategory =
    | 'wrong_field_value'
    | 'wrong_element'
    | 'missing_data'
    | 'duplicate_listing'
    | 'not_a_listing'
    | 'parsing_error'
    | 'wrong_currency'
    | 'low_quality_data';

export interface EditExtractionRequest {
    fieldCorrections: FieldCorrection[];
}

// Helper functions
export function getStatusColor(status: ReviewStatus): string {
    switch (status) {
        case 'Pending': return 'text-yellow-600';
        case 'Approved': return 'text-green-600';
        case 'AutoApproved': return 'text-green-500';
        case 'Rejected': return 'text-red-600';
        case 'NeedsEdit': return 'text-orange-600';
        default: return 'text-gray-600';
    }
}

export function getStatusBgColor(status: ReviewStatus): string {
    switch (status) {
        case 'Pending': return 'bg-yellow-100';
        case 'Approved': return 'bg-green-100';
        case 'AutoApproved': return 'bg-green-50';
        case 'Rejected': return 'bg-red-100';
        case 'NeedsEdit': return 'bg-orange-100';
        default: return 'bg-gray-100';
    }
}

export function formatReviewStatus(status: ReviewStatus): string {
    switch (status) {
        case 'Pending': return 'Pending Review';
        case 'Approved': return 'Approved';
        case 'AutoApproved': return 'Auto-Approved';
        case 'Rejected': return 'Rejected';
        case 'NeedsEdit': return 'Needs Editing';
        default: return status;
    }
}
