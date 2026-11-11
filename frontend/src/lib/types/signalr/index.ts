// Barrel re-export for SignalR hub broadcast contracts.
// One event map per hub; method-name string literal → payload type.
//
// These contracts mirror Constants/SignalRMethods.cs on the backend.
// Property names use camelCase to match System.Text.Json output.

export * from './scraperHub';
export * from './semanticIntelligenceHub';
export * from './recommendationHub';
export * from './notificationHub';
export * from './priceUpdateHub';

import type { ScraperHubEvents } from './scraperHub';
import type { SemanticIntelligenceHubEvents } from './semanticIntelligenceHub';
import type { RecommendationHubEvents } from './recommendationHub';
import type { NotificationHubEvents } from './notificationHub';
import type { PriceUpdateHubEvents } from './priceUpdateHub';

/**
 * Aggregate map of every hub → its event map. Useful for generic helpers
 * that need to dispatch by hub path. Adoption is opt-in; existing
 * consumers continue to use inline shapes until migrated.
 */
export interface SignalRHubEventMaps {
  scraperHub: ScraperHubEvents;
  semanticIntelligenceHub: SemanticIntelligenceHubEvents;
  recommendationHub: RecommendationHubEvents;
  notificationHub: NotificationHubEvents;
  priceUpdateHub: PriceUpdateHubEvents;
}

export type SignalRHubName = keyof SignalRHubEventMaps;
