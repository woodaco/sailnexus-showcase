// MFA (Multi-Factor Authentication) Types

/**
 * User preferences nested within login response
 */
export interface MfaUserPreferences {
  notifications: {
    priceAlerts: boolean;
    newListings: boolean;
    marketUpdates: boolean;
    weeklyDigest: boolean;
    emailFrequency: 'immediate' | 'daily' | 'weekly';
  };
  preferences: {
    currency: 'USD' | 'EUR' | 'GBP';
    lengthUnit: 'ft' | 'm';
    theme: 'light' | 'dark' | 'auto';
    defaultSearchRadius: number;
    resultsPerPage: number;
    showPriceHistory: boolean;
    autoSaveSearches: boolean;
  };
  privacy: {
    showProfile: boolean;
    shareSearchHistory: boolean;
    allowAnalytics: boolean;
    marketingEmails: boolean;
  };
}

/**
 * User subscription information nested within login response
 */
export interface MfaUserSubscription {
  plan: string;
  status: string;
  renewsOn?: string;
  features: string[];
}

/**
 * User statistics nested within login response
 */
export interface MfaUserStats {
  totalSearches: number;
  favoriteBoats: number;
  priceAlerts: number;
  timeOnPlatform: number;
  lastActive: string;
}

/**
 * User DTO returned in MFA login response
 */
export interface MfaUserDto {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  avatar?: string;
  roles: string[];
  preferences: MfaUserPreferences;
  subscription: MfaUserSubscription;
  stats: MfaUserStats;
}

/**
 * Response from GET /api/mfa/setup
 * Contains QR code and manual entry key for authenticator app setup
 */
export interface MfaSetupResponse {
  qrCodeUri: string;
  manualEntryKey: string;
}

/**
 * Response from GET /api/mfa/status
 * Contains the current MFA status for the authenticated user
 */
export interface MfaStatusResponse {
  isEnabled: boolean;
  enabledAt?: string;
  lastUsedAt?: string;
  remainingRecoveryCodes: number;
}

/**
 * Result from MFA validation attempts
 */
export interface MfaValidationResult {
  success: boolean;
  message?: string;
  isLockedOut: boolean;
  lockoutEndTime?: string;
}

/**
 * Request body for POST /api/mfa/enable
 */
export interface EnableMfaRequest {
  code: string;
}

/**
 * Response from POST /api/mfa/enable
 * Contains recovery codes that should be shown once and saved by the user
 */
export interface EnableMfaResponse {
  success: boolean;
  recoveryCodes: string[];
  message?: string;
}

/**
 * Request body for POST /api/mfa/disable
 */
export interface DisableMfaRequest {
  code: string;
}

/**
 * Request body for POST /api/mfa/validate
 */
export interface ValidateMfaRequest {
  code: string;
}

/**
 * Request body for POST /api/mfa/validate-recovery
 */
export interface ValidateRecoveryCodeRequest {
  code: string;
}

/**
 * Response from POST /api/mfa/recovery-codes
 * Contains newly generated recovery codes
 */
export interface GenerateRecoveryCodesResponse {
  recoveryCodes: string[];
}

/**
 * Login response when MFA is required
 * The mfaToken is used for the X-MFA-Token header in subsequent MFA validation calls
 */
export interface MfaRequiredResponse {
  requiresMfa: boolean;
  mfaToken: string;
  email?: string;
}

/**
 * Extended login response that includes MFA status
 */
export interface LoginWithMfaResponse {
  // Standard login fields (when MFA not required or validation successful)
  token?: string;
  refreshToken?: string;
  user?: MfaUserDto;
  // MFA-specific fields
  requiresMfa?: boolean;
  mfaToken?: string;
}
