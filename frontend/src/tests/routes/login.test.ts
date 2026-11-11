import { vi, describe, it, expect, beforeEach, beforeAll } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Hoisted mocks

const { mockGoto, mockPageUrl, mockAuthStore } = vi.hoisted(() => {
  const mockGoto = vi.fn();

  const mockPageUrl = {
    current: new URL('http://localhost/login')
  };

  const mockAuthStore = {
    isAuthenticated: false,
    isReady: false,
    isLoading: false,
    requiresMfa: false,
    mfaPendingEmail: null as string | null,
    user: null as any,
    login: vi.fn().mockResolvedValue({ success: false }),
    register: vi.fn(),
    logout: vi.fn(),
    checkAuth: vi.fn(),
    restoreMfaState: vi.fn(),
    cancelMfa: vi.fn()
  };

  return { mockGoto, mockPageUrl, mockAuthStore };
});

// Module mocks

vi.mock('$app/navigation', () => ({ goto: mockGoto }));

vi.mock('$app/stores', () => {
  const page = {
    subscribe: vi.fn((fn: (val: unknown) => void) => {
      fn({
        url: mockPageUrl.current,
        params: {},
        route: { id: '/login' },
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

vi.mock('$lib/utils/logger', () => {
  const l = { error: vi.fn(), warn: vi.fn(), info: vi.fn(), debug: vi.fn() };
  return { logger: { ...l, scoped: vi.fn(() => l) } };
});

// Import component after mocks

let LoginPage: typeof import('../../routes/login/+page.svelte').default;

// Helpers

async function flushAsync() {
  await tick();
  await new Promise((r) => setTimeout(r, 10));
  await tick();
}

async function renderLogin() {
  const result = render(LoginPage);
  await flushAsync();
  return result;
}

// Test Suite

describe('Login Page', () => {
  beforeAll(async () => {
    const mod = await import('../../routes/login/+page.svelte');
    LoginPage = mod.default;
  }, 60000);

  beforeEach(() => {
    vi.clearAllMocks();
    mockAuthStore.isAuthenticated = false;
    mockAuthStore.isReady = false;
    mockAuthStore.isLoading = false;
    mockAuthStore.requiresMfa = false;
    mockAuthStore.mfaPendingEmail = null;
    mockAuthStore.login.mockResolvedValue({ success: false });
    mockPageUrl.current = new URL('http://localhost/login');
  });

  // Rendering

  describe('Rendering', () => {
    it('renders the login page with heading', async () => {
      await renderLogin();

      expect(screen.getByText('Welcome back')).toBeInTheDocument();
    });

    it('renders the email input field', async () => {
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      expect(emailInput).toBeInTheDocument();
      expect(emailInput.getAttribute('type')).toBe('email');
      expect(emailInput.getAttribute('placeholder')).toBe('Enter your email');
    });

    it('renders the password input field', async () => {
      await renderLogin();

      const passwordInput = screen.getByTestId('password-input');
      expect(passwordInput).toBeInTheDocument();
      expect(passwordInput.getAttribute('type')).toBe('password');
      expect(passwordInput.getAttribute('placeholder')).toBe('Enter your password');
    });

    it('renders the email label', async () => {
      await renderLogin();

      expect(screen.getByLabelText('Email address')).toBeInTheDocument();
    });

    it('renders the password label', async () => {
      await renderLogin();

      expect(screen.getByLabelText('Password')).toBeInTheDocument();
    });

    it('renders the Sign in button', async () => {
      await renderLogin();

      const loginBtn = screen.getByTestId('login-button');
      expect(loginBtn).toBeInTheDocument();
      expect(loginBtn).toHaveTextContent('Sign in');
    });

    it('renders the remember me checkbox', async () => {
      await renderLogin();

      const rememberMe = screen.getByTestId('remember-me');
      expect(rememberMe).toBeInTheDocument();
      expect(rememberMe.getAttribute('type')).toBe('checkbox');
    });

    it('renders the SailNexus branding', async () => {
      await renderLogin();

      expect(screen.getByText('SailNexus')).toBeInTheDocument();
    });

    it('renders the subtitle text', async () => {
      await renderLogin();

      expect(screen.getByText('Sign in to your account to continue your boat search.')).toBeInTheDocument();
    });

    it('renders page title in head', async () => {
      await renderLogin();

      // The svelte:head sets the title, but in happy-dom we can check the document title
      expect(document.title).toBe('Sign In — SailNexus');
    });
  });

  // Links

  describe('Navigation Links', () => {
    it('has a link to the register page', async () => {
      await renderLogin();

      const registerLink = screen.getByTestId('register-link');
      expect(registerLink).toBeInTheDocument();
      expect(registerLink.getAttribute('href')).toBe('/register');
      expect(registerLink).toHaveTextContent('Create new account');
    });

    it('has a link to the forgot password page', async () => {
      await renderLogin();

      const forgotLink = screen.getByTestId('forgot-password-link');
      expect(forgotLink).toBeInTheDocument();
      expect(forgotLink.getAttribute('href')).toBe('/forgot-password');
      expect(forgotLink).toHaveTextContent('Forgot your password?');
    });

    it('renders "Don\'t have an account?" text', async () => {
      await renderLogin();

      expect(screen.getByText("Don't have an account?")).toBeInTheDocument();
    });
  });

  // Validation

  describe('Form Validation', () => {
    it('shows email validation error for empty email on submit', async () => {
      await renderLogin();

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('email-validation-error')).toHaveTextContent('Email is required');
      });
    });

    it('shows password validation error for empty password on submit', async () => {
      await renderLogin();

      // Fill email but leave password empty
      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'test@example.com' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('password-validation-error')).toHaveTextContent('Password is required');
      });
    });

    it('shows validation error for invalid email format', async () => {
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'not-an-email' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'password123' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('email-validation-error')).toHaveTextContent('Please enter a valid email address');
      });
    });

    it('shows validation error when password is too short', async () => {
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'test@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: '12345' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('password-validation-error')).toHaveTextContent('Password must be at least 8 characters');
      });
    });

    it('does not show validation errors when both fields are valid', async () => {
      mockAuthStore.login.mockResolvedValue({ success: true });
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'test@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'validPassword123' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await tick();

      expect(screen.queryByTestId('email-validation-error')).not.toBeInTheDocument();
      expect(screen.queryByTestId('password-validation-error')).not.toBeInTheDocument();
    });

    it('sets aria-invalid on email input when email error exists', async () => {
      await renderLogin();

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        const emailInput = screen.getByTestId('email-input');
        expect(emailInput.getAttribute('aria-invalid')).toBe('true');
      });
    });

    it('sets aria-describedby on email input when email error exists', async () => {
      await renderLogin();

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        const emailInput = screen.getByTestId('email-input');
        expect(emailInput.getAttribute('aria-describedby')).toBe('login-email-error');
      });
    });
  });

  // Login Flow

  describe('Login Flow', () => {
    it('calls authStore.login with email, password, and rememberMe on valid submit', async () => {
      mockAuthStore.login.mockResolvedValue({ success: true });
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'securePassword' } });

      const rememberMe = screen.getByTestId('remember-me');
      await fireEvent.click(rememberMe);

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(mockAuthStore.login).toHaveBeenCalledWith({
          email: 'user@example.com',
          password: 'securePassword',
          rememberMe: true
        });
      });
    });

    it('navigates to /app on successful login', async () => {
      mockAuthStore.login.mockResolvedValue({ success: true });
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'securePassword' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(mockGoto).toHaveBeenCalledWith('/app');
      });
    });

    it('shows error message on failed login', async () => {
      mockAuthStore.login.mockResolvedValue({ success: false, error: 'Invalid credentials' });
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'wrongPassword' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        const errorMsg = screen.getByTestId('error-message');
        expect(errorMsg).toBeInTheDocument();
        expect(errorMsg).toHaveTextContent('Invalid credentials');
      });
    });

    it('shows default error message when no specific error message provided', async () => {
      mockAuthStore.login.mockResolvedValue({ success: false });
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'wrongPassword' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        const errorMsg = screen.getByTestId('error-message');
        expect(errorMsg).toHaveTextContent('Invalid email or password. Please try again.');
      });
    });

    it('shows generic error message on exception', async () => {
      mockAuthStore.login.mockRejectedValue(new Error('Network error'));
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'securePassword' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        const errorMsg = screen.getByTestId('error-message');
        expect(errorMsg).toHaveTextContent('An error occurred. Please try again.');
      });
    });

    it('navigates to /mfa when login requires MFA', async () => {
      mockAuthStore.login.mockResolvedValue({ success: false, requiresMfa: true });
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'securePassword' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(mockGoto).toHaveBeenCalledWith('/mfa');
      });
    });

    it('does not call login when validation fails', async () => {
      await renderLogin();

      // Submit without filling any fields
      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await tick();

      expect(mockAuthStore.login).not.toHaveBeenCalled();
    });
  });

  // Loading State

  describe('Loading State', () => {
    it('disables the submit button while loading', async () => {
      // Make login never resolve to keep loading state
      mockAuthStore.login.mockImplementation(() => new Promise(() => {}));
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'securePassword' } });

      // Form is fully filled so the submit button is enabled — click it
      // directly so the post-click `disabled` flip can be observed.
      const submitBtn = screen.getByTestId('login-button');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(submitBtn).toBeDisabled();
      });
    });

    it('shows "Signing in..." text while loading', async () => {
      mockAuthStore.login.mockImplementation(() => new Promise(() => {}));
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'securePassword' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByText('Signing in...')).toBeInTheDocument();
      });
    });

    it('disables email input while loading', async () => {
      mockAuthStore.login.mockImplementation(() => new Promise(() => {}));
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'securePassword' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('email-input')).toBeDisabled();
      });
    });

    it('disables password input while loading', async () => {
      mockAuthStore.login.mockImplementation(() => new Promise(() => {}));
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'securePassword' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('password-input')).toBeDisabled();
      });
    });

    it('sets aria-busy on form while loading', async () => {
      mockAuthStore.login.mockImplementation(() => new Promise(() => {}));
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'securePassword' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        const form = document.querySelector('form');
        expect(form?.getAttribute('aria-busy')).toBe('true');
      });
    });
  });

  // Password Visibility Toggle

  describe('Password Visibility Toggle', () => {
    it('toggles password visibility when toggle button is clicked', async () => {
      await renderLogin();

      const passwordInput = screen.getByTestId('password-input');
      expect(passwordInput.getAttribute('type')).toBe('password');

      const toggleBtn = screen.getByLabelText('Show password');
      await fireEvent.click(toggleBtn);

      expect(passwordInput.getAttribute('type')).toBe('text');
    });

    it('changes toggle label to "Hide password" when password is visible', async () => {
      await renderLogin();

      const toggleBtn = screen.getByLabelText('Show password');
      await fireEvent.click(toggleBtn);

      expect(screen.getByLabelText('Hide password')).toBeInTheDocument();
    });

    it('sets aria-pressed on toggle button', async () => {
      await renderLogin();

      const toggleBtn = screen.getByLabelText('Show password');
      expect(toggleBtn.getAttribute('aria-pressed')).toBe('false');

      await fireEvent.click(toggleBtn);

      expect(toggleBtn.getAttribute('aria-pressed')).toBe('true');
    });
  });

  // Registration Success Message

  describe('Registration Success Message', () => {
    it('shows success message when URL has registration-success parameter', async () => {
      mockPageUrl.current = new URL('http://localhost/login?message=registration-success');
      await renderLogin();

      await waitFor(() => {
        expect(screen.getByText('Account created successfully! Please sign in with your credentials.')).toBeInTheDocument();
      });
    });

    it('does not show success message on normal login page', async () => {
      await renderLogin();

      expect(screen.queryByText('Account created successfully! Please sign in with your credentials.')).not.toBeInTheDocument();
    });
  });

  // Dark Mode

  describe('Dark Mode', () => {
    it('renders without errors when dark class is on document', async () => {
      document.documentElement.classList.add('dark');

      await renderLogin();

      expect(screen.getByText('Welcome back')).toBeInTheDocument();
      expect(screen.getByTestId('email-input')).toBeInTheDocument();
      expect(screen.getByTestId('password-input')).toBeInTheDocument();
      expect(screen.getByTestId('login-button')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });
  });

  // Error Message Role

  describe('Accessibility', () => {
    it('error message has role="alert"', async () => {
      mockAuthStore.login.mockResolvedValue({ success: false, error: 'Bad login' });
      await renderLogin();

      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'user@example.com' } });

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'securePassword' } });

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        const errorMsg = screen.getByTestId('error-message');
        expect(errorMsg.getAttribute('role')).toBe('alert');
      });
    });

    it('validation error paragraphs have role="alert"', async () => {
      await renderLogin();

      // Submit via the form element, not button click — button is `disabled`
      // when the form is invalid (UX requirement: no accidental submits), so
      // a click would no-op. Dispatching `submit` on the form fires the
      // Svelte handler regardless of button state, mirroring what happens
      // when a user presses Enter inside a field.
      const form = screen.getByTestId('login-button').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        const emailError = screen.getByTestId('email-validation-error');
        expect(emailError.getAttribute('role')).toBe('alert');
      });
    });
  });
});
