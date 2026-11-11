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

let mockUrl = new URL('http://localhost/app/settings');
const mockPageStore = {
  subscribe(fn: (val: unknown) => void) {
    fn({
      url: mockUrl,
      params: {},
      route: { id: '/app/settings' },
      status: 200,
      error: null,
      data: {},
      form: null
    });
    return () => {};
  }
};
vi.mock('$app/stores', () => ({
  page: mockPageStore
}));

// Auth store mock
const mockUser = {
  id: 'user-123',
  email: 'test@sailnexus.com',
  firstName: 'Test',
  lastName: 'User',
  roles: ['User'],
  preferences: { theme: 'auto', currency: 'USD', lengthUnit: 'ft' },
  subscription: { plan: 'pro', status: 'active' }
};

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: {
    get user() { return mockUser; },
    get isReady() { return true; },
    get isAuthenticated() { return true; },
    isAdmin: vi.fn().mockReturnValue(false),
    refreshSubscription: vi.fn().mockResolvedValue({ success: true, data: { plan: 'pro', status: 'active' } }),
    updatePreferences: vi.fn().mockResolvedValue({ success: true }),
    changePassword: vi.fn().mockResolvedValue({ success: true }),
    deleteAccount: vi.fn().mockResolvedValue({ success: true }),
    revokeAllSessions: vi.fn().mockResolvedValue({ success: true }),
    exportData: vi.fn().mockResolvedValue({ success: true, data: {} }),
    logout: vi.fn().mockResolvedValue(undefined)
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

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    updateUserPreferences: vi.fn().mockResolvedValue({ success: true }),
    changePassword: vi.fn().mockResolvedValue({ success: true }),
    deleteAccount: vi.fn().mockResolvedValue({ success: true }),
    exportUserData: vi.fn().mockResolvedValue({ success: true, data: {} }),
    revokeAllSessions: vi.fn().mockResolvedValue({ success: true })
  }
}));

// Mock mode-watcher
vi.mock('mode-watcher', () => ({
  setMode: vi.fn(),
  userPrefersMode: { current: 'system' as any, subscribe: vi.fn() }
}));

// Mock logger
vi.mock('$lib/utils/logger', () => ({
  logger: {
    info: vi.fn(),
    warn: vi.fn(),
    error: vi.fn(),
    debug: vi.fn(),
    scoped: vi.fn(() => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }))
  }
}));

// Mock pageEntrance action - not used in settings but mock just in case
vi.mock('$lib/actions/pageEntrance', () => ({
  pageEntrance: () => ({ destroy() {} })
}));

// Helpers

async function renderSettings(section?: string) {
  if (section) {
    mockUrl = new URL(`http://localhost/app/settings?section=${section}`);
  } else {
    mockUrl = new URL('http://localhost/app/settings');
  }
  const Page = (await import('../../../routes/app/settings/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Settings Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mockUrl = new URL('http://localhost/app/settings');
  });

  // Rendering

  describe('rendering', () => {
    it('renders the settings page container', { timeout: 30000 }, async () => {
      await renderSettings();
      expect(screen.getByTestId('settings-page')).toBeInTheDocument();
    });

    it('renders the settings navigation', async () => {
      await renderSettings();
      expect(screen.getByTestId('settings-nav')).toBeInTheDocument();
    });

    it('renders all navigation items', async () => {
      await renderSettings();
      expect(screen.getByTestId('settings-nav-subscription')).toBeInTheDocument();
      expect(screen.getByTestId('settings-nav-notifications')).toBeInTheDocument();
      expect(screen.getByTestId('settings-nav-preferences')).toBeInTheDocument();
      expect(screen.getByTestId('settings-nav-privacy')).toBeInTheDocument();
      expect(screen.getByTestId('settings-nav-security')).toBeInTheDocument();
    });
  });

  // Subscription Section (default)

  describe('subscription section', () => {
    it('shows subscription heading by default', async () => {
      await renderSettings();
      expect(screen.getByTestId('subscription-heading')).toHaveTextContent('Subscription');
    });

    it('displays the current plan name', async () => {
      await renderSettings();
      expect(screen.getByTestId('current-plan-name')).toBeInTheDocument();
    });
  });

  // Notifications Section

  describe('notifications section', () => {
    it('renders notifications section when navigated to', async () => {
      await renderSettings('notifications');
      expect(screen.getByTestId('notifications-section')).toBeInTheDocument();
    });

    it('shows email and push notification toggles', async () => {
      await renderSettings('notifications');
      expect(screen.getByTestId('toggle-email-notifications')).toBeInTheDocument();
      expect(screen.getByTestId('toggle-push-notifications')).toBeInTheDocument();
    });

    it('shows individual notification type toggles', async () => {
      await renderSettings('notifications');
      expect(screen.getByTestId('toggle-price-alerts')).toBeInTheDocument();
      expect(screen.getByTestId('toggle-new-listings')).toBeInTheDocument();
      expect(screen.getByTestId('toggle-market-updates')).toBeInTheDocument();
      expect(screen.getByTestId('toggle-weekly-digest')).toBeInTheDocument();
    });
  });

  // Preferences Section

  describe('preferences section', () => {
    it('renders preferences section when navigated to', async () => {
      await renderSettings('preferences');
      expect(screen.getByTestId('preferences-section')).toBeInTheDocument();
    });

    it('shows currency select', async () => {
      await renderSettings('preferences');
      expect(screen.getByTestId('currency-select')).toBeInTheDocument();
    });

    it('shows length unit select', async () => {
      await renderSettings('preferences');
      expect(screen.getByTestId('length-unit-select')).toBeInTheDocument();
    });

    it('shows theme select', async () => {
      await renderSettings('preferences');
      expect(screen.getByTestId('theme-select')).toBeInTheDocument();
    });

    it('shows price history and auto save toggles', async () => {
      await renderSettings('preferences');
      expect(screen.getByTestId('toggle-price-history')).toBeInTheDocument();
      expect(screen.getByTestId('toggle-auto-save')).toBeInTheDocument();
    });
  });

  // Privacy Section

  describe('privacy section', () => {
    it('renders privacy section when navigated to', async () => {
      await renderSettings('privacy');
      expect(screen.getByTestId('privacy-section')).toBeInTheDocument();
    });

    it('shows privacy toggles', async () => {
      await renderSettings('privacy');
      expect(screen.getByTestId('toggle-public-profile')).toBeInTheDocument();
      expect(screen.getByTestId('toggle-share-history')).toBeInTheDocument();
      expect(screen.getByTestId('toggle-analytics')).toBeInTheDocument();
      expect(screen.getByTestId('toggle-marketing')).toBeInTheDocument();
    });

    it('shows export data button', async () => {
      await renderSettings('privacy');
      expect(screen.getByTestId('export-data-button')).toBeInTheDocument();
    });

    it('shows delete account button', async () => {
      await renderSettings('privacy');
      expect(screen.getByTestId('delete-account-button')).toBeInTheDocument();
    });
  });

  // Security Section

  describe('security section', () => {
    it('renders security section when navigated to', async () => {
      await renderSettings('security');
      expect(screen.getByTestId('security-section')).toBeInTheDocument();
    });

    it('shows change password form', async () => {
      await renderSettings('security');
      expect(screen.getByTestId('change-password-form')).toBeInTheDocument();
    });

    it('shows current password input', async () => {
      await renderSettings('security');
      expect(screen.getByTestId('current-password')).toBeInTheDocument();
    });

    it('shows new password input', async () => {
      await renderSettings('security');
      expect(screen.getByTestId('new-password')).toBeInTheDocument();
    });

    it('shows confirm new password input', async () => {
      await renderSettings('security');
      expect(screen.getByTestId('confirm-new-password')).toBeInTheDocument();
    });

    it('does not show password strength meter when password is empty', async () => {
      await renderSettings('security');
      // The meter only renders when newPassword is non-empty
      expect(screen.queryByTestId('password-strength-meter')).not.toBeInTheDocument();
    });

    it('shows change password button', async () => {
      await renderSettings('security');
      expect(screen.getByTestId('change-password-button')).toBeInTheDocument();
    });

    it('shows sign out other sessions button', async () => {
      await renderSettings('security');
      expect(screen.getByTestId('sign-out-other-sessions-btn')).toBeInTheDocument();
    });
  });

  // Navigation Between Sections

  describe('section navigation', () => {
    it('switches to notifications when nav item is clicked', async () => {
      await renderSettings();
      const navItem = screen.getByTestId('settings-nav-notifications');
      await fireEvent.click(navItem);
      await tick();
      await flushPromises();
      await tick();
      expect(screen.getByTestId('notifications-section')).toBeInTheDocument();
    });

    it('switches to security when nav item is clicked', async () => {
      await renderSettings();
      const navItem = screen.getByTestId('settings-nav-security');
      await fireEvent.click(navItem);
      await tick();
      await flushPromises();
      await tick();
      expect(screen.getByTestId('security-section')).toBeInTheDocument();
    });
  });

  // Save Button

  describe('save button', () => {
    it('shows save preferences button', async () => {
      await renderSettings('preferences');
      expect(screen.getByTestId('save-preferences')).toBeInTheDocument();
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('applies dark mode text classes on settings page', async () => {
      await renderSettings();
      const heading = screen.getByTestId('subscription-heading');
      expect(heading.className).toContain('dark:text-white');
    });
  });
});
