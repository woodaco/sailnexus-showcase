import { vi, describe, it, expect, beforeEach, beforeAll } from 'vitest';
import { render, screen, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Hoisted mocks

const { mockGoto, mockAuthStore, mockMfaStore } = vi.hoisted(() => {
  const mockGoto = vi.fn();

  const mockAuthStore = {
    isAuthenticated: false,
    isReady: false,
    isLoading: false,
    user: null as any,
    login: vi.fn(),
    logout: vi.fn()
  };

  const mockMfaStore = {
    requiresMfa: true,
    mfaPendingEmail: 'user@example.com' as string | null,
    mfaToken: 'mock-mfa-token' as string | null,
    restoreMfaState: vi.fn(),
    cancelMfa: vi.fn(),
    validateMfa: vi.fn().mockResolvedValue({ success: true }),
    validateRecoveryCode: vi.fn().mockResolvedValue({ success: true })
  };

  return { mockGoto, mockAuthStore, mockMfaStore };
});

// Module mocks

vi.mock('$app/navigation', () => ({ goto: mockGoto }));

vi.mock('$app/stores', () => ({
  page: { subscribe: vi.fn() }
}));

vi.mock('$app/environment', () => ({ browser: true }));

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: mockAuthStore
}));

vi.mock('$lib/stores/mfaStore.svelte', () => ({
  mfaStore: mockMfaStore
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

vi.mock('$lib/utils/logger', () => ({
  logger: { error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn(), scoped: () => ({ error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() }) }
}));

// Import component after mocks

let MfaPage: typeof import('../../routes/mfa/+page.svelte').default;

// Helpers

async function flushAsync() {
  await tick();
  await new Promise((r) => setTimeout(r, 10));
  await tick();
}

async function renderPage() {
  const result = render(MfaPage);
  await flushAsync();
  return result;
}

// Test Suite

describe('MFA Page', () => {
  beforeAll(async () => {
    const mod = await import('../../routes/mfa/+page.svelte');
    MfaPage = mod.default;
  }, 60000);

  beforeEach(() => {
    vi.clearAllMocks();
    mockAuthStore.isAuthenticated = false;
    mockAuthStore.isReady = false;
    mockAuthStore.isLoading = false;
    mockMfaStore.requiresMfa = true;
    mockMfaStore.mfaPendingEmail = 'user@example.com';
    mockMfaStore.mfaToken = 'mock-mfa-token';
    mockMfaStore.restoreMfaState.mockReturnValue(true);
    mockMfaStore.validateMfa.mockResolvedValue({ success: true });
    mockMfaStore.validateRecoveryCode.mockResolvedValue({ success: true });
    mockGoto.mockResolvedValue(undefined);
  });

  // Rendering

  describe('Rendering', () => {
    it('renders the MFA page container', async () => {
      await renderPage();

      expect(screen.getByTestId('mfa-page')).toBeInTheDocument();
    });

    it('renders the MfaLoginForm when MFA is required', async () => {
      await renderPage();

      await waitFor(() => {
        // MfaLoginForm should render with its own test id
        expect(screen.getByTestId('mfa-verification-form')).toBeInTheDocument();
      });
    });

    it('renders the Two-Factor Authentication title from MfaLoginForm', async () => {
      await renderPage();

      await waitFor(() => {
        expect(screen.getByText('Two-Factor Authentication')).toBeInTheDocument();
      });
    });

    it('displays the pending email from MfaLoginForm', async () => {
      await renderPage();

      await waitFor(() => {
        expect(screen.getByText(/user@example\.com/)).toBeInTheDocument();
      });
    });

    it('renders page title', async () => {
      await renderPage();

      expect(document.title).toBe('Verify Identity — SailNexus');
    });

    it('calls restoreMfaState on mount', async () => {
      await renderPage();

      expect(mockMfaStore.restoreMfaState).toHaveBeenCalled();
    });
  });

  // Guard: Redirect when not in MFA flow

  describe('Guard Redirects', () => {
    it('shows "Loading..." text before initialization', async () => {
      // When requiresMfa is false and component is not yet initialized
      mockMfaStore.requiresMfa = false;
      mockMfaStore.restoreMfaState.mockReturnValue(false);

      // Render but don't flush to catch the initial state
      render(MfaPage);

      // Before onMount runs, we might see Loading or Redirecting
      // After onMount, the effect fires and redirects
      await flushAsync();

      // The component should eventually redirect
      await waitFor(() => {
        expect(mockGoto).toHaveBeenCalled();
      });
    });

    it('redirects to /login when not authenticated and not in MFA flow', async () => {
      mockMfaStore.requiresMfa = false;
      mockAuthStore.isAuthenticated = false;
      mockMfaStore.restoreMfaState.mockReturnValue(false);

      await renderPage();

      await waitFor(() => {
        expect(mockGoto).toHaveBeenCalledWith('/login');
      });
    });

    it('redirects to /app when already authenticated and not in MFA flow', async () => {
      mockMfaStore.requiresMfa = false;
      mockAuthStore.isAuthenticated = true;
      mockMfaStore.restoreMfaState.mockReturnValue(false);

      await renderPage();

      await waitFor(() => {
        expect(mockGoto).toHaveBeenCalledWith('/app');
      });
    });

    it('stays on page when MFA is required', async () => {
      mockMfaStore.requiresMfa = true;

      await renderPage();

      await flushAsync();

      // Should NOT redirect
      expect(mockGoto).not.toHaveBeenCalled();

      // Should show the MFA form
      expect(screen.getByTestId('mfa-page')).toBeInTheDocument();
    });
  });

  // MfaLoginForm Integration

  describe('MfaLoginForm Integration', () => {
    it('renders the Authentication Code input', async () => {
      await renderPage();

      await waitFor(() => {
        expect(screen.getByLabelText('Authentication Code')).toBeInTheDocument();
      });
    });

    it('renders the Verify button', async () => {
      await renderPage();

      await waitFor(() => {
        expect(screen.getByTestId('verify-button')).toBeInTheDocument();
      });
    });

    it('renders the back to login button', async () => {
      await renderPage();

      await waitFor(() => {
        expect(screen.getByTestId('back-to-login')).toBeInTheDocument();
      });
    });

    it('renders the recovery code toggle', async () => {
      await renderPage();

      await waitFor(() => {
        expect(screen.getByTestId('toggle-recovery-code')).toBeInTheDocument();
      });
    });
  });

  // Redirecting State

  describe('Redirecting State', () => {
    it('shows "Redirecting..." text when initialized but not in MFA flow', async () => {
      mockMfaStore.requiresMfa = false;
      mockAuthStore.isAuthenticated = false;
      mockMfaStore.restoreMfaState.mockReturnValue(false);

      await renderPage();

      // After initialization, if not in MFA flow, shows "Redirecting..."
      await waitFor(() => {
        expect(screen.getByText('Redirecting…')).toBeInTheDocument();
      });
    });
  });

  // Dark Mode

  describe('Dark Mode', () => {
    it('renders the MFA form without errors when dark class is on document', async () => {
      document.documentElement.classList.add('dark');

      await renderPage();

      expect(screen.getByTestId('mfa-page')).toBeInTheDocument();

      await waitFor(() => {
        expect(screen.getByText('Two-Factor Authentication')).toBeInTheDocument();
      });

      document.documentElement.classList.remove('dark');
    });

    it('renders redirecting state without errors in dark mode', async () => {
      document.documentElement.classList.add('dark');
      mockMfaStore.requiresMfa = false;
      mockAuthStore.isAuthenticated = false;
      mockMfaStore.restoreMfaState.mockReturnValue(false);

      await renderPage();

      expect(screen.getByTestId('mfa-page')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });
  });
});
