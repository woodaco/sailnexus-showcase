export interface ActivityLogEntry {
	id: string;
	scraperRunId: number;
	scraperConfigurationId: number;
	timestamp: string;
	phase: string;
	phaseDisplayName: string | null;
	subPhase: string | null;
	subPhaseDisplayName: string | null;
	progressPercentage: number;
	phaseProgress: number;
	itemsFound: number;
	itemsProcessed: number;
	itemsSuccessful: number;
	itemsFailed: number;
	currentUrl: string | null;
	currentAction: string | null;
	currentElement: string | null;
	phaseElapsedMs: number;
	estimatedRemainingMs: number | null;
	totalElapsedMs: number;
	averageQualityScore: number;
	extractionConfidence: number;
	pagesLoaded: number;
	bytesDownloaded: number;
	requestsMade: number;
	errorsEncountered: number;
}
