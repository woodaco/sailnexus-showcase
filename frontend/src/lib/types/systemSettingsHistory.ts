export interface SystemSettingsHistoryDto {
  id: number;
  version: number;
  changedByUserId: string | null;
  changedByUserName: string | null;
  changeType: string;
  changeDescription: string | null;
  settingsSnapshot: string;
  changesDiff: string | null;
  ipAddress: string | null;
  createdAt: string;
  isStable: boolean;
  notes: string | null;

  // Snapshot fields for quick display
  applicationName: string;
  environment: string;
  timezone: string;
  maxConcurrentScrapers: number;
  defaultTimeout: number;
  retryAttempts: number;
  enableLogging: boolean;
  logLevel: string;
  loadBalancingStrategy: string;
  minDelayBetweenScrapersSeconds: number;
}

export interface SystemSettingsHistoryPagedResponse {
  items: SystemSettingsHistoryDto[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  currentVersion: number | null;
  latestStableVersion: number | null;
}

export interface RollbackSystemSettingsRequest {
  version: number;
  reason?: string;
}

export interface MarkVersionStableRequest {
  historyId: number;
  isStable: boolean;
  notes?: string;
}

export interface SettingChangeSummary {
  fieldName: string;
  displayName: string;
  oldValue: string | null;
  newValue: string | null;
  changeType: string;
}

export interface VersionComparisonDto {
  oldVersion: SystemSettingsHistoryDto;
  newVersion: SystemSettingsHistoryDto;
  changes: SettingChangeSummary[];
}

// Change type constants
export const SettingsChangeType = {
  Created: 'Created',
  Updated: 'Updated',
  Reset: 'Reset',
  Rollback: 'Rollback'
} as const;

export type SettingsChangeTypeValue = typeof SettingsChangeType[keyof typeof SettingsChangeType];
