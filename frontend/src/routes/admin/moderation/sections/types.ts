// Shared types for the moderation page sections.

export interface PendingSubmission {
	id: number;
	type: 'listing' | 'boat';
	title: string;
	make: string;
	model: string;
	submitterName: string;
	submitterId: number;
	submittedDate: string;
	qualityScore: number;
	status: string;
	imageUrl?: string;
	price?: number;
	year?: number;
	length?: number;
	location?: string;
	description?: string;
	submitterApprovedCount?: number;
	submitterRejectedCount?: number;
	// System-discovered boat fields
	sourceMatchId?: number;
	hasDomCapture?: boolean;
	sailboatDataUrl?: string;
	confidenceScore?: number;
	isSystemDiscovered?: boolean;
}

export function getQualityBadgeColor(score: number): string {
	if (score >= 0.7) return 'bg-green-500';
	if (score >= 0.5) return 'bg-yellow-500';
	return 'bg-red-500';
}
