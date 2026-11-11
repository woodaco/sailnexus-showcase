import * as signalR from '@microsoft/signalr';
import { logger } from '$lib/utils/logger';
import { authStore } from '$lib/stores/authStore.svelte';
import { notifications } from '$lib/stores/toastStore.svelte';
import { boatStore } from '$lib/stores/boatStore.svelte';
import { scraperStore } from '$lib/stores/scraperStore.svelte';
import { notificationStore } from '$lib/stores/notificationStore.svelte';
import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
import { config } from '../config';
import { ScraperHubMethods, NotificationHubMethods, PriceUpdateHubMethods, RecommendationHubMethods, SchedulingHubMethods, SemanticIntelligenceHubMethods, AtlasHubMethods, AIAnalysisHubMethods, WindowEvents } from '$lib/constants/signalr';
import type { AIAnalysisStore, ComponentKey } from '$lib/components/ai/AIAnalysisStore.svelte';
import { atlasStore } from '../stores/atlasStore.svelte';
import * as modelLabStore from '../stores/modelLabStore.svelte';
import type { JobStatusUpdate, ConflictNotification, ScheduledJob } from '../types/scheduling';
import { JobStatus, ConflictSeverity } from '../types/scheduling';
import type {
	ScraperStatusDetails,
	PythonScrapingStartedEvent,
	PythonScrapingCompletedEvent,
	PythonScrapingProgressEvent,
	PythonScrapingErrorEvent,
	ScrapingStatusUpdateEvent,
	DetailedScrapingProgressEvent,
	ExtractionCaptureCreatedEvent,
	ScraperRunResultEvent,
	SemanticAnalysisStartedEvent,
	SemanticAnalysisProgressEvent,
	SemanticAnalysisCompletedEvent,
	MarketIntelligenceGeneratedEvent,
	MarketTrendDetectedEvent,
	RecommendationsUpdatedEvent,
	LearningEventOccurredEvent,
	LearningOptimizationCompletedEvent,
	InsightGeneratedEvent,
	SemanticSystemHealthUpdateEvent,
	LlmServerMetricsUpdateEvent,
	LlmServersConfigChangedEvent,
	InAppNotification,
	PriceAlertTriggeredEvent,
	ScheduleOptimizationResultEvent,
	ConflictResolvedEvent,
	NewBoatListingEvent,
	PriceUpdateEvent,
	StaleRunsCleanedUpEvent,
	ScrapingLogEntry,
	ScrapingDataSummary,
	PythonServiceLogPayload,
	ScrapingProgress as ScrapingProgressType,
	WorkerMetricsPayload,
	AnalyticsPayload,
	DashboardPayload
} from '../types/signalr';
import type { ScraperConfiguration } from '../types/scraper';

// Hub type interfaces (ScraperHubEvents, ScraperHubMethods, NotificationHubEvents,
// NotificationHubMethods, PriceUpdateHubEvents, PriceUpdateHubMethods, SchedulingHubEvents,
// SchedulingHubMethods, RecommendationHubEvents, RecommendationHubMethods) are available
// from '$lib/types/signalr' for type-safe event handler signatures in consuming components.

/**
 * Coerce a typed event payload into the loose `Record<string, unknown>`
 * shape the in-app notification store accepts for its opaque `data` blob.
 * The runtime value is unchanged — this is purely a TS bridge across the
 * named-properties → index-signature boundary.
 */
function asRecord(value: object): Record<string, unknown> {
	return value as Record<string, unknown>;
}

const SCRAPER_STATUS_MAP: Record<string, string> = {
	'started': 'Running', 'running': 'Running', 'Running': 'Running',
	'completed': 'Idle', 'Completed': 'Idle', 'Success': 'Idle',
	'failed': 'Error', 'Failed': 'Error', 'blocked': 'Error',
	'error': 'Error', 'Error': 'Error',
	'idle': 'Idle', 'Idle': 'Idle',
	'cancelled': 'Idle', 'Cancelled': 'Idle'
};

const log = logger.scoped('SignalRService');

class SignalRService {
	public scraperConnection: signalR.HubConnection | null = null;
	public notificationConnection: signalR.HubConnection | null = null;
	private priceUpdateConnection: signalR.HubConnection | null = null;
	private schedulingConnection: signalR.HubConnection | null = null;
	public recommendationConnection: signalR.HubConnection | null = null;
	public semanticIntelligenceConnection: signalR.HubConnection | null = null;
	private isStarted = $state(false);
	private reconnecting = $state(false);
	private isInitialized = false;

	// Per-boat AI analysis stores. The detail page registers itself on
	// mount and unregisters on cleanup so the SignalR handlers below
	// route ComponentCompleted events to the correct store instance.
	private aiAnalysisStores = new Map<number, AIAnalysisStore>();

	registerAIAnalysisStore(boatId: number, store: AIAnalysisStore): void {
		this.aiAnalysisStores.set(boatId, store);
	}

	unregisterAIAnalysisStore(boatId: number): void {
		this.aiAnalysisStores.delete(boatId);
	}

	private routeAIAnalysisEvent(boatId: number, action: (store: AIAnalysisStore) => void): void {
		const store = this.aiAnalysisStores.get(boatId);
		if (store) action(store);
	}
	private lastUsedToken: string | null = null;
	private keepaliveInterval: ReturnType<typeof setInterval> | null = null;
	private tokenCheckInterval: ReturnType<typeof setInterval> | null = null;
	private reconnectAfterCloseInterval: ReturnType<typeof setInterval> | null = null;
	private recoveryPromise: Promise<void> | null = null;
	// Track whether we WERE connected (so we know to auto-recover after onclose)
	private wasConnected = false;
	// Throttle progress toasts to avoid flooding (500 items = 500 toasts)
	private lastProgressToast = 0;

	// Track connection states to prevent duplicate notifications
	private connectionStates = {
		scraper: 'disconnected' as 'disconnected' | 'connected' | 'reconnecting',
		notification: 'disconnected' as 'disconnected' | 'connected' | 'reconnecting',
		priceUpdate: 'disconnected' as 'disconnected' | 'connected' | 'reconnecting',
		scheduling: 'disconnected' as 'disconnected' | 'connected' | 'reconnecting',
		recommendation: 'disconnected' as 'disconnected' | 'connected' | 'reconnecting',
		semanticIntelligence: 'disconnected' as 'disconnected' | 'connected' | 'reconnecting'
	};
	private hasShownReconnectingToast = false;
	private hasShownDisconnectedToast = false;

	constructor() {
		// Only initialize once
		if (!this.isInitialized) {
			this.initializeConnections();
			this.isInitialized = true;
		}
	}

	// Public getter for connection status
	get connectionStarted(): boolean {
		return this.isStarted;
	}

	private initializeConnections() {
		// Only initialize on client side (browser)
		if (typeof window === 'undefined') {
			return;
		}

		// Stop any existing connections that might be in Connecting/Reconnecting state
		// before replacing them (prevents leaked connections during recovery rebuilds)
		const oldConnections = [
			this.scraperConnection, this.notificationConnection,
			this.priceUpdateConnection, this.schedulingConnection,
			this.recommendationConnection, this.semanticIntelligenceConnection
		];
		for (const conn of oldConnections) {
			if (conn && conn.state !== signalR.HubConnectionState.Disconnected) {
				conn.stop().catch((err) => log.debug('Stale connection stop failed during reconnect', { error: err }));
			}
		}

		this.scraperConnection = this.createHubConnection('scraperHub');
		this.notificationConnection = this.createHubConnection('notificationHub');
		this.priceUpdateConnection = this.createHubConnection('priceUpdateHub');
		this.schedulingConnection = this.createHubConnection('schedulingHub');
		this.recommendationConnection = this.createHubConnection('recommendationHub');
		this.semanticIntelligenceConnection = this.createHubConnection('semanticIntelligenceHub');
		this.registerEventHandlers();
	}

	private createHubConnection = (hubName: string) => {
		// Use window.location.origin if apiUrl is empty (relative URLs)
		// This ensures SignalR gets a full URL that goes through Vite proxy
		let baseUrl = config.apiUrl;
		
		// If apiUrl is empty or not set, use current origin (for Vite proxy)
		if (!baseUrl || baseUrl.trim() === '') {
			if (typeof window !== 'undefined') {
				baseUrl = window.location.origin;
			} else {
				// Fallback for SSR (shouldn't happen, but just in case)
				baseUrl = 'http://localhost:3456';
			}
		}
		
		const hubUrl = `${baseUrl}/${hubName}`;

		const connection = new signalR.HubConnectionBuilder()
			.withUrl(hubUrl, {
				accessTokenFactory: () => authStore.token || '',
				// Let SignalR negotiate the best transport (WebSockets preferred)
				transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.ServerSentEvents | signalR.HttpTransportType.LongPolling,
				// Connection timeout - allow enough time for transport negotiation
				timeout: 15000,
				withCredentials: false
			})
			// Mobile-tuned progressive backoff: immediate, 2s, 10s, 30s.
			// Beyond this, startReconnectAfterClose() handles long-tail recovery
			// every 10s so we still survive multi-minute LTE/Wi-Fi handoff drops.
			.withAutomaticReconnect([0, 2000, 10000, 30000])
			.configureLogging(signalR.LogLevel.Critical) // Only critical errors
			.build();

		// Mobile-friendly heartbeat: ping every 30s (default 15s is too aggressive
		// on LTE/3G — burns radio battery and triggers carrier NAT timeouts faster
		// than necessary). Server timeout 60s gives the keepalive room to miss one
		// beat before declaring the connection dead.
		connection.serverTimeoutInMilliseconds = 60000;
		connection.keepAliveIntervalInMilliseconds = 30000;

		return connection;
	};

	private registerEventHandlers = () => {
		const registerCommonHandlers = (connection: signalR.HubConnection, hubName: string) => {
			connection.onreconnecting((error) => {
				// SignalR reconnecting
				this.connectionStates[hubName as keyof typeof this.connectionStates] = 'reconnecting';
				this.reconnecting = true;
				
				// Only show toast if we haven't already shown one for reconnecting
				if (!this.hasShownReconnectingToast) {
					this.hasShownReconnectingToast = true;
					this.hasShownDisconnectedToast = false; // Reset disconnected flag
					try {
						if (notifications && typeof notifications.add === 'function') {
							notifications.add({
								type: 'warning',
								title: 'Connection Lost',
								message: 'Attempting to reconnect to real-time updates...'
							});
						}
					} catch (error) {
						// Failed to add reconnecting notification
					}
				}
			});

			connection.onreconnected((connectionId) => {
				// SignalR reconnected successfully
				this.connectionStates[hubName as keyof typeof this.connectionStates] = 'connected';

				// Re-join SignalR groups after reconnection
				if (hubName === 'scraper' && connection.state === signalR.HubConnectionState.Connected) {
					connection.invoke('JoinMonitoringGroup').catch((err) => log.error('JoinMonitoringGroup failed after reconnect', { error: err }));
					// LlmMonitoring removed — live LLM activity now flows over the dedicated LlmActivityHub
					// (see llmActivityStore.svelte.ts). This file no longer manages the LLM connection.
				}

				// Show reconnected when critical hubs are back (scraper + notification)
				// Don't wait for ALL 6 hubs — one non-critical hub failing shouldn't
				// leave the user stuck in perpetual "reconnecting" state
				const criticalHubsConnected =
					this.connectionStates.scraper === 'connected' &&
					this.connectionStates.notification === 'connected';
				if (criticalHubsConnected && this.hasShownReconnectingToast) {
					this.reconnecting = false;
					this.hasShownReconnectingToast = false; // Reset flag
					try {
						if (notifications && typeof notifications.add === 'function') {
							notifications.add({
								type: 'success',
								title: 'Reconnected',
								message: 'Real-time updates restored.'
							});
						}
					} catch {
						// Failed to add reconnected notification
					}
				}
			});

			connection.onclose((error) => {
				// SignalR connection closed (automatic reconnection exhausted)
				this.connectionStates[hubName as keyof typeof this.connectionStates] = 'disconnected';
				this.reconnecting = false;

				// Only show disconnected toast once if there's an error and we haven't shown it yet
				if (error && !this.hasShownDisconnectedToast) {
					this.hasShownDisconnectedToast = true;
					this.hasShownReconnectingToast = false; // Reset reconnecting flag
					try {
						if (notifications && typeof notifications.add === 'function') {
							notifications.add({
								type: 'error',
								title: 'Connection Lost',
								message: 'Lost connection to the server. Attempting to reconnect...'
							});
						}
					} catch {
						// Notification display failed silently
					}
				}

				const allDisconnected = Object.values(this.connectionStates).every(state => state === 'disconnected');
				if (allDisconnected) {
					this.isStarted = false;

					// If we were previously connected, start periodic recovery attempts
					// This handles the case where SignalR's built-in reconnection exhausted
					// its retries (~5 min) but the server is actually still reachable.
					// Don't gate on canConnect() — attemptRecovery() handles token refresh internally
					if (this.wasConnected) {
						this.startReconnectAfterClose();
					}
				}
			});
		};

		if (this.scraperConnection) {
			registerCommonHandlers(this.scraperConnection, 'scraper');
			// Enhanced scraper status update with details from Python service
			this.scraperConnection.on(ScraperHubMethods.ReceiveScraperStatusUpdate, (scraperId: string, status: string, details?: ScraperStatusDetails) => {
				try {

					// Map Python service statuses to frontend statuses
					const mappedStatus = SCRAPER_STATUS_MAP[status] || status;
					const validStatuses = ['Idle', 'Running', 'Paused', 'Error', 'Disabled'] as const;
					type ValidStatus = typeof validStatuses[number];
					const scraperStatus: ValidStatus = (validStatuses as readonly string[]).includes(mappedStatus) ? mappedStatus as ValidStatus : 'Error';

					if (scraperStore && typeof scraperStore.updateScraperStatus === 'function') {
						scraperStore.updateScraperStatus(scraperId, scraperStatus);
					}

					// Get scraper name from multiple sources (prioritized)
					const getScraperName = (): string => {
						// 1. Check details.scraperName (new backend payload)
						if (details?.scraperName) return details.scraperName;
						// 2. Check details.config_name (legacy/Python)
						if (details?.config_name) return details.config_name;
						// 3. Look up from scraperStore
						if (scraperStore?.scrapers) {
							const scraper = scraperStore.scrapers.find(
								(s: ScraperConfiguration) => s.id?.toString() === scraperId
							);
							if (scraper?.name) return scraper.name;
						}
						// 4. Fallback to scraperId
						return `Scraper ${scraperId}`;
					};
					const scraperName = getScraperName();

					// Show notification for status changes and add to in-app notifications
					if (notifications && typeof notifications.add === 'function') {
						let message = '';
						let type: 'info' | 'success' | 'error' | 'warning' = 'info';
						let severity = 'Low';

						if (status === 'started') {
							message = `${scraperName} started scraping${details?.target_url ? ` on ${details.target_url}` : ''}`;
							type = 'info';
							severity = 'Medium';
						} else if (status === 'completed') {
							const itemsProcessed = details?.items_processed || 0;
							message = `${scraperName} completed. Processed ${itemsProcessed} items.`;
							type = 'success';
							severity = 'Medium';
						} else if (status === 'failed') {
							message = `${scraperName} failed: ${details?.error || 'Unknown error'}`;
							type = 'error';
							severity = 'High';
						} else if (status === 'blocked') {
							message = `${scraperName} blocked: ${details?.block_type || 'Unknown block type'}`;
							type = 'warning';
							severity = 'High';
						} else {
							const statusMessages: Record<string, string> = {
								'Running': `${scraperName} is running`,
								'Idle': `${scraperName} completed`,
								'Error': `${scraperName} failed`,
								'Paused': `${scraperName} paused`
							};
							message = statusMessages[mappedStatus] || `${scraperName}: ${status}`;
							type = mappedStatus === 'Error' ? 'error' : mappedStatus === 'Running' ? 'info' : 'success';
							severity = mappedStatus === 'Error' ? 'High' : 'Medium';
						}
						
						notifications.add({
							type,
							title: scraperName,
							message,
							duration: status === 'failed' || status === 'blocked' ? 8000 : 4000
						});

						// Add to in-app notification store for comprehensive tracking
						if (notificationStore && typeof notificationStore.add === 'function') {
							notificationStore.add({
								id: crypto.randomUUID(),
								userId: authStore.user?.id ?? 'anonymous',
								type: 'scraper_status',
								severity,
								title: scraperName,
								message,
								createdAt: new Date().toISOString(),
								isRead: false,
								category: 'Scraper Operations',
								icon: '🤖',
								data: { scraperId, status, details, scraperName }
							});
						}
					}
				} catch {
					// Error handling scraper status update silently
				}
			});

			// Handle scraper progress updates from Python service
			this.scraperConnection.on(ScraperHubMethods.ReceiveScraperProgress, (scraperId: string, progress: ScrapingProgressType) => {
				try {
					
					// Emit custom event for progress monitoring components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.scraperProgress, {
							detail: { scraperId, progress }
						}));
					}
					
					// Show progress notification for major stages
					const majorStages = ['browser_launch', 'navigation', 'extraction'];
					if (majorStages.includes(progress.stage)) {
						if (notifications && typeof notifications.add === 'function') {
							const stageMessages: Record<string, string> = {
								'browser_launch': 'Launching browser...',
								'navigation': `Navigating to ${progress.current_url || 'target'}...`,
								'extraction': `Extracting data (${progress.items_processed || 0} items)...`
							};
							
							notifications.add({
								type: 'info',
								title: `Scraper ${scraperId}`,
								message: stageMessages[progress.stage] || `Stage: ${progress.stage}`,
								duration: 2000
							});
						}
					}
				} catch {
					// Error handling scraper progress silently
				}
			});

			// Handle scraper log entries from Python service
			this.scraperConnection.on(ScraperHubMethods.ReceiveScraperLog, (scraperId: string, logEntry: ScrapingLogEntry) => {
				try {
					
					// Emit custom event for log viewer components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.scraperLog, {
							detail: { scraperId, logEntry }
						}));
					}
					
					if (logEntry.level === 'ERROR' || logEntry.level === 'CRITICAL') {
						if (notifications && typeof notifications.add === 'function') {
							notifications.add({
								type: 'error',
								title: `Scraper ${scraperId} Error`,
								message: logEntry.message || 'An error occurred',
								duration: 6000
							});
						}
					}
				} catch {
					// Error handling scraper log silently
				}
			});

			// Handle scraped data notifications from Python service
			this.scraperConnection.on(ScraperHubMethods.ReceiveScraperData, (scraperId: string, dataSummary: ScrapingDataSummary) => {
				try {
					
					// Emit custom event for data monitoring components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.scraperData, {
							detail: { scraperId, dataSummary }
						}));
					}
					
					if (notifications && typeof notifications.add === 'function') {
						const count = dataSummary.data_count || 0;
						const dataType = dataSummary.data_type || 'items';
						
						notifications.add({
							type: 'success',
							title: `Scraper ${scraperId}`,
							message: `Extracted ${count} ${dataType}`,
							duration: 3000
						});
					}
				} catch {
					// Error handling scraper data silently
				}
			});
			
			this.scraperConnection.on(ScraperHubMethods.ReceiveScraperRunComplete, (scraperId: string, result: ScraperRunResultEvent) => {
				try {
					if (scraperStore && typeof scraperStore.updateScraperResults === 'function') {
						scraperStore.updateScraperResults(scraperId, {
							scraperConfigurationId: parseInt(scraperId, 10),
							scraperName: '',
							success: result.success,
							itemsAdded: result.itemsAdded ?? 0,
							itemsUpdated: result.itemsUpdated ?? 0,
							itemsErrored: result.errorCount ?? 0,
							duration: result.duration ? `PT${result.duration}S` : 'PT0S',
							errors: []
						});
					}

					if (notifications && typeof notifications.add === 'function') {
						const message = result.success
							? `Found ${result.itemsFound ?? 0} items, added ${result.itemsAdded ?? 0}, updated ${result.itemsUpdated ?? 0}`
							: 'Scraper failed to complete';

						notifications.add({
							type: result.success ? 'success' : 'error',
							title: 'Scraper Completed',
							message,
							duration: 6000
						});
					}
				} catch (err) {
					log.debug('Error handling scraper run completion', { error: err });
				}
			});

			// Python service specific events - ScrapingStarted is the canonical event
			// Note: Removed duplicate 'scrapingstarted' (lowercase) handler that was causing
			// "[object Object]" display issues. All scraper started events use 'ScrapingStarted'.
			this.scraperConnection.on(ScraperHubMethods.ScrapingStarted, (data: PythonScrapingStartedEvent) => {
				try {
					
					if (data.pythonService) {
						if (scraperStore && typeof scraperStore.updateScraperStatus === 'function') {
							scraperStore.updateScraperStatus(data.scraperId.toString(), 'Running');
						}
						
						// Initialize progress tracking for this run
						if (scraperStore && typeof scraperStore.updateScraperProgress === 'function') {
							scraperStore.updateScraperProgress(data.runId?.toString() || '', {
								runId: data.runId?.toString() || '',
								scraperId: data.scraperId?.toString() || '',
								scraperName: data.scraperName || '',
								stage: 'Starting',
								itemsScraped: 0,
								currentUrl: data.targetUrl || '',
								progress: 0,
								startTime: new Date(),
								lastUpdate: new Date()
							});
						}

						if (notifications && typeof notifications.add === 'function') {
							notifications.add({
								type: 'info',
								title: data.scraperName || 'Scraper Started',
								message: `Started scraping${data.targetUrl ? ` ${data.targetUrl}` : ''} (Run #${data.runId})`,
								duration: 3000
							});
						}
					}
				} catch {
					// Error handling Python scraping started silently
				}
			});

			this.scraperConnection.on(ScraperHubMethods.ScrapingCompleted, (data: PythonScrapingCompletedEvent) => {
				try {
					if (data.pythonService) {
						const scraperName = data.scraperName || `Scraper ${data.scraperId}`;

						if (scraperStore && typeof scraperStore.updateScraperStatus === 'function') {
							scraperStore.updateScraperStatus(data.scraperId.toString(), 'Idle');
						}

						if (scraperStore && typeof scraperStore.clearScraperProgress === 'function') {
							scraperStore.clearScraperProgress(data.runId?.toString() || '');
						}

						if (scraperStore && typeof scraperStore.updateScraperResults === 'function') {
							scraperStore.updateScraperResults(data.scraperId.toString(), {
								scraperConfigurationId: data.scraperId,
								scraperName: '',
								success: data.success,
								itemsAdded: data.newListings || 0,
								itemsUpdated: data.updatedListings || 0,
								itemsErrored: data.errors || 0,
								duration: 'PT0S',
								errors: []
							});
						}

						if (notifications && typeof notifications.add === 'function') {
							const message = data.success
								? `Completed: ${data.newListings || 0} new, ${data.updatedListings || 0} updated`
								: `Failed with ${data.errors || 0} errors`;

							notifications.add({
								type: data.success ? 'success' : 'error',
								title: scraperName,
								message,
								duration: 6000
							});
						}
					}
				} catch {
					// Error handling Python scraping completed silently
				}
			});

			// ScrapingStatusUpdate handler - broadcast by ScraperStreamConsumerService
			// when it processes status events from the Python scraper's Redis Streams output
			this.scraperConnection.on(ScraperHubMethods.ScrapingStatusUpdate, (data: ScrapingStatusUpdateEvent) => {
				try {
					const scraperId = data.scraperId?.toString();
					const runId = data.runId?.toString();
					const status = data.status;
					const message = data.message;
					const scraperName = data.scraperName || `Scraper ${scraperId}`;

					// Map status strings to valid scraper statuses
					const mappedStatus = SCRAPER_STATUS_MAP[status as string] || status || 'Running';

					if (scraperStore && typeof scraperStore.updateScraperStatus === 'function' && scraperId) {
						scraperStore.updateScraperStatus(scraperId, mappedStatus as 'Idle' | 'Running' | 'Paused' | 'Error' | 'Disabled');
					}

					if (scraperStore && typeof scraperStore.updateScraperProgress === 'function' && runId) {
						scraperStore.updateScraperProgress(runId, {
							runId,
							scraperId,
							scraperName,
							stage: message || status,
							itemsScraped: data.itemsScraped || 0,
							currentUrl: data.currentUrl || '',
							progress: data.progress || 0
						});
					}

					// Emit custom event for UI components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.scrapingStatusUpdate, { detail: data }));
					}

					if (notifications && typeof notifications.add === 'function') {
						const notificationType = mappedStatus === 'Error' ? 'error' :
							mappedStatus === 'Running' ? 'info' : 'success';

						notifications.add({
							type: notificationType,
							title: scraperName,
							message: message || `Status: ${mappedStatus}`,
							duration: 3000
						});
					}
				} catch {
					// Error handling ScrapingStatusUpdate silently
				}
			});

			// Comprehensive ScrapingProgress handler with per-item notifications
			this.scraperConnection.on(ScraperHubMethods.ScrapingProgress, (data: PythonScrapingProgressEvent) => {
				try {
					const scraperName = data.scraperName || `Scraper ${data.scraperId}`;
					const runId = data.runId?.toString() || '';
					const scraperId = data.scraperId?.toString() || '';

					// Update scraper store with progress if method exists
					if (scraperStore && typeof scraperStore.updateScraperProgress === 'function') {
						scraperStore.updateScraperProgress(runId, {
							runId,
							scraperId,
							scraperName,
							stage: data.stage,
							itemsScraped: data.itemsScraped || 0,
							currentUrl: data.currentUrl || '',
							progress: data.progress || 0,
							startTime: data.startTime ? new Date(data.startTime) : new Date(),
							lastUpdate: new Date()
						});
					}

					// Emit custom event for UI components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.scrapingProgress, { detail: data }));
					}

					// Show throttled progress toast (at most once every 5 seconds to avoid flooding)
					if (notifications && typeof notifications.add === 'function' && (data.itemsScraped ?? 0) > 0) {
						const now = Date.now();
						if (now - this.lastProgressToast > 5000) {
							this.lastProgressToast = now;

							// Truncate URL for display
							const truncateUrl = (url: string, maxLength = 40): string => {
								if (!url || url.length <= maxLength) return url || 'unknown';
								return url.substring(0, maxLength - 3) + '...';
							};

							notifications.add({
								type: 'info',
								title: `${scraperName} Progress`,
								message: `Scraped ${data.itemsScraped} items${data.currentUrl ? ` — latest: ${truncateUrl(data.currentUrl)}` : ''}`,
								duration: 3000
							});
						}
					}
				} catch {
					// Error handling Python scraping progress silently
				}
			});

			// NEW: Detailed progress handler for full scraper visibility
			this.scraperConnection.on(ScraperHubMethods.ScrapingDetailedProgress, (data: DetailedScrapingProgressEvent) => {
				try {
					// Update scraper store with detailed progress
					if (scraperStore && typeof scraperStore.updateDetailedProgress === 'function') {
						scraperStore.updateDetailedProgress({
							runId: data.runId,
							scraperId: data.scraperId,
							scraperName: data.scraperName,
							timestamp: data.timestamp,
							phase: data.phase,
							subPhase: data.subPhase,
							phaseDisplayName: data.phaseDisplayName,
							subPhaseDisplayName: data.subPhaseDisplayName,
							progressPercentage: data.progressPercentage || 0,
							phaseProgress: data.phaseProgress || 0,
							itemsFound: data.itemsFound || 0,
							itemsProcessed: data.itemsProcessed || 0,
							itemsSuccessful: data.itemsSuccessful || 0,
							itemsFailed: data.itemsFailed || 0,
							currentUrl: data.currentUrl,
							currentAction: data.currentAction,
							currentElement: data.currentElement,
							phaseElapsedMs: data.phaseElapsedMs || 0,
							estimatedRemainingMs: data.estimatedRemainingMs,
							totalElapsedMs: data.totalElapsedMs || 0,
							averageQualityScore: data.averageQualityScore || 0,
							extractionConfidence: data.extractionConfidence || 0,
							pagesLoaded: data.pagesLoaded || 0,
							bytesDownloaded: data.bytesDownloaded || 0,
							requestsMade: data.requestsMade || 0,
							errorsEncountered: data.errorsEncountered || 0,
							browserState: data.browserState as import('$lib/stores/scraperStore.svelte').BrowserState | undefined,
							discoveryStats: data.discoveryStats as import('$lib/stores/scraperStore.svelte').DiscoveryStats | undefined,
							status: data.status || 'Running',
							pythonService: data.pythonService || true
						});
					}

					// Emit custom event for UI components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.scrapingDetailedProgress, { detail: data }));
					}
				} catch {
					// Error handling detailed scraping progress silently
				}
			});

			// ScrapingListingsProgress handler for listing-level data processing updates
			this.scraperConnection.on(ScraperHubMethods.ScrapingListingsProgress, (data: PythonScrapingProgressEvent) => {
				try {
					const scraperName = data.scraperName || `Scraper ${data.scraperId}`;
					const runId = data.runId?.toString() || '';
					const scraperId = data.scraperId?.toString() || '';

					// Update scraper store with progress if method exists
					if (scraperStore && typeof scraperStore.updateScraperProgress === 'function') {
						scraperStore.updateScraperProgress(runId, {
							runId,
							scraperId,
							scraperName,
							stage: data.stage,
							itemsScraped: data.itemsScraped || 0,
							currentUrl: data.currentUrl || '',
							progress: data.progress || 0,
							startTime: data.startTime ? new Date(data.startTime) : new Date(),
							lastUpdate: new Date()
						});
					}

					// Emit custom event for UI components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.scrapingProgress, { detail: data }));
					}
				} catch {
					// Error handling listings progress silently
				}
			});

			this.scraperConnection.on(ScraperHubMethods.ScrapingError, (data: PythonScrapingErrorEvent) => {
				try {
					if (data.pythonService) {
						const scraperName = data.scraperName || `Scraper ${data.scraperId}`;

						if (scraperStore && typeof scraperStore.updateScraperStatus === 'function') {
							scraperStore.updateScraperStatus(data.scraperId.toString(), 'Error');
						}

						if (scraperStore && typeof scraperStore.clearScraperProgress === 'function') {
							scraperStore.clearScraperProgress(data.runId?.toString() || '');
						}

						if (notifications && typeof notifications.add === 'function') {
							notifications.add({
								type: 'error',
								title: `${scraperName} Error`,
								message: data.error || 'An error occurred during scraping',
								duration: 8000
							});
						}
					}
				} catch {
					// Error handling Python scraping error silently
				}
			});

			// Extraction pipeline capture created (for pipeline visibility)
			this.scraperConnection.on(ScraperHubMethods.ExtractionCaptureCreated, (data: ExtractionCaptureCreatedEvent) => {
				try {
					// Emit custom event for extraction pipeline visibility components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.extractionCaptureCreated, {
							detail: data
						}));
					}

					if (notifications && typeof notifications.add === 'function') {
						const qualityText = data.qualityScore ? ` (${(data.qualityScore * 100).toFixed(0)}% quality)` : '';
						notifications.add({
							type: data.success ? 'info' : 'warning',
							title: 'Extraction Capture',
							message: `${data.success ? 'Captured' : 'Failed'}: ${data.sourceUrl?.substring(0, 50)}...${qualityText}`,
							duration: 3000
						});
					}
				} catch {
					// Error handling extraction capture created silently
				}
			});

			// Extraction review workflow events
			this.scraperConnection.on(ScraperHubMethods.ReviewCreated, (data: { reviewId: number; captureId: number; qualityScore: number; qualityLevel: string; createdAt: string }) => {
				try {
					// Emit custom event for review panel components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.reviewCreated, { detail: data }));
					}

					if (notifications && typeof notifications.add === 'function') {
						const qualityText = data.qualityScore ? ` (${(data.qualityScore * 100).toFixed(0)}% quality)` : '';
						notifications.add({
							type: 'info',
							title: 'Review Queued',
							message: `New extraction review #${data.reviewId} pending${qualityText}`,
							duration: 4000
						});
					}
				} catch {
					// Error handling review created silently
				}
			});

			this.scraperConnection.on(ScraperHubMethods.ReviewApproved, (data: { reviewId: number; listingId?: number; approvedBy: number; approvedAt: string }) => {
				try {
					// Emit custom event for review panel components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.reviewApproved, { detail: data }));
					}

					if (notifications && typeof notifications.add === 'function') {
						const listingText = data.listingId ? ` - Listing #${data.listingId} created` : '';
						notifications.add({
							type: 'success',
							title: 'Review Approved',
							message: `Review #${data.reviewId} approved${listingText}`,
							duration: 5000
						});
					}
				} catch {
					// Error handling review approved silently
				}
			});

			this.scraperConnection.on(ScraperHubMethods.ReviewRejected, (data: { reviewId: number; rejectedBy: number; reason?: string; rejectedAt: string }) => {
				try {
					// Emit custom event for review panel components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.reviewRejected, { detail: data }));
					}

					if (notifications && typeof notifications.add === 'function') {
						const reasonText = data.reason ? `: ${data.reason}` : '';
						notifications.add({
							type: 'warning',
							title: 'Review Rejected',
							message: `Review #${data.reviewId} rejected${reasonText}`,
							duration: 5000
						});
					}
				} catch {
					// Error handling review rejected silently
				}
			});

			// Python service log streaming
			this.scraperConnection.on(ScraperHubMethods.PythonServiceLog, (logEntry: PythonServiceLogPayload) => {
				try {
					
					// Emit custom event for log viewer components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.pythonServiceLog, {
							detail: logEntry
						}));
					}
				} catch {
					// Error handling Python service log silently
				}
			});

			// Python worker status updates
			this.scraperConnection.on(ScraperHubMethods.WorkerStatusUpdate, (workerStatus: WorkerMetricsPayload) => {
				try {

					// Emit custom event for worker status components
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.workerStatusUpdate, {
							detail: workerStatus
						}));
					}
				} catch {
					// Error handling Python worker status update silently
				}
			});

			// RefreshScraperStatus - triggered when backend cleans up stale runs on startup
			// or when the stale run cleanup job runs
			this.scraperConnection.on(ScraperHubMethods.RefreshScraperStatus, (data?: { cleanedCount?: number; reason?: string }) => {
				try {
					// Refresh scraper list to get updated statuses
					if (scraperStore && typeof scraperStore.loadScrapers === 'function') {
						scraperStore.loadScrapers();
					}

					// Emit custom event for UI components that need to refresh
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.refreshScraperStatus, {
							detail: data || { reason: 'backend_cleanup' }
						}));
					}

					// Show notification if runs were cleaned up
					if (data?.cleanedCount && notifications && typeof notifications.add === 'function') {
						notifications.add({
							type: 'info',
							title: 'Scraper Status Updated',
							message: `${data.cleanedCount} stale run(s) have been cleaned up`,
							duration: 4000
						});
					}
				} catch {
					// Error handling RefreshScraperStatus silently
				}
			});

			// StaleRunsCleanedUp - detailed notification when stale runs are cleaned
			this.scraperConnection.on(ScraperHubMethods.StaleRunsCleanedUp, (data: StaleRunsCleanedUpEvent) => {
				try {
					// Refresh scraper data
					if (scraperStore && typeof scraperStore.loadScrapers === 'function') {
						scraperStore.loadScrapers();
					}

					if (notifications && typeof notifications.add === 'function') {
						notifications.add({
							type: 'warning',
							title: 'Stale Runs Cleaned Up',
							message: data.message || `${data.cleanedCount || 0} orphaned runs were marked as failed`,
							duration: 5000
						});
					}
				} catch {
					// Error handling StaleRunsCleanedUp silently
				}
			});

			// LLM request log + router status events used to flow over ScraperHub
			// via the LlmMonitoring group. They now flow over the dedicated
			// LlmActivityHub — see llmActivityStore.svelte.ts. The store owns
			// admin-only failure toasts off the request_failed event.

			// Real-time LLM server metrics updates (from Python health monitor)
			this.scraperConnection.on(ScraperHubMethods.LlmServerMetricsUpdate, (data: LlmServerMetricsUpdateEvent) => {
				try {
					// Emit custom event for LLM server management page
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.llmServerMetricsUpdate, {
							detail: data
						}));
					}
				} catch {
					// Error handling LLM server metrics update silently
				}
			});

			// Real-time LLM servers configuration change
			this.scraperConnection.on(ScraperHubMethods.LlmServersConfigChanged, (data: LlmServersConfigChangedEvent) => {
				try {
					// Emit custom event for LLM server management page
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.llmServersConfigChanged, {
							detail: data
						}));
					}
				} catch {
					// Error handling LLM servers config changed silently
				}
			});

			// Real-time LLM server health updates — pushed every 30s by
			// LlmServerHealthMonitorService. Keeps Admin → AI → Runtime
			// reflecting Online/Offline/Unhealthy without manual refresh.
			this.scraperConnection.on(ScraperHubMethods.LlmServerHealthUpdated, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.llmServerHealthUpdated, {
							detail: data
						}));
					}
				} catch { /* silent */ }
			});

			// Managed LLM runtime — spawned llama-server container lifecycle
			const forwardWindowEvent = (eventName: string, data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(eventName, { detail: data }));
					}
				} catch { /* silent */ }
			};
			this.scraperConnection.on(ScraperHubMethods.ManagedInstanceStatusChanged, (data: unknown) => {
				forwardWindowEvent(WindowEvents.managedInstanceStatusChanged, data);
			});
			this.scraperConnection.on(ScraperHubMethods.ManagedInstanceLogLine, (data: unknown) => {
				forwardWindowEvent(WindowEvents.managedInstanceLogLine, data);
			});
			this.scraperConnection.on(ScraperHubMethods.ManagedInstanceStatsUpdate, (data: unknown) => {
				forwardWindowEvent(WindowEvents.managedInstanceStatsUpdate, data);
			});
			this.scraperConnection.on(ScraperHubMethods.ManagedInstanceDeleted, (data: unknown) => {
				forwardWindowEvent(WindowEvents.managedInstanceDeleted, data);
			});
			this.scraperConnection.on(ScraperHubMethods.ModelDownloadProgress, (data: unknown) => {
				forwardWindowEvent(WindowEvents.modelDownloadProgress, data);
			});
			this.scraperConnection.on(ScraperHubMethods.ModelDownloadCompleted, (data: unknown) => {
				forwardWindowEvent(WindowEvents.modelDownloadCompleted, data);
			});
			this.scraperConnection.on(ScraperHubMethods.ModelDownloadFailed, (data: unknown) => {
				forwardWindowEvent(WindowEvents.modelDownloadFailed, data);
			});
			this.scraperConnection.on(ScraperHubMethods.ModelFileDeleted, (data: unknown) => {
				forwardWindowEvent(WindowEvents.modelFileDeleted, data);
			});
			this.scraperConnection.on(ScraperHubMethods.EngineCapacityUpdated, (data: unknown) => {
				forwardWindowEvent(WindowEvents.engineCapacityUpdated, data);
			});
			this.scraperConnection.on(ScraperHubMethods.EngineProbeStarted, (data: unknown) => {
				forwardWindowEvent(WindowEvents.engineProbeStarted, data);
			});
			this.scraperConnection.on(ScraperHubMethods.EngineProbeProgress, (data: unknown) => {
				forwardWindowEvent(WindowEvents.engineProbeProgress, data);
			});
			this.scraperConnection.on(ScraperHubMethods.EngineProbeCompleted, (data: unknown) => {
				forwardWindowEvent(WindowEvents.engineProbeCompleted, data);
			});

			// Model Lab events
			// The Model Lab run/[id] page drives its progress panel off
			// these events. The 2.5s poller in that page is a backup —
			// real-time updates come through here.
			this.scraperConnection.on('ModelLabRunStarted', (data: { runId: number; runGuid: string; models?: unknown[] }) => {
				try {
					modelLabStore.handleModelLabRunStarted({
						runId: data.runId,
						runGuid: data.runGuid,
						models: data.models ?? [],
					});
				} catch {
					// Error handling ModelLabRunStarted silently
				}
			});

			this.scraperConnection.on('ModelLabRunComplete', (data: { runId: number; runGuid: string; status: string; winners?: Record<string, string> }) => {
				try {
					modelLabStore.handleModelLabRunComplete({
						runId: data.runId,
						status: data.status,
					});
				} catch {
					// Error handling ModelLabRunComplete silently
				}
			});

			this.scraperConnection.on('ModelLabBatchStarted', (_data: unknown) => {
				// Batch runs trigger the history list to refresh on batch
				// detail pages; we ignore the event here since batch pages
				// poll their own endpoint. Handler exists to avoid SignalR
				// logging "no handler registered for method".
			});

			this.scraperConnection.on('scrapingcompleted' /* legacy lowercase variant from backend */, (scraperId: string, result: ScraperRunResultEvent) => {
				try {
					if (scraperStore && typeof scraperStore.updateScraperStatus === 'function') {
						scraperStore.updateScraperStatus(scraperId, result?.success ? 'Idle' : 'Error');
					}

					if (scraperStore && typeof scraperStore.updateScraperResults === 'function') {
						scraperStore.updateScraperResults(scraperId, {
							scraperConfigurationId: parseInt(scraperId, 10),
							scraperName: '',
							success: result.success,
							itemsAdded: result.itemsAdded ?? 0,
							itemsUpdated: result.itemsUpdated ?? 0,
							itemsErrored: result.errorCount ?? 0,
							duration: result.duration ? `PT${result.duration}S` : 'PT0S',
							errors: []
						});
					}

					if (notifications && typeof notifications.add === 'function') {
						const message = result?.success
							? `Scraping completed: ${result.newListings || 0} new, ${result.updatedListings || 0} updated`
							: 'Scraping failed';

						notifications.add({
							type: result?.success ? 'success' : 'error',
							title: 'Scraping Completed',
							message,
							duration: 5000
						});
					}
				} catch (err) {
					log.debug('Error handling scrapingcompleted event', { error: err });
				}
			});
			this.scraperConnection.on(ScraperHubMethods.ReceiveNewBoatListing, (boat: NewBoatListingEvent) => {
				try {
					const b = asRecord(boat);
					boatStore.addBoat(boat as unknown as import('$lib/types/boat').BoatListing);

					const boatTitle = `${b.Year || b.year || ''} ${b.Make || b.make || ''} ${b.Model || b.model || ''}`.trim() || 'New Boat';
					const rawPrice = Number(b.Price || b.price || 0);
					const priceText = rawPrice ? `$${rawPrice.toLocaleString()}` : 'Price TBD';
					const message = `${boatTitle} - ${priceText}`;

					// Emit custom event for boat listing page to track new boats
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.newBoatListing, {
							detail: { boat, title: boatTitle, price: priceText }
						}));
					}

					if (notifications && typeof notifications.add === 'function') {
						notifications.add({
							type: 'boat',
							title: 'New Boat Found',
							message,
							action: { label: 'View', handler: () => window.location.href = `/app/boat-listings/${boat.Id || (b.id as number)}` },
							duration: 8000
						});
					}

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'new_boat_listing',
							severity: 'Medium',
							title: 'New Boat Discovery',
							message: `Found ${boatTitle} for ${priceText}`,
							actionUrl: `/app/boats/${boat.Id}`,
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'New Listings',
							icon: '⛵',
							data: asRecord({ boat })
						});
					}
				} catch {
					// Error handling new boat listing silently
				}
			});
		}

		if (this.notificationConnection) {
			registerCommonHandlers(this.notificationConnection, 'notification');
			this.notificationConnection.on(NotificationHubMethods.ReceiveNotification, (notification: InAppNotification) => {
				try {
					if (notifications && typeof notifications.add === 'function') {
						notifications.add({
							type: (notification.type as 'success' | 'error' | 'warning' | 'info' | 'boat') || 'info',
							title: notification.title,
							message: notification.message
						});
					}
					// Also add to the in-app notification store
					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add(notification);
					}
				} catch {
					// Error handling received notification silently
				}
			});

			this.notificationConnection.on(NotificationHubMethods.NotificationRead, (notificationId: number) => {
				try {
					if (notificationStore && typeof notificationStore.markNotificationAsRead === 'function') {
						notificationStore.markNotificationAsRead(notificationId);
					}
				} catch {
					// Error handling notification read silently
				}
			});

			// Cross-tab favorite sync (W6-5): when tab A toggles a favorite, the
			// backend broadcasts on User_{id} so every other tab can reconcile
			// without polling. We only update the id mirror — the next consumer
			// that mounts a list of favorites will refetch the rich payload via
			// favoritesStore.load() (the bulk-store TTL is invalidated below).
			this.notificationConnection.on(NotificationHubMethods.FavoriteUpdated, (payload: {
				boatListingId: number;
				action: 'added' | 'removed' | 'status';
				updatedAt: string;
			}) => {
				try {
					if (!payload || typeof payload.boatListingId !== 'number') return;
					boatStore.applyRemoteFavoriteUpdate(payload.boatListingId, payload.action);
				} catch {
					// Reconciliation is best-effort; failures fall back to the
					// next mount-time load().
				}
			});

			this.notificationConnection.on(NotificationHubMethods.AllNotificationsRead, () => {
				try {
					// Mark all notifications as read in the store
					if (notificationStore && Array.isArray(notificationStore.notifications)) {
						notificationStore.notifications.forEach((n: InAppNotification) => {
							n.isRead = true;
							n.readAt = new Date().toISOString();
						});
					}
				} catch {
					// Error handling all notifications read silently
				}
			});

			// Canonical alert-event broadcast from the V2 alert pipeline. The
			// NotificationEvent row is already persisted server-side (it is the
			// inbox row); this push just bumps the bell badge and prepends the
			// new entry into notificationStore so the dropdown reflects it
			// without a refetch. Payload shape: see InboxChannelAdapter.SendAsync.
			this.notificationConnection.on(NotificationHubMethods.AlertEventReceived, (payload: {
				id: number;
				subscriptionId?: number | null;
				subscriptionKind: number;
				triggerEventType?: number;
				severity: number;
				title: string;
				body: string;
				primaryBoatListingId?: number | null;
				matchScore?: number | null;
				matchCount?: number;
				actionUrl?: string;
				createdAt: string;
			}) => {
				try {
					// Backend sends NotificationSeverity as a byte: 1=Info, 2=Notable, 3=Urgent.
					const severityLabel = payload.severity === 3
						? 'Urgent'
						: payload.severity === 2
							? 'Notable'
							: 'Info';

					const actionUrl = payload.actionUrl
						?? (payload.primaryBoatListingId
							? `/app/boat-listings/${payload.primaryBoatListingId}`
							: `/app/notifications`);

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: payload.id,
							userId: authStore.user?.id ?? 'anonymous',
							type: 'alert_event',
							severity: severityLabel,
							title: payload.title,
							message: payload.body,
							actionUrl,
							createdAt: payload.createdAt,
							isRead: false,
							category: 'Alerts',
							data: payload as unknown as Record<string, unknown>
						});
					}
				} catch {
					// Failure here must not break the SignalR pipe — the row is
					// already persisted server-side and a page refresh will
					// surface it via the /api/notifications GET.
				}
			});

			// Handle user-specific price alert triggers (backend sends on NotificationHub)
			this.notificationConnection.on(NotificationHubMethods.ReceivePriceAlert, (alert: PriceAlertTriggeredEvent) => {
				try {
					const boatCount = alert.matchingBoatCount || alert.boatCount || 1;
					const alertName = alert.alertName || alert.name || 'Your Price Alert';
					const triggerReason = alert.triggerReason || 'new_listing';

					// Show prominent toast notification for price alerts
					if (notifications && typeof notifications.add === 'function') {
						notifications.add({
							type: 'success',
							title: 'Price Alert Triggered!',
							message: alert.message || `${boatCount} boat(s) match "${alertName}"`,
							action: alert.boatId ? {
								label: 'View Boat',
								handler: () => window.location.href = `/app/boat-listings/${alert.boatId}`
							} : {
								label: 'View Alerts',
								handler: () => window.location.href = '/app/notifications?tab=price-alerts'
							},
							duration: 10000
						});
					}

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'price_alert_triggered',
							severity: 'High',
							title: 'Price Alert Triggered',
							message: alert.message || `${boatCount} boat(s) match your "${alertName}" alert`,
							actionUrl: alert.boatId ? `/app/boat-listings/${alert.boatId}` : '/app/notifications?tab=price-alerts',
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'Price Alerts',
							icon: triggerReason === 'price_drop' ? '📉' : '🚤',
							data: asRecord(alert)
						});
					}
				} catch {
					// Error handling price alert silently
				}
			});

			// Handle smart alert triggers from NotificationService
			this.notificationConnection.on(NotificationHubMethods.SmartAlertTriggered, (data: { alertId: number; alertName: string; alertType: string; alertTypeDescription: string; matchCount: number; triggeredAt: string; topMatches: Array<{ boatId: number; title: string; price: number; matchScore: number; matchReasons: string[] }> }) => {
				try {
					if (notifications && typeof notifications.add === 'function') {
						const topMatch = data.topMatches?.[0];
						const topMatchText = topMatch ? ` - Top: ${topMatch.title || 'Unknown'}` : '';

						notifications.add({
							type: 'success',
							title: `Smart Alert: ${data.alertName}`,
							message: `${data.matchCount} ${data.alertTypeDescription?.toLowerCase() || 'matching'} boat(s) found${topMatchText}`,
							action: data.topMatches?.[0]?.boatId ? {
								label: 'View Top Match',
								handler: () => window.location.href = `/app/boat-listings/${data.topMatches[0].boatId}`
							} : {
								label: 'View Alerts',
								handler: () => window.location.href = '/app/notifications?tab=smart-alerts'
							},
							duration: 12000
						});
					}

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'smart_alert',
							severity: 'High',
							title: `Smart Alert: ${data.alertName}`,
							message: `${data.matchCount} boat(s) match your "${data.alertName}" smart alert`,
							actionUrl: '/app/notifications?tab=smart-alerts',
							createdAt: data.triggeredAt || new Date().toISOString(),
							isRead: false,
							category: 'Smart Alerts',
							icon: '🎯',
							data: asRecord(data)
						});
					}
				} catch {
					// Error handling smart alert triggered silently
				}
			});

			// Handle price drop alerts from NotificationHub
			this.notificationConnection.on(NotificationHubMethods.PriceDropAlert, (alertData: { boatId?: number; boatName?: string; oldPrice?: number; newPrice?: number; dropPercentage?: number }) => {
				try {
					if (notifications && typeof notifications.add === 'function') {
						const boatName = alertData.boatName || `Boat ${alertData.boatId}`;
						const dropText = alertData.dropPercentage ? `${alertData.dropPercentage.toFixed(1)}% drop` : 'Price dropped';

						notifications.add({
							type: 'success',
							title: 'Price Drop Alert',
							message: `${boatName}: ${dropText}`,
							action: alertData.boatId ? {
								label: 'View',
								handler: () => window.location.href = `/app/boat-listings/${alertData.boatId}`
							} : undefined,
							duration: 8000
						});
					}

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'price_drop',
							severity: 'Medium',
							title: 'Price Drop Alert',
							message: `${alertData.boatName || 'A boat'} price dropped${alertData.dropPercentage ? ` by ${alertData.dropPercentage.toFixed(1)}%` : ''}`,
							actionUrl: alertData.boatId ? `/app/boat-listings/${alertData.boatId}` : undefined,
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'Price Alerts',
							icon: '📉',
							data: asRecord(alertData)
						});
					}
				} catch {
					// Error handling price drop alert silently
				}
			});

			// Handle alert triggered notifications from NotificationHub
			this.notificationConnection.on(NotificationHubMethods.AlertTriggered, (data: { alertId: number; alertName: string; matchCount: number; boats: unknown[]; triggeredAt: string }) => {
				try {
					if (notifications && typeof notifications.add === 'function') {
						notifications.add({
							type: 'info',
							title: 'Alert Triggered',
							message: `"${data.alertName}" matched ${data.matchCount} boat(s)`,
							action: {
								label: 'View',
								handler: () => window.location.href = '/app/notifications?tab=alerts'
							},
							duration: 8000
						});
					}

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'alert_triggered',
							severity: 'Medium',
							title: 'Alert Triggered',
							message: `"${data.alertName}" matched ${data.matchCount} boat(s)`,
							actionUrl: '/app/notifications?tab=alerts',
							createdAt: data.triggeredAt || new Date().toISOString(),
							isRead: false,
							category: 'Alerts',
							icon: '🔔',
							data: asRecord(data)
						});
					}
				} catch {
					// Error handling alert triggered silently
				}
			});

			// AI Analysis live events — route per-boat to the registered store.
			// The orchestrator emits ComponentStarted → ComponentCompleted (or
			// ComponentFailed) per analysis, then a final AnalysisCompleted.
			this.notificationConnection.on(AIAnalysisHubMethods.ComponentStarted, (payload: {
				boatId: number; component: string;
			}) => {
				const component = (payload?.component ?? '').toLowerCase() as ComponentKey;
				if (!component || !payload?.boatId) return;
				this.routeAIAnalysisEvent(payload.boatId, s => s.onComponentStarted(component));
			});

			this.notificationConnection.on(AIAnalysisHubMethods.ComponentCompleted, (payload: {
				boatId: number; component: string; result: unknown;
			}) => {
				const component = (payload?.component ?? '').toLowerCase() as ComponentKey;
				if (!component || !payload?.boatId) return;
				this.routeAIAnalysisEvent(payload.boatId, s => s.onComponentCompleted(component, payload.result));
			});

			this.notificationConnection.on(AIAnalysisHubMethods.ComponentFailed, (payload: {
				boatId: number; component: string; errorMessage: string;
			}) => {
				const component = (payload?.component ?? '').toLowerCase() as ComponentKey;
				if (!component || !payload?.boatId) return;
				this.routeAIAnalysisEvent(payload.boatId, s => s.onComponentFailed(component, payload.errorMessage ?? 'Analysis failed'));
			});

			this.notificationConnection.on(AIAnalysisHubMethods.AnalysisCompleted, (payload: {
				boatId: number; finalStatus: string;
			}) => {
				if (!payload?.boatId) return;
				this.routeAIAnalysisEvent(payload.boatId, s => s.onAnalysisCompleted(payload.finalStatus));
			});

			// Atlas live events
			this.notificationConnection.on(AtlasHubMethods.XpAwarded, (data: {
				xpAwarded: number; newXpTotal: number; reason: string; timestamp: string;
			}) => {
				if (atlasStore.progress.xpTotal < data.newXpTotal) {
					atlasStore.progress = { ...atlasStore.progress, xpTotal: data.newXpTotal };
				}
			});

			this.notificationConnection.on(AtlasHubMethods.RankAdvanced, (data: {
				newRank: number; newRankName: string; xpTotal: number; timestamp: string;
			}) => {
				atlasStore.progress = {
					...atlasStore.progress,
					currentRank: data.newRank as import('../types/atlas').AtlasRankValue,
					currentRankName: data.newRankName,
					xpTotal: data.xpTotal,
				};
			});

			this.notificationConnection.on(AtlasHubMethods.StreakUpdated, (data: {
				streakDays: number; longestStreak: number; timestamp: string;
			}) => {
				atlasStore.progress = {
					...atlasStore.progress,
					streakDays: data.streakDays,
					longestStreakDays: data.longestStreak,
				};
			});

			this.notificationConnection.on(AtlasHubMethods.CodexEntryRead, () => {
				void atlasStore.refreshProgress();
			});

			this.notificationConnection.on(AtlasHubMethods.CodexEntryMastered, () => {
				void atlasStore.refreshProgress();
			});

			this.notificationConnection.on(AtlasHubMethods.GlossaryTermLearned, () => {
				void atlasStore.refreshProgress();
			});

			this.notificationConnection.on(AtlasHubMethods.InteractiveLabCompleted, () => {
				void atlasStore.refreshProgress();
			});
		}

		if (this.priceUpdateConnection) {
			registerCommonHandlers(this.priceUpdateConnection, 'priceUpdate');
			this.priceUpdateConnection.on(PriceUpdateHubMethods.ReceivePriceUpdate, (update: PriceUpdateEvent) => {
				try {
					boatStore.updateBoatPrice(update.boatId, update.newPrice);
					
					// Show notification for significant price changes
					const priceChange = update.oldPrice ? update.newPrice - update.oldPrice : 0;
					const isSignificant = Math.abs(priceChange) > 1000; // Only notify for changes > $1000
					
					if (isSignificant && notifications && typeof notifications.add === 'function') {
						const changeText = priceChange > 0 ? 'increased' : 'decreased';
						const changeAmount = Math.abs(priceChange).toLocaleString();
						const boatName = update.boatName || `Boat ${update.boatId}`;
						
						notifications.add({
							type: priceChange > 0 ? 'warning' : 'success',
							title: 'Price Alert',
							message: `${boatName} price ${changeText} by $${changeAmount}`,
							action: { label: 'View', handler: () => window.location.href = `/app/boats/${update.boatId}` },
							duration: 6000
						});
						
						// Add comprehensive in-app notification for price alerts
						if (notificationStore && typeof notificationStore.add === 'function') {
							notificationStore.add({
								id: crypto.randomUUID(),
								userId: authStore.user?.id ?? 'anonymous',
								type: 'price_alert',
								severity: priceChange > 0 ? 'Medium' : 'Low',
								title: 'Price Alert',
								message: `${boatName} price ${changeText} by $${changeAmount} (${update.oldPrice?.toLocaleString()} → ${update.newPrice?.toLocaleString()})`,
								actionUrl: `/app/boats/${update.boatId}`,
								createdAt: new Date().toISOString(),
								isRead: false,
								category: 'Price Updates',
								icon: priceChange > 0 ? '📈' : '📉',
								data: { update, priceChange }
							});
						}
					}
				} catch {
					// Error handling price update silently
				}
			});

			this.priceUpdateConnection.on(PriceUpdateHubMethods.ReceiveMarketAlert, (marketAlert: { category?: string; message?: string; severity?: string; data?: unknown }) => {
				try {
					if (notifications && typeof notifications.add === 'function') {
						const severity = marketAlert.severity || 'info';
						const notifType = severity === 'critical' ? 'error' : severity === 'high' ? 'warning' : 'info';

						notifications.add({
							type: notifType as 'info' | 'warning' | 'error',
							title: 'Market Alert',
							message: marketAlert.message || `Market alert for ${marketAlert.category || 'unknown category'}`,
							duration: 8000
						});
					}
				} catch {
					// Error handling market alert silently
				}
			});
		}

		// Scheduling Hub Event Handlers
		if (this.schedulingConnection) {
			registerCommonHandlers(this.schedulingConnection, 'scheduling');
			
			// Job status updates
			this.schedulingConnection.on(SchedulingHubMethods.JobStatusChanged, (statusUpdate: JobStatusUpdate) => {
				try {
					if (schedulingStore && typeof schedulingStore.handleRealtimeUpdate === 'function') {
						schedulingStore.handleRealtimeUpdate({
							type: 'job_status_changed',
							jobId: statusUpdate.jobId,
							data: asRecord(statusUpdate),
							timestamp: new Date().toISOString()
						});
					}

					// Generate status message
					let statusMessage = '';
					switch (statusUpdate.newStatus) {
						case JobStatus.Running:
							statusMessage = 'started running';
							break;
						case JobStatus.Completed:
							statusMessage = 'completed successfully';
							break;
						case JobStatus.Failed:
							statusMessage = 'failed';
							break;
						case JobStatus.Cancelled:
							statusMessage = 'was cancelled';
							break;
						default:
							statusMessage = `status changed to ${statusUpdate.newStatus}`;
							break;
					}

					// Show toast notification for important status changes
					const shouldShowToast = [JobStatus.Running, JobStatus.Completed, JobStatus.Failed, JobStatus.Cancelled].includes(statusUpdate.newStatus);
					if (shouldShowToast && notifications && typeof notifications.add === 'function') {

						notifications.add({
							type: statusUpdate.newStatus === JobStatus.Completed ? 'success' : 
								  statusUpdate.newStatus === JobStatus.Failed ? 'error' : 
								  statusUpdate.newStatus === JobStatus.Cancelled ? 'warning' : 'info',
							title: 'Job Status Update',
							message: `Job ${statusMessage}${statusUpdate.message ? ': ' + statusUpdate.message : ''}`,
							duration: 5000
						});
					}

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'job_status',
							severity: statusUpdate.newStatus === JobStatus.Failed ? 'High' : 'Medium',
							title: 'Scheduled Job Update',
							message: `Job ${statusUpdate.jobId} ${statusMessage}`,
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'Scheduling',
							icon: '⚙️',
							data: asRecord(statusUpdate)
						});
					}
				} catch {
					// Error handling job status change silently
				}
			});

			// Conflict detection
			this.schedulingConnection.on(SchedulingHubMethods.ConflictDetected, (conflict: ConflictNotification) => {
				try {
					if (schedulingStore && typeof schedulingStore.handleRealtimeUpdate === 'function') {
						schedulingStore.handleRealtimeUpdate({
							type: 'conflict_detected',
							conflictId: conflict.conflictId,
							data: asRecord(conflict),
							timestamp: new Date().toISOString()
						});
					}

					// Always show toast for conflicts
					if (notifications && typeof notifications.add === 'function') {
						notifications.add({
							type: conflict.severity === ConflictSeverity.Critical ? 'error' : 'warning',
							title: 'Schedule Conflict Detected',
							message: conflict.message,
							action: { 
								label: 'Resolve', 
								handler: () => window.location.href = `/admin/schedule?conflict=${conflict.conflictId}` 
							},
							duration: 8000
						});
					}

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'schedule_conflict',
							severity: conflict.severity === ConflictSeverity.Critical ? 'Critical' : 'High',
							title: 'Schedule Conflict',
							message: conflict.message,
							actionUrl: `/admin/schedule?conflict=${conflict.conflictId}`,
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'Scheduling',
							icon: '⚠️',
							data: asRecord(conflict)
						});
					}
				} catch {
					// Error handling conflict detection silently
				}
			});

			// Conflict resolution
			this.schedulingConnection.on(SchedulingHubMethods.ConflictResolved, (data: ConflictResolvedEvent) => {
				try {
					if (schedulingStore && typeof schedulingStore.handleRealtimeUpdate === 'function') {
						schedulingStore.handleRealtimeUpdate({
							type: 'conflict_resolved',
							conflictId: data.conflictId,
							data: asRecord(data),
							timestamp: new Date().toISOString()
						});
					}

					if (notifications && typeof notifications.add === 'function') {
						notifications.add({
							type: 'success',
							title: 'Conflict Resolved',
							message: data.resolutionMessage || 'Schedule conflict has been resolved',
							duration: 4000
						});
					}
				} catch {
					// Error handling conflict resolution silently
				}
			});

			// Job lifecycle events
			this.schedulingConnection.on(SchedulingHubMethods.JobCreated, (job: ScheduledJob) => {
				try {
					if (schedulingStore && typeof schedulingStore.handleRealtimeUpdate === 'function') {
						schedulingStore.handleRealtimeUpdate({
							type: 'job_created',
							jobId: job.id,
							data: asRecord(job),
							timestamp: new Date().toISOString()
						});
					}
				} catch {
					// Error handling job created silently
				}
			});

			this.schedulingConnection.on(SchedulingHubMethods.JobUpdated, (job: ScheduledJob) => {
				try {
					if (schedulingStore && typeof schedulingStore.handleRealtimeUpdate === 'function') {
						schedulingStore.handleRealtimeUpdate({
							type: 'job_updated',
							jobId: job.id,
							data: asRecord(job),
							timestamp: new Date().toISOString()
						});
					}
				} catch {
					// Error handling job updated silently
				}
			});

			this.schedulingConnection.on(SchedulingHubMethods.JobDeleted, (jobId: number) => {
				try {
					if (schedulingStore && typeof schedulingStore.handleRealtimeUpdate === 'function') {
						schedulingStore.handleRealtimeUpdate({
							type: 'job_deleted',
							jobId: jobId,
							data: { jobId },
							timestamp: new Date().toISOString()
						});
					}
				} catch {
					// Error handling job deleted silently
				}
			});

			// Schedule optimization events
			this.schedulingConnection.on(SchedulingHubMethods.ScheduleOptimized, (data: ScheduleOptimizationResultEvent) => {
				try {
					if (notifications && typeof notifications.add === 'function') {
						notifications.add({
							type: 'success',
							title: 'Schedule Optimized',
							message: `Schedule optimization completed. ${data.improvements?.conflictsReduced || 0} conflicts resolved.`,
							action: { 
								label: 'View', 
								handler: () => window.location.href = '/admin/schedule' 
							},
							duration: 6000
						});
					}

					// Refresh scheduling data
					if (schedulingStore && typeof schedulingStore.loadJobs === 'function') {
						schedulingStore.loadJobs();
					}
					if (schedulingStore && typeof schedulingStore.loadConflicts === 'function') {
						schedulingStore.loadConflicts();
					}
				} catch {
					// Error handling schedule optimization silently
				}
			});

			// Analytics updates
			this.schedulingConnection.on(SchedulingHubMethods.AnalyticsUpdated, (_analytics: AnalyticsPayload) => {
				try {
					if (schedulingStore && typeof schedulingStore.loadAnalytics === 'function') {
						schedulingStore.loadAnalytics();
					}
				} catch {
					// Error handling analytics update silently
				}
			});

			// Dashboard updates
			this.schedulingConnection.on(SchedulingHubMethods.DashboardUpdated, (_dashboard: DashboardPayload) => {
				try {
					if (schedulingStore && typeof schedulingStore.loadDashboard === 'function') {
						schedulingStore.loadDashboard();
					}
				} catch {
					// Error handling dashboard update silently
				}
			});
		}

		// Semantic Intelligence Hub Event Handlers
		if (this.semanticIntelligenceConnection) {
			registerCommonHandlers(this.semanticIntelligenceConnection, 'semanticIntelligence');

			// Semantic analysis events
			this.semanticIntelligenceConnection.on(ScraperHubMethods.SemanticAnalysisStarted, (data: SemanticAnalysisStartedEvent) => {
				try {
					notifications.add({
						type: 'info',
						title: 'Semantic Analysis Started',
						message: `Analysis ${data.analysisType || 'unknown'} initiated for scraper ${data.scraperId}`,
						duration: 4000
					});

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'semantic_analysis',
							severity: 'Medium',
							title: 'Semantic Analysis Started',
							message: `Analyzing ${data.analysisType || 'content'} for intelligent insights`,
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'Semantic Intelligence',
							icon: '🧠',
							data: asRecord(data)
						});
					}
				} catch {
					// Error handling semantic analysis started silently
				}
			});

			this.semanticIntelligenceConnection.on('SemanticAnalysisProgress', (data: SemanticAnalysisProgressEvent) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.semanticAnalysisProgress, { detail: data }));
					}
				} catch {
					// Error handling semantic analysis progress silently
				}
			});

			this.semanticIntelligenceConnection.on(ScraperHubMethods.SemanticAnalysisCompleted, (data: SemanticAnalysisCompletedEvent) => {
				try {
					const message = data.success
						? `Found ${data.clustersFound || 0} clusters with ${((data.confidenceScore || 0) * 100).toFixed(1)}% confidence`
						: data.errorMessage || 'Analysis failed';

					notifications.add({
						type: data.success ? 'success' : 'error',
						title: 'Semantic Analysis Complete',
						message,
						duration: data.success ? 6000 : 8000
					});

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'semantic_analysis_complete',
							severity: data.success ? 'Medium' : 'High',
							title: 'Semantic Analysis Complete',
							message: data.success
								? `Analysis completed successfully. Processing time: ${data.processingTimeMs}ms`
								: `Analysis failed: ${data.errorMessage}`,
							actionUrl: data.success ? `/app/semantic-analytics?analysisId=${data.analysisId}` : undefined,
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'Semantic Intelligence',
							icon: data.success ? '✅' : '❌',
							data: asRecord(data)
						});
					}
				} catch {
					// Error handling semantic analysis completed silently
				}
			});

			this.semanticIntelligenceConnection.on(ScraperHubMethods.SemanticAnalysisFailed, (data: { analysisId: string; error?: string }) => {
				try {
					notifications.add({
						type: 'error',
						title: 'Semantic Analysis Failed',
						message: data.error || 'Unknown error occurred during analysis',
						duration: 8000
					});
				} catch {
					// Error handling semantic analysis failed silently
				}
			});

			// Market intelligence events
			this.semanticIntelligenceConnection.on(ScraperHubMethods.MarketIntelligenceGenerated, (data: MarketIntelligenceGeneratedEvent) => {
				try {
					notifications.add({
						type: 'success',
						title: 'Market Intelligence Ready',
						message: `New market insights available for ${data.category || 'market analysis'}`,
						action: {
							label: 'View',
							handler: () => window.location.href = `/app/market-intelligence?intelligenceId=${data.intelligenceId}`
						},
						duration: 6000
					});

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'market_intelligence',
							severity: 'Medium',
							title: 'Market Intelligence Available',
							message: `New market insights generated with ${data.trendsFound || 0} trends and ${data.opportunitiesFound || 0} opportunities`,
							actionUrl: `/app/market-intelligence?intelligenceId=${data.intelligenceId}`,
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'Market Intelligence',
							icon: '📊',
							data: asRecord(data)
						});
					}

				} catch {
					// Error handling market intelligence generated silently
				}
			});

			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.MarketTrendDetected, (data: MarketTrendDetectedEvent) => {
				try {
					notifications.add({
						type: data.trend === 'increasing' ? 'success' : data.trend === 'decreasing' ? 'warning' : 'info',
						title: 'Market Trend Alert',
						message: `${data.category}: ${data.description}`,
						duration: 5000
					});

					if (notificationStore && typeof notificationStore.add === 'function') {
						const trendTypeMap: { [key: string]: string } = { 'increasing': '📈', 'decreasing': '📉', 'stable': '➡️' };
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'market_trend',
							severity: (data.strength ?? 0) > 0.7 ? 'High' : 'Medium',
							title: 'Market Trend Detected',
							message: `${data.category}: ${data.trend} trend with ${((data.strength ?? 0) * 100).toFixed(1)}% strength`,
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'Market Trends',
							icon: trendTypeMap[data.trend] || '📊',
							data: asRecord(data)
						});
					}
				} catch {
					// Error handling market trend detected silently
				}
			});

			// Adaptive learning events
			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.LearningEventOccurred, (data: LearningEventOccurredEvent) => {
				try {
					if (adaptiveLearningStore && typeof adaptiveLearningStore.handleLearningEvent === 'function') {
						adaptiveLearningStore.handleLearningEvent(data as unknown as import('$lib/stores/adaptiveLearningStore.svelte').LearningEvent);
					}

					if (data.impact === 'high') {
						notifications.add({
							type: 'info',
							title: 'Adaptive Learning Update',
							message: data.description || 'System has learned something new',
							duration: 4000
						});
					}

					if (notificationStore && typeof notificationStore.add === 'function') {
						const severityMap = { low: 'Low', medium: 'Medium', high: 'High' };
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'adaptive_learning',
							severity: severityMap[data.impact as keyof typeof severityMap] || 'Low',
							title: 'Adaptive Learning Event',
							message: data.description || 'System adaptation event occurred',
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'Adaptive Learning',
							icon: '🤖',
							data: asRecord(data)
						});
					}
				} catch {
					// Error handling learning event occurred silently
				}
			});

			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.LearningOptimizationCompleted, (data: LearningOptimizationCompletedEvent) => {
				try {
					if (adaptiveLearningStore && typeof adaptiveLearningStore.handleOptimizationProgress === 'function') {
						adaptiveLearningStore.handleOptimizationProgress(100);
					}

					notifications.add({
						type: 'success',
						title: 'Learning Optimization Complete',
						message: `Optimized ${data.rulesOptimized || 0} rules with ${(data.performanceImprovement || 0).toFixed(1)}% improvement`,
						duration: 6000
					});

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'learning_optimization',
							severity: 'Medium',
							title: 'Learning System Optimized',
							message: `System performance improved by ${(data.performanceImprovement || 0).toFixed(1)}% through rule optimization`,
							actionUrl: '/admin/adaptive-learning',
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'System Optimization',
							icon: '⚡',
							data: asRecord(data)
						});
					}
				} catch {
					// Error handling learning optimization completed silently
				}
			});

			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.InsightGenerated, (data: InsightGeneratedEvent) => {
				try {

					const priorityMap: { [key: string]: 'info' | 'warning' | 'error' } = {
						'low': 'info', 'medium': 'info', 'high': 'warning', 'critical': 'error'
					};
					const notificationType = priorityMap[data.priority || 'low'] || 'info';

					notifications.add({
						type: notificationType,
						title: 'New Market Insight',
						message: data.title || 'A new market insight has been generated',
						duration: notificationType === 'error' ? 8000 : 5000
					});

					if (notificationStore && typeof notificationStore.add === 'function') {
						const severityMap = { low: 'Low', medium: 'Medium', high: 'High', critical: 'Critical' };
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'market_insight',
							severity: severityMap[data.priority as keyof typeof severityMap] || 'Low',
							title: 'Market Insight Generated',
							message: data.description || data.title || 'New market insight available',
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'Market Insights',
							icon: '💡',
							data: asRecord(data)
						});
					}
				} catch {
					// Error handling insight generated silently
				}
			});

			// System health and monitoring events
			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.SemanticSystemHealthUpdate, (data: SemanticSystemHealthUpdateEvent) => {
				try {
					if (data.isHealthy === false) {
						notifications.add({
							type: 'warning',
							title: 'System Health Warning',
							message: 'Semantic intelligence system health has degraded',
							duration: 8000
						});
					}
				} catch {
					// Error handling semantic system health update silently
				}
			});

			// Events from SemanticIntelligenceHub server-side methods
			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.AnalysisProgressUpdate, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.analysisProgressUpdate, { detail: data }));
					}
				} catch {
					// Error handling analysis progress update silently
				}
			});

			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.ClusteringUpdate, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.clusteringUpdate, { detail: data }));
					}
				} catch {
					// Error handling clustering update silently
				}
			});

			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.MarketIntelligenceUpdate, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.marketIntelligenceUpdate, { detail: data }));
					}
				} catch {
					// Error handling market intelligence update silently
				}
			});

			this.semanticIntelligenceConnection.on(ScraperHubMethods.AdaptiveLearningEvent, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.adaptiveLearningEvent, { detail: data }));
					}
				} catch {
					// Error handling adaptive learning event silently
				}
			});

			// ── Adaptive Learning closed-loop events ────────────────────
			// Each handler fans the payload out to a window CustomEvent so
			// the adaptiveLearningStore can subscribe without owning the
			// SignalR connection lifecycle. Failure here is non-fatal —
			// the UI will fall back to its periodic store refresh.
			const fanout = (name: string) => (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(name, { detail: data }));
					}
				} catch {
					/* non-fatal */
				}
			};

			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.LearningRuleCreated, fanout(WindowEvents.learningRuleCreated));
			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.LearningRuleUpdated, fanout(WindowEvents.learningRuleUpdated));
			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.LearningRuleDeactivated, fanout(WindowEvents.learningRuleDeactivated));
			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.LearningRuleApplied, fanout(WindowEvents.learningRuleApplied));
			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.LearningOptimizationStarted, fanout(WindowEvents.learningOptimizationStarted));
			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.LearningOptimizationProgress, fanout(WindowEvents.learningOptimizationProgress));
			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.LearningOptimizationFinished, fanout(WindowEvents.learningOptimizationFinished));
			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.LearningConfigurationChanged, fanout(WindowEvents.learningConfigurationChanged));
			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.LearningRecommendationsRefreshed, fanout(WindowEvents.learningRecommendationsRefreshed));
			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.LearningInsightsRefreshed, fanout(WindowEvents.learningInsightsRefreshed));

			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.SemanticInsight, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.semanticInsight, { detail: data }));
					}
				} catch {
					// Error handling semantic insight silently
				}
			});

			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.AnalysisCompleted, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.analysisCompleted, { detail: data }));
					}
				} catch {
					// Error handling analysis completed silently
				}
			});

			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.AnalysisError, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.analysisError, { detail: data }));
					}
				} catch {
					// Error handling analysis error silently
				}
			});

			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.SystemHealthUpdate, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.systemHealthUpdate, { detail: data }));
					}
				} catch {
					// Error handling system health update silently
				}
			});

			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.PerformanceMetrics, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.performanceMetrics, { detail: data }));
					}
				} catch {
					// Error handling performance metrics silently
				}
			});

			this.semanticIntelligenceConnection.on(SemanticIntelligenceHubMethods.TrendAnalysis, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.trendAnalysis, { detail: data }));
					}
				} catch {
					// Error handling trend analysis silently
				}
			});
		}

		// Recommendation Hub Event Handlers
		if (this.recommendationConnection) {
			registerCommonHandlers(this.recommendationConnection, 'recommendation');

			// Recommendation updates
			this.recommendationConnection.on(RecommendationHubMethods.RecommendationsUpdated, (data: RecommendationsUpdatedEvent) => {
				try {
					notifications.add({
						type: 'success',
						title: 'New Recommendations',
						message: `${data.count || 0} personalized recommendations available`,
						action: {
							label: 'View',
							handler: () => window.location.href = '/app/analytics'
						},
						duration: 6000
					});

					if (notificationStore && typeof notificationStore.add === 'function') {
						notificationStore.add({
							id: crypto.randomUUID(),
							userId: authStore.user?.id ?? 'anonymous',
							type: 'recommendations',
							severity: 'Low',
							title: 'New Recommendations',
							message: `${data.count || 0} new recommendations based on your preferences and recent activity`,
							actionUrl: '/app/analytics',
							createdAt: new Date().toISOString(),
							isRead: false,
							category: 'Recommendations',
							icon: '🎯',
							data: asRecord(data)
						});
					}
				} catch {
					// Error handling recommendations updated silently
				}
			});

			// Personalized recommendations received from hub
			this.recommendationConnection.on(RecommendationHubMethods.PersonalizedRecommendations, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.personalizedRecommendations, { detail: data }));
					}
				} catch {
					// Error handling personalized recommendations silently
				}
			});

			this.recommendationConnection.on(RecommendationHubMethods.NewRecommendationsAvailable, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.newRecommendationsAvailable, { detail: data }));
					}
				} catch {
					// Error handling new recommendations available silently
				}
			});

			this.recommendationConnection.on(RecommendationHubMethods.RecommendationScoreUpdate, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.recommendationScoreUpdate, { detail: data }));
					}
				} catch {
					// Error handling recommendation score update silently
				}
			});

			this.recommendationConnection.on(RecommendationHubMethods.DealQualityUpdate, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.dealQualityUpdate, { detail: data }));
					}
				} catch {
					// Error handling deal quality update silently
				}
			});

			this.recommendationConnection.on(RecommendationHubMethods.MarketTrendsUpdate, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.marketTrendsUpdate, { detail: data }));
					}
				} catch {
					// Error handling market trends update silently
				}
			});

			this.recommendationConnection.on(RecommendationHubMethods.RecommendationError, (data: { error: string; timestamp: string; fallback?: boolean; isInitial?: boolean; isStartup?: boolean; isTimeout?: boolean }) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.recommendationError, { detail: data }));
					}
				} catch {
					// Error handling recommendation error silently
				}
			});

			this.recommendationConnection.on(RecommendationHubMethods.SeasonalInsightsUpdate, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.seasonalInsightsUpdate, { detail: data }));
					}
				} catch {
					// Error handling seasonal insights update silently
				}
			});

			this.recommendationConnection.on(RecommendationHubMethods.SimilarBoatsFound, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.similarBoatsFound, { detail: data }));
					}
				} catch {
					// Error handling similar boats found silently
				}
			});

			this.recommendationConnection.on(RecommendationHubMethods.TrendingBoatsUpdate, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.trendingBoatsUpdate, { detail: data }));
					}
				} catch {
					// Error handling trending boats update silently
				}
			});

			this.recommendationConnection.on(RecommendationHubMethods.InteractionTracked, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.interactionTracked, { detail: data }));
					}
				} catch {
					// Error handling interaction tracked silently
				}
			});

			this.recommendationConnection.on(RecommendationHubMethods.CacheCleared, (data: unknown) => {
				try {
					if (typeof window !== 'undefined') {
						window.dispatchEvent(new CustomEvent(WindowEvents.cacheCleared, { detail: data }));
					}
				} catch {
					// Error handling cache cleared silently
				}
			});
		}
	};

	start = async () => {
		if (this.isStarted || this.reconnecting) {
			return;
		}

		if (!this.canConnect()) {
			return;
		}

		// Track the token we're using for this connection
		this.lastUsedToken = authStore.token;

		try {
			// Build array of connection promises with individual timeouts
			const connectionAttempts: Promise<{ hub: string; success: boolean; error?: unknown }>[] = [];

			const createConnectionPromise = (connection: signalR.HubConnection | null, hubName: string) => {
				if (!connection || connection.state !== signalR.HubConnectionState.Disconnected) {
					return Promise.resolve({ hub: hubName, success: false, error: 'Not in disconnected state' });
				}

				return Promise.race([
					connection.start().then(() => {
						this.connectionStates[hubName as keyof typeof this.connectionStates] = 'connected';
						return { hub: hubName, success: true };
					}).catch((err) => {
						return { hub: hubName, success: false, error: err };
					}),
					new Promise<{ hub: string; success: boolean; error: string }>((resolve) =>
						setTimeout(() => resolve({ hub: hubName, success: false, error: 'Connection timeout' }), 10000)
					)
				]);
			};

			connectionAttempts.push(createConnectionPromise(this.scraperConnection, 'scraper'));
			connectionAttempts.push(createConnectionPromise(this.notificationConnection, 'notification'));
			connectionAttempts.push(createConnectionPromise(this.priceUpdateConnection, 'priceUpdate'));
			connectionAttempts.push(createConnectionPromise(this.schedulingConnection, 'scheduling'));
			connectionAttempts.push(createConnectionPromise(this.recommendationConnection, 'recommendation'));
			connectionAttempts.push(createConnectionPromise(this.semanticIntelligenceConnection, 'semanticIntelligence'));

			// Wait for all connections with Promise.allSettled (don't fail on partial success)
			const results = await Promise.allSettled(connectionAttempts);

			// Check results
			let successCount = 0;
			let failedHubs: string[] = [];

			results.forEach((result) => {
				if (result.status === 'fulfilled' && result.value.success) {
					successCount++;
				} else if (result.status === 'fulfilled' && !result.value.success) {
					failedHubs.push(result.value.hub);
				} else if (result.status === 'rejected') {
					failedHubs.push('unknown');
				}
			});

			// Mark as started if at least one hub connected (preferably scraper)
			if (successCount > 0) {
				this.isStarted = true;
				this.wasConnected = true;
				this.stopReconnectAfterClose(); // Cancel any pending recovery timer
				this.hasShownDisconnectedToast = false; // Reset so we can show reconnected
				// Start keepalive and token refresh monitoring
				this.startKeepalive();
				this.startTokenMonitoring();
				this.startNetworkMonitoring();

				// Join SignalR groups so the server delivers events to this client
				if (this.scraperConnection?.state === signalR.HubConnectionState.Connected) {
					this.scraperConnection.invoke('JoinMonitoringGroup').catch((err) => log.debug('JoinMonitoringGroup failed at startup', { error: err }));
				}
			} else {
				this.isStarted = false;
				const errorMsg = `Failed to connect to any SignalR hub. Failed hubs: ${failedHubs.join(', ')}. Please ensure the backend is running.`;
				throw new Error(errorMsg);
			}
		} catch {
			// Still mark as started if we got at least one connection
			if (this.scraperConnection?.state === signalR.HubConnectionState.Connected) {
				this.isStarted = true;
				this.wasConnected = true;
				this.stopReconnectAfterClose();
				this.startKeepalive();
				this.startTokenMonitoring();
				this.startNetworkMonitoring();
				// Join SignalR groups so the server delivers events to this client
				this.scraperConnection.invoke('JoinMonitoringGroup').catch((err) => log.debug('JoinMonitoringGroup failed during partial-failure recovery', { error: err }));
			} else {
				this.isStarted = false;
				// Don't throw - allow app to continue without SignalR
			}
		}
	};

	stop = async () => {
		// Always kill recovery interval and reset wasConnected, even if we're
		// already stopped. forceReset() calls stop() during recovery when
		// isStarted=false and reconnecting=false — the interval must still be cleared.
		this.wasConnected = false;
		this.stopReconnectAfterClose();

		if (!this.isStarted && !this.reconnecting) {
			return;
		}

		this.stopKeepalive();
		this.stopTokenMonitoring();
		this.stopNetworkMonitoring();

		try {
			const stopPromises = [];

			if (this.scraperConnection && this.scraperConnection.state !== signalR.HubConnectionState.Disconnected) {
				stopPromises.push(this.scraperConnection.stop());
			}
			if (this.notificationConnection && this.notificationConnection.state !== signalR.HubConnectionState.Disconnected) {
				stopPromises.push(this.notificationConnection.stop());
			}
			if (this.priceUpdateConnection && this.priceUpdateConnection.state !== signalR.HubConnectionState.Disconnected) {
				stopPromises.push(this.priceUpdateConnection.stop());
			}
			if (this.schedulingConnection && this.schedulingConnection.state !== signalR.HubConnectionState.Disconnected) {
				stopPromises.push(this.schedulingConnection.stop());
			}
			if (this.recommendationConnection && this.recommendationConnection.state !== signalR.HubConnectionState.Disconnected) {
				stopPromises.push(this.recommendationConnection.stop());
			}
			if (this.semanticIntelligenceConnection && this.semanticIntelligenceConnection.state !== signalR.HubConnectionState.Disconnected) {
				stopPromises.push(this.semanticIntelligenceConnection.stop());
			}

			await Promise.all(stopPromises);

			// Reset connection states
			this.connectionStates.scraper = 'disconnected';
			this.connectionStates.notification = 'disconnected';
			this.connectionStates.priceUpdate = 'disconnected';
			this.connectionStates.scheduling = 'disconnected';
			this.connectionStates.recommendation = 'disconnected';
			this.connectionStates.semanticIntelligence = 'disconnected';
			this.hasShownReconnectingToast = false;
			this.hasShownDisconnectedToast = false;

			this.isStarted = false;
			this.reconnecting = false;
		} catch {
			// Still mark as stopped even if there were errors
			this.isStarted = false;
			this.reconnecting = false;
		}
	};

	/**
	 * Invoke a server-side hub method.
	 *
	 * For available method signatures per hub, see the corresponding interfaces
	 * in `$lib/types/signalr.ts`:
	 * - scraperHub: {@link ScraperHubMethods}
	 * - notificationHub: {@link NotificationHubMethods}
	 * - priceUpdateHub: {@link PriceUpdateHubMethods}
	 */
	invoke = async (hubName: 'scraperHub' | 'notificationHub' | 'priceUpdateHub' | 'schedulingHub' | 'recommendationHub' | 'semanticIntelligenceHub', methodName: string, ...args: unknown[]) => {
		if (!this.isStarted) {
			throw new Error('SignalR connection is not started.');
		}

		let connection: signalR.HubConnection | null = null;
		switch (hubName) {
			case 'scraperHub':
				connection = this.scraperConnection;
				break;
			case 'notificationHub':
				connection = this.notificationConnection;
				break;
			case 'priceUpdateHub':
				connection = this.priceUpdateConnection;
				break;
			case 'schedulingHub':
				connection = this.schedulingConnection;
				break;
			case 'recommendationHub':
				connection = this.recommendationConnection;
				break;
			case 'semanticIntelligenceHub':
				connection = this.semanticIntelligenceConnection;
				break;
			default:
				throw new Error(`Unknown hub: ${hubName}`);
		}

		if (!connection) {
			throw new Error(`Connection for hub ${hubName} is not initialized.`);
		}

		// Ensure connection is in Connected state before invoking
		if (connection.state !== signalR.HubConnectionState.Connected) {
			// Wait for connection to be established with timeout
			let retries = 0;
			const maxRetries = 10;
			// Use a helper to re-read state after async operations (avoids TS narrowing issue)
			const getState = () => connection!.state;

			while (retries < maxRetries && getState() !== signalR.HubConnectionState.Connected) {
				if (getState() === signalR.HubConnectionState.Disconnected) {
					// Try to reconnect if disconnected
					try {
						await connection.start();
					} catch {
						// Reconnection failed, will retry
					}
				}

				await new Promise(resolve => setTimeout(resolve, 100));
				retries++;
			}

			// Final check after retry loop
			if (getState() !== signalR.HubConnectionState.Connected) {
				throw new Error(`Connection for hub ${hubName} is not in Connected state: ${connection.state}`);
			}
		}

		return await connection.invoke(methodName, ...args);
	};

	get isConnected() {
		return this.isStarted;
	}

	get isReconnecting() {
		return this.reconnecting;
	}

	/**
	 * Route an event name to the correct hub connection.
	 *
	 * Events are routed based on their registration in registerEventHandlers():
	 * - Notification events -> notificationConnection
	 * - Price events -> priceUpdateConnection
	 * - Scheduling events -> schedulingConnection
	 * - Everything else (scraper, semantic, LLM, etc.) -> scraperConnection
	 */
	private getConnectionForEvent = (eventName: string): signalR.HubConnection | null => {
		// Notification hub events (includes ReceivePriceAlert and SmartAlertTriggered - backend sends on NotificationHub)
		const notificationEvents: string[] = [
			NotificationHubMethods.ReceiveNotification, NotificationHubMethods.NotificationRead, NotificationHubMethods.AllNotificationsRead,
			NotificationHubMethods.AlertEventReceived,
			NotificationHubMethods.ReceivePriceAlert, NotificationHubMethods.SmartAlertTriggered, NotificationHubMethods.PriceDropAlert,
			NotificationHubMethods.AlertTriggered, NotificationHubMethods.AlertHistoryUpdate,
			NotificationHubMethods.FavoriteUpdated
		];
		if (notificationEvents.includes(eventName)) {
			return this.notificationConnection;
		}

		// Price update hub events
		const priceUpdateEvents: string[] = [PriceUpdateHubMethods.ReceivePriceUpdate, PriceUpdateHubMethods.ReceiveMarketAlert, PriceUpdateHubMethods.ReceiveMarketTrendUpdate,
			NotificationHubMethods.ReceivePriceRangeAlert, NotificationHubMethods.ReceiveLocationPriceAlert];
		if (priceUpdateEvents.includes(eventName)) {
			return this.priceUpdateConnection;
		}

		// Scheduling hub events
		const schedulingEvents: string[] = [
			SchedulingHubMethods.JobStatusChanged, SchedulingHubMethods.ConflictDetected, SchedulingHubMethods.ConflictResolved,
			SchedulingHubMethods.JobCreated, SchedulingHubMethods.JobUpdated, SchedulingHubMethods.JobDeleted,
			SchedulingHubMethods.ScheduleOptimized, SchedulingHubMethods.AnalyticsUpdated, SchedulingHubMethods.DashboardUpdated
		];
		if (schedulingEvents.includes(eventName)) {
			return this.schedulingConnection;
		}

		// Semantic intelligence hub events
		const semanticEvents: string[] = [
			ScraperHubMethods.SemanticAnalysisStarted, 'SemanticAnalysisProgress' /* no constant */, ScraperHubMethods.SemanticAnalysisCompleted,
			ScraperHubMethods.SemanticAnalysisFailed, ScraperHubMethods.MarketIntelligenceGenerated, SemanticIntelligenceHubMethods.MarketTrendDetected,
			SemanticIntelligenceHubMethods.LearningEventOccurred, SemanticIntelligenceHubMethods.LearningOptimizationCompleted, SemanticIntelligenceHubMethods.InsightGenerated,
			SemanticIntelligenceHubMethods.SemanticSystemHealthUpdate, SemanticIntelligenceHubMethods.AnalysisProgressUpdate, SemanticIntelligenceHubMethods.ClusteringUpdate,
			SemanticIntelligenceHubMethods.MarketIntelligenceUpdate, ScraperHubMethods.AdaptiveLearningEvent, SemanticIntelligenceHubMethods.SemanticInsight,
			SemanticIntelligenceHubMethods.AnalysisCompleted, SemanticIntelligenceHubMethods.AnalysisError, SemanticIntelligenceHubMethods.SystemHealthUpdate,
			SemanticIntelligenceHubMethods.PerformanceMetrics, SemanticIntelligenceHubMethods.TrendAnalysis, ScraperHubMethods.NewClusterDiscovered,
			ScraperHubMethods.MarketInsight, SemanticIntelligenceHubMethods.AnalysisFinished, ScraperHubMethods.SemanticError,
			ScraperHubMethods.SemanticStatusResponse, ScraperHubMethods.RecommendationUpdate
		];
		if (semanticEvents.includes(eventName)) {
			return this.semanticIntelligenceConnection;
		}

		// Recommendation hub events
		const recommendationEvents: string[] = [
			RecommendationHubMethods.RecommendationsUpdated, RecommendationHubMethods.PersonalizedRecommendations,
			RecommendationHubMethods.NewRecommendationsAvailable, RecommendationHubMethods.RecommendationScoreUpdate,
			RecommendationHubMethods.DealQualityUpdate, RecommendationHubMethods.MarketTrendsUpdate, RecommendationHubMethods.RecommendationError,
			RecommendationHubMethods.SeasonalInsightsUpdate, RecommendationHubMethods.SimilarBoatsFound, RecommendationHubMethods.TrendingBoatsUpdate,
			RecommendationHubMethods.InteractionTracked, RecommendationHubMethods.CacheCleared, RecommendationHubMethods.DealQualityError,
			RecommendationHubMethods.PreferencesUpdated
		];
		if (recommendationEvents.includes(eventName)) {
			return this.recommendationConnection;
		}

		// Default: scraper connection (handles scraper, LLM, and boat events)
		return this.scraperConnection;
	};

	/**
	 * Listen for specific SignalR events (for components).
	 *
	 * Events are automatically routed to the correct hub connection based on event name.
	 * For type-safe usage, cast the callback to the appropriate event handler type
	 * from ScraperHubEvents (e.g., `ScraperHubEvents['ScrapingStarted']`).
	 */
	on = (eventName: string, callback: (...args: unknown[]) => void) => {
		const connection = this.getConnectionForEvent(eventName);
		if (connection) {
			connection.on(eventName, callback);
		}
	};

	/**
	 * Remove event listener.
	 *
	 * Must pass the same function reference that was registered with `on()`.
	 * Uses the same routing logic as `on()` to find the correct connection.
	 */
	off = (eventName: string, callback: (...args: unknown[]) => void) => {
		const connection = this.getConnectionForEvent(eventName);
		if (connection) {
			connection.off(eventName, callback);
		}
	};

	// Force reconnect all hubs (useful after auth token refresh)
	reconnect = async () => {
		// Preserve wasConnected across intentional reconnects so recovery
		// still works if start() fails after this stop()
		const prevWasConnected = this.wasConnected;
		await this.stop();
		this.wasConnected = prevWasConnected;
		await new Promise(resolve => setTimeout(resolve, 1000)); // Wait 1 second
		await this.start();
	};

	// Check if we can connect (have valid, non-expired auth token)
	private canConnect = (): boolean => {
		const token = authStore.token;
		if (!token || token.length < 10 || token === 'undefined' || token === 'null') {
			return false;
		}
		// Check token expiry to avoid hammering server with expired tokens
		try {
			const payload = JSON.parse(atob(token.split('.')[1]));
			if (payload.exp && payload.exp < Math.floor(Date.now() / 1000)) {
				return false;
			}
		} catch {
			// Can't parse token — let the server decide
		}
		return true;
	};

	// Keepalive - Periodic heartbeat to detect zombie connections
	private startKeepalive = () => {
		if (this.keepaliveInterval) {
			clearInterval(this.keepaliveInterval);
		}

		// Send keepalive every 30 seconds to detect zombie connections
		this.keepaliveInterval = setInterval(async () => {
			if (!this.isStarted) return;

			// Check if any connection appears connected but might be dead
			const connectionsToCheck = [
				{ connection: this.scraperConnection, name: 'scraper' },
				{ connection: this.notificationConnection, name: 'notification' },
				{ connection: this.priceUpdateConnection, name: 'priceUpdate' },
				{ connection: this.schedulingConnection, name: 'scheduling' },
				{ connection: this.recommendationConnection, name: 'recommendation' },
				{ connection: this.semanticIntelligenceConnection, name: 'semanticIntelligence' }
			];

			for (const { connection, name } of connectionsToCheck) {
				if (connection && connection.state === signalR.HubConnectionState.Connected) {
					try {
						// Use the hub's Ping method to verify connection is alive
						// All hubs implement Ping() => Task.CompletedTask
						await Promise.race([
							connection.invoke('Ping'),
							new Promise((_, reject) => setTimeout(() => reject(new Error('Keepalive timeout')), 5000))
						]);
					} catch {
						// Connection is dead, trigger reconnect
						this.handleZombieConnection();
						break; // Only need to trigger once
					}
				}
			}
		}, 30000); // Every 30 seconds
	};

	private stopKeepalive = () => {
		if (this.keepaliveInterval) {
			clearInterval(this.keepaliveInterval);
			this.keepaliveInterval = null;
		}
	};

	private handleZombieConnection = async () => {
		// Don't show notification spam, just quietly reconnect
		try {
			// If token is expired, refresh before reconnecting
			if (!this.canConnect()) {
				try {
					await authStore.refreshToken();
				} catch {
					return; // Can't refresh — let token monitoring handle cleanup
				}
			}
			await this.reconnect();
		} catch {
			// Failed to recover from zombie connection silently
		}
	};

	// Token Monitoring - Reconnect when auth token changes
	private startTokenMonitoring = () => {
		if (this.tokenCheckInterval) {
			clearInterval(this.tokenCheckInterval);
		}

		// Check for token changes every 5 seconds
		this.tokenCheckInterval = setInterval(async () => {
			if (!this.isStarted) return;

			const currentToken = authStore.token;

			// If token changed, we need to reconnect with the new token
			if (currentToken !== this.lastUsedToken) {
				// Check if we lost authentication
				if (!currentToken || currentToken === 'undefined' || currentToken === 'null') {
					await this.stop();
					return;
				}

				// Token changed (likely refreshed), reconnect with new token
				await this.reconnect();
			}
		}, 5000); // Every 5 seconds
	};

	private stopTokenMonitoring = () => {
		if (this.tokenCheckInterval) {
			clearInterval(this.tokenCheckInterval);
			this.tokenCheckInterval = null;
		}
	};

	// Network Monitoring - Detect online/offline and visibility changes
	private networkOnlineHandler = () => {
		if (this.isStarted) {
			this.checkAndReconnect();
		} else if (this.wasConnected) {
			// Network came back online and we were previously connected
			// attemptRecovery handles token refresh internally if needed
			this.attemptRecovery();
		}
	};

	private networkOfflineHandler = () => {
		// Don't stop connections - let SignalR's built-in reconnection handle it
	};

	private visibilityChangeHandler = () => {
		if (!document.hidden) {
			if (this.isStarted) {
				// Small delay to avoid race conditions when tab becomes visible
				setTimeout(() => this.checkAndReconnect(), 500);
			} else if (this.wasConnected) {
				// Tab became visible and we were previously connected but all hubs closed
				// attemptRecovery handles token refresh internally if needed
				setTimeout(() => this.attemptRecovery(), 500);
			}
		}
	};

	private startNetworkMonitoring = () => {
		if (typeof window === 'undefined') return;

		window.addEventListener('online', this.networkOnlineHandler);
		window.addEventListener('offline', this.networkOfflineHandler);
		document.addEventListener('visibilitychange', this.visibilityChangeHandler);
	};

	private stopNetworkMonitoring = () => {
		if (typeof window === 'undefined') return;

		window.removeEventListener('online', this.networkOnlineHandler);
		window.removeEventListener('offline', this.networkOfflineHandler);
		document.removeEventListener('visibilitychange', this.visibilityChangeHandler);
	};

	// Recovery After Close - Periodic retry when automatic reconnection exhausted
	private startReconnectAfterClose = () => {
		if (this.reconnectAfterCloseInterval) return; // Already running

		// Retry every 10 seconds indefinitely until we reconnect or stop() is called
		this.reconnectAfterCloseInterval = setInterval(() => {
			this.attemptRecovery();
		}, 10000);
	};

	private stopReconnectAfterClose = () => {
		if (this.reconnectAfterCloseInterval) {
			clearInterval(this.reconnectAfterCloseInterval);
			this.reconnectAfterCloseInterval = null;
		}
	};

	private attemptRecovery = async () => {
		// Don't attempt if already started/reconnecting
		if (this.isStarted || this.reconnecting) return;
		// Prevent concurrent recovery attempts with a promise-based lock
		if (this.recoveryPromise) return;

		this.recoveryPromise = (async () => {
			this.reconnecting = true;
			try {
				// If token is expired, try to refresh it before reconnecting
				if (!this.canConnect()) {
					try {
						await authStore.refreshToken();
					} catch {
						// Refresh failed — can't recover right now
					}
					// Re-check after refresh attempt
					if (!this.canConnect()) return;
				}

				// Need to rebuild connections since they're in a permanently closed state
				// after onclose fires (SignalR connections can't be restarted once closed)
				this.initializeConnections();
				await this.start();
				if (this.isStarted) {
					// Re-join the notification group after recovery
					const userId = authStore.user?.id;
					if (userId) {
						try {
							await this.invoke('notificationHub', NotificationHubMethods.JoinUserGroup, userId);
						} catch {
							// Non-critical - notifications may not work but connection is up
						}
					}
					try {
						if (notifications && typeof notifications.add === 'function') {
							notifications.add({
								type: 'success',
								title: 'Reconnected',
								message: 'Real-time updates restored.'
							});
						}
					} catch {
						// Notification display failed silently
					}
				}
			} catch {
				// Recovery failed, will retry on next interval tick
			} finally {
				this.reconnecting = false;
			}
		})();

		try {
			await this.recoveryPromise;
		} finally {
			this.recoveryPromise = null;
		}
	};

	private checkAndReconnect = async () => {
		if (!this.isStarted || this.reconnecting) return;

		// Check if any critical hub is disconnected
		const criticalConnections = [
			{ connection: this.scraperConnection, name: 'scraper' },
			{ connection: this.notificationConnection, name: 'notification' }
		];

		let needsReconnect = false;
		for (const { connection } of criticalConnections) {
			if (connection && connection.state !== signalR.HubConnectionState.Connected) {
				needsReconnect = true;
				break;
			}
		}

		if (needsReconnect) {
			try {
				await this.reconnect();
			} catch {
				// Reconnect after visibility change failed silently
			}
		}
	};

	// Refresh connection with new token (can be called externally after token refresh)
	refreshToken = async () => {
		const newToken = authStore.token;
		if (this.lastUsedToken !== newToken && this.canConnect()) {
			this.lastUsedToken = newToken;
			await this.reconnect();
		}
	};
}

// Create singleton instance (lazy initialization, client-side only)
let signalrServiceInstance: SignalRService | null = null;

export function getSignalRService(): SignalRService {
	// Only create on client side
	if (typeof window === 'undefined') {
		// Return a dummy service for SSR (methods will be no-ops)
		return {
			start: async () => {},
			stop: async () => {},
			invoke: async () => {},
			isStarted: false,
			connectionStarted: false,
			scraperConnection: null,
			notificationConnection: null,
			isConnected: false,
			isReconnecting: false,
			on: () => {},
			off: () => {},
			reconnect: async () => {},
			refreshToken: async () => {}
			// Server-side stub: only the methods called during SSR are populated.
			// The full SignalRService class can't be instantiated without window/auth.
		} as unknown as SignalRService;
	}
	
	if (!signalrServiceInstance) {
		signalrServiceInstance = new SignalRService();
	}
	return signalrServiceInstance;
}

// Export getter - call getSignalRService() to get the instance
// This ensures it's only created on the client side when needed
export const signalrService = getSignalRService();
