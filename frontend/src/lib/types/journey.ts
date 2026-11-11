/**
 * Frontend mirror of the backend SailNexus.DTOs.Journey.* contracts.
 * Keep in lockstep with:
 *   - DTOs/Journey/JourneyEventType.cs
 *   - DTOs/Journey/JourneyEventCategory.cs
 *   - DTOs/Journey/JourneyStageCode.cs
 *   - DTOs/Journey/JourneyEvent.cs
 *   - DTOs/Journey/JourneyEventMetadata.cs
 */

/**
 * Interest status — user-declared buying intent for a favorited boat listing.
 * Mirrors SailNexus.Models.Listings.InterestStatus. Kept as a numeric const
 * object to match the C# enum underlying int values on the wire, but we also
 * accept string values via normalizeInterestStatus().
 */
export const InterestStatus = {
  Watching: 0,
  Pursuing: 1,
  Passed: 2,
  Dream: 3
} as const;

export type InterestStatusValue = (typeof InterestStatus)[keyof typeof InterestStatus];

export const InterestStatusNames: Record<number, string> = Object.fromEntries(
  Object.entries(InterestStatus).map(([k, v]) => [v, k])
);

export function toInterestStatus(value: unknown): InterestStatusValue {
  if (typeof value === 'number') return value as InterestStatusValue;
  if (typeof value === 'string') {
    const match = (InterestStatus as Record<string, number>)[value];
    if (typeof match === 'number') return match as InterestStatusValue;
  }
  return InterestStatus.Watching;
}

// Kept as numeric enum values to match C# enum underlying ints on the wire.
export const JourneyEventType = {
  AccountCreated: 0,
  FirstLogin: 1,

  SearchPerformed: 10,
  NaturalLanguageSearch: 11,
  BoatViewed: 12,
  BoatViewedRepeat: 13,
  NewMatchingListing: 14,
  RecommendationGenerated: 15,
  RecommendationViewed: 16,
  TravelPlanned: 17,
  TravelOptimized: 18,

  BoatFavorited: 30,
  BoatUnfavorited: 31,
  BoatModelFavorited: 32,
  SearchSaved: 33,
  SavedSearchUpdated: 34,
  PriceAlertCreated: 35,
  SmartAlertCreated: 36,
  PriceAlertTriggered: 37,
  PriceDropDetected: 38,
  BoatCompared: 39,
  BoatShared: 40,
  RecommendationRejected: 41,
  InterestStatusChanged: 42,
  DreamBoatListingMatched: 43,

  BrokerInquirySent: 60,
  BrokerInquiryForwarded: 61,

  ShowingRequested: 70,
  ShowingConfirmed: 71,
  ShowingCompleted: 72,
  ShowingCancelled: 73,

  FinancingInquirySent: 80,

  SurveyRequested: 90,
  SurveyScheduled: 91,
  SurveyCompleted: 92,

  BrokerReviewPosted: 100,

  SubscriptionStarted: 110,
  SubscriptionUpgraded: 111,
  SubscriptionRenewed: 112,
  PaymentMade: 113,
  NotificationReceived: 114,
  NotificationOpened: 115,

  MilestoneUnlocked: 200,
  StageAdvanced: 201
} as const;

export type JourneyEventTypeValue = (typeof JourneyEventType)[keyof typeof JourneyEventType];

export const JourneyEventCategory = {
  Sighting: 0,
  Interest: 1,
  Hail: 2,
  Boarding: 3,
  SeaTrial: 4,
  Provisioning: 5,
  Commitment: 6,
  Commendation: 7,
  System: 8
} as const;

export type JourneyEventCategoryValue = (typeof JourneyEventCategory)[keyof typeof JourneyEventCategory];

export const JourneyStageCode = {
  Dreaming: 0,
  LeftHarbor: 1,
  Exploring: 2,
  Shortlisting: 3,
  Narrowing: 4,
  Hailing: 5,
  Boarding: 6,
  SeaTrial: 7,
  MadePort: 8
} as const;

export type JourneyStageCodeValue = (typeof JourneyStageCode)[keyof typeof JourneyStageCode];

export interface JourneyEventLocation {
  latitude?: number | null;
  longitude?: number | null;
  marinaName?: string | null;
  city?: string | null;
  state?: string | null;
  country?: string | null;
  displayName?: string | null;
}

export interface JourneyBoatContext {
  boatListingId: number;
  title?: string | null;
  make?: string | null;
  model?: string | null;
  year?: number | null;
  lengthFeet?: number | null;
  price?: number | null;
  currency?: string | null;
  thumbnailUrl?: string | null;
}

export interface JourneySearchContext {
  savedSearchId: number;
  name?: string | null;
  searchType?: string | null;
  lastResultCount?: number | null;
}

export interface JourneyEvent {
  id: string;
  type: JourneyEventTypeValue;
  category: JourneyEventCategoryValue;
  timestamp: string; // ISO UTC string
  title: string;
  subtitle?: string | null;
  description?: string | null;
  location?: JourneyEventLocation | null;
  boat?: JourneyBoatContext | null;
  search?: JourneySearchContext | null;
  threadKey?: string | null;
  stageAtEvent?: JourneyStageCodeValue | null;
  metadata: Record<string, unknown>;
  icon: string;
  gradientFrom: string;
  gradientTo: string;
  actionUrl?: string | null;
  isMilestone: boolean;
  milestoneCode?: string | null;
}

export interface JourneyResponse {
  items: JourneyEvent[];
  nextCursor?: string | null;
  totalCount?: number | null;
}

export interface JourneyQueryParams {
  since?: string; // ISO string
  until?: string;
  types?: JourneyEventTypeValue[];
  threadKey?: string;
  boatId?: number;
  cursor?: string;
  limit?: number;
}

/**
 * Reverse lookup: enum value → name. Used by the category filter chips and for
 * rendering a human-readable event type label when no title override is provided.
 */
export const JourneyEventTypeNames: Record<number, string> = Object.fromEntries(
  Object.entries(JourneyEventType).map(([k, v]) => [v, k])
);

export const JourneyEventCategoryNames: Record<number, string> = Object.fromEntries(
  Object.entries(JourneyEventCategory).map(([k, v]) => [v, k])
);

export const JourneyStageCodeNames: Record<number, string> = Object.fromEntries(
  Object.entries(JourneyStageCode).map(([k, v]) => [v, k])
);

/**
 * The backend serializes enums as strings via a global JsonStringEnumConverter,
 * but the frontend uses numeric const objects for fast Set.has() lookups in
 * filters and color maps. These helpers normalize incoming payloads so the
 * rest of the app can assume numeric enum values everywhere.
 *
 * Accepts either the enum name (e.g. "Interest") or the numeric value, and
 * returns the numeric value. Unknown inputs fall back to 0 so that a bad
 * payload never silently filters all events out.
 */
export function toJourneyEventCategory(value: unknown): JourneyEventCategoryValue {
  if (typeof value === 'number') return value as JourneyEventCategoryValue;
  if (typeof value === 'string') {
    const match = (JourneyEventCategory as Record<string, number>)[value];
    if (typeof match === 'number') return match as JourneyEventCategoryValue;
  }
  return JourneyEventCategory.System;
}

export function toJourneyEventType(value: unknown): JourneyEventTypeValue {
  if (typeof value === 'number') return value as JourneyEventTypeValue;
  if (typeof value === 'string') {
    const match = (JourneyEventType as Record<string, number>)[value];
    if (typeof match === 'number') return match as JourneyEventTypeValue;
  }
  return JourneyEventType.AccountCreated;
}

export function toJourneyStageCode(value: unknown): JourneyStageCodeValue | null {
  if (value == null) return null;
  if (typeof value === 'number') return value as JourneyStageCodeValue;
  if (typeof value === 'string') {
    const match = (JourneyStageCode as Record<string, number>)[value];
    if (typeof match === 'number') return match as JourneyStageCodeValue;
  }
  return null;
}

/**
 * Normalize a JourneyEvent coming off the wire. Mutates string enum values
 * to numeric ones in-place so downstream code (filters, color maps, tick
 * markers) can compare with .has() / switch / etc. without wire-format drift.
 */
export function normalizeJourneyEvent(event: JourneyEvent): JourneyEvent {
  event.category = toJourneyEventCategory(event.category);
  event.type = toJourneyEventType(event.type);
  if (event.stageAtEvent != null) {
    event.stageAtEvent = toJourneyStageCode(event.stageAtEvent);
  }
  return event;
}

/**
 * User-facing stage display info. Lives on the client so we don't need another
 * server round-trip just to render the stage rail — the backend still owns
 * "which stage am I at" via the summary endpoint.
 */
export interface JourneyStageDisplay {
  code: JourneyStageCodeValue;
  name: string;
  tagline: string;
  icon: string;
  description: string;
}

export const JOURNEY_STAGE_DISPLAY: JourneyStageDisplay[] = [
  {
    code: JourneyStageCode.Dreaming,
    name: 'Dreaming',
    tagline: 'Imagining the voyage',
    icon: 'Cloud',
    description: 'Getting oriented. Early exploration, no firm direction yet.'
  },
  {
    code: JourneyStageCode.LeftHarbor,
    name: 'Left Harbor',
    tagline: 'Lines cast off',
    icon: 'Anchor',
    description: 'Signed in and set the first searches going.'
  },
  {
    code: JourneyStageCode.Exploring,
    name: 'Exploring',
    tagline: 'Scanning the horizon',
    icon: 'Search',
    description: 'Viewing vessels broadly to understand what is out there.'
  },
  {
    code: JourneyStageCode.Shortlisting,
    name: 'Shortlisting',
    tagline: 'Dropping first anchors',
    icon: 'Heart',
    description: 'Favoriting candidates to return to.'
  },
  {
    code: JourneyStageCode.Narrowing,
    name: 'Narrowing',
    tagline: 'Alerts are working for you',
    icon: 'Filter',
    description: 'Saved searches and price alerts are actively working for you.'
  },
  {
    code: JourneyStageCode.Hailing,
    name: 'Hailing',
    tagline: 'Contact the broker',
    icon: 'Send',
    description: 'First broker hails sent. Real conversations beginning.'
  },
  {
    code: JourneyStageCode.Boarding,
    name: 'Boarding',
    tagline: 'Stepping aboard',
    icon: 'Footprints',
    description: 'Showing requests booked. You are physically meeting boats.'
  },
  {
    code: JourneyStageCode.SeaTrial,
    name: 'Sea Trial',
    tagline: 'Trust, then verify',
    icon: 'ClipboardCheck',
    description: 'Surveys scheduled or completed. Financing discussions are live.'
  },
  {
    code: JourneyStageCode.MadePort,
    name: 'Made Port',
    tagline: 'Voyage complete',
    icon: 'Crown',
    description: 'You found her. Welcome aboard.'
  }
];

export interface JourneyMilestone {
  code: string;
  name: string;
  description: string;
  rarity: 'common' | 'uncommon' | 'rare' | 'epic' | 'legendary';
  isUnlocked: boolean;
  unlockedAt?: string | null;
  progress: number;
  target: number;
  triggeringEventId?: string | null;
}

export interface JourneyStage {
  code: JourneyStageCodeValue;
  name: string;
  description: string;
  isActive: boolean;
  isReached: boolean;
  enteredAt?: string | null;
  progressWithin: number;
}

export interface JourneyInsights {
  totalEvents: number;
  totalNauticalMiles: number;
  portsVisited: number;
  daysAtSea: number;
  activeDayOfWeek?: string | null;
  activeHourBlock?: string | null;
  categoryCounts: Record<string, number>;
  narrativeLines: string[];
  /**
   * Captain's-log-style prose paragraph summarizing the voyage.
   * Templated server-side, rendered as the Insights view hero beat.
   */
  storyParagraph?: string | null;
}

export interface JourneyThread {
  threadKey: string;
  threadKind: 'boat' | 'search';
  title: string;
  eventIds: string[];
  stageCode?: JourneyStageCodeValue | null;
  summary: string;
  eventCount: number;
}

export interface JourneyStageGateProgress {
  fromStage: JourneyStageCodeValue;
  toStage: JourneyStageCodeValue;
  toStageName: string;
  gateLabel: string;
  current: number;
  target: number;
  whyCurrent?: string | null;
  actionUrl?: string | null;
  actionLabel?: string | null;
}

export const JourneyCalloutKind = {
  Cluster: 0,
  Gap: 1,
  Pivot: 2,
  Ritual: 3,
  StageEnter: 4,
  Milestone: 5
} as const;

export type JourneyCalloutKindValue = (typeof JourneyCalloutKind)[keyof typeof JourneyCalloutKind];

export interface JourneyCallout {
  kind: JourneyCalloutKindValue;
  timestamp: string;
  eventIds: string[];
  title: string;
  body?: string | null;
  icon: string;
  accent: string;
}

export interface JourneySummary {
  events: JourneyEvent[];
  threads: JourneyThread[];
  milestones: JourneyMilestone[];
  stages: JourneyStage[];
  insights: JourneyInsights;
  currentStage: JourneyStageCodeValue;
  stageGate?: JourneyStageGateProgress | null;
  callouts?: JourneyCallout[] | null;
}

export interface VoyageShareResponse {
  token: string;
  publicUrl: string;
  expiresAt: string;
}

export interface VoyageSnapshotEvent {
  id: string;
  type: JourneyEventTypeValue;
  category: JourneyEventCategoryValue;
  timestamp: string;
  title: string;
  subtitle?: string | null;
  locationDisplayName?: string | null;
  boatTitle?: string | null;
  icon: string;
  gradientFrom: string;
  gradientTo: string;
}

export interface VoyageSnapshotBoat {
  title?: string | null;
  make?: string | null;
  model?: string | null;
  year?: number | null;
  lengthFeet?: number | null;
  eventCount: number;
  lastInteraction?: string | null;
}

export interface VoyageSnapshotPayload {
  displayName?: string | null;
  publishedAt: string;
  voyageStartedAt?: string | null;
  currentStage: JourneyStageCodeValue;
  currentStageName: string;
  totalEvents: number;
  portsVisited: number;
  totalNauticalMiles: number;
  daysAtSea: number;
  voyageDayCount: number;
  storyParagraph?: string | null;
  significantEvents: VoyageSnapshotEvent[];
  topBoats: VoyageSnapshotBoat[];
  stages: JourneyStage[];
  milestones: JourneyMilestone[];
  callouts: JourneyCallout[];
}
