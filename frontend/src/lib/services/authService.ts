import { apiService, type ApiResponse } from './apiService';
import type {
  MfaSetupResponse,
  MfaStatusResponse,
  EnableMfaResponse,
  GenerateRecoveryCodesResponse,
  LoginWithMfaResponse
} from '../types/mfa';

/** S19: a session's token pair as the server returns it (SessionTokensDto). */
export interface SessionTokens {
  token: string;
  refreshToken?: string | null;
}

export interface LoginRequest {
  email: string;
  password: string;
  rememberMe?: boolean;
}

export interface RegisterRequest {
  email: string;
  password: string;
  confirmPassword: string;
  firstName: string;
  lastName: string;
}

/** User preferences shape returned by the API */
export interface UserPreferences {
  theme?: string;
  language?: string;
  currency?: string;
  measurementUnit?: string;
  emailNotifications?: boolean;
  pushNotifications?: boolean;
  digestFrequency?: string;
  [key: string]: unknown;
}

/** User subscription status returned by the API */
export interface UserSubscription {
  plan?: string;
  status?: string;
  renewsOn?: string;
  features?: string[];
  [key: string]: unknown;
}

/** User stats returned by the API */
export interface UserStats {
  favoritesCount?: number;
  alertsCount?: number;
  savedSearchesCount?: number;
  lastLogin?: string;
  [key: string]: unknown;
}

/** Profile update request */
export interface ProfileUpdateRequest {
  firstName?: string;
  lastName?: string;
  avatar?: string;
  [key: string]: unknown;
}

export interface LoginResponse {
  token?: string;
  refreshToken?: string;
  user?: {
    id: string;
    email: string;
    firstName: string;
    lastName: string;
    avatar?: string;
    roles: string[];
    preferences: UserPreferences;
    subscription: UserSubscription;
    stats: UserStats;
  };
  requiresMfa?: boolean;
  mfaToken?: string;
}

export interface PasswordChangeRequest {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
}

export interface PasswordResetRequest {
  email: string;
}

export interface ResetPasswordRequest {
  token: string;
  email: string;
  newPassword: string;
}

class AuthService {
  async login(credentials: LoginRequest): Promise<ApiResponse<LoginResponse>> {
    return apiService.post<LoginResponse>('/api/auth/login', credentials);
  }

  async register(data: RegisterRequest): Promise<ApiResponse<{ message: string }>> {
    return apiService.post<{ message: string }>('/api/auth/register', data);
  }

  async verifyAuth(): Promise<ApiResponse<{ isValid: boolean; user?: LoginResponse['user'] }>> {
    return apiService.get('/api/auth/verify');
  }

  async refreshAuthToken(): Promise<ApiResponse<{ token: string }>> {
    return apiService.post('/api/auth/refresh-token');
  }

  async logoutUser(): Promise<ApiResponse<{ message: string }>> {
    return apiService.post<{ message: string }>('/api/auth/logout');
  }

  async updateUserProfile(updates: ProfileUpdateRequest): Promise<ApiResponse<{ message: string }>> {
    return apiService.put<{ message: string }>('/api/auth/profile', updates);
  }

  /**
   * S19: the server ends every session and returns the caller's NEW session pair
   * (SessionTokensDto); the caller must store it via authStore.applySessionTokens.
   */
  async changeUserPassword(data: PasswordChangeRequest): Promise<ApiResponse<SessionTokens>> {
    return apiService.post<SessionTokens>('/api/auth/change-password', data);
  }

  async requestPasswordReset(email: string): Promise<ApiResponse<{ message: string }>> {
    return apiService.post<{ message: string }>('/api/auth/forgot-password', { email });
  }

  async resetPassword(token: string, email: string, newPassword: string): Promise<ApiResponse<{ message: string }>> {
    // W2-1: backend needs email (or userId) to look up the user the token
    // was issued for. Without this the reset is silently a no-op.
    return apiService.post<{ message: string }>('/api/auth/reset-password', { token, email, newPassword });
  }

  async uploadAvatar(file: File): Promise<ApiResponse<{ avatarUrl: string }>> {
    const formData = new FormData();
    formData.append('avatar', file);
    
    return apiService.request('/api/auth/avatar', {
      method: 'POST',
      body: formData,
      headers: {
        ...apiService.getAuthHeaders(),
        // Don't set Content-Type for FormData - browser will set it with boundary
      }
    });
  }

  async getUserPreferences(): Promise<ApiResponse<UserPreferences>> {
    return apiService.get<UserPreferences>('/api/auth/preferences');
  }

  async updateUserPreferences(preferences: UserPreferences): Promise<ApiResponse<UserPreferences>> {
    return apiService.put<UserPreferences>('/api/auth/preferences', preferences);
  }

  async getSubscriptionStatus(): Promise<ApiResponse<UserSubscription>> {
    return apiService.get<UserSubscription>('/api/subscription/status');
  }

  setAuthToken(token: string) {
    apiService.setAuthToken(token);
  }

  getAuthToken(): string | null {
    return apiService.getAuthToken();
  }

  clearAuthToken() {
    apiService.clearAuthToken();
  }

  // ACCOUNT MANAGEMENT ENDPOINTS

  async exportUserData(): Promise<Response> {
    const token = apiService.getAuthToken();
    return fetch('/api/auth/export-data', {
      headers: {
        'Authorization': token ? `Bearer ${token}` : ''
      }
    });
  }

  async deleteAccount(confirmationText: string): Promise<ApiResponse<{ message: string }>> {
    return apiService.request<{ message: string }>('/api/auth/account', {
      method: 'DELETE',
      body: JSON.stringify({ confirmationText })
    });
  }

  async getConnectedAccounts(): Promise<ApiResponse<Array<{ provider: string; isConnected: boolean; email?: string }>>> {
    return apiService.get<Array<{ provider: string; isConnected: boolean; email?: string }>>('/api/auth/connected-accounts');
  }

  // MFA (Multi-Factor Authentication) ENDPOINTS

  /**
   * Get MFA setup information including QR code URI and manual entry key
   * Requires authentication
   */
  async getMfaSetup(): Promise<ApiResponse<MfaSetupResponse>> {
    // Every call mints a new TOTP secret; never serve one from the GET
    // dedupe cache to a later wizard start.
    return apiService.get<MfaSetupResponse>('/api/mfa/setup', { cache: 'no-store' });
  }

  /**
   * Get current MFA status for the authenticated user
   * Returns whether MFA is enabled, when it was enabled, last used, and remaining recovery codes
   */
  async getMfaStatus(): Promise<ApiResponse<MfaStatusResponse>> {
    return apiService.get<MfaStatusResponse>('/api/mfa/status');
  }

  /**
   * Enable MFA for the authenticated user
   * Requires a valid TOTP code from the authenticator app to verify setup
   * Returns recovery codes on success
   */
  async enableMfa(code: string): Promise<ApiResponse<EnableMfaResponse>> {
    return apiService.post<EnableMfaResponse>('/api/mfa/enable', { code });
  }

  /**
   * Disable MFA for the authenticated user
   * Requires a valid TOTP code to confirm the action
   */
  async disableMfa(code: string): Promise<ApiResponse<{ success: boolean; message?: string }>> {
    return apiService.post<{ success: boolean; message?: string }>('/api/mfa/disable', { code });
  }

  /**
   * Validate an MFA code during login
   * Requires the mfaToken from the initial login response in the X-MFA-Token header
   * Returns the full authentication response on success
   */
  async validateMfa(code: string, mfaToken: string, rememberDevice: boolean = false): Promise<ApiResponse<LoginWithMfaResponse>> {
    return apiService.post<LoginWithMfaResponse>('/api/mfa/validate', { code, rememberDevice }, {
      headers: {
        'X-MFA-Token': mfaToken
      }
    });
  }

  /**
   * Validate a recovery code during login (when authenticator app is unavailable)
   * Requires the mfaToken from the initial login response in the X-MFA-Token header
   * Returns the full authentication response on success
   * Note: Each recovery code can only be used once
   */
  async validateRecoveryCode(code: string, mfaToken: string, rememberDevice: boolean = false): Promise<ApiResponse<LoginWithMfaResponse>> {
    return apiService.post<LoginWithMfaResponse>('/api/mfa/validate-recovery', { code, rememberDevice }, {
      headers: {
        'X-MFA-Token': mfaToken
      }
    });
  }

  /**
   * Generate new recovery codes for the authenticated user
   * This invalidates all previous recovery codes
   * Requires authentication and active MFA
   */
  async generateRecoveryCodes(): Promise<ApiResponse<GenerateRecoveryCodesResponse>> {
    return apiService.post<GenerateRecoveryCodesResponse>('/api/mfa/recovery-codes');
  }
}

export const authService = new AuthService();
export default authService;
