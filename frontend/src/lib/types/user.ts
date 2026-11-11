export interface User {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  displayName?: string;
  avatar?: string;
  token?: string;
  createdDate: string;
  lastLoginDate: string;
  emailAlerts: boolean;
  smsAlerts: boolean;
  pushNotifications: boolean;
  roles: string[];
  status: string; // Active, Disabled, Pending
  isActive: boolean;
  // Two-Factor Authentication
  twoFactorEnabled: boolean;
  twoFactorEnabledAt?: string;
  twoFactorLastUsedAt?: string;
}

export interface User2faStatusResponse {
  userId: string;
  email: string;
  isEnabled: boolean;
  enabledAt?: string;
  lastUsedAt?: string;
  remainingRecoveryCodes: number;
}

export interface CreateUserRequest {
  email: string;
  firstName: string;
  lastName: string;
  password: string;
  roles: string[];
  sendInvitation: boolean;
}

export interface UpdateUserRequest {
  email?: string;
  firstName?: string;
  lastName?: string;
  roles?: string[];
  isActive?: boolean;
}

export interface BulkUserOperationResult {
  total: number;
  successful: number;
  failed: number;
  errors: string[];
}

export interface AdminResetPasswordRequest {
  newPassword: string;
}

// Admin user deep-dive DTOs (activity / favorites / alerts)

export interface AdminUserActivityEntry {
  eventType:
    | 'View'
    | 'Favorite'
    | 'BrokerInquiry'
    | 'ShowingRequest'
    | 'FinancingInquiry'
    | 'AlertFired';
  timestamp: string;
  summary: string;
  boatListingId?: number | null;
  alertSubscriptionId?: number | null;
  activityId: number;
}

export interface AdminUserActivityResponse {
  items: AdminUserActivityEntry[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasMore: boolean;
}

export interface AdminUserFavorite {
  favoriteId: number;
  boatListingId: number;
  make?: string | null;
  model?: string | null;
  year?: number | null;
  price: number;
  thumbnailUrl?: string | null;
  status: 'Watching' | 'Pursuing' | 'Passed' | string;
  createdDate: string;
  notes?: string | null;
}

export interface AdminUserFavoritesResponse {
  items: AdminUserFavorite[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface AdminUserAlert {
  id: number;
  kind: number;
  kindLabel: string;
  name?: string | null;
  description?: string | null;
  isActive: boolean;
  requiresProTier: boolean;
  pausedUntil?: string | null;
  status: 'Active' | 'Paused' | 'Seed-Pending' | 'Inactive' | string;
  criteriaSummary: string;
  criteriaJson: string;
  lastMatchedAt?: string | null;
  matchCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface PaginatedUsers {
  items: User[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface PaginatedUsersQuery {
  page?: number;
  pageSize?: number;
  sort?: 'name' | 'email' | 'createdAt' | 'lastLogin' | 'status';
  order?: 'asc' | 'desc';
  role?: string | null;
  active?: boolean | null;
  hasAlerts?: boolean | null;
  search?: string | null;
}