/** Shared types for the admin database page. */

export interface DatabaseStatus {
	mainDatabase: {
		exists: boolean;
		boats: number;
		favorites: number;
		scrapers: number;
		images?: number;
		priceHistory?: number;
	};
	identityDatabase: {
		exists: boolean;
		users: number;
	};
	semanticIntelligence?: {
		analysisResults: number;
		clusters: number;
	};
	alerts?: {
		activePriceAlerts: number;
	};
	scraperActivity?: {
		runsLast24h: number;
		activityLogs: number;
	};
	enrichment?: {
		pending: number;
		completed: number;
	};
	dataQuality?: {
		issues: number;
	};
	analytics?: {
		apiUsageLogs: number;
		searchActivities: number;
	};
	timestamp: string;
}

export interface EnvironmentInfo {
	environment: string;
	isDevelopment: boolean;
	isProduction: boolean;
	destructiveOperationsAllowed: boolean;
	dataStores: {
		pythonServiceConnected: boolean;
		qdrant?: {
			connected: boolean;
			collections?: Record<string, { pointsCount: number; status: string }>;
			totalPoints?: number;
			error?: string;
		};
		redis?: {
			connected: boolean;
			keysCount?: number;
			usedMemory?: string;
			version?: string;
			error?: string;
		};
		error?: string;
	};
	timestamp: string;
}

export interface VerifyCleanResult {
	isClean: boolean;
	timestamp: string;
	redisKeyCount: number;
	qdrantCollectionCount: number;
	qdrantTotalPoints: number;
	sqlBoats: number;
	sqlScrapers: number;
	sqlFavorites: number;
	sqlUsers: number;
	nonEmptyReasons: string[];
}

export interface ResetComponentResult {
	success: boolean;
	message?: string;
	error?: string;
}
