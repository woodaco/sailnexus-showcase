import { vi, describe, it, expect, beforeEach, beforeAll } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Hoisted mocks

const { mockAuthStore, mockProfileStore } = vi.hoisted(() => {
  const mockProfileStore = {
    isLoading: false,
    error: null as string | null,
    requestPasswordReset: vi.fn().mockResolvedValue({ success: false }),
    resetPassword: vi.fn().mockResolvedValue({ success: false })
  };

  const mockAuthStore = {
    isAuthenticated: false,
    isLoading: false,
    isReady: false,
    user: null as any,
    requestPasswordReset: vi.fn().mockResolvedValue({ success: false }),
    login: vi.fn(),
    logout: vi.fn()
  };

  return { mockAuthStore, mockProfileStore };
});

// Module mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));

vi.mock('$app/stores', () => ({
  page: { subscribe: vi.fn() }
}));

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

let ForgotPasswordPage: typeof import('../../routes/forgot-password/+page.svelte').default;

// Helpers

async function flushAsync() {
  await tick();
  // Wait past the 300ms email-validation debounce in the component.
  await new Promise((r) => setTimeout(r, 350));
  await tick();
}

async function renderPage() {
  const result = render(ForgotPasswordPage);
  await flushAsync();
  return result;
}

// Test Suite

describe('Forgot Password Page', () => {
  beforeAll(async () => {
    const mod = await import('../../routes/forgot-password/+page.svelte');
    ForgotPasswordPage = mod.default;
  }, 60000);

  beforeEach(() => {
    vi.clearAllMocks();
    mockAuthStore.isLoading = false;
    mockProfileStore.isLoading = false;
    mockProfileStore.requestPasswordReset.mockResolvedValue({ success: false });
  });

  // Rendering

  describe('Rendering', () => {
    it('renders the page heading', async () => {
      await renderPage();

      expect(screen.getByText('Forgot your password?')).toBeInTheDocument();
    });

    it('renders the subtitle', async () => {
      await renderPage();

      expect(screen.getByText("No worries! Enter your email and we'll send you reset instructions.")).toBeInTheDocument();
    });

    it('renders the email input field', async () => {
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      expect(emailInput).toBeInTheDocument();
      expect(emailInput.getAttribute('type')).toBe('email');
      expect(emailInput.getAttribute('placeholder')).toBe('Enter your email address');
    });

    it('renders the email label', async () => {
      await renderPage();

      expect(screen.getByLabelText('Email address')).toBeInTheDocument();
    });

    it('renders the submit button', async () => {
      await renderPage();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      expect(submitBtn).toBeInTheDocument();
      expect(submitBtn).toHaveTextContent('Send Reset Instructions');
    });

    it('renders the form element', async () => {
      await renderPage();

      expect(screen.getByTestId('forgot-password-form')).toBeInTheDocument();
    });

    it('renders the "Back to Login" link', async () => {
      await renderPage();

      const backLink = screen.getByTestId('forgot-password-back-link');
      expect(backLink).toBeInTheDocument();
      expect(backLink.getAttribute('href')).toBe('/login');
      expect(backLink).toHaveTextContent('Back to Login');
    });

    it('renders "Remember your password? Sign in here" link', async () => {
      await renderPage();

      expect(screen.getByText('Remember your password?')).toBeInTheDocument();
      expect(screen.getByText('Sign in here')).toBeInTheDocument();
    });

    it('renders page title', async () => {
      await renderPage();

      expect(document.title).toBe('Forgot Password — SailNexus');
    });
  });

  // Submit Button State

  describe('Submit Button State', () => {
    it('submit button is disabled when email is empty', async () => {
      await renderPage();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      expect(submitBtn).toBeDisabled();
    });

    it('submit button is disabled when email is invalid', async () => {
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'not-an-email' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      expect(submitBtn).toBeDisabled();
    });

    it('submit button is enabled when email is valid', async () => {
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      expect(submitBtn).not.toBeDisabled();
    });
  });

  // Form Submission

  describe('Form Submission', () => {
    it('calls requestPasswordReset on valid email submit', async () => {
      mockProfileStore.requestPasswordReset.mockResolvedValue({ success: true });
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(mockProfileStore.requestPasswordReset).toHaveBeenCalledWith('user@example.com');
      });
    });

    it('does not call requestPasswordReset when email is empty', async () => {
      await renderPage();

      // Submit the form directly - button is disabled, so submit the form element
      const form = screen.getByTestId('forgot-password-form');
      await fireEvent.submit(form);

      await tick();

      expect(mockProfileStore.requestPasswordReset).not.toHaveBeenCalled();
    });
  });

  // Success State

  describe('Success State', () => {
    it('shows success message after successful submission', async () => {
      mockProfileStore.requestPasswordReset.mockResolvedValue({ success: true });
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.getByTestId('forgot-password-success')).toBeInTheDocument();
      });
    });

    it('displays "Check your email" heading in success state', async () => {
      mockProfileStore.requestPasswordReset.mockResolvedValue({ success: true });
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.getByText('Check your email')).toBeInTheDocument();
      });
    });

    it('displays the submitted email in success state', async () => {
      mockProfileStore.requestPasswordReset.mockResolvedValue({ success: true });
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        const emailDisplay = screen.getByTestId('forgot-password-email-display');
        expect(emailDisplay).toHaveTextContent('user@example.com');
      });
    });

    it('shows "try again" button in success state', async () => {
      mockProfileStore.requestPasswordReset.mockResolvedValue({ success: true });
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.getByTestId('forgot-password-try-again')).toBeInTheDocument();
      });
    });

    it('returns to form when "try again" is clicked', async () => {
      mockProfileStore.requestPasswordReset.mockResolvedValue({ success: true });
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.getByTestId('forgot-password-success')).toBeInTheDocument();
      });

      const tryAgainBtn = screen.getByTestId('forgot-password-try-again');
      await fireEvent.click(tryAgainBtn);

      await waitFor(() => {
        expect(screen.getByTestId('forgot-password-form')).toBeInTheDocument();
      });
    });

    it('hides the form when success state is shown', async () => {
      mockProfileStore.requestPasswordReset.mockResolvedValue({ success: true });
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.queryByTestId('forgot-password-form')).not.toBeInTheDocument();
      });
    });

    it('shows spam folder reminder in success state', async () => {
      mockProfileStore.requestPasswordReset.mockResolvedValue({ success: true });
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.getByText(/Check your spam folder/)).toBeInTheDocument();
      });
    });
  });

  // Non-Success (Error) State

  describe('Non-Success State', () => {
    it('still shows the success state when the request fails (anti-enumeration)', async () => {
      // T-0673: the outcome must be identical whether the backend succeeds or
      // fails, so a 5xx / network error can't be used to probe email validity.
      mockProfileStore.requestPasswordReset.mockResolvedValue({ success: false });
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      await fireEvent.click(submitBtn);

      await flushAsync();

      // Same "check your email" outcome as a success — no discriminator.
      expect(screen.queryByTestId('forgot-password-form')).not.toBeInTheDocument();
      expect(screen.getByTestId('forgot-password-success')).toBeInTheDocument();
    });
  });

  // Loading State

  describe('Loading State', () => {
    it('disables submit button while loading', async () => {
      // Simulate profileStore.isLoading being true
      mockProfileStore.isLoading = true;
      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      expect(submitBtn).toBeDisabled();
    });
  });

  // Dark Mode

  describe('Dark Mode', () => {
    it('renders without errors when dark class is on document', async () => {
      document.documentElement.classList.add('dark');

      await renderPage();

      expect(screen.getByText('Forgot your password?')).toBeInTheDocument();
      expect(screen.getByTestId('forgot-password-email')).toBeInTheDocument();
      expect(screen.getByTestId('forgot-password-submit')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });

    it('renders success state without errors in dark mode', async () => {
      document.documentElement.classList.add('dark');
      mockProfileStore.requestPasswordReset.mockResolvedValue({ success: true });

      await renderPage();

      const emailInput = screen.getByTestId('forgot-password-email');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      await flushAsync();

      const submitBtn = screen.getByTestId('forgot-password-submit');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(screen.getByTestId('forgot-password-success')).toBeInTheDocument();
        expect(screen.getByText('Check your email')).toBeInTheDocument();
      });

      document.documentElement.classList.remove('dark');
    });
  });
});
