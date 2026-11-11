// Auto-derived from Constants/SignalRMethods.cs (Notification, Journey, Atlas).
// Single source of truth for NotificationHub broadcast payloads.

// ─── Notifications ──────────────────────────────────────────────────────────

export interface ReceiveNotificationPayload {
  id: string;
  userId?: string;
  type: string;
  title: string;
  message: string;
  level?: 'info' | 'success' | 'warning' | 'error';
  data?: Record<string, unknown>;
  link?: string;
  timestamp: string;
}

export interface NotificationReadPayload {
  notificationId: string;
  userId: string;
  timestamp: string;
}

export interface AllNotificationsReadPayload {
  userId: string;
  timestamp: string;
}

export interface NotificationDeletedPayload {
  notificationId: string;
  userId: string;
  timestamp: string;
}

// ─── Price alerts ───────────────────────────────────────────────────────────

export interface ReceivePriceAlertPayload {
  alertId: string;
  userId: string;
  boatId: number;
  oldPrice: number;
  newPrice: number;
  changePercent: number;
  timestamp: string;
}

export interface PriceDropAlertPayload {
  alertId: string;
  boatId: number;
  oldPrice: number;
  newPrice: number;
  dropAmount: number;
  dropPercent: number;
  timestamp: string;
}

export interface ReceiveLocationPriceAlertPayload {
  alertId: string;
  location: string;
  boats: unknown[];
  timestamp: string;
}

export interface ReceivePriceRangeAlertPayload {
  alertId: string;
  minPrice: number;
  maxPrice: number;
  matches: unknown[];
  timestamp: string;
}

export interface AlertTriggeredPayload {
  alertId: string;
  alertType: string;
  userId: string;
  data?: Record<string, unknown>;
  timestamp: string;
}

export interface SmartAlertTriggeredPayload {
  alertId: string;
  userId: string;
  reason: string;
  matches: unknown[];
  timestamp: string;
}

export interface AlertHistoryUpdatePayload {
  userId: string;
  alertId: string;
  status: string;
  timestamp: string;
}

export interface PriceAlertTriggeredPayload {
  alertId: string;
  userId: string;
  boatId: number;
  threshold: number;
  currentPrice: number;
  timestamp: string;
}

export interface NewMatchingListingsPayload {
  userId: string;
  searchId?: string;
  listings: unknown[];
  timestamp: string;
}

export interface AlertEventReceivedPayload {
  alertId: string;
  eventType: string;
  data?: Record<string, unknown>;
  timestamp: string;
}

export interface AlertDigestReceivedPayload {
  userId: string;
  period: string;
  summary: Record<string, unknown>;
  timestamp: string;
}

export interface LogIntegrityStatusPayload {
  status: string;
  details?: Record<string, unknown>;
  timestamp: string;
}

export interface SecurityAlertPayload {
  severity: 'info' | 'warning' | 'critical';
  category: string;
  message: string;
  details?: Record<string, unknown>;
  timestamp: string;
}

export interface HotDealAlertPayload {
  boatId: number;
  dealScore: number;
  reason?: string;
  timestamp: string;
}

export interface WatchedBoatDealUpdatePayload {
  userId: string;
  boatId: number;
  dealQuality: number;
  changeReason?: string;
  timestamp: string;
}

export interface MarketTrendAlertPayload {
  userId?: string;
  segment: string;
  trend: string;
  details?: Record<string, unknown>;
  timestamp: string;
}

export interface NewListingAlertPayload {
  userId?: string;
  boatId: number;
  listingId?: string;
  data?: Record<string, unknown>;
  timestamp: string;
}

export interface SystemMaintenancePayload {
  scheduledStart: string;
  scheduledEnd?: string;
  message: string;
  timestamp: string;
}

// ─── Journey (Voyage) ───────────────────────────────────────────────────────

export interface JourneyEventReceivedPayload {
  eventId: string;
  userId: string;
  eventType: string;
  category?: string;
  boatId?: number;
  data?: Record<string, unknown>;
  occurredAt: string;
  timestamp: string;
}

export interface JourneyMilestoneUnlockedPayload {
  userId: string;
  milestoneKey: string;
  title: string;
  description?: string;
  unlockedAt: string;
}

export interface JourneyStageAdvancedPayload {
  userId: string;
  fromStage: string;
  toStage: string;
  advancedAt: string;
}

// ─── Sailing Atlas ──────────────────────────────────────────────────────────

export interface AtlasEntryPayload {
  userId: string;
  entryId: string;
  title?: string;
  category?: string;
  timestamp: string;
}

export interface AtlasGlossaryTermLearnedPayload {
  userId: string;
  termId: string;
  term: string;
  timestamp: string;
}

export interface AtlasQuizPayload {
  userId: string;
  quizId: string;
  score: number;
  perfectScore?: boolean;
  timestamp: string;
}

export interface AtlasInteractiveLabPayload {
  userId: string;
  labId: string;
  status?: string;
  durationMs?: number;
  timestamp: string;
}

export interface AtlasHistoricalPortDockedPayload {
  userId: string;
  portId: string;
  portName: string;
  timestamp: string;
}

export interface AtlasFamousVoyageExploredPayload {
  userId: string;
  voyageId: string;
  voyageName: string;
  timestamp: string;
}

export interface AtlasRankAdvancedPayload {
  userId: string;
  fromRank: string;
  toRank: string;
  advancedAt: string;
}

export interface AtlasXpAwardedPayload {
  userId: string;
  amount: number;
  source: string;
  totalXp: number;
  timestamp: string;
}

export interface AtlasStreakUpdatedPayload {
  userId: string;
  streakCount: number;
  longestStreak?: number;
  timestamp: string;
}

export interface AtlasChartOfTheWeekCompletedPayload {
  userId: string;
  chartId: string;
  weekStart: string;
  timestamp: string;
}

export interface NotificationHubEvents {
  // Core notifications
  ReceiveNotification: ReceiveNotificationPayload;
  NotificationRead: NotificationReadPayload;
  AllNotificationsRead: AllNotificationsReadPayload;
  NotificationDeleted: NotificationDeletedPayload;

  // Price alerts
  ReceivePriceAlert: ReceivePriceAlertPayload;
  PriceDropAlert: PriceDropAlertPayload;
  ReceiveLocationPriceAlert: ReceiveLocationPriceAlertPayload;
  ReceivePriceRangeAlert: ReceivePriceRangeAlertPayload;
  AlertTriggered: AlertTriggeredPayload;
  SmartAlertTriggered: SmartAlertTriggeredPayload;
  AlertHistoryUpdate: AlertHistoryUpdatePayload;
  PriceAlertTriggered: PriceAlertTriggeredPayload;
  NewMatchingListings: NewMatchingListingsPayload;
  AlertEventReceived: AlertEventReceivedPayload;
  AlertDigestReceived: AlertDigestReceivedPayload;
  LogIntegrityStatus: LogIntegrityStatusPayload;
  SecurityAlert: SecurityAlertPayload;
  HotDealAlert: HotDealAlertPayload;
  WatchedBoatDealUpdate: WatchedBoatDealUpdatePayload;
  MarketTrendAlert: MarketTrendAlertPayload;
  NewListingAlert: NewListingAlertPayload;
  SystemMaintenance: SystemMaintenancePayload;

  // Journey
  JourneyEventReceived: JourneyEventReceivedPayload;
  JourneyMilestoneUnlocked: JourneyMilestoneUnlockedPayload;
  JourneyStageAdvanced: JourneyStageAdvancedPayload;

  // Atlas
  AtlasCodexEntryRead: AtlasEntryPayload;
  AtlasCodexEntryMastered: AtlasEntryPayload;
  AtlasGlossaryTermLearned: AtlasGlossaryTermLearnedPayload;
  AtlasQuizPassed: AtlasQuizPayload;
  AtlasQuizPerfectScored: AtlasQuizPayload;
  AtlasInteractiveLabStarted: AtlasInteractiveLabPayload;
  AtlasInteractiveLabCompleted: AtlasInteractiveLabPayload;
  AtlasInteractiveLabMastered: AtlasInteractiveLabPayload;
  AtlasHistoricalPortDocked: AtlasHistoricalPortDockedPayload;
  AtlasFamousVoyageExplored: AtlasFamousVoyageExploredPayload;
  AtlasRankAdvanced: AtlasRankAdvancedPayload;
  AtlasXpAwarded: AtlasXpAwardedPayload;
  AtlasStreakUpdated: AtlasStreakUpdatedPayload;
  AtlasChartOfTheWeekCompleted: AtlasChartOfTheWeekCompletedPayload;
}
