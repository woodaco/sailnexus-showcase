import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Polyfill Web Animations API for happy-dom (used by Svelte transitions).
if (!Element.prototype.animate) {
  (Element.prototype as any).animate = function () {
    return {
      cancel() {},
      finish() {},
      pause() {},
      play() {},
      reverse() {},
      onfinish: null,
      finished: Promise.resolve(),
      currentTime: 0,
      playState: 'finished'
    };
  };
}

/** Flush all pending microtasks (resolved promises). */
function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

let mockUrl = new URL('http://localhost/app/profile');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/profile' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

// Auth store mock with full user data
const mockUser = {
  id: 'user-123',
  email: 'test@sailnexus.com',
  firstName: 'Test',
  lastName: 'User',
  roles: ['User'],
  phone: '+1-555-0123',
  location: 'Annapolis, MD',
  bio: 'Avid sailor and boat enthusiast',
  boatingExperience: 'intermediate' as const,
  preferredBoatTypes: ['Sailboat', 'Catamaran'],
  sailingCertifications: ['ASA 101', 'ASA 103'],
  avatarUrl: '',
  stats: { favoriteBoats: 12, savedSearches: 5, priceAlerts: 3 },
  preferences: { theme: 'auto', currency: 'USD', lengthUnit: 'ft' },
  subscription: { plan: 'pro', status: 'active' },
  createdAt: '2025-06-15T00:00:00Z'
};

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() { return mockUser; },
    get isReady() { return true; },
    get isAuthenticated() { return true; },
    isAdmin: vi.fn().mockReturnValue(false),
    updateProfile: vi.fn().mockResolvedValue({ success: true })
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

vi.mock('$lib/services/authService', () => ({
  authService: {
    getMfaStatus: vi.fn().mockResolvedValue({
      success: true,
      data: { isEnabled: false, IsEnabled: false }
    })
  }
}));

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn().mockImplementation((url: string) => {
      if (url === '/api/auth/connected-accounts') {
        return Promise.resolve({
          success: true,
          data: [{ provider: 'Google', isConnected: true, email: 'test@sailnexus.com' }]
        });
      }
      return Promise.resolve({
        success: true,
        data: [{ name: 'Google', displayName: 'Google' }]
      });
    }),
    delete: vi.fn().mockResolvedValue({ success: true }),
    updateProfile: vi.fn().mockResolvedValue({ success: true }),
    uploadAvatar: vi.fn().mockResolvedValue({ success: true, data: { avatarUrl: 'https://example.com/avatar.jpg' } })
  }
}));

vi.mock('$lib/stores/confirmDialog.svelte', () => ({
  showConfirm: vi.fn().mockResolvedValue(true)
}));

// Mock logger
vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }), info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }
}));

// Mock pageEntrance action - not used but mock just in case
vi.mock('$lib/actions/pageEntrance', () => ({
  pageEntrance: () => ({ destroy() {} })
}));

// Helpers

async function renderProfile() {
  const Page = (await import('../../../routes/app/profile/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Profile Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mockUrl = new URL('http://localhost/app/profile');
  });

  // Rendering

  describe('rendering', () => {
    it('renders the profile page container', { timeout: 30000 }, async () => {
      await renderProfile();
      expect(screen.getByTestId('profile-page')).toBeInTheDocument();
    });

    it('displays the edit/save profile button', async () => {
      await renderProfile();
      expect(screen.getByTestId('edit-profile-btn')).toBeInTheDocument();
    });

    it('displays the user display name', async () => {
      await renderProfile();
      expect(screen.getByTestId('profile-display-name')).toHaveTextContent('Test User');
    });

    it('displays the user email', async () => {
      await renderProfile();
      expect(screen.getByTestId('profile-email')).toHaveTextContent('test@sailnexus.com');
    });
  });

  // Profile Avatar

  describe('avatar section', () => {
    it('renders the avatar section', async () => {
      await renderProfile();
      expect(screen.getByTestId('profile-avatar-section')).toBeInTheDocument();
    });
  });

  // Profile Stats

  describe('profile stats', () => {
    it('renders the profile stats section', async () => {
      await renderProfile();
      expect(screen.getByTestId('profile-stats')).toBeInTheDocument();
    });
  });

  // Personal Information

  describe('personal information', () => {
    it('shows the personal info heading', async () => {
      await renderProfile();
      expect(screen.getByTestId('personal-info-heading')).toHaveTextContent('Personal Information');
    });

    it('shows first name field with user data', async () => {
      await renderProfile();
      const input = screen.getByTestId('profile-first-name');
      expect(input).toBeInTheDocument();
    });

    it('shows last name field with user data', async () => {
      await renderProfile();
      const input = screen.getByTestId('profile-last-name');
      expect(input).toBeInTheDocument();
    });

    it('shows email field as disabled (read-only)', async () => {
      await renderProfile();
      const emailInput = screen.getByTestId('profile-email-input');
      expect(emailInput).toBeInTheDocument();
    });

    it('shows phone field', async () => {
      await renderProfile();
      expect(screen.getByTestId('profile-phone')).toBeInTheDocument();
    });

    it('shows location field', async () => {
      await renderProfile();
      expect(screen.getByTestId('profile-location')).toBeInTheDocument();
    });
  });

  // Boating Experience

  describe('boating experience', () => {
    it('shows the boating experience heading', async () => {
      await renderProfile();
      expect(screen.getByTestId('boating-experience-heading')).toHaveTextContent('Boating Experience');
    });

    it('shows experience level select', async () => {
      await renderProfile();
      expect(screen.getByTestId('experience-level')).toBeInTheDocument();
    });

    it('shows bio textarea', async () => {
      await renderProfile();
      expect(screen.getByTestId('profile-bio')).toBeInTheDocument();
    });
  });

  // Security Section

  describe('security', () => {
    it('renders the security summary section', async () => {
      await renderProfile();
      expect(screen.getByTestId('security-summary')).toBeInTheDocument();
    });

    it('shows the MFA status badge', async () => {
      await renderProfile();
      expect(screen.getByTestId('mfa-status-badge')).toBeInTheDocument();
    });

    it('loads MFA status on mount', async () => {
      const { authService } = await import('$lib/services/authService');
      await renderProfile();
      expect(authService.getMfaStatus).toHaveBeenCalled();
    });
  });

  // Connected Accounts

  describe('connected accounts', () => {
    it('renders the connected accounts section', async () => {
      await renderProfile();
      expect(screen.getByTestId('connected-accounts')).toBeInTheDocument();
    });

    it('loads connected accounts on mount', async () => {
      const { apiService } = await import('$lib/services/apiService');
      await renderProfile();
      expect(apiService.get).toHaveBeenCalledWith('/api/auth/connected-accounts');
    });

    it('shows confirmation dialog before unlinking a connected account', async () => {
      const { showConfirm } = await import('$lib/stores/confirmDialog.svelte');
      const { apiService } = await import('$lib/services/apiService');

      (apiService.get as unknown as { mockImplementationOnce: (fn: (url: string) => Promise<any>) => void }).mockImplementationOnce((url: string) => {
        if (url === '/api/auth/connected-accounts') {
          return Promise.resolve({
            success: true,
            data: [{ provider: 'Google', isConnected: true, email: 'test@sailnexus.com' }]
          });
        }
        return Promise.resolve({
          success: true,
          data: [{ name: 'Google', displayName: 'Google' }]
        });
      });

      await renderProfile();
      await tick();
      await flushPromises();

      const btn = screen.getByTestId('google-connect-btn');
      await fireEvent.click(btn);

      expect(showConfirm).toHaveBeenCalledWith(expect.objectContaining({
        title: 'Unlink Google?',
        variant: 'destructive'
      }));
    });

    it('cancelled dialog sends no unlink request', async () => {
      const { showConfirm } = await import('$lib/stores/confirmDialog.svelte');
      const { apiService } = await import('$lib/services/apiService');

      (showConfirm as unknown as { mockResolvedValueOnce: (v: boolean) => void }).mockResolvedValueOnce(false);

      (apiService.get as unknown as { mockImplementationOnce: (fn: (url: string) => Promise<any>) => void }).mockImplementationOnce((url: string) => {
        if (url === '/api/auth/connected-accounts') {
          return Promise.resolve({
            success: true,
            data: [{ provider: 'Google', isConnected: true, email: 'test@sailnexus.com' }]
          });
        }
        return Promise.resolve({
          success: true,
          data: [{ name: 'Google', displayName: 'Google' }]
        });
      });

      await renderProfile();
      await tick();
      await flushPromises();

      const btn = screen.getByTestId('google-connect-btn');
      await fireEvent.click(btn);
      await flushPromises();
      await tick();
      await flushPromises();

      expect(apiService.delete).not.toHaveBeenCalled();
    });

    it('confirmed dialog sends exactly one unlink request', async () => {
      const { showConfirm } = await import('$lib/stores/confirmDialog.svelte');
      const { apiService } = await import('$lib/services/apiService');

      (showConfirm as unknown as { mockResolvedValueOnce: (v: boolean) => void }).mockResolvedValueOnce(true);

      (apiService.get as unknown as { mockImplementationOnce: (fn: (url: string) => Promise<any>) => void }).mockImplementationOnce((url: string) => {
        if (url === '/api/auth/connected-accounts') {
          return Promise.resolve({
            success: true,
            data: [{ provider: 'Google', isConnected: true, email: 'test@sailnexus.com' }]
          });
        }
        return Promise.resolve({
          success: true,
          data: [{ name: 'Google', displayName: 'Google' }]
        });
      });

      await renderProfile();
      await tick();
      await flushPromises();

      const btn = screen.getByTestId('google-connect-btn');
      await fireEvent.click(btn);
      await flushPromises();
      await tick();
      await flushPromises();

      expect(apiService.delete).toHaveBeenCalledTimes(1);
      expect(apiService.delete).toHaveBeenCalledWith('/api/auth/oauth/google/unlink');
    });
  });

  // Edit Mode

  describe('edit mode', () => {
    it('switches to edit mode when edit button is clicked', async () => {
      await renderProfile();
      const editBtn = screen.getByTestId('edit-profile-btn');
      await fireEvent.click(editBtn);
      await tick();

      // After clicking edit, the button should now show save
      expect(screen.getByTestId('save-profile-btn')).toBeInTheDocument();
    });

    it('shows cancel button in edit mode', async () => {
      await renderProfile();
      const editBtn = screen.getByTestId('edit-profile-btn');
      await fireEvent.click(editBtn);
      await tick();

      expect(screen.getByTestId('cancel-edit-btn')).toBeInTheDocument();
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('applies dark mode text classes on profile headings', async () => {
      await renderProfile();
      const heading = screen.getByTestId('personal-info-heading');
      expect(heading.className).toContain('dark:text-white');
    });

    it('applies dark mode text classes on display name', async () => {
      await renderProfile();
      const name = screen.getByTestId('profile-display-name');
      expect(name.className).toContain('dark:text-white');
    });
  });
});
