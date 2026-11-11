import { notifications } from './toastStore.svelte';
import type { SessionTokens } from '../services/authService';
import { notificationStore } from './notificationStore.svelte';
import { adminAnalyticsStore } from './adminAnalyticsStore.svelte';
import { adaptiveLearningStore } from './adaptiveLearningStore.svelte';
import { atlasStore } from './atlasStore.svelte';
import { boatStore } from './boatStore.svelte';
import { enrichmentStore } from './enrichmentStore.svelte';
import { extractionCaptureStore } from './extractionCaptureStore.svelte';
import { extractionReviewStore } from './extractionReviewStore.svelte';
import { filterStore } from './filterStore.svelte';
import { journeyStore } from './journeyStore.svelte';
import { managedLlmStore } from './managedLlmStore.svelte';
import { mapFilterStore } from './mapFilterStore.svelte';
import { modelLabStore } from './modelLabStore.svelte';
import { notificationManagementStore } from './notificationManagementStore.svelte';
import { recommendationQueryState } from './recommendationStore.svelte';
import { schedulingStore } from './schedulingStore.svelte';
import { scraperStore } from './scraperStore.svelte';
import { scraperTemplateStore } from './scraperTemplateStore.svelte';
import { semanticStore } from './semanticStore.svelte';
import { submissionStore } from './submissionStore.svelte';
import { subscriptionStore } from './subscriptionStore.svelte';
import { userLocationStore } from './userLocationStore.svelte';
import { mfaStore } from './mfaStore.svelte';
import { apiService } from '../services/apiService';
import { authService } from '../services/authService';
import { signalrService } from '../services/signalrService.svelte';
import { logger } from '../utils/logger';
import { LocalStorageKeys } from '../constants/localStorage';
import { RoleNames } from '../constants/roles';
import { NotificationHubMethods } from '$lib/constants/signalr';

const log = logger.scoped('AuthStore');

interface TokenRefreshResponseRaw {
  token?: string;
  refreshToken?: string;
  user?: RawUserData;
  requiresMfa?: boolean;
  mfaToken?: string;
}

interface RawUserData {
  id?: string;
  email?: string;
  firstName?: string;
  lastName?: string;
  avatar?: string;
  roles?: string[];
  preferences?: UserPreferences;
  subscription?: UserSubscription;
  stats?: UserStats;
}

// Helper function to extract roles from JWT token.
// JwtSecurityTokenHandler.DefaultOutboundClaimTypeMap maps ClaimTypes.Role
// (http://schemas.microsoft.com/ws/2008/06/identity/claims/role) → "role" during
// serialization, so the JWT payload contains the short "role" key, NOT the URI.
// Verified by Tests/Unit/Infrastructure/JwtTokenServiceTests.cs:157.
function extractRolesFromToken(token: string): string[] {
  try {
    const payloadSegment = token.split('.')[1];
    if (!payloadSegment) return [];
    const base64 = payloadSegment.replace(/-/g, '+').replace(/_/g, '/');
    const padded = base64 + '='.repeat((4 - (base64.length % 4)) % 4);
    const payload = JSON.parse(atob(padded));
    const roleClaim =
      payload.role ??
      payload['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'];
    if (Array.isArray(roleClaim)) return roleClaim.filter((r): r is string => typeof r === 'string');
    if (typeof roleClaim === 'string') return [roleClaim];
    return [];
  } catch {
    return [];
  }
}

function enhanceUserWithRoles(userData: RawUserData, token: string): RawUserData & { roles: string[] } {
  const roles = extractRolesFromToken(token);
  return { ...userData, roles: roles };
}

export interface User {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  avatar?: string;
  phone?: string;
  location?: string;
  bio?: string;
  boatingExperience?: 'beginner' | 'intermediate' | 'advanced' | 'professional';
  preferredBoatTypes?: string[];
  sailingCertifications?: string[];
  roles: string[];
  preferences: UserPreferences;
  subscription: UserSubscription;
  stats: UserStats;
  token?: string;
  refreshToken?: string;
}

export interface UserPreferences {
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

export interface UserSubscription {
  plan: string;
  status: string;
  renewsOn?: string;
  features: string[];
}

export interface UserStats {
  totalSearches: number;
  favoriteBoats: number;
  priceAlerts: number;
  timeOnPlatform: number;
  lastActive: string;
  memberSince?: string;
  createdAt?: string;
}

export interface LoginCredentials {
  email: string;
  password: string;
  rememberMe?: boolean;
}

export interface RegisterData {
  email: string;
  password: string;
  confirmPassword: string;
  firstName: string;
  lastName: string;
  agreeToTerms: boolean;
  subscribeToNewsletter?: boolean;
}

export interface AuthState {
  user: User | null;
  token: string | null;
  isAuthenticated: boolean;
  isLoading: boolean;
  isReady: boolean;
  lastLoginAttempt: Date | null;
  loginAttempts: number;
  // Admin impersonation state — when true, the active token is an
  // impersonation JWT and `admin_original_token` in localStorage holds
  // the admin's real token for restoration on stop.
  isImpersonating: boolean;
  impersonatedUserId: string | null;
  impersonatedEmail: string | null;
}

const IMPERSONATION_KEYS = {
  AdminOriginalToken: 'admin_original_token',
  AdminOriginalRefreshToken: 'admin_original_refresh_token',
  AdminOriginalUser: 'admin_original_user',
  ImpersonatedUserId: 'impersonated_user_id',
  ImpersonatedEmail: 'impersonated_email'
} as const;

// Re-exported from mfaStore so existing consumers that imported this from
// authStore keep compiling. New code should import from mfaStore directly.
export type { MfaLoginResult } from './mfaStore.svelte';

// T-0298: orchestrated reset of every store that caches user-scoped data.
function resetAllCachedStores(): void {
  const cachedStores: Array<{ name: string; reset: () => void | Promise<void> }> = [
    { name: 'adaptiveLearningStore', reset: () => adaptiveLearningStore.reset() },
    { name: 'adminAnalyticsStore', reset: () => adminAnalyticsStore.reset() },
    { name: 'atlasStore', reset: () => atlasStore.reset() },
    { name: 'boatStore', reset: () => boatStore.reset() },
    { name: 'enrichmentStore', reset: () => enrichmentStore.reset() },
    { name: 'extractionCaptureStore', reset: () => extractionCaptureStore.reset() },
    { name: 'extractionReviewStore', reset: () => extractionReviewStore.reset() },
    { name: 'filterStore', reset: () => filterStore.reset() },
    { name: 'journeyStore', reset: () => journeyStore.reset() },
    { name: 'managedLlmStore', reset: () => managedLlmStore.reset() },
    { name: 'mapFilterStore', reset: () => mapFilterStore.reset() },
    { name: 'modelLabStore', reset: () => modelLabStore.reset() },
    { name: 'notificationManagementStore', reset: () => notificationManagementStore.reset() },
    { name: 'notificationStore', reset: () => notificationStore.reset() },
    { name: 'recommendationQueryState', reset: () => recommendationQueryState.reset() },
    { name: 'schedulingStore', reset: () => schedulingStore.reset() },
    { name: 'scraperStore', reset: () => scraperStore.reset() },
    { name: 'scraperTemplateStore', reset: () => scraperTemplateStore.reset() },
    { name: 'semanticStore', reset: () => semanticStore.reset() },
    { name: 'submissionStore', reset: () => submissionStore.reset() },
    { name: 'subscriptionStore', reset: () => subscriptionStore.reset() },
    { name: 'userLocationStore', reset: () => userLocationStore.reset() },
  ];

  for (const { name, reset } of cachedStores) {
    try {
      reset();
    } catch (err) {
      log.warn(`Store reset failed for ${name}: ${err}`);
    }
  }
}

function createAuthStore() {
  let state = $state<AuthState>({
    user: null,
    token: null,
    isAuthenticated: false,
    isLoading: false,
    isReady: false,
    lastLoginAttempt: null,
    loginAttempts: 0,
    isImpersonating: false,
    impersonatedUserId: null,
    impersonatedEmail: null
  });

  if (typeof window !== 'undefined') {
    const stashedToken = localStorage.getItem(IMPERSONATION_KEYS.AdminOriginalToken);
    const impUserId = localStorage.getItem(IMPERSONATION_KEYS.ImpersonatedUserId);
    const impEmail = localStorage.getItem(IMPERSONATION_KEYS.ImpersonatedEmail);
    if (stashedToken && impUserId) {
      state.isImpersonating = true;
      state.impersonatedUserId = impUserId;
      state.impersonatedEmail = impEmail;
    }
  }

  let tokenRefreshTimer: ReturnType<typeof setTimeout> | null = null;

  function getTokenExpiryTime(token: string): number | null {
    try {
      const payload = JSON.parse(atob(token.split('.')[1]));
      return payload.exp ? payload.exp * 1000 : null;
    } catch {
      return null;
    }
  }

  function scheduleTokenRefresh(token: string) {
    if (tokenRefreshTimer) {
      clearTimeout(tokenRefreshTimer);
      tokenRefreshTimer = null;
    }

    const expiryTime = getTokenExpiryTime(token);
    if (!expiryTime) return;

    const now = Date.now();
    const timeUntilExpiry = expiryTime - now;

    const refreshBuffer = 5 * 60 * 1000;
    const refreshTime = Math.max(timeUntilExpiry - refreshBuffer, 1000);

    if (timeUntilExpiry <= 0) {
      refreshTokenWithRetry();
      return;
    }

    tokenRefreshTimer = setTimeout(async () => {
      const success = await refreshTokenWithRetry();
      if (success && state.token) {
        signalrService.refreshToken();
      }
    }, refreshTime);
  }

  async function refreshTokenWithRetry(maxAttempts = 5): Promise<boolean> {
    for (let attempt = 1; attempt <= maxAttempts; attempt++) {
      try {
        const success = await doRefreshToken();
        if (success) return true;
        break;
      } catch (e) {
        log.warn(`Token refresh attempt ${attempt}/${maxAttempts} failed: ${e}`);
        if (attempt < maxAttempts) {
          await new Promise(r => setTimeout(r, Math.pow(2, attempt - 1) * 1000));
          continue;
        }
      }
    }
    authStore.forceReset();
    notifications.add({
      type: 'warning',
      title: 'Session Expired',
      message: 'Your session has expired. Please log in again.',
      duration: 5000
    });
    return false;
  }

  let refreshInProgress: Promise<boolean> | null = null;

  async function doRefreshToken(): Promise<boolean> {
    if (refreshInProgress) {
      return refreshInProgress;
    }
    refreshInProgress = doRefreshTokenInternal();
    try {
      return await refreshInProgress;
    } finally {
      refreshInProgress = null;
    }
  }

  async function doRefreshTokenInternal(): Promise<boolean> {
    const refreshToken = localStorage.getItem(LocalStorageKeys.RefreshToken);
    if (!refreshToken) return false;

    const response = await apiService.post('/api/auth/refresh-token', { RefreshToken: refreshToken });
    if (response.success && response.data) {
      const responseData = response.data as TokenRefreshResponseRaw;
      const newToken = responseData.token;
      const newRefreshToken = responseData.refreshToken;

      if (newToken) {
        writeSessionTokens({ token: newToken, refreshToken: newRefreshToken }, responseData.user);
        return true;
      }
    }
    return false;
  }

  /**
   * S19: the one token write. Every path that receives a session's token pair from the server —
   * refresh, and actions that rotate the caller's own session (change-password returns a
   * SessionTokensDto) — stores it here, so the in-memory token, the API client's bearer, the
   * persisted pair and the refresh timer never disagree. A missing refresh token keeps the
   * stored one (a refresh response without rotation).
   */
  function writeSessionTokens(tokens: SessionTokens, userData?: RawUserData | null): void {
    const { token, refreshToken } = tokens;
    if (userData) {
      state.user = enhanceUserWithRoles(userData, token) as User;
      localStorage.setItem(LocalStorageKeys.UserData, JSON.stringify(state.user));
    } else if (state.user) {
      const roles = extractRolesFromToken(token);
      state.user = { ...state.user, roles, token };
      localStorage.setItem(LocalStorageKeys.UserData, JSON.stringify(state.user));
    }

    state.token = token;
    state.isAuthenticated = true;
    apiService.setAuthToken(token);
    localStorage.setItem(LocalStorageKeys.AuthToken, token);
    if (refreshToken) {
      localStorage.setItem(LocalStorageKeys.RefreshToken, refreshToken);
    }
    scheduleTokenRefresh(token);
  }

  function stopTokenRefreshTimer() {
    if (tokenRefreshTimer) {
      clearTimeout(tokenRefreshTimer);
      tokenRefreshTimer = null;
    }
  }

  // Named handler (not an anonymous arrow) so HMR cleanup can remove the
  // listener on module dispose. Without this, every Vite HMR cycle would
  // bind a fresh handler to `document` while the previous one stays live,
  // accumulating duplicate token-refresh fires on every tab focus.
  const handleVisibilityChange = async () => {
    if (document.visibilityState !== 'visible') return;
    if (!state.isAuthenticated || !state.token) return;

    const expiryTime = getTokenExpiryTime(state.token);
    if (!expiryTime) return;

    const now = Date.now();
    const timeUntilExpiry = expiryTime - now;

    if (timeUntilExpiry <= 0) {
      log.info('Token expired while tab was backgrounded, refreshing...');
      await refreshTokenWithRetry();
    } else if (timeUntilExpiry < 5 * 60 * 1000) {
      log.info('Token expiring soon after tab return, refreshing...');
      await refreshTokenWithRetry();
    } else {
      scheduleTokenRefresh(state.token);
    }
  };

  if (typeof document !== 'undefined') {
    document.addEventListener('visibilitychange', handleVisibilityChange);
    // Vite HMR: detach the listener (and clear any pending refresh timer)
    // when this module is replaced so the next instantiation does not have
    // to coexist with a zombie listener from the previous version.
    if (import.meta.hot) {
      import.meta.hot.dispose(() => {
        document.removeEventListener('visibilitychange', handleVisibilityChange);
        if (tokenRefreshTimer) {
          clearTimeout(tokenRefreshTimer);
          tokenRefreshTimer = null;
        }
      });
    }
  }

  apiService.registerTokenRefreshHandler(() => doRefreshToken());

  async function finalizeLogin(tokenRefreshResponse: TokenRefreshResponseRaw, _rememberMe: boolean = true): Promise<User> {
    const token = tokenRefreshResponse.token;
    const refreshToken = tokenRefreshResponse.refreshToken;
    const rawUserData = tokenRefreshResponse.user;

    if (!token) throw new Error('Invalid login response - missing token field');
    if (!rawUserData) throw new Error('Invalid login response - user data is missing');

    const userId = rawUserData.id;
    const userEmail = rawUserData.email;

    if (!userId) throw new Error('Invalid login response - missing id field');
    if (!userEmail) throw new Error('Invalid login response - missing email field');

    // T-0449: derive roles from the JWT, not from rawUserData.roles. The JWT is
    // the single source of truth used by every backend [Authorize] check and by
    // `checkAuth`'s rehydration path on subsequent loads. If the login response
    // body and the JWT disagree (empty array, missing field, serializer quirk),
    // the previous `roles: rawUserData.roles || []` path could leave the user
    // with no roles right after login — the admin `+layout.svelte` then bounces
    // SuperAdmins out of `/admin/*` to `/?error=unauthorized`, which the
    // homepage `$effect` chains into `/app` → `/app/dashboard`. Mirroring
    // `checkAuth`'s behavior via `extractRolesFromToken` makes login and
    // re-hydration agree on the role set, eliminating the divergence.
    const jwtRoles = extractRolesFromToken(token);
    const responseRoles = rawUserData.roles ?? [];
    // Union of JWT + response roles, JWT first — preserves both sources but
    // the JWT (authoritative for backend authz) cannot be missing.
    const mergedRoles = Array.from(new Set([...jwtRoles, ...responseRoles]));

    const userData: User = {
      id: userId,
      email: userEmail,
      firstName: rawUserData.firstName || '',
      lastName: rawUserData.lastName || '',
      avatar: rawUserData.avatar,
      roles: mergedRoles,
      preferences: rawUserData.preferences || {} as UserPreferences,
      subscription: rawUserData.subscription || { plan: 'free', status: 'active', features: [] },
      stats: rawUserData.stats || { totalSearches: 0, favoriteBoats: 0, priceAlerts: 0, timeOnPlatform: 0, lastActive: '' },
      token: token,
      refreshToken: refreshToken
    };

    state.token = token;
    state.user = userData;
    state.isAuthenticated = true;
    state.loginAttempts = 0;

    apiService.setAuthToken(token);
    localStorage.setItem(LocalStorageKeys.AuthToken, token);
    localStorage.setItem(LocalStorageKeys.RefreshToken, refreshToken || '');
    localStorage.setItem(LocalStorageKeys.UserData, JSON.stringify(userData));

    scheduleTokenRefresh(token);

    // S07 (FIND-108): the login payload's subscription is whatever the login
    // endpoint (or the MFA validation) serialised — not necessarily the plan the
    // server holds now. Replace it through the one refresh path before the app
    // renders plan-gated UI. A failure keeps the payload's value.
    try {
      await subscriptionStore.refreshSubscription();
    } catch {
      log.warn('Subscription refresh failed during login - using the login payload plan');
    }

    try {
      await signalrService.start();
      await signalrService.invoke('notificationHub', NotificationHubMethods.JoinUserGroup, userData.id);
    } catch {
      log.warn('SignalR connection failed during login - real-time updates unavailable');
    }

    try {
      await notificationStore.initialize();
    } catch {
      log.warn('Notification store initialization failed during login');
    }

    return userData;
  }

  return {
    /** S19: store a token pair the server issued for this session (see writeSessionTokens). */
    applySessionTokens(tokens: SessionTokens): void {
      writeSessionTokens(tokens);
    },
    get user() { return state.user; },
    get token() { return state.token; },
    get isAuthenticated() { return state.isAuthenticated; },
    get isLoading() { return state.isLoading; },
    get isReady() { return state.isReady; },
    get isGuest() { return !state.isAuthenticated; },
    get isPremium() {
      if (authStore.isAdmin()) return true;
      const plan = state.user?.subscription?.plan?.toLowerCase();
      return plan === 'admin' || plan === 'basic' || plan === 'pro' || plan === 'enterprise';
    },
    get isPro() {
      if (authStore.isAdmin()) return true;
      const plan = state.user?.subscription?.plan?.toLowerCase();
      return plan === 'admin' || plan === 'pro' || plan === 'enterprise';
    },
    get isEnterprise() {
      if (authStore.isAdmin()) return true;
      const plan = state.user?.subscription?.plan?.toLowerCase();
      return plan === 'admin' || plan === 'enterprise';
    },
    get canUseFeature() {
      return (feature: string) => {
        if (authStore.isAdmin()) return true;
        if (state.user?.subscription?.plan?.toLowerCase() === 'admin') return true;
        return state.user?.subscription?.features?.includes(feature) ?? false;
      };
    },
    get state() { return state; },

    setLoading: (loading: boolean) => {
      state.isLoading = loading;
    },

    /**
     * Replace the in-memory authenticated user. Used by sibling stores
     * (profileStore, subscriptionStore) that mutate user-scoped data and
     * need to reflect the change in authStore.user without re-running
     * the full finalizeLogin flow.
     */
    setUser: (user: User) => {
      state.user = user;
    },

    /**
     * Internal-but-exported helper: persists a freshly-issued token +
     * user payload, kicks off SignalR + notifications, and returns the
     * normalized User. Used by both the standard login() path and by
     * mfaStore after a successful MFA / recovery-code validation.
     */
    finalizeLogin,

    login: async (credentials: LoginCredentials) => {
      state.isLoading = true;
      state.lastLoginAttempt = new Date();
      state.loginAttempts++;

      // Clear any previous MFA challenge state
      mfaStore.clearChallenge();

      try {
        const response = await authService.login(credentials);

        if (!response.success || !response.data) {
          throw new Error(response.error || 'Login failed');
        }

        const tokenRefreshResponse = response.data as TokenRefreshResponseRaw;

        if (!tokenRefreshResponse) {
          throw new Error('Invalid login response - missing token data');
        }

        const requiresMfa = tokenRefreshResponse.requiresMfa;
        const mfaToken = tokenRefreshResponse.mfaToken;

        if (requiresMfa && mfaToken) {
          mfaStore.setChallenge(mfaToken, credentials.email);
          state.isLoading = false;

          return {
            success: false,
            requiresMfa: true,
            mfaToken: mfaToken,
            email: credentials.email
          };
        }

        const userData = await finalizeLogin(tokenRefreshResponse, credentials.rememberMe ?? false);

        notifications.add({
          type: 'success',
          title: 'Welcome back!',
          message: `Logged in as ${userData.firstName || userData.email}`,
          duration: 3000
        });

        return { success: true, user: userData };
      } catch (error) {
        const rawMessage = error instanceof Error ? error.message : 'Login failed';
        const isConnectionError = rawMessage.includes('NetworkError') ||
          rawMessage.includes('Failed to fetch') ||
          rawMessage.includes('Backend unavailable') ||
          rawMessage.includes('BACKEND_UNAVAILABLE');
        const message = isConnectionError
          ? 'Cannot connect to the server. Please wait a moment and try again.'
          : rawMessage;
        notifications.add({
          type: 'error',
          title: 'Login Failed',
          message,
          duration: 5000
        });
        return { success: false, error: message };
      } finally {
        state.isLoading = false;
      }
    },

    register: async (data: RegisterData) => {
      state.isLoading = true;

      try {
        const response = await authService.register(data);

        if (!response.success) {
          throw new Error(response.error || 'Registration failed');
        }

        notifications.add({
          type: 'success',
          title: 'Account Created!',
          message: 'Please check your email to verify your account',
          duration: 5000
        });

        return { success: true, message: 'Registration successful' };
      } catch (error) {
        notifications.add({
          type: 'error',
          title: 'Registration Failed',
          message: error instanceof Error ? error.message : 'Please try again',
          duration: 5000
        });
        return { success: false, error: error instanceof Error ? error.message : 'Registration failed' };
      } finally {
        state.isLoading = false;
      }
    },

    logout: async () => {
      const hasInMemoryAuth = state.token !== null || state.user !== null || state.isAuthenticated;
      const hasPersistedAuth = typeof window !== 'undefined' && (
        localStorage.getItem(LocalStorageKeys.AuthToken) !== null ||
        localStorage.getItem(LocalStorageKeys.RefreshToken) !== null ||
        localStorage.getItem(LocalStorageKeys.UserData) !== null ||
        sessionStorage.getItem('mfa_required') !== null ||
        sessionStorage.getItem('mfa_token') !== null ||
        sessionStorage.getItem('mfa_pending_email') !== null
      );
      if (!hasInMemoryAuth && !hasPersistedAuth) return;

      const userIdForSignalr = state.user?.id;
      const hadToken = state.token !== null;

      try {
        if (hadToken) {
          await authService.logoutUser();
        }
      } catch (e) {
        log.debug('Logout API call failed during logout flow', { error: e });
      } finally {
        stopTokenRefreshTimer();
        adminAnalyticsStore.destroy();

        try {
          if (userIdForSignalr) {
            await signalrService.invoke('notificationHub', NotificationHubMethods.LeaveUserGroup, userIdForSignalr);
          }
          await signalrService.stop();
        } catch {
          log.warn('SignalR cleanup failed during logout');
        }

        state.user = null;
        state.token = null;
        state.isAuthenticated = false;
        state.loginAttempts = 0;
        mfaStore.clearChallenge();

        apiService.clearAuthToken();

        // Clear BOTH storages — auth could have been persisted to either
        // depending on the rememberMe choice at login time.
        if (typeof window !== 'undefined') {
          localStorage.removeItem(LocalStorageKeys.AuthToken);
          localStorage.removeItem(LocalStorageKeys.RefreshToken);
          localStorage.removeItem(LocalStorageKeys.UserData);
          sessionStorage.removeItem(LocalStorageKeys.AuthToken);
          sessionStorage.removeItem(LocalStorageKeys.RefreshToken);
          sessionStorage.removeItem(LocalStorageKeys.UserData);
        }

        resetAllCachedStores();

        notifications.add({
          type: 'info',
          title: 'Logged Out',
          message: 'You have been successfully logged out',
          duration: 3000
        });
      }
    },

    checkAuth: async () => {
      state.isLoading = true;

      try {
        const storedToken = localStorage.getItem(LocalStorageKeys.AuthToken);
        const storedRefreshToken = localStorage.getItem(LocalStorageKeys.RefreshToken);
        const storedUser = localStorage.getItem(LocalStorageKeys.UserData);

        if (!storedToken || !storedUser || !storedRefreshToken) {
          state.isAuthenticated = false;
          state.user = null;
          state.token = null;
          // No stored token — surface any in-flight MFA challenge from sessionStorage
          mfaStore.hydrateFromSession();
          return false;
        }

        if (storedToken === 'undefined' || storedToken === 'null' || storedToken.trim() === '' || storedToken.length < 10) {
          state.user = null;
          state.token = null;
          state.isAuthenticated = false;
          state.loginAttempts = 0;
          apiService.clearAuthToken();
          localStorage.removeItem(LocalStorageKeys.AuthToken);
          localStorage.removeItem(LocalStorageKeys.UserData);
          return false;
        }

        try {
          const payload = JSON.parse(atob(storedToken.split('.')[1]));
          const currentTime = Math.floor(Date.now() / 1000);

          if (payload.exp && payload.exp < currentTime) {
            if (storedRefreshToken) {
              try {
                const refreshSuccess = await doRefreshToken();
                if (refreshSuccess && state.token && state.user) {
                  try {
                    await notificationStore.initialize();
                  } catch {
                    // non-critical
                  }

                  try {
                    if (state.user?.id) {
                      await signalrService.start();
                      await signalrService.invoke('notificationHub', NotificationHubMethods.JoinUserGroup, state.user.id);
                    }
                  } catch {
                    log.warn('SignalR connection failed during checkAuth refresh - real-time updates unavailable');
                  }

                  return true;
                }
              } catch (e) {
                log.debug('Token refresh during checkAuth failed; clearing session', { error: e });
              }
            }

            state.user = null;
            state.token = null;
            state.isAuthenticated = false;
            state.loginAttempts = 0;
            apiService.clearAuthToken();
            localStorage.removeItem(LocalStorageKeys.AuthToken);
            localStorage.removeItem(LocalStorageKeys.RefreshToken);
            localStorage.removeItem(LocalStorageKeys.UserData);

            notifications.add({
              type: 'warning',
              title: 'Session Expired',
              message: 'Your session has expired. Please log in again.',
              duration: 5000
            });

            return false;
          }
        } catch (e) {
          log.debug('Stored token decode failed during checkAuth; deferring to server validation', { error: e });
        }

        apiService.setAuthToken(storedToken);

        try {
          const userData = JSON.parse(storedUser);

          if (!userData.id || !userData.email) {
            throw new Error('Invalid user data');
          }

          state.token = storedToken;
          state.user = enhanceUserWithRoles(userData, storedToken) as User;
          state.isAuthenticated = true;

          scheduleTokenRefresh(storedToken);

          try {
            await notificationStore.initialize();
          } catch (e) {
            log.debug('Notification store init failed during checkAuth (non-critical)', { error: e });
          }

          try {
            if (state.user?.id) {
              await signalrService.start();
              await signalrService.invoke('notificationHub', NotificationHubMethods.JoinUserGroup, state.user.id);
            }
          } catch (e) {
            log.warn('SignalR connection failed during checkAuth - real-time updates unavailable', { error: e });
          }

          return true;
        } catch (e) {
          log.debug('Stored user data parse failed during checkAuth; clearing session', { error: e });
          apiService.clearAuthToken();
          localStorage.removeItem(LocalStorageKeys.AuthToken);
          localStorage.removeItem(LocalStorageKeys.UserData);
          state.isAuthenticated = false;
          state.user = null;
          state.token = null;
          return false;
        }
      } catch (e) {
        log.debug('checkAuth outer flow failed; clearing session', { error: e });
        apiService.clearAuthToken();
        localStorage.removeItem(LocalStorageKeys.AuthToken);
        localStorage.removeItem(LocalStorageKeys.UserData);
        state.isAuthenticated = false;
        state.user = null;
        state.token = null;
        return false;
      } finally {
        state.isLoading = false;
        state.isReady = true;
      }
    },

    refreshToken: async () => {
      state.isLoading = true;
      try {
        return await refreshTokenWithRetry();
      } finally {
        state.isLoading = false;
      }
    },

    forceReset: () => {
      stopTokenRefreshTimer();
      signalrService.stop();
      adminAnalyticsStore.destroy();

      state.user = null;
      state.token = null;
      state.isAuthenticated = false;
      state.loginAttempts = 0;
      state.isLoading = false;
      state.isReady = true;
      mfaStore.clearChallenge();

      apiService.clearAuthToken();
      if (typeof window !== 'undefined') {
        localStorage.removeItem(LocalStorageKeys.AuthToken);
        localStorage.removeItem(LocalStorageKeys.RefreshToken);
        localStorage.removeItem(LocalStorageKeys.UserData);
        sessionStorage.removeItem(LocalStorageKeys.AuthToken);
        sessionStorage.removeItem(LocalStorageKeys.RefreshToken);
        sessionStorage.removeItem(LocalStorageKeys.UserData);
      }

      resetAllCachedStores();
    },

    initialize: async () => {
      await authStore.checkAuth();
    },

    hasRole: (role: string): boolean => {
      return state.user?.roles?.includes(role) || false;
    },

    hasAnyRole: (roles: string[]): boolean => {
      return state.user?.roles?.some((role: string) => roles.includes(role)) || false;
    },

    hasAllRoles: (roles: string[]): boolean => {
      return state.user?.roles ? roles.every((role: string) => state.user?.roles?.includes(role)) : false;
    },

    isAdmin: (): boolean => {
      return authStore.hasAnyRole([RoleNames.Admin, RoleNames.SuperAdmin]);
    },

    isModerator: (): boolean => {
      return authStore.hasAnyRole([RoleNames.Admin, RoleNames.SuperAdmin, RoleNames.Moderator]);
    },

    isSupport: (): boolean => {
      return authStore.hasRole(RoleNames.Support);
    },

    canManageScrapers: (): boolean => {
      return authStore.hasAnyRole([RoleNames.Admin, RoleNames.SuperAdmin]);
    },

    canViewAdminPanel: (): boolean => {
      return authStore.hasAnyRole([
        RoleNames.Admin,
        RoleNames.SuperAdmin,
        RoleNames.Moderator,
        RoleNames.Support
      ]);
    },

    // ── Impersonation ──────────────────────────────────────────────────
    get isImpersonating() { return state.isImpersonating; },
    get impersonatedUserId() { return state.impersonatedUserId; },
    get impersonatedEmail() { return state.impersonatedEmail; },

    beginImpersonation: (impersonationToken: string, targetUserId: string, targetEmail: string) => {
      if (typeof window === 'undefined') return;

      if (state.isImpersonating) {
        log.warn('beginImpersonation called while already impersonating; aborting');
        return;
      }

      const currentToken = state.token ?? localStorage.getItem(LocalStorageKeys.AuthToken);
      const currentRefresh = localStorage.getItem(LocalStorageKeys.RefreshToken);
      const currentUserData = localStorage.getItem(LocalStorageKeys.UserData);

      if (currentToken) {
        localStorage.setItem(IMPERSONATION_KEYS.AdminOriginalToken, currentToken);
      }
      if (currentRefresh) {
        localStorage.setItem(IMPERSONATION_KEYS.AdminOriginalRefreshToken, currentRefresh);
      }
      if (currentUserData) {
        localStorage.setItem(IMPERSONATION_KEYS.AdminOriginalUser, currentUserData);
      }
      localStorage.setItem(IMPERSONATION_KEYS.ImpersonatedUserId, targetUserId);
      localStorage.setItem(IMPERSONATION_KEYS.ImpersonatedEmail, targetEmail);
      localStorage.removeItem(LocalStorageKeys.RefreshToken);

      stopTokenRefreshTimer();

      apiService.setAuthToken(impersonationToken);
      state.token = impersonationToken;

      const roles = extractRolesFromToken(impersonationToken);
      state.user = {
        id: targetUserId,
        email: targetEmail,
        firstName: '',
        lastName: '',
        roles,
        preferences: {} as UserPreferences,
        subscription: { plan: 'free', status: 'active', features: [] },
        stats: { totalSearches: 0, favoriteBoats: 0, priceAlerts: 0, timeOnPlatform: 0, lastActive: '' },
        token: impersonationToken
      };
      state.isAuthenticated = true;

      state.isImpersonating = true;
      state.impersonatedUserId = targetUserId;
      state.impersonatedEmail = targetEmail;

      log.info(`Impersonation started: ${targetEmail} (${targetUserId})`);
    },

    endImpersonation: async (): Promise<{ success: boolean; error?: string }> => {
      if (typeof window === 'undefined') {
        return { success: false, error: 'Not in a browser context' };
      }
      if (!state.isImpersonating) {
        return { success: false, error: 'Not currently impersonating' };
      }

      const stashedToken = localStorage.getItem(IMPERSONATION_KEYS.AdminOriginalToken);
      const stashedRefresh = localStorage.getItem(IMPERSONATION_KEYS.AdminOriginalRefreshToken);
      const stashedUser = localStorage.getItem(IMPERSONATION_KEYS.AdminOriginalUser);
      const impUserId = state.impersonatedUserId;

      try {
        await apiService.stopImpersonation(impUserId ?? undefined);
      } catch (err) {
        log.warn(`stopImpersonation backend call failed: ${err}`);
      }

      localStorage.removeItem(IMPERSONATION_KEYS.AdminOriginalToken);
      localStorage.removeItem(IMPERSONATION_KEYS.AdminOriginalRefreshToken);
      localStorage.removeItem(IMPERSONATION_KEYS.AdminOriginalUser);
      localStorage.removeItem(IMPERSONATION_KEYS.ImpersonatedUserId);
      localStorage.removeItem(IMPERSONATION_KEYS.ImpersonatedEmail);

      if (!stashedToken) {
        state.isImpersonating = false;
        state.impersonatedUserId = null;
        state.impersonatedEmail = null;
        authStore.forceReset();
        return { success: false, error: 'Admin session was lost. Please log in again.' };
      }

      apiService.setAuthToken(stashedToken);
      state.token = stashedToken;
      if (stashedRefresh) {
        localStorage.setItem(LocalStorageKeys.RefreshToken, stashedRefresh);
      }
      if (stashedUser) {
        localStorage.setItem(LocalStorageKeys.UserData, stashedUser);
        try {
          const parsed = JSON.parse(stashedUser);
          state.user = enhanceUserWithRoles(parsed, stashedToken) as User;
        } catch (e) {
          log.debug('Stashed user data parse failed during impersonation stop; will rehydrate on next checkAuth', { error: e });
        }
      }
      state.isAuthenticated = true;
      state.isImpersonating = false;
      state.impersonatedUserId = null;
      state.impersonatedEmail = null;

      scheduleTokenRefresh(stashedToken);

      log.info('Impersonation stopped; admin token restored');
      return { success: true };
    }
  };
}

export const authStore = createAuthStore();
