/**
 * Tests for AuthService - authentication, user management, and MFA operations
 */

// Mock the notifications store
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

// Mock the config module
vi.mock('$lib/config', () => ({
  config: {
    apiUrl: 'http://localhost:5000',
    imageServiceUrl: 'http://localhost:5000',
    isDev: true,
    isProd: false,
    mode: 'development',
  },
  API_BASE_URL: 'http://localhost:5000',
}));

// Mock the subscriptionStore to prevent dynamic import issues
vi.mock('$lib/stores/subscriptionStore.svelte', () => ({
  subscriptionStore: {
    handleLimitError: vi.fn(),
  },
}));

import { authService } from '../authService';
import { apiService } from '../apiService';

// Helper to create a mock Response
function mockResponse(body: unknown, init?: ResponseInit): Response {
  const responseBody = typeof body === 'string' ? body : JSON.stringify(body);
  return new Response(responseBody, {
    status: init?.status ?? 200,
    statusText: init?.statusText ?? 'OK',
    headers: { 'Content-Type': 'application/json', ...(init?.headers as Record<string, string>) },
  });
}

describe('AuthService', () => {
  let fetchSpy: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    localStorage.clear();
    (localStorage.getItem as ReturnType<typeof vi.fn>).mockClear();
    (localStorage.setItem as ReturnType<typeof vi.fn>).mockClear();
    (localStorage.removeItem as ReturnType<typeof vi.fn>).mockClear();

    fetchSpy = vi.fn();
    vi.stubGlobal('fetch', fetchSpy);
    Object.defineProperty(window, 'fetch', { value: fetchSpy, writable: true, configurable: true });

    // Pre-seed CSRF token so state-changing requests don't consume a mock
    // response fetching /api/auth/csrf-token
    (apiService as unknown as { csrfToken: string }).csrfToken = 'test-csrf-token';
  });

  // login
  describe('login()', () => {
    it('sends POST to /api/auth/login with credentials', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { token: 'abc', user: { id: '1' } } })
      );
      const result = await authService.login({ email: 'test@test.com', password: 'pass123' });
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/login'),
        expect.objectContaining({ method: 'POST' })
      );
      expect(result.success).toBe(true);
    });

    it('includes email and password in request body', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { token: 'abc' } })
      );
      await authService.login({ email: 'user@example.com', password: 'secret' });
      const body = JSON.parse(fetchSpy.mock.calls[0][1].body);
      expect(body.email).toBe('user@example.com');
      expect(body.password).toBe('secret');
    });

    it('returns login response data on success', async () => {
      const loginData = { token: 'jwt_token', refreshToken: 'refresh_123', user: { id: '1', email: 'test@test.com' } };
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: loginData })
      );
      const result = await authService.login({ email: 'test@test.com', password: 'pass' });
      expect(result.data).toEqual(loginData);
    });

    it('returns error on failed login', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ message: 'Invalid credentials' }, { status: 401, statusText: 'Unauthorized' })
      );
      const result = await authService.login({ email: 'test@test.com', password: 'wrong' });
      expect(result.success).toBe(false);
    });
  });

  // register
  describe('register()', () => {
    it('sends POST to /api/auth/register with registration data', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { message: 'Registration successful' } })
      );
      await authService.register({
        email: 'new@test.com',
        password: 'Pass123!',
        confirmPassword: 'Pass123!',
        firstName: 'John',
        lastName: 'Doe',
      });
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/register'),
        expect.objectContaining({ method: 'POST' })
      );
    });

    it('returns success message on successful registration', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { message: 'Registration successful' } })
      );
      const result = await authService.register({
        email: 'new@test.com',
        password: 'Pass123!',
        confirmPassword: 'Pass123!',
        firstName: 'John',
        lastName: 'Doe',
      });
      expect(result.success).toBe(true);
    });
  });

  // verifyAuth
  describe('verifyAuth()', () => {
    it('sends GET to /api/auth/verify', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { isValid: true } })
      );
      await authService.verifyAuth();
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/verify'),
        expect.objectContaining({ method: 'GET' })
      );
    });

    it('returns isValid status', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { isValid: true, user: { id: '1' } } })
      );
      const result = await authService.verifyAuth();
      expect(result.success).toBe(true);
    });
  });

  // refreshAuthToken
  describe('refreshAuthToken()', () => {
    it('sends POST to /api/auth/refresh-token', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { token: 'new_token' } })
      );
      await authService.refreshAuthToken();
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/refresh-token'),
        expect.objectContaining({ method: 'POST' })
      );
    });
  });

  // logoutUser
  describe('logoutUser()', () => {
    it('sends POST to /api/auth/logout', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { message: 'Logged out' } })
      );
      const result = await authService.logoutUser();
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/logout'),
        expect.objectContaining({ method: 'POST' })
      );
      expect(result.success).toBe(true);
    });
  });

  // Token management delegation
  describe('token management', () => {
    it('setAuthToken delegates to apiService', () => {
      authService.setAuthToken('token_123');
      expect(localStorage.setItem).toHaveBeenCalledWith('auth_token', 'token_123');
    });

    it('getAuthToken returns current token', () => {
      authService.setAuthToken('token_abc');
      expect(authService.getAuthToken()).toBe('token_abc');
    });

    it('clearAuthToken removes the token', () => {
      authService.setAuthToken('token_abc');
      authService.clearAuthToken();
      expect(localStorage.removeItem).toHaveBeenCalledWith('auth_token');
    });
  });

  // Profile and password operations
  describe('profile operations', () => {
    it('updateUserProfile sends PUT to /api/auth/profile', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { message: 'Profile updated' } })
      );
      await authService.updateUserProfile({ firstName: 'Jane' });
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/profile'),
        expect.objectContaining({ method: 'PUT' })
      );
    });

    it('changeUserPassword sends POST to /api/auth/change-password', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { message: 'Password changed' } })
      );
      await authService.changeUserPassword({ currentPassword: 'old', newPassword: 'new', confirmPassword: 'new' });
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/change-password'),
        expect.objectContaining({ method: 'POST' })
      );
    });

    it('requestPasswordReset sends POST to /api/auth/forgot-password', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { message: 'Email sent' } })
      );
      await authService.requestPasswordReset('user@test.com');
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/api/auth/forgot-password'),
        expect.objectContaining({ method: 'POST' })
      );
    });

    it('resetPassword sends POST to /api/auth/reset-password', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { message: 'Password reset' } })
      );
      await authService.resetPassword('reset_token_123', 'user@test.com', 'NewPass!');
      const body = JSON.parse(fetchSpy.mock.calls[0][1].body);
      expect(body.token).toBe('reset_token_123');
      expect(body.email).toBe('user@test.com');
      expect(body.newPassword).toBe('NewPass!');
    });
  });

  // MFA methods
  describe('MFA operations', () => {
    it('getMfaSetup sends GET to /api/mfa/setup', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { qrCodeUri: 'otpauth://totp/...', manualEntryKey: 'ABC123' } })
      );
      const result = await authService.getMfaSetup();
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/api/mfa/setup'),
        expect.objectContaining({ method: 'GET' })
      );
      expect(result.success).toBe(true);
    });

    it('getMfaStatus sends GET to /api/mfa/status', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { isEnabled: false, remainingRecoveryCodes: 0 } })
      );
      const result = await authService.getMfaStatus();
      expect(result.success).toBe(true);
    });

    it('enableMfa sends POST to /api/mfa/enable with code', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { success: true, recoveryCodes: ['code1', 'code2'] } })
      );
      await authService.enableMfa('123456');
      const body = JSON.parse(fetchSpy.mock.calls[0][1].body);
      expect(body.code).toBe('123456');
    });

    it('disableMfa sends POST to /api/mfa/disable with code', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { success: true } })
      );
      await authService.disableMfa('654321');
      const body = JSON.parse(fetchSpy.mock.calls[0][1].body);
      expect(body.code).toBe('654321');
    });

    it('validateMfa sends POST with X-MFA-Token header', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { token: 'jwt', user: { id: '1' } } })
      );
      await authService.validateMfa('123456', 'mfa_tok_abc');
      const callArgs = fetchSpy.mock.calls[0][1];
      expect(callArgs.headers['X-MFA-Token']).toBe('mfa_tok_abc');
    });

    it('validateRecoveryCode sends POST with X-MFA-Token header', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { token: 'jwt', user: { id: '1' } } })
      );
      await authService.validateRecoveryCode('RECOVERY-CODE', 'mfa_tok_xyz');
      const callArgs = fetchSpy.mock.calls[0][1];
      expect(callArgs.headers['X-MFA-Token']).toBe('mfa_tok_xyz');
      const body = JSON.parse(callArgs.body);
      expect(body.code).toBe('RECOVERY-CODE');
    });

    it('generateRecoveryCodes sends POST to /api/mfa/recovery-codes', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { recoveryCodes: ['a', 'b', 'c'] } })
      );
      const result = await authService.generateRecoveryCodes();
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/api/mfa/recovery-codes'),
        expect.objectContaining({ method: 'POST' })
      );
      expect(result.success).toBe(true);
    });
  });

  // Preferences and subscription
  describe('preferences and subscription', () => {
    it('getUserPreferences sends GET to /auth/preferences', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { theme: 'dark' } })
      );
      await authService.getUserPreferences();
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/auth/preferences'),
        expect.objectContaining({ method: 'GET' })
      );
    });

    it('updateUserPreferences sends PUT with preferences data', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { theme: 'light' } })
      );
      await authService.updateUserPreferences({ theme: 'light', currency: 'EUR' });
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/auth/preferences'),
        expect.objectContaining({ method: 'PUT' })
      );
    });

    it('getSubscriptionStatus sends GET to /api/subscription/status', async () => {
      fetchSpy.mockResolvedValueOnce(
        mockResponse({ success: true, data: { plan: 'pro', status: 'active' } })
      );
      await authService.getSubscriptionStatus();
      expect(fetchSpy).toHaveBeenCalledWith(
        expect.stringContaining('/api/subscription/status'),
        expect.objectContaining({ method: 'GET' })
      );
    });
  });
});
