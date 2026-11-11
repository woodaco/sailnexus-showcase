import { vi, describe, it, expect, beforeEach, beforeAll } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Hoisted mocks

const { mockGoto, mockPageUrl, mockAuthStore, mockProfileStore } = vi.hoisted(() => {
  const mockGoto = vi.fn();

  const mockPageUrl = {
    current: new URL('http://localhost/reset-password?token=valid-reset-token-123&email=user%40example.com')
  };

  const mockAuthStore = {
    isAuthenticated: false,
    isLoading: false,
    isReady: false,
    user: null as unknown,
    login: vi.fn(),
    logout: vi.fn()
  };

  const mockProfileStore = {
    isLoading: false,
    error: null as string | null,
    resetPassword: vi.fn().mockResolvedValue({ success: false }),
    requestPasswordReset: vi.fn().mockResolvedValue({ success: false })
  };

  return { mockGoto, mockPageUrl, mockAuthStore, mockProfileStore };
});

// Module mocks

vi.mock('$app/navigation', () => ({ goto: mockGoto }));

// The component only reads `token`/`email` from the URL when `browser` is
// true (during prerender url.searchParams is unavailable). Vitest runs the
// real $app/environment where browser is false, which would force the
// invalid-token branch even with a valid URL — so mark this as a browser
// environment for the page to source the reset token.
vi.mock('$app/environment', () => ({ browser: true, dev: false, building: false, version: 'test' }));

vi.mock('$app/stores', () => {
  const page = {
    subscribe: vi.fn((fn: (val: unknown) => void) => {
      fn({
        url: mockPageUrl.current,
        params: {},
        route: { id: '/reset-password' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    })
  };
  return { page };
});

vi.mock('$lib/stores/authStore.svelte', () => ({
  authStore: mockAuthStore
}));

vi.mock('$lib/stores/profileStore.svelte', () => ({
  profileStore: mockProfileStore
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

let ResetPasswordPage: typeof import('../../routes/reset-password/+page.svelte').default;

// Helpers

async function flushAsync() {
  await tick();
  await new Promise((r) => setTimeout(r, 10));
  await tick();
}

async function renderPage() {
  const result = render(ResetPasswordPage);
  await flushAsync();
  return result;
}

// Test Suite

describe('Reset Password Page', () => {
  beforeAll(async () => {
    const mod = await import('../../routes/reset-password/+page.svelte');
    ResetPasswordPage = mod.default;
  }, 60000);

  beforeEach(() => {
    vi.clearAllMocks();
    mockAuthStore.isLoading = false;
    mockProfileStore.isLoading = false;
    mockProfileStore.resetPassword.mockResolvedValue({ success: false });
    mockPageUrl.current = new URL('http://localhost/reset-password?token=valid-reset-token-123&email=user%40example.com');
  });

  // Rendering

  describe('Rendering', () => {
    it('renders the page heading', async () => {
      await renderPage();

      expect(screen.getByText('Reset your password')).toBeInTheDocument();
    });

    it('renders the subtitle', async () => {
      await renderPage();

      expect(screen.getByText('Enter your new password below')).toBeInTheDocument();
    });

    it('renders the password input field', async () => {
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      expect(passwordInput).toBeInTheDocument();
      expect(passwordInput.getAttribute('placeholder')).toBe('Enter new password');
    });

    it('renders the confirm password input field', async () => {
      await renderPage();

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      expect(confirmInput).toBeInTheDocument();
      expect(confirmInput.getAttribute('placeholder')).toBe('Confirm new password');
    });

    it('renders the form element', async () => {
      await renderPage();

      expect(screen.getByTestId('reset-password-form')).toBeInTheDocument();
    });

    it('renders the submit button', async () => {
      await renderPage();

      const submitBtn = screen.getByTestId('reset-password-submit');
      expect(submitBtn).toBeInTheDocument();
      expect(submitBtn).toHaveTextContent('Reset Password');
    });

    it('renders password requirements list', async () => {
      await renderPage();

      const requirements = screen.getByTestId('reset-password-requirements');
      expect(requirements).toBeInTheDocument();
      expect(screen.getByText('At least 8 characters')).toBeInTheDocument();
      expect(screen.getByText('One uppercase letter')).toBeInTheDocument();
      expect(screen.getByText('One lowercase letter')).toBeInTheDocument();
      expect(screen.getByText('One number')).toBeInTheDocument();
    });

    it('renders password and confirm password labels', async () => {
      await renderPage();

      expect(screen.getByLabelText('New Password')).toBeInTheDocument();
      expect(screen.getByLabelText('Confirm New Password')).toBeInTheDocument();
    });

    it('renders page title', async () => {
      await renderPage();

      expect(document.title).toBe('Reset Password — SailNexus');
    });
  });

  // Invalid Token

  describe('Invalid Token', () => {
    it('shows invalid token view when no token in URL', async () => {
      mockPageUrl.current = new URL('http://localhost/reset-password');
      await renderPage();

      await waitFor(() => {
        expect(screen.getByTestId('reset-password-invalid-token')).toBeInTheDocument();
      });
    });

    it('displays "Invalid Reset Link" heading when token is missing', async () => {
      mockPageUrl.current = new URL('http://localhost/reset-password');
      await renderPage();

      await waitFor(() => {
        expect(screen.getByText('Invalid Reset Link')).toBeInTheDocument();
      });
    });

    it('shows message about expired or invalid link', async () => {
      mockPageUrl.current = new URL('http://localhost/reset-password');
      await renderPage();

      await waitFor(() => {
        expect(screen.getByText('This password reset link is invalid or has expired.')).toBeInTheDocument();
      });
    });

    it('shows "Request New Reset Link" button when token is invalid', async () => {
      mockPageUrl.current = new URL('http://localhost/reset-password');
      await renderPage();

      await waitFor(() => {
        expect(screen.getByText('Request New Reset Link')).toBeInTheDocument();
      });
    });

    it('shows "Back to Login" link when token is invalid', async () => {
      mockPageUrl.current = new URL('http://localhost/reset-password');
      await renderPage();

      await waitFor(() => {
        expect(screen.getByText('Back to Login')).toBeInTheDocument();
      });
    });

    it('does not show the reset form when token is missing', async () => {
      mockPageUrl.current = new URL('http://localhost/reset-password');
      await renderPage();

      await waitFor(() => {
        expect(screen.queryByTestId('reset-password-form')).not.toBeInTheDocument();
      });
    });
  });

  // Password Strength Indicator

  describe('Password Strength Indicator', () => {
    it('does not show strength indicator when password is empty', async () => {
      await renderPage();

      expect(screen.queryByTestId('reset-password-strength-label')).not.toBeInTheDocument();
    });

    it('shows strength label when password is entered', async () => {
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'a' } });

      await waitFor(() => {
        expect(screen.getByTestId('reset-password-strength-label')).toBeInTheDocument();
      });
    });

    it('shows "Weak" for a single lowercase character (score 1)', async () => {
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      // score 1: lowercase only
      await fireEvent.input(passwordInput, { target: { value: 'a' } });

      await waitFor(() => {
        expect(screen.getByTestId('reset-password-strength-label')).toHaveTextContent('Weak');
      });
    });

    it('shows "Fair" for a password with score 2', async () => {
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      // score 2: lowercase (1) + uppercase (1) = Fair
      await fireEvent.input(passwordInput, { target: { value: 'abcABC' } });

      await waitFor(() => {
        expect(screen.getByTestId('reset-password-strength-label')).toHaveTextContent('Fair');
      });
    });

    it('shows "Good" for a password with score 3', async () => {
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      // score 3: 8+ chars (1), lowercase (1), uppercase (1) = Good
      await fireEvent.input(passwordInput, { target: { value: 'abcABCde' } });

      await waitFor(() => {
        expect(screen.getByTestId('reset-password-strength-label')).toHaveTextContent('Good');
      });
    });

    it('shows "Strong" for a password with score 4+', async () => {
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      // score 4: 8+ chars (1), lowercase (1), uppercase (1), digit (1) = Strong
      await fireEvent.input(passwordInput, { target: { value: 'abcABC12' } });

      await waitFor(() => {
        expect(screen.getByTestId('reset-password-strength-label')).toHaveTextContent('Strong');
      });
    });
  });

  // Password Match Indicator

  describe('Password Match Indicator', () => {
    it('does not show match indicator when confirm password is empty', async () => {
      await renderPage();

      expect(screen.queryByTestId('reset-password-match-indicator')).not.toBeInTheDocument();
    });

    it('shows "Passwords match" when passwords are identical', async () => {
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'StrongPass1!' } });

      await waitFor(() => {
        const indicator = screen.getByTestId('reset-password-match-indicator');
        expect(indicator).toHaveTextContent('Passwords match');
      });
    });

    it('shows "Passwords don\'t match" when passwords differ', async () => {
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'DifferentPass1!' } });

      await waitFor(() => {
        const indicator = screen.getByTestId('reset-password-match-indicator');
        expect(indicator).toHaveTextContent("Passwords don't match");
      });
    });
  });

  // Submit Button State

  describe('Submit Button State', () => {
    it('submit button is disabled when form is incomplete', async () => {
      await renderPage();

      const submitBtn = screen.getByTestId('reset-password-submit');
      expect(submitBtn).toBeDisabled();
    });

    it('submit button is disabled when password is too short', async () => {
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'short' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'short' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('reset-password-submit');
      expect(submitBtn).toBeDisabled();
    });

    it('submit button is disabled when passwords do not match', async () => {
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'DifferentPass1!' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('reset-password-submit');
      expect(submitBtn).toBeDisabled();
    });

    it('submit button is disabled when password strength is below Fair (score < 3)', async () => {
      await renderPage();

      // Only lowercase + 8 chars = score 2
      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'alllowercase' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'alllowercase' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('reset-password-submit');
      expect(submitBtn).toBeDisabled();
    });

    it('submit button is enabled when all conditions are met', async () => {
      await renderPage();

      // Strong password: 8+ chars, lowercase, uppercase, number, special = score 5
      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'StrongPass1!' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('reset-password-submit');
      expect(submitBtn).not.toBeDisabled();
    });
  });

  // Form Submission

  describe('Form Submission', () => {
    it('calls profileStore.resetPassword with token and password', async () => {
      mockProfileStore.resetPassword.mockResolvedValue({ success: true });
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'StrongPass1!' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('reset-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(mockProfileStore.resetPassword).toHaveBeenCalledWith('valid-reset-token-123', 'user@example.com', 'StrongPass1!');
      });
    });
  });

  // Success State

  describe('Success State', () => {
    it('shows success message after successful reset', async () => {
      mockProfileStore.resetPassword.mockResolvedValue({ success: true });
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'StrongPass1!' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('reset-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.getByTestId('reset-password-success')).toBeInTheDocument();
      });
    });

    it('shows "Password Reset Successful!" heading in success state', async () => {
      mockProfileStore.resetPassword.mockResolvedValue({ success: true });
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'StrongPass1!' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('reset-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.getByText('Password Reset Successful!')).toBeInTheDocument();
      });
    });

    it('shows redirect message in success state', async () => {
      mockProfileStore.resetPassword.mockResolvedValue({ success: true });
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'StrongPass1!' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('reset-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.getByText(/redirected to the login page/)).toBeInTheDocument();
      });
    });

    it('shows "Go to Login" link in success state', async () => {
      mockProfileStore.resetPassword.mockResolvedValue({ success: true });
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'StrongPass1!' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('reset-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.getByText('Go to Login')).toBeInTheDocument();
      });
    });

    it('hides the form when success state is shown', async () => {
      mockProfileStore.resetPassword.mockResolvedValue({ success: true });
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'StrongPass1!' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('reset-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.queryByTestId('reset-password-form')).not.toBeInTheDocument();
      });
    });

    it('schedules redirect to login after successful reset', async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      mockProfileStore.resetPassword.mockResolvedValue({ success: true });

      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'StrongPass1!' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('reset-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.getByTestId('reset-password-success')).toBeInTheDocument();
      });

      await vi.advanceTimersByTimeAsync(3500);

      expect(mockGoto).toHaveBeenCalledWith('/login');

      vi.useRealTimers();
    });
  });

  // Password Visibility Toggle

  describe('Password Visibility Toggle', () => {
    it('toggles new password field visibility', async () => {
      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      expect(passwordInput.getAttribute('type')).toBe('password');

      // The toggle buttons are type="button" inside the form.
      // The first toggle button corresponds to the password field.
      const form = screen.getByTestId('reset-password-form');
      const toggleButtons = form.querySelectorAll('button[type="button"]');
      expect(toggleButtons.length).toBeGreaterThanOrEqual(2);

      await fireEvent.click(toggleButtons[0]);

      expect(passwordInput.getAttribute('type')).toBe('text');
    });

    it('toggles confirm password field visibility', async () => {
      await renderPage();

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      expect(confirmInput.getAttribute('type')).toBe('password');

      const form = screen.getByTestId('reset-password-form');
      const toggleButtons = form.querySelectorAll('button[type="button"]');
      expect(toggleButtons.length).toBeGreaterThanOrEqual(2);

      await fireEvent.click(toggleButtons[1]);

      expect(confirmInput.getAttribute('type')).toBe('text');
    });
  });

  // Dark Mode

  describe('Dark Mode', () => {
    it('renders form without errors when dark class is on document', async () => {
      document.documentElement.classList.add('dark');

      await renderPage();

      expect(screen.getByText('Reset your password')).toBeInTheDocument();
      expect(screen.getByTestId('reset-password-input')).toBeInTheDocument();
      expect(screen.getByTestId('reset-password-confirm-input')).toBeInTheDocument();
      expect(screen.getByTestId('reset-password-submit')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });

    it('renders invalid token view without errors in dark mode', async () => {
      document.documentElement.classList.add('dark');
      mockPageUrl.current = new URL('http://localhost/reset-password');

      await renderPage();

      await waitFor(() => {
        expect(screen.getByTestId('reset-password-invalid-token')).toBeInTheDocument();
        expect(screen.getByText('Invalid Reset Link')).toBeInTheDocument();
      });

      document.documentElement.classList.remove('dark');
    });

    it('renders success view without errors in dark mode', async () => {
      document.documentElement.classList.add('dark');
      mockProfileStore.resetPassword.mockResolvedValue({ success: true });

      await renderPage();

      const passwordInput = screen.getByTestId('reset-password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      const confirmInput = screen.getByTestId('reset-password-confirm-input');
      await fireEvent.input(confirmInput, { target: { value: 'StrongPass1!' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('reset-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.getByTestId('reset-password-success')).toBeInTheDocument();
        expect(screen.getByText('Password Reset Successful!')).toBeInTheDocument();
      });

      document.documentElement.classList.remove('dark');
    });
  });
});
