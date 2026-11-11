// Mock all dependencies BEFORE importing authStore
// The authStore module is loaded lazily to allow mocks to be configured first.

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    setAuthToken: vi.fn(),
    clearAuthToken: vi.fn(),
    getAuthToken: vi.fn(),
    getAuthHeaders: vi.fn(() => ({})),
    post: vi.fn(),
    get: vi.fn(),
    put: vi.fn(),
    request: vi.fn(),
    registerTokenRefreshHandler: vi.fn(),
  }
}));

vi.mock('$lib/services/authService', () => ({
  authService: {
    login: vi.fn(),
    register: vi.fn(),
    verifyAuth: vi.fn(),
    refreshAuthToken: vi.fn(),
    logoutUser: vi.fn(),
    updateUserProfile: vi.fn(),
    changeUserPassword: vi.fn(),
    requestPasswordReset: vi.fn(),
    resetPassword: vi.fn(),
    getSubscriptionStatus: vi.fn(),
    validateMfa: vi.fn(),
    validateRecoveryCode: vi.fn(),
    setAuthToken: vi.fn(),
    getAuthToken: vi.fn(),
    clearAuthToken: vi.fn(),
  },
  default: {
    login: vi.fn(),
  }
}));

vi.mock('$lib/services/signalrService.svelte', () => ({
  signalrService: {
    start: vi.fn().mockResolvedValue(undefined),
    stop: vi.fn().mockResolvedValue(undefined),
    invoke: vi.fn().mockResolvedValue(undefined),
    refreshToken: vi.fn().mockResolvedValue(undefined),
    isStarted: false,
    connectionStarted: false,
    isConnected: false,
  }
}));

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: {
    success: vi.fn(),
    error: vi.fn(),
    warning: vi.fn(),
    info: vi.fn(),
    boat: vi.fn(),
    clear: vi.fn(),
    add: vi.fn()
  },
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
  boat: vi.fn(),
  clear: vi.fn()
}));

vi.mock('$lib/stores/notificationStore.svelte', () => ({
  notificationStore: {
    initialize: vi.fn().mockResolvedValue(undefined),
  }
}));

// Helper: Build a minimal JWT token with a given payload
function buildJwt(payload: Record<string, unknown>): string {
  const header = btoa(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
  const body = btoa(JSON.stringify(payload));
  const signature = 'test-signature';
  return `${header}.${body}.${signature}`;
}

// Helper: Build a JWT token with an expiry time N seconds from now
function buildJwtWithExpiry(secondsFromNow: number, extra: Record<string, unknown> = {}): string {
  const exp = Math.floor(Date.now() / 1000) + secondsFromNow;
  return buildJwt({ exp, ...extra });
}

// Helper: Build a JWT with role claims.
// JwtSecurityTokenHandler maps ClaimTypes.Role → "role" during serialization,
// so real backend tokens put the roles under "role", not the URI form.
function buildJwtWithRoles(roles: string | string[], secondsFromNow = 3600): string {
  return buildJwtWithExpiry(secondsFromNow, {
    role: roles,
  });
}

// Standard user data returned by login endpoint
function makeUserData(overrides: Record<string, unknown> = {}) {
  return {
    id: 'user-1',
    email: 'test@example.com',
    firstName: 'John',
    lastName: 'Doe',
    roles: ['User'],
    preferences: {
      notifications: { priceAlerts: true, newListings: true, marketUpdates: false, weeklyDigest: false, emailFrequency: 'immediate' as const },
      preferences: { currency: 'USD' as const, lengthUnit: 'ft' as const, theme: 'light' as const, defaultSearchRadius: 50, resultsPerPage: 20, showPriceHistory: true, autoSaveSearches: false },
      privacy: { showProfile: true, shareSearchHistory: false, allowAnalytics: true, marketingEmails: false },
    },
    subscription: { plan: 'free', status: 'active', features: [] },
    stats: { totalSearches: 0, favoriteBoats: 0, priceAlerts: 0, timeOnPlatform: 0, lastActive: '' },
    ...overrides,
  };
}

// Standard successful login response
function makeLoginResponse(token: string, overrides: Record<string, unknown> = {}) {
  return {
    success: true,
    data: {
      token,
      refreshToken: 'refresh-abc',
      user: makeUserData(),
      ...overrides,
    },
  };
}

// Tests

describe('authStore', () => {
  // We need to re-import authStore for each test to get fresh state.
  // Since Svelte 5 runes rely on module-level $state, and the store is a
  // module-level singleton created via createAuthStore(), we reset it
  // using authStore.forceReset() in beforeEach.
  let authStore: typeof import('../authStore.svelte')['authStore'];
  let mfaStore: typeof import('../mfaStore.svelte')['mfaStore'];
  let profileStore: typeof import('../profileStore.svelte')['profileStore'];
  let subscriptionStore: typeof import('../subscriptionStore.svelte')['subscriptionStore'];
  let apiService: typeof import('$lib/services/apiService')['apiService'];
  let authService: typeof import('$lib/services/authService')['authService'];
  let signalrService: typeof import('$lib/services/signalrService.svelte')['signalrService'];
  let notifications: typeof import('$lib/stores/toastStore.svelte')['notifications'];
  let notificationStore: typeof import('$lib/stores/notificationStore.svelte')['notificationStore'];

  beforeEach(async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });

    // Import the mocked modules fresh
    const authStoreMod = await import('../authStore.svelte');
    const mfaStoreMod = await import('../mfaStore.svelte');
    const profileStoreMod = await import('../profileStore.svelte');
    const subscriptionStoreMod = await import('../subscriptionStore.svelte');
    const apiMod = await import('$lib/services/apiService');
    const authSvcMod = await import('$lib/services/authService');
    const signalrMod = await import('$lib/services/signalrService.svelte');
    const notifMod = await import('$lib/stores/toastStore.svelte');
    const notifStoreMod = await import('$lib/stores/notificationStore.svelte');

    authStore = authStoreMod.authStore;
    mfaStore = mfaStoreMod.mfaStore;
    profileStore = profileStoreMod.profileStore;
    subscriptionStore = subscriptionStoreMod.subscriptionStore;
    apiService = apiMod.apiService;
    authService = authSvcMod.authService;
    signalrService = signalrMod.signalrService;
    notifications = notifMod.notifications;
    notificationStore = notifStoreMod.notificationStore;

    // Reset the store to clean state before each test
    authStore.forceReset();
    localStorage.clear();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  // extractRolesFromToken (tested indirectly via checkAuth which calls enhanceUserWithRoles)
  describe('extractRolesFromToken (via checkAuth / enhanceUserWithRoles)', () => {
    it('extracts a single role string from a valid JWT', async () => {
      const token = buildJwtWithRoles('Admin');
      const userData = makeUserData({ id: 'u1', email: 'a@b.com' });
      localStorage.setItem('auth_token', token);
      localStorage.setItem('refresh_token', 'rt-1');
      localStorage.setItem('user_data', JSON.stringify(userData));

      await authStore.checkAuth();

      expect(authStore.user?.roles).toContain('Admin');
    });

    it('extracts multiple roles from a valid JWT', async () => {
      const token = buildJwtWithRoles(['Admin', 'SuperAdmin', 'User']);
      const userData = makeUserData({ id: 'u1', email: 'a@b.com' });
      localStorage.setItem('auth_token', token);
      localStorage.setItem('refresh_token', 'rt-1');
      localStorage.setItem('user_data', JSON.stringify(userData));

      await authStore.checkAuth();

      expect(authStore.user?.roles).toEqual(expect.arrayContaining(['Admin', 'SuperAdmin', 'User']));
    });

    it('returns empty roles array for a JWT without role claim', async () => {
      const token = buildJwtWithExpiry(3600); // no role claim
      const userData = makeUserData({ id: 'u1', email: 'a@b.com' });
      localStorage.setItem('auth_token', token);
      localStorage.setItem('refresh_token', 'rt-1');
      localStorage.setItem('user_data', JSON.stringify(userData));

      await authStore.checkAuth();

      expect(authStore.user?.roles).toEqual([]);
    });

    it('returns empty roles array for malformed JWT payload', async () => {
      // Manually craft a JWT with invalid base64 payload
      const token = 'header.!!!invalid-base64!!!.signature';
      const userData = makeUserData({ id: 'u1', email: 'a@b.com' });
      localStorage.setItem('auth_token', token);
      localStorage.setItem('refresh_token', 'rt-1');
      localStorage.setItem('user_data', JSON.stringify(userData));

      // checkAuth will try to parse the token payload, fail, and fall through
      // to the server-decision path. It may still set the user or fail.
      // The roles will default to empty array since token parse fails.
      const result = await authStore.checkAuth();
      // Token is invalid, so checkAuth behavior depends on parsing:
      // The token won't parse for expiry check but catches the error and continues.
      // enhanceUserWithRoles will return [] for roles since extractRolesFromToken catches errors.
      if (result) {
        expect(authStore.user?.roles).toEqual([]);
      }
    });
  });

  // Initial State
  describe('initial state', () => {
    it('has user set to null', () => {
      expect(authStore.user).toBeNull();
    });

    it('has isAuthenticated set to false', () => {
      expect(authStore.isAuthenticated).toBe(false);
    });

    it('has token set to null', () => {
      expect(authStore.token).toBeNull();
    });

    it('has isLoading set to false', () => {
      expect(authStore.isLoading).toBe(false);
    });

    it('has isGuest set to true when not authenticated', () => {
      expect(authStore.isGuest).toBe(true);
    });

    it('has requiresMfa set to false', () => {
      expect(mfaStore.requiresMfa).toBe(false);
    });

    it('has mfaToken set to null', () => {
      expect(mfaStore.mfaToken).toBeNull();
    });

    it('has mfaPendingEmail set to null', () => {
      expect(mfaStore.mfaPendingEmail).toBeNull();
    });
  });

  // login()
  describe('login', () => {
    const credentials = { email: 'test@example.com', password: 'pass123' };

    it('sets isLoading to true during login', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockImplementation(async () => {
        expect(authStore.isLoading).toBe(true);
        return makeLoginResponse(token);
      });

      await authStore.login(credentials);
    });

    it('successful login sets user, token, and isAuthenticated', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));

      const result = await authStore.login(credentials);

      expect(result.success).toBe(true);
      expect(authStore.user).not.toBeNull();
      expect(authStore.user!.email).toBe('test@example.com');
      expect(authStore.token).toBe(token);
      expect(authStore.isAuthenticated).toBe(true);
    });

    it('successful login stores token in localStorage', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));

      await authStore.login(credentials);

      expect(localStorage.setItem).toHaveBeenCalledWith('auth_token', token);
      expect(localStorage.setItem).toHaveBeenCalledWith('refresh_token', 'refresh-abc');
    });

    it('successful login calls apiService.setAuthToken', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));

      await authStore.login(credentials);

      expect(apiService.setAuthToken).toHaveBeenCalledWith(token);
    });

    it('successful login starts SignalR and joins user group', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));

      await authStore.login(credentials);

      expect(signalrService.start).toHaveBeenCalled();
      expect(signalrService.invoke).toHaveBeenCalledWith('notificationHub', 'JoinUserGroup', 'user-1');
    });

    it('successful login initializes notification store', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));

      await authStore.login(credentials);

      expect(notificationStore.initialize).toHaveBeenCalled();
    });

    it('successful login shows success notification', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));

      await authStore.login(credentials);

      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({
          type: 'success',
          title: 'Welcome back!',
        })
      );
    });

    it('successful login resets loginAttempts to 0', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));

      // Login once to fail, then succeed
      vi.mocked(authService.login).mockResolvedValueOnce({
        success: false,
        error: 'bad creds',
      });
      await authStore.login(credentials);

      vi.mocked(authService.login).mockResolvedValueOnce(makeLoginResponse(token));
      await authStore.login(credentials);

      expect(authStore.state.loginAttempts).toBe(0);
    });

    it('successful login stores user_data in localStorage', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));

      await authStore.login(credentials);

      expect(localStorage.setItem).toHaveBeenCalledWith(
        'user_data',
        expect.any(String)
      );
      const stored = JSON.parse(
        (localStorage.setItem as ReturnType<typeof vi.fn>).mock.calls.find(
          (c: string[]) => c[0] === 'user_data'
        )![1]
      );
      expect(stored.email).toBe('test@example.com');
    });

    it('sets isLoading to false after login completes', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));

      await authStore.login(credentials);

      expect(authStore.isLoading).toBe(false);
    });

    it('returns MFA-required result when server demands MFA', async () => {
      vi.mocked(authService.login).mockResolvedValue({
        success: true,
        data: {
          requiresMfa: true,
          mfaToken: 'mfa-token-123',
        },
      });

      const result = await authStore.login(credentials);

      expect(result.success).toBe(false);
      expect(result.requiresMfa).toBe(true);
      expect(result.mfaToken).toBe('mfa-token-123');
      expect(result.email).toBe('test@example.com');
    });

    it('sets MFA state when MFA is required', async () => {
      vi.mocked(authService.login).mockResolvedValue({
        success: true,
        data: {
          requiresMfa: true,
          mfaToken: 'mfa-token-123',
        },
      });

      await authStore.login(credentials);

      expect(mfaStore.requiresMfa).toBe(true);
      expect(mfaStore.mfaToken).toBe('mfa-token-123');
      expect(mfaStore.mfaPendingEmail).toBe('test@example.com');
    });

    it('does not set isAuthenticated when MFA is required', async () => {
      vi.mocked(authService.login).mockResolvedValue({
        success: true,
        data: {
          requiresMfa: true,
          mfaToken: 'mfa-token-123',
        },
      });

      await authStore.login(credentials);

      expect(authStore.isAuthenticated).toBe(false);
      expect(authStore.user).toBeNull();
    });

    it('handles failed login (API returns success:false)', async () => {
      vi.mocked(authService.login).mockResolvedValue({
        success: false,
        error: 'Invalid credentials',
      });

      const result = await authStore.login(credentials);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Invalid credentials');
      expect(authStore.isAuthenticated).toBe(false);
    });

    it('handles failed login when response.data is null', async () => {
      vi.mocked(authService.login).mockResolvedValue({
        success: true,
        data: undefined,
      });

      const result = await authStore.login(credentials);

      expect(result.success).toBe(false);
      expect(authStore.isAuthenticated).toBe(false);
    });

    it('shows error notification on login failure', async () => {
      vi.mocked(authService.login).mockResolvedValue({
        success: false,
        error: 'Invalid credentials',
      });

      await authStore.login(credentials);

      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({
          type: 'error',
          title: 'Login Failed',
        })
      );
    });

    it('handles network/thrown errors during login', async () => {
      vi.mocked(authService.login).mockRejectedValue(new Error('Network error'));

      const result = await authStore.login(credentials);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Network error');
      expect(authStore.isAuthenticated).toBe(false);
    });

    it('sets isLoading to false after failed login', async () => {
      vi.mocked(authService.login).mockRejectedValue(new Error('fail'));

      await authStore.login(credentials);

      expect(authStore.isLoading).toBe(false);
    });

    it('increments loginAttempts on each login call', async () => {
      vi.mocked(authService.login).mockResolvedValue({
        success: false,
        error: 'bad',
      });

      await authStore.login(credentials);
      expect(authStore.state.loginAttempts).toBe(1);

      await authStore.login(credentials);
      expect(authStore.state.loginAttempts).toBe(2);
    });

    it('clears previous MFA state before a new login attempt', async () => {
      // First login triggers MFA
      vi.mocked(authService.login).mockResolvedValueOnce({
        success: true,
        data: { requiresMfa: true, mfaToken: 'mfa-1' },
      });
      await authStore.login(credentials);
      expect(mfaStore.requiresMfa).toBe(true);

      // Second login attempt should clear MFA state before proceeding
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValueOnce(makeLoginResponse(token));
      await authStore.login(credentials);

      expect(mfaStore.requiresMfa).toBe(false);
      expect(mfaStore.mfaToken).toBeNull();
    });

    it('handles login response missing token field', async () => {
      vi.mocked(authService.login).mockResolvedValue({
        success: true,
        data: {
          user: makeUserData(),
          refreshToken: 'rt',
          // no token field
        },
      });

      const result = await authStore.login(credentials);

      expect(result.success).toBe(false);
      expect(result.error).toContain('missing token');
    });

    it('handles login response missing user data', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue({
        success: true,
        data: {
          token,
          refreshToken: 'rt',
          // no user field
        },
      });

      const result = await authStore.login(credentials);

      expect(result.success).toBe(false);
      expect(result.error).toContain('user data is missing');
    });

    it('handles login response user missing id', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue({
        success: true,
        data: {
          token,
          refreshToken: 'rt',
          user: { email: 'a@b.com', firstName: 'X', lastName: 'Y' } as any,
        },
      });

      const result = await authStore.login(credentials);

      expect(result.success).toBe(false);
      expect(result.error).toContain('missing id');
    });

    it('handles login response user missing email', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue({
        success: true,
        data: {
          token,
          refreshToken: 'rt',
          user: { id: 'u1', firstName: 'X', lastName: 'Y' } as any,
        },
      });

      const result = await authStore.login(credentials);

      expect(result.success).toBe(false);
      expect(result.error).toContain('missing email');
    });
  });

  // register()
  describe('register', () => {
    const registerData = {
      email: 'new@user.com',
      password: 'pass123',
      confirmPassword: 'pass123',
      firstName: 'New',
      lastName: 'User',
      agreeToTerms: true,
    };

    it('returns success on successful registration', async () => {
      vi.mocked(authService.register).mockResolvedValue({ success: true });

      const result = await authStore.register(registerData);

      expect(result.success).toBe(true);
    });

    it('shows success notification on registration', async () => {
      vi.mocked(authService.register).mockResolvedValue({ success: true });

      await authStore.register(registerData);

      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Account Created!' })
      );
    });

    it('returns error on failed registration', async () => {
      vi.mocked(authService.register).mockResolvedValue({
        success: false,
        error: 'Email already in use',
      });

      const result = await authStore.register(registerData);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Email already in use');
    });

    it('shows error notification on failed registration', async () => {
      vi.mocked(authService.register).mockResolvedValue({
        success: false,
        error: 'Email already in use',
      });

      await authStore.register(registerData);

      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'error', title: 'Registration Failed' })
      );
    });

    it('sets isLoading to false after registration', async () => {
      vi.mocked(authService.register).mockResolvedValue({ success: true });

      await authStore.register(registerData);

      expect(authStore.isLoading).toBe(false);
    });

    it('handles thrown errors during registration', async () => {
      vi.mocked(authService.register).mockRejectedValue(new Error('Server down'));

      const result = await authStore.register(registerData);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Server down');
    });
  });

  // logout()
  describe('logout', () => {
    async function loginFirst() {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));
      await authStore.login({ email: 'test@example.com', password: 'pass' });
      // Reset mocks after login so we can verify logout calls cleanly
      vi.mocked(apiService.clearAuthToken).mockClear();
      vi.mocked(signalrService.stop).mockClear();
      vi.mocked(signalrService.invoke).mockClear();
    }

    it('clears user after logout', async () => {
      await loginFirst();
      vi.mocked(authService.logoutUser).mockResolvedValue({ success: true });

      await authStore.logout();

      expect(authStore.user).toBeNull();
    });

    it('clears token after logout', async () => {
      await loginFirst();
      vi.mocked(authService.logoutUser).mockResolvedValue({ success: true });

      await authStore.logout();

      expect(authStore.token).toBeNull();
    });

    it('sets isAuthenticated to false after logout', async () => {
      await loginFirst();
      vi.mocked(authService.logoutUser).mockResolvedValue({ success: true });

      await authStore.logout();

      expect(authStore.isAuthenticated).toBe(false);
    });

    it('removes auth items from localStorage', async () => {
      await loginFirst();
      vi.mocked(authService.logoutUser).mockResolvedValue({ success: true });

      await authStore.logout();

      expect(localStorage.removeItem).toHaveBeenCalledWith('auth_token');
      expect(localStorage.removeItem).toHaveBeenCalledWith('refresh_token');
      expect(localStorage.removeItem).toHaveBeenCalledWith('user_data');
    });

    it('calls apiService.clearAuthToken', async () => {
      await loginFirst();
      vi.mocked(authService.logoutUser).mockResolvedValue({ success: true });

      await authStore.logout();

      expect(apiService.clearAuthToken).toHaveBeenCalled();
    });

    it('stops SignalR service', async () => {
      await loginFirst();
      vi.mocked(authService.logoutUser).mockResolvedValue({ success: true });

      await authStore.logout();

      expect(signalrService.stop).toHaveBeenCalled();
    });

    it('leaves SignalR user group before stopping', async () => {
      await loginFirst();
      vi.mocked(authService.logoutUser).mockResolvedValue({ success: true });

      await authStore.logout();

      expect(signalrService.invoke).toHaveBeenCalledWith(
        'notificationHub',
        'LeaveUserGroup',
        'user-1'
      );
    });

    it('shows logout notification', async () => {
      await loginFirst();
      vi.mocked(authService.logoutUser).mockResolvedValue({ success: true });
      vi.mocked(notifications.add).mockClear();

      await authStore.logout();

      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'info', title: 'Logged Out' })
      );
    });

    it('clears MFA state on logout', async () => {
      await loginFirst();
      vi.mocked(authService.logoutUser).mockResolvedValue({ success: true });

      await authStore.logout();

      expect(mfaStore.requiresMfa).toBe(false);
      expect(mfaStore.mfaToken).toBeNull();
      expect(mfaStore.mfaPendingEmail).toBeNull();
    });

    it('completes local cleanup even if API logout call fails', async () => {
      await loginFirst();
      vi.mocked(authService.logoutUser).mockRejectedValue(new Error('Network error'));

      await authStore.logout();

      expect(authStore.user).toBeNull();
      expect(authStore.isAuthenticated).toBe(false);
      expect(apiService.clearAuthToken).toHaveBeenCalled();
    });

    it('calls authService.logoutUser when token is present', async () => {
      await loginFirst();
      vi.mocked(authService.logoutUser).mockResolvedValue({ success: true });

      await authStore.logout();

      expect(authService.logoutUser).toHaveBeenCalled();
    });
  });

  // refreshToken()
  describe('refreshToken', () => {
    it('returns true on successful token refresh', async () => {
      const newToken = buildJwtWithExpiry(3600);
      localStorage.setItem('refresh_token', 'old-refresh');

      vi.mocked(apiService.post).mockResolvedValue({
        success: true,
        data: {
          token: newToken,
          refreshToken: 'new-refresh',
          user: makeUserData(),
        },
      });

      const result = await authStore.refreshToken();

      expect(result).toBe(true);
    });

    it('updates token and user after successful refresh', async () => {
      const newToken = buildJwtWithExpiry(3600);
      localStorage.setItem('refresh_token', 'old-refresh');

      vi.mocked(apiService.post).mockResolvedValue({
        success: true,
        data: {
          token: newToken,
          user: makeUserData({ email: 'refreshed@test.com' }),
          refreshToken: 'new-rt',
        },
      });

      await authStore.refreshToken();

      expect(authStore.token).toBe(newToken);
      expect(authStore.isAuthenticated).toBe(true);
    });

    it('updates localStorage after successful refresh', async () => {
      const newToken = buildJwtWithExpiry(3600);
      localStorage.setItem('refresh_token', 'old-refresh');

      vi.mocked(apiService.post).mockResolvedValue({
        success: true,
        data: {
          token: newToken,
          user: makeUserData(),
          refreshToken: 'new-refresh',
        },
      });

      await authStore.refreshToken();

      expect(localStorage.setItem).toHaveBeenCalledWith('auth_token', newToken);
      expect(localStorage.setItem).toHaveBeenCalledWith('refresh_token', 'new-refresh');
    });

    it('calls apiService.setAuthToken on successful refresh', async () => {
      const newToken = buildJwtWithExpiry(3600);
      localStorage.setItem('refresh_token', 'old-refresh');

      vi.mocked(apiService.post).mockResolvedValue({
        success: true,
        data: {
          token: newToken,
          user: makeUserData(),
        },
      });

      await authStore.refreshToken();

      expect(apiService.setAuthToken).toHaveBeenCalledWith(newToken);
    });

    it('returns false and forces reset when no refresh token available', async () => {
      // no refresh_token in localStorage

      const result = await authStore.refreshToken();

      expect(result).toBe(false);
      expect(authStore.isAuthenticated).toBe(false);
    });

    it('returns false and forces reset when API returns failure', async () => {
      localStorage.setItem('refresh_token', 'old-refresh');

      vi.mocked(apiService.post).mockResolvedValue({
        success: false,
        error: 'Token expired',
      });

      const result = await authStore.refreshToken();

      expect(result).toBe(false);
      expect(authStore.isAuthenticated).toBe(false);
    });

    it('shows session expired notification on refresh failure', async () => {
      localStorage.setItem('refresh_token', 'old-refresh');

      vi.mocked(apiService.post).mockResolvedValue({
        success: false,
        error: 'Token expired',
      });

      await authStore.refreshToken();

      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ title: 'Session Expired' })
      );
    });

    it('returns false and forces reset on network error', async () => {
      localStorage.setItem('refresh_token', 'old-refresh');

      vi.mocked(apiService.post).mockRejectedValue(new Error('Network fail'));

      // refreshTokenWithRetry does exponential backoff across 5 attempts
      // (1s + 2s + 4s + 8s = 15s of real sleeps). Use fake timers so the
      // test completes in milliseconds instead of timing out.
      vi.useFakeTimers();
      try {
        const promise = authStore.refreshToken();
        await vi.runAllTimersAsync();
        const result = await promise;

        expect(result).toBe(false);
        expect(authStore.isAuthenticated).toBe(false);
      } finally {
        vi.useRealTimers();
      }
    });

    it('sets isLoading to false after refresh', async () => {
      localStorage.setItem('refresh_token', 'old-refresh');
      vi.mocked(apiService.post).mockResolvedValue({ success: false });

      await authStore.refreshToken();

      expect(authStore.isLoading).toBe(false);
    });
  });

  // Role getters: isGuest, isPremium, isPro, isAdmin, isEnterprise
  describe('role getters', () => {
    async function loginWithSubscription(plan: string, roles: string[] = ['User']) {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(
        makeLoginResponse(token, {
          user: makeUserData({
            roles,
            subscription: { plan, status: 'active', features: ['feature1', 'feature2'] },
          }),
        })
      );
      await authStore.login({ email: 'test@example.com', password: 'pass' });
    }

    describe('isGuest', () => {
      it('returns true when not authenticated', () => {
        expect(authStore.isGuest).toBe(true);
      });

      it('returns false when authenticated', async () => {
        await loginWithSubscription('free');
        expect(authStore.isGuest).toBe(false);
      });
    });

    describe('isPremium', () => {
      it('returns true for basic plan', async () => {
        await loginWithSubscription('basic');
        expect(authStore.isPremium).toBe(true);
      });

      it('returns true for pro plan', async () => {
        await loginWithSubscription('pro');
        expect(authStore.isPremium).toBe(true);
      });

      it('returns true for enterprise plan', async () => {
        await loginWithSubscription('enterprise');
        expect(authStore.isPremium).toBe(true);
      });

      it('returns false for free plan', async () => {
        await loginWithSubscription('free');
        expect(authStore.isPremium).toBe(false);
      });

      it('returns true for admin plan', async () => {
        await loginWithSubscription('admin');
        expect(authStore.isPremium).toBe(true);
      });

      it('returns true when user has Admin role regardless of plan', async () => {
        await loginWithSubscription('free', ['Admin']);
        expect(authStore.isPremium).toBe(true);
      });
    });

    describe('isPro', () => {
      it('returns true for pro plan', async () => {
        await loginWithSubscription('pro');
        expect(authStore.isPro).toBe(true);
      });

      it('returns true for enterprise plan', async () => {
        await loginWithSubscription('enterprise');
        expect(authStore.isPro).toBe(true);
      });

      it('returns false for basic plan', async () => {
        await loginWithSubscription('basic');
        expect(authStore.isPro).toBe(false);
      });

      it('returns false for free plan', async () => {
        await loginWithSubscription('free');
        expect(authStore.isPro).toBe(false);
      });

      it('returns true for admin plan', async () => {
        await loginWithSubscription('admin');
        expect(authStore.isPro).toBe(true);
      });

      it('returns true when user has Admin role regardless of plan', async () => {
        await loginWithSubscription('free', ['Admin']);
        expect(authStore.isPro).toBe(true);
      });
    });

    describe('isEnterprise', () => {
      it('returns true for enterprise plan', async () => {
        await loginWithSubscription('enterprise');
        expect(authStore.isEnterprise).toBe(true);
      });

      it('returns false for pro plan', async () => {
        await loginWithSubscription('pro');
        expect(authStore.isEnterprise).toBe(false);
      });

      it('returns true for admin plan', async () => {
        await loginWithSubscription('admin');
        expect(authStore.isEnterprise).toBe(true);
      });

      it('returns true when user has Admin role regardless of plan', async () => {
        await loginWithSubscription('free', ['Admin']);
        expect(authStore.isEnterprise).toBe(true);
      });
    });
  });

  // canUseFeature
  describe('canUseFeature', () => {
    async function loginWithFeatures(features: string[], roles: string[] = ['User'], plan = 'pro') {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(
        makeLoginResponse(token, {
          user: makeUserData({
            roles,
            subscription: { plan, status: 'active', features },
          }),
        })
      );
      await authStore.login({ email: 'test@example.com', password: 'pass' });
    }

    it('returns true when feature is in subscription features', async () => {
      await loginWithFeatures(['advanced_search', 'price_alerts']);

      expect(authStore.canUseFeature('advanced_search')).toBe(true);
    });

    it('returns false when feature is not in subscription features', async () => {
      await loginWithFeatures(['basic_search']);

      expect(authStore.canUseFeature('advanced_search')).toBe(false);
    });

    it('returns true for admin user regardless of features list', async () => {
      await loginWithFeatures([], ['Admin']);

      expect(authStore.canUseFeature('any_feature')).toBe(true);
    });

    it('returns true for SuperAdmin user regardless of features list', async () => {
      await loginWithFeatures([], ['SuperAdmin']);

      expect(authStore.canUseFeature('any_feature')).toBe(true);
    });

    it('returns true for admin plan regardless of features list', async () => {
      await loginWithFeatures([], ['User'], 'admin');

      expect(authStore.canUseFeature('any_feature')).toBe(true);
    });

    it('returns false when user is not authenticated', () => {
      expect(authStore.canUseFeature('advanced_search')).toBe(false);
    });
  });

  // Role checking methods
  describe('role checking methods', () => {
    async function loginWithRoles(roles: string[]) {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(
        makeLoginResponse(token, { user: makeUserData({ roles }) })
      );
      await authStore.login({ email: 'test@example.com', password: 'pass' });
    }

    describe('hasRole', () => {
      it('returns true when user has the specified role', async () => {
        await loginWithRoles(['Admin', 'User']);
        expect(authStore.hasRole('Admin')).toBe(true);
      });

      it('returns false when user does not have the specified role', async () => {
        await loginWithRoles(['User']);
        expect(authStore.hasRole('Admin')).toBe(false);
      });

      it('returns false when user is not authenticated', () => {
        expect(authStore.hasRole('Admin')).toBe(false);
      });
    });

    describe('hasAnyRole', () => {
      it('returns true when user has at least one of the specified roles', async () => {
        await loginWithRoles(['User', 'Moderator']);
        expect(authStore.hasAnyRole(['Admin', 'Moderator'])).toBe(true);
      });

      it('returns false when user has none of the specified roles', async () => {
        await loginWithRoles(['User']);
        expect(authStore.hasAnyRole(['Admin', 'SuperAdmin'])).toBe(false);
      });
    });

    describe('hasAllRoles', () => {
      it('returns true when user has all specified roles', async () => {
        await loginWithRoles(['Admin', 'Moderator', 'User']);
        expect(authStore.hasAllRoles(['Admin', 'Moderator'])).toBe(true);
      });

      it('returns false when user is missing some roles', async () => {
        await loginWithRoles(['Admin']);
        expect(authStore.hasAllRoles(['Admin', 'SuperAdmin'])).toBe(false);
      });
    });

    describe('isAdmin', () => {
      it('returns true for Admin role', async () => {
        await loginWithRoles(['Admin']);
        expect(authStore.isAdmin()).toBe(true);
      });

      it('returns true for SuperAdmin role', async () => {
        await loginWithRoles(['SuperAdmin']);
        expect(authStore.isAdmin()).toBe(true);
      });

      it('returns false for non-admin roles', async () => {
        await loginWithRoles(['User', 'Moderator']);
        expect(authStore.isAdmin()).toBe(false);
      });
    });

    describe('isModerator', () => {
      it('returns true for Moderator role', async () => {
        await loginWithRoles(['Moderator']);
        expect(authStore.isModerator()).toBe(true);
      });

      it('returns true for Admin role', async () => {
        await loginWithRoles(['Admin']);
        expect(authStore.isModerator()).toBe(true);
      });

      it('returns false for User role only', async () => {
        await loginWithRoles(['User']);
        expect(authStore.isModerator()).toBe(false);
      });
    });

    describe('canManageScrapers', () => {
      it('returns true for Admin', async () => {
        await loginWithRoles(['Admin']);
        expect(authStore.canManageScrapers()).toBe(true);
      });

      it('returns false for Moderator', async () => {
        await loginWithRoles(['Moderator']);
        expect(authStore.canManageScrapers()).toBe(false);
      });
    });

    describe('canViewAdminPanel', () => {
      it('returns true for Moderator', async () => {
        await loginWithRoles(['Moderator']);
        expect(authStore.canViewAdminPanel()).toBe(true);
      });

      it('returns true for Admin', async () => {
        await loginWithRoles(['Admin']);
        expect(authStore.canViewAdminPanel()).toBe(true);
      });

      it('returns false for regular User', async () => {
        await loginWithRoles(['User']);
        expect(authStore.canViewAdminPanel()).toBe(false);
      });
    });
  });

  // MFA flow
  describe('MFA flow', () => {
    describe('validateMfa', () => {
      it('returns error when no MFA session is active', async () => {
        const result = await mfaStore.validateMfa('123456');

        expect(result.success).toBe(false);
        expect(result.error).toBe('No MFA session active');
      });

      it('successful MFA validation sets user and clears MFA state', async () => {
        vi.mocked(authService.login).mockResolvedValue({
          success: true,
          data: { requiresMfa: true, mfaToken: 'mfa-token-1' },
        });
        await authStore.login({ email: 'test@example.com', password: 'pass' });

        const token = buildJwtWithExpiry(3600);
        vi.mocked(authService.validateMfa).mockResolvedValue({
          success: true,
          data: {
            token,
            refreshToken: 'refresh-mfa',
            user: makeUserData(),
          },
        });

        const result = await mfaStore.validateMfa('123456');

        expect(result.success).toBe(true);
        expect(authStore.isAuthenticated).toBe(true);
        expect(mfaStore.requiresMfa).toBe(false);
        expect(mfaStore.mfaToken).toBeNull();
        expect(mfaStore.mfaPendingEmail).toBeNull();
      });

      it('failed MFA validation returns error', async () => {
        // Set up MFA state
        vi.mocked(authService.login).mockResolvedValue({
          success: true,
          data: { requiresMfa: true, mfaToken: 'mfa-token-1' },
        });
        await authStore.login({ email: 'test@example.com', password: 'pass' });

        vi.mocked(authService.validateMfa).mockResolvedValue({
          success: false,
          error: 'Invalid code',
        });

        const result = await mfaStore.validateMfa('000000');

        expect(result.success).toBe(false);
        expect(result.error).toBe('Invalid code');
      });

      it('MFA validation starts SignalR after success', async () => {
        vi.mocked(authService.login).mockResolvedValue({
          success: true,
          data: { requiresMfa: true, mfaToken: 'mfa-token-1' },
        });
        await authStore.login({ email: 'test@example.com', password: 'pass' });
        vi.mocked(signalrService.start).mockClear();

        const token = buildJwtWithExpiry(3600);
        vi.mocked(authService.validateMfa).mockResolvedValue({
          success: true,
          data: { token, refreshToken: 'rt', user: makeUserData() },
        });

        await mfaStore.validateMfa('123456');

        expect(signalrService.start).toHaveBeenCalled();
      });

      it('MFA validation stores tokens in localStorage', async () => {
        vi.mocked(authService.login).mockResolvedValue({
          success: true,
          data: { requiresMfa: true, mfaToken: 'mfa-token-1' },
        });
        await authStore.login({ email: 'test@example.com', password: 'pass' });

        const token = buildJwtWithExpiry(3600);
        vi.mocked(authService.validateMfa).mockResolvedValue({
          success: true,
          data: { token, refreshToken: 'mfa-rt', user: makeUserData() },
        });

        await mfaStore.validateMfa('123456');

        expect(localStorage.setItem).toHaveBeenCalledWith('auth_token', token);
        expect(localStorage.setItem).toHaveBeenCalledWith('refresh_token', 'mfa-rt');
      });
    });

    describe('validateRecoveryCode', () => {
      it('returns error when no MFA session is active', async () => {
        const result = await mfaStore.validateRecoveryCode('recovery-code-1');

        expect(result.success).toBe(false);
        expect(result.error).toBe('No MFA session active');
      });

      it('successful recovery code validation sets user and clears MFA state', async () => {
        vi.mocked(authService.login).mockResolvedValue({
          success: true,
          data: { requiresMfa: true, mfaToken: 'mfa-token-1' },
        });
        await authStore.login({ email: 'test@example.com', password: 'pass' });

        const token = buildJwtWithExpiry(3600);
        vi.mocked(authService.validateRecoveryCode).mockResolvedValue({
          success: true,
          data: { token, refreshToken: 'recovery-rt', user: makeUserData() },
        });

        const result = await mfaStore.validateRecoveryCode('recovery-code-1');

        expect(result.success).toBe(true);
        expect(authStore.isAuthenticated).toBe(true);
        expect(mfaStore.requiresMfa).toBe(false);
      });

      it('shows recovery code warning notification on success', async () => {
        vi.mocked(authService.login).mockResolvedValue({
          success: true,
          data: { requiresMfa: true, mfaToken: 'mfa-token-1' },
        });
        await authStore.login({ email: 'test@example.com', password: 'pass' });
        vi.mocked(notifications.add).mockClear();

        const token = buildJwtWithExpiry(3600);
        vi.mocked(authService.validateRecoveryCode).mockResolvedValue({
          success: true,
          data: { token, refreshToken: 'recovery-rt', user: makeUserData() },
        });

        await mfaStore.validateRecoveryCode('recovery-code-1');

        expect(notifications.add).toHaveBeenCalledWith(
          expect.objectContaining({
            type: 'warning',
            title: 'Recovery Code Used',
          })
        );
      });
    });

    describe('cancelMfa', () => {
      it('clears all MFA state', async () => {
        // Set up MFA state
        vi.mocked(authService.login).mockResolvedValue({
          success: true,
          data: { requiresMfa: true, mfaToken: 'mfa-token-1' },
        });
        await authStore.login({ email: 'test@example.com', password: 'pass' });

        mfaStore.cancelMfa();

        expect(mfaStore.requiresMfa).toBe(false);
        expect(mfaStore.mfaToken).toBeNull();
        expect(mfaStore.mfaPendingEmail).toBeNull();
        expect(authStore.isLoading).toBe(false);
      });
    });
  });

  // checkAuth / initializeFromStorage
  describe('checkAuth (initializeFromStorage)', () => {
    it('returns false when no token in localStorage', async () => {
      const result = await authStore.checkAuth();

      expect(result).toBe(false);
      expect(authStore.isAuthenticated).toBe(false);
    });

    it('returns false when no user_data in localStorage', async () => {
      localStorage.setItem('auth_token', 'some-token');
      localStorage.setItem('refresh_token', 'some-rt');

      const result = await authStore.checkAuth();

      expect(result).toBe(false);
    });

    it('returns false when no refresh_token in localStorage', async () => {
      localStorage.setItem('auth_token', 'some-token');
      localStorage.setItem('user_data', JSON.stringify(makeUserData()));

      const result = await authStore.checkAuth();

      expect(result).toBe(false);
    });

    it('returns false for invalid token format "undefined"', async () => {
      localStorage.setItem('auth_token', 'undefined');
      localStorage.setItem('refresh_token', 'rt');
      localStorage.setItem('user_data', JSON.stringify(makeUserData()));

      const result = await authStore.checkAuth();

      expect(result).toBe(false);
      expect(apiService.clearAuthToken).toHaveBeenCalled();
    });

    it('returns false for invalid token format "null"', async () => {
      localStorage.setItem('auth_token', 'null');
      localStorage.setItem('refresh_token', 'rt');
      localStorage.setItem('user_data', JSON.stringify(makeUserData()));

      const result = await authStore.checkAuth();

      expect(result).toBe(false);
    });

    it('returns false for empty token', async () => {
      localStorage.setItem('auth_token', '   ');
      localStorage.setItem('refresh_token', 'rt');
      localStorage.setItem('user_data', JSON.stringify(makeUserData()));

      const result = await authStore.checkAuth();

      expect(result).toBe(false);
    });

    it('returns false for very short token (< 10 chars)', async () => {
      localStorage.setItem('auth_token', 'short');
      localStorage.setItem('refresh_token', 'rt');
      localStorage.setItem('user_data', JSON.stringify(makeUserData()));

      const result = await authStore.checkAuth();

      expect(result).toBe(false);
    });

    it('returns false for expired token and shows notification', async () => {
      const expiredToken = buildJwtWithExpiry(-3600); // expired 1 hour ago
      localStorage.setItem('auth_token', expiredToken);
      localStorage.setItem('refresh_token', 'rt');
      localStorage.setItem('user_data', JSON.stringify(makeUserData()));

      const result = await authStore.checkAuth();

      expect(result).toBe(false);
      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'warning', title: 'Session Expired' })
      );
    });

    it('returns true and restores state for valid token and user', async () => {
      const token = buildJwtWithExpiry(3600);
      const userData = makeUserData();
      localStorage.setItem('auth_token', token);
      localStorage.setItem('refresh_token', 'rt');
      localStorage.setItem('user_data', JSON.stringify(userData));

      const result = await authStore.checkAuth();

      expect(result).toBe(true);
      expect(authStore.isAuthenticated).toBe(true);
      expect(authStore.token).toBe(token);
      expect(authStore.user).not.toBeNull();
    });

    it('calls apiService.setAuthToken when restoring from localStorage', async () => {
      const token = buildJwtWithExpiry(3600);
      localStorage.setItem('auth_token', token);
      localStorage.setItem('refresh_token', 'rt');
      localStorage.setItem('user_data', JSON.stringify(makeUserData()));

      await authStore.checkAuth();

      expect(apiService.setAuthToken).toHaveBeenCalledWith(token);
    });

    it('starts SignalR when restoring a valid session', async () => {
      const token = buildJwtWithExpiry(3600);
      localStorage.setItem('auth_token', token);
      localStorage.setItem('refresh_token', 'rt');
      localStorage.setItem('user_data', JSON.stringify(makeUserData()));

      await authStore.checkAuth();

      expect(signalrService.start).toHaveBeenCalled();
    });

    it('sets isLoading to false and isReady to true after checkAuth', async () => {
      const result = await authStore.checkAuth();

      expect(authStore.isLoading).toBe(false);
      expect(authStore.state.isReady).toBe(true);
    });

    it('returns false for invalid JSON in user_data', async () => {
      const token = buildJwtWithExpiry(3600);
      localStorage.setItem('auth_token', token);
      localStorage.setItem('refresh_token', 'rt');
      localStorage.setItem('user_data', 'not-json');

      const result = await authStore.checkAuth();

      expect(result).toBe(false);
      expect(authStore.isAuthenticated).toBe(false);
    });

    it('returns false for user_data missing id and email', async () => {
      const token = buildJwtWithExpiry(3600);
      localStorage.setItem('auth_token', token);
      localStorage.setItem('refresh_token', 'rt');
      localStorage.setItem('user_data', JSON.stringify({ firstName: 'X' }));

      const result = await authStore.checkAuth();

      expect(result).toBe(false);
    });

  });

  // updateProfile
  describe('updateProfile', () => {
    async function loginFirst() {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));
      await authStore.login({ email: 'test@example.com', password: 'pass' });
    }

    it('throws when not authenticated', async () => {
      await expect(profileStore.updateProfile({ firstName: 'New' })).rejects.toThrow('Not authenticated');
    });

    it('updates user data on success', async () => {
      await loginFirst();

      vi.mocked(authService.updateUserProfile).mockResolvedValue({
        success: true,
        data: { message: 'Profile updated', firstName: 'Updated' } as any,
      });

      const result = await profileStore.updateProfile({ firstName: 'Updated' });

      expect(result.success).toBe(true);
      expect(authStore.user!.firstName).toBe('Updated');
    });

    it('updates localStorage after profile update', async () => {
      await loginFirst();

      vi.mocked(authService.updateUserProfile).mockResolvedValue({
        success: true,
        data: { message: 'Profile updated', firstName: 'Updated' } as any,
      });

      await profileStore.updateProfile({ firstName: 'Updated' });

      expect(localStorage.setItem).toHaveBeenCalledWith(
        'user_data',
        expect.stringContaining('Updated')
      );
    });

    it('returns error on failed profile update', async () => {
      await loginFirst();

      vi.mocked(authService.updateUserProfile).mockResolvedValue({
        success: false,
        error: 'Validation error',
      });

      const result = await profileStore.updateProfile({ firstName: '' });

      expect(result.success).toBe(false);
      expect(result.error).toBe('Validation error');
    });
  });

  // changePassword
  describe('changePassword', () => {
    async function loginFirst() {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));
      await authStore.login({ email: 'test@example.com', password: 'pass' });
    }

    it('throws when not authenticated', async () => {
      await expect(profileStore.changePassword('old', 'new')).rejects.toThrow('Not authenticated');
    });

    it('returns success on valid password change', async () => {
      await loginFirst();
      vi.mocked(authService.changeUserPassword).mockResolvedValue({ success: true });

      const result = await profileStore.changePassword('old', 'new');

      expect(result.success).toBe(true);
    });

    it('shows success notification on password change', async () => {
      await loginFirst();
      vi.mocked(authService.changeUserPassword).mockResolvedValue({ success: true });
      vi.mocked(notifications.add).mockClear();

      await profileStore.changePassword('old', 'new');

      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Password Changed' })
      );
    });

    it('stores the new session pair the server returns, so the actor stays signed in (S19 / FIND-078)', async () => {
      await loginFirst();
      const newToken = buildJwtWithExpiry(3600, { sid: 'new-session' });
      vi.mocked(apiService.setAuthToken).mockClear();
      vi.mocked(authService.changeUserPassword).mockResolvedValue({
        success: true,
        data: { token: newToken, refreshToken: 'rt-after-password-change' },
      });

      const result = await profileStore.changePassword('old', 'new');

      expect(result.success).toBe(true);
      expect(authStore.token).toBe(newToken);
      expect(authStore.isAuthenticated).toBe(true);
      expect(apiService.setAuthToken).toHaveBeenCalledWith(newToken);
      expect(localStorage.getItem('auth_token')).toBe(newToken);
      expect(localStorage.getItem('refresh_token')).toBe('rt-after-password-change');
      expect(authStore.user?.token).toBe(newToken);
    });

    it('applySessionTokens without a refresh token keeps the stored one', async () => {
      await loginFirst();
      const storedRefresh = localStorage.getItem('refresh_token');
      const newToken = buildJwtWithExpiry(3600);

      authStore.applySessionTokens({ token: newToken });

      expect(authStore.token).toBe(newToken);
      expect(localStorage.getItem('auth_token')).toBe(newToken);
      expect(localStorage.getItem('refresh_token')).toBe(storedRefresh);
    });

    it('returns error on failed password change', async () => {
      await loginFirst();
      vi.mocked(authService.changeUserPassword).mockResolvedValue({
        success: false,
        error: 'Incorrect current password',
      });

      const result = await profileStore.changePassword('wrong', 'new');

      expect(result.success).toBe(false);
      expect(result.error).toBe('Incorrect current password');
    });
  });

  // requestPasswordReset
  describe('requestPasswordReset', () => {
    it('returns success on valid request', async () => {
      vi.mocked(authService.requestPasswordReset).mockResolvedValue({ success: true });

      const result = await profileStore.requestPasswordReset('test@example.com');

      expect(result.success).toBe(true);
    });

    it('shows success notification', async () => {
      vi.mocked(authService.requestPasswordReset).mockResolvedValue({ success: true });

      await profileStore.requestPasswordReset('test@example.com');

      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Reset Email Sent' })
      );
    });

    it('returns error on failure', async () => {
      vi.mocked(authService.requestPasswordReset).mockResolvedValue({
        success: false,
        error: 'Email not found',
      });

      const result = await profileStore.requestPasswordReset('unknown@example.com');

      expect(result.success).toBe(false);
      expect(result.error).toBe('Email not found');
    });
  });

  // resetPassword
  describe('resetPassword', () => {
    it('returns success on valid reset', async () => {
      vi.mocked(authService.resetPassword).mockResolvedValue({ success: true });

      const result = await profileStore.resetPassword('reset-token', 'user@example.com', 'newpass');

      expect(result.success).toBe(true);
    });

    it('shows success notification', async () => {
      vi.mocked(authService.resetPassword).mockResolvedValue({ success: true });

      await profileStore.resetPassword('reset-token', 'user@example.com', 'newpass');

      expect(notifications.add).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'success', title: 'Password Reset' })
      );
    });

    it('returns error on failure', async () => {
      vi.mocked(authService.resetPassword).mockResolvedValue({
        success: false,
        error: 'Token expired',
      });

      const result = await profileStore.resetPassword('bad-token', 'user@example.com', 'newpass');

      expect(result.success).toBe(false);
      expect(result.error).toBe('Token expired');
    });
  });

  // forceReset
  describe('forceReset', () => {
    it('clears all auth state', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));
      await authStore.login({ email: 'test@example.com', password: 'pass' });

      authStore.forceReset();

      expect(authStore.user).toBeNull();
      expect(authStore.token).toBeNull();
      expect(authStore.isAuthenticated).toBe(false);
      expect(authStore.state.loginAttempts).toBe(0);
      expect(authStore.state.isReady).toBe(true);
    });

    it('clears localStorage', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));
      await authStore.login({ email: 'test@example.com', password: 'pass' });
      vi.mocked(localStorage.removeItem).mockClear();

      authStore.forceReset();

      expect(localStorage.removeItem).toHaveBeenCalledWith('auth_token');
      expect(localStorage.removeItem).toHaveBeenCalledWith('refresh_token');
      expect(localStorage.removeItem).toHaveBeenCalledWith('user_data');
    });

    it('calls apiService.clearAuthToken', () => {
      authStore.forceReset();

      expect(apiService.clearAuthToken).toHaveBeenCalled();
    });

    it('clears MFA state', async () => {
      vi.mocked(authService.login).mockResolvedValue({
        success: true,
        data: { requiresMfa: true, mfaToken: 'mfa-1' },
      });
      await authStore.login({ email: 'test@example.com', password: 'pass' });

      authStore.forceReset();

      expect(mfaStore.requiresMfa).toBe(false);
      expect(mfaStore.mfaToken).toBeNull();
    });
  });

  // initialize
  describe('initialize', () => {
    it('calls checkAuth', async () => {
      // initialize() simply delegates to checkAuth()
      const token = buildJwtWithExpiry(3600);
      localStorage.setItem('auth_token', token);
      localStorage.setItem('refresh_token', 'rt');
      localStorage.setItem('user_data', JSON.stringify(makeUserData()));

      await authStore.initialize();

      expect(authStore.isAuthenticated).toBe(true);
      expect(authStore.state.isReady).toBe(true);
    });
  });

  // setLoading
  describe('setLoading', () => {
    it('sets isLoading state', () => {
      authStore.setLoading(true);
      expect(authStore.isLoading).toBe(true);

      authStore.setLoading(false);
      expect(authStore.isLoading).toBe(false);
    });
  });

  // refreshSubscription
  describe('refreshSubscription', () => {
    async function loginFirst() {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));
      await authStore.login({ email: 'test@example.com', password: 'pass' });
    }

    it('returns error when not authenticated', async () => {
      const result = await subscriptionStore.refreshSubscription();

      expect(result.success).toBe(false);
      expect(result.error).toBe('Not authenticated');
    });

    it('updates subscription on success', async () => {
      await loginFirst();

      vi.mocked(apiService.get).mockResolvedValue({
        success: true,
        data: { plan: 'pro', status: 'active', features: ['feature1'] },
      });

      const result = await subscriptionStore.refreshSubscription();

      expect(result.success).toBe(true);
      expect(apiService.get).toHaveBeenCalledWith('/api/subscription/status');
      expect(authStore.user!.subscription.plan).toBe('pro');
      expect(authStore.user!.subscription.features).toContain('feature1');
      expect(JSON.parse(localStorage.getItem('user_data')!).subscription.plan).toBe('pro');
    });

    it('returns error on API failure', async () => {
      await loginFirst();

      vi.mocked(apiService.get).mockResolvedValue({
        success: false,
        error: 'Server error',
      });

      const result = await subscriptionStore.refreshSubscription();

      expect(result.success).toBe(false);
      expect(authStore.user!.subscription.plan).toBe('free');
    });

    it('returns error on thrown exception', async () => {
      await loginFirst();

      vi.mocked(apiService.get).mockRejectedValue(new Error('Network down'));

      const result = await subscriptionStore.refreshSubscription();

      expect(result.success).toBe(false);
      expect(result.error).toBe('Network down');
    });
  });

  // S07 (FIND-108): authStore.user.subscription is never a login-time snapshot.
  describe('one subscription refresh path (FIND-108)', () => {
    function statusAnswer(plan: string, status = 'active') {
      return { success: true, data: { plan, status, features: [`${plan}-feature`] } };
    }

    it('password login replaces the payload plan with the server plan', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token)); // payload says free
      vi.mocked(apiService.get).mockImplementation(async (url: string) =>
        url === '/api/subscription/status' ? statusAnswer('pro') : { success: false });

      await authStore.login({ email: 'test@example.com', password: 'pass' });

      expect(authStore.user!.subscription.plan).toBe('pro');
      expect(authStore.isPro).toBe(true);
      expect(JSON.parse(localStorage.getItem('user_data')!).subscription.plan).toBe('pro');
    });

    it('MFA login replaces the payload plan with the server plan', async () => {
      vi.mocked(authService.login).mockResolvedValue({
        success: true,
        data: { requiresMfa: true, mfaToken: 'mfa-token-1' },
      });
      await authStore.login({ email: 'test@example.com', password: 'pass' });
      vi.mocked(apiService.get).mockImplementation(async (url: string) =>
        url === '/api/subscription/status' ? statusAnswer('enterprise') : { success: false });
      vi.mocked(authService.validateMfa).mockResolvedValue({
        success: true,
        data: { token: buildJwtWithExpiry(3600), refreshToken: 'refresh-mfa', user: makeUserData() },
      });

      const result = await mfaStore.validateMfa('123456');

      expect(result.success).toBe(true);
      expect(authStore.user!.subscription.plan).toBe('enterprise');
      expect(authStore.isEnterprise).toBe(true);
    });

    it('login still succeeds with the payload plan when the status refresh fails', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));
      vi.mocked(apiService.get).mockRejectedValue(new Error('status down'));

      await authStore.login({ email: 'test@example.com', password: 'pass' });

      expect(authStore.isAuthenticated).toBe(true);
      expect(authStore.user!.subscription.plan).toBe('free');
    });

    it('fetchStatus (plan change, cancel, checkout success) writes authStore.user.subscription', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));
      vi.mocked(apiService.get).mockResolvedValue(statusAnswer('free'));
      await authStore.login({ email: 'test@example.com', password: 'pass' });
      expect(authStore.isPro).toBe(false);

      vi.mocked(apiService.get).mockResolvedValue(statusAnswer('pro', 'trialing'));
      await subscriptionStore.fetchStatus();

      expect(authStore.user!.subscription.plan).toBe('pro');
      expect(authStore.user!.subscription.status).toBe('trialing');
      expect(authStore.isPro).toBe(true);
      expect(subscriptionStore.currentSubscription?.planId).toBe('pro');
    });

    it('an answer for a user who signed out meanwhile is not applied to the next user', async () => {
      const token = buildJwtWithExpiry(3600);
      vi.mocked(authService.login).mockResolvedValue(makeLoginResponse(token));
      vi.mocked(apiService.get).mockResolvedValue(statusAnswer('free'));
      await authStore.login({ email: 'test@example.com', password: 'pass' });

      let release!: (v: unknown) => void;
      vi.mocked(apiService.get).mockImplementation(() => new Promise((r) => { release = r; }) as never);
      const inFlight = subscriptionStore.fetchStatus();
      authStore.setUser({ ...authStore.user!, id: 'someone-else', subscription: { plan: 'free', status: 'active', features: [] } });
      release(statusAnswer('enterprise'));
      await inFlight;

      expect(authStore.user!.id).toBe('someone-else');
      expect(authStore.user!.subscription.plan).toBe('free');
    });
  });
});
