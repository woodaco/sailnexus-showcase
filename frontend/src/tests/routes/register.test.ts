import { vi, describe, it, expect, beforeEach, beforeAll } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Hoisted mocks

const { mockGoto, mockAuthStore } = vi.hoisted(() => {
  const mockGoto = vi.fn();

  const mockAuthStore = {
    isAuthenticated: false,
    isReady: false,
    isLoading: false,
    user: null as any,
    register: vi.fn().mockResolvedValue({ success: false }),
    login: vi.fn(),
    logout: vi.fn(),
    checkAuth: vi.fn()
  };

  return { mockGoto, mockAuthStore };
});

// Module mocks

vi.mock('$app/navigation', () => ({ goto: mockGoto }));

vi.mock('$app/stores', () => ({
  page: {
    subscribe: vi.fn((fn: (val: unknown) => void) => {
      fn({
        url: new URL('http://localhost/register'),
        params: {},
        route: { id: '/register' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    })
  }
}));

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

let RegisterPage: typeof import('../../routes/register/+page.svelte').default;

// Helpers

async function flushAsync() {
  await tick();
  await new Promise((r) => setTimeout(r, 10));
  await tick();
}

async function renderRegister() {
  const result = render(RegisterPage);
  await flushAsync();
  return result;
}

async function fillValidForm() {
  const firstNameInput = screen.getByTestId('first-name-input');
  const lastNameInput = screen.getByTestId('last-name-input');
  const emailInput = screen.getByTestId('email-input');
  const passwordInput = screen.getByTestId('password-input');
  const confirmPasswordInput = screen.getByTestId('confirm-password-input');
  const termsCheckbox = screen.getByTestId('terms-checkbox');

  await fireEvent.input(firstNameInput, { target: { value: 'John' } });
  await fireEvent.input(lastNameInput, { target: { value: 'Doe' } });
  await fireEvent.input(emailInput, { target: { value: 'john@example.com' } });
  await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });
  await fireEvent.input(confirmPasswordInput, { target: { value: 'StrongPass1!' } });
  await fireEvent.click(termsCheckbox);
}

// Test Suite

describe('Register Page', () => {
  beforeAll(async () => {
    const mod = await import('../../routes/register/+page.svelte');
    RegisterPage = mod.default;
  }, 60000);

  beforeEach(() => {
    vi.clearAllMocks();
    mockAuthStore.isAuthenticated = false;
    mockAuthStore.isReady = false;
    mockAuthStore.isLoading = false;
    mockAuthStore.register.mockResolvedValue({ success: false });
  });

  // Rendering

  describe('Rendering', () => {
    it('renders the register page container', async () => {
      await renderRegister();

      expect(screen.getByTestId('register-page')).toBeInTheDocument();
    });

    it('renders the page heading', async () => {
      await renderRegister();

      expect(screen.getByText('Create your account')).toBeInTheDocument();
    });

    it('renders the subtitle', async () => {
      await renderRegister();

      expect(screen.getByText('Join thousands of sailors finding their perfect boat.')).toBeInTheDocument();
    });

    it('renders first name input field', async () => {
      await renderRegister();

      const input = screen.getByTestId('first-name-input');
      expect(input).toBeInTheDocument();
      expect(input.getAttribute('placeholder')).toBe('First name');
    });

    it('renders last name input field', async () => {
      await renderRegister();

      const input = screen.getByTestId('last-name-input');
      expect(input).toBeInTheDocument();
      expect(input.getAttribute('placeholder')).toBe('Last name');
    });

    it('renders email input field', async () => {
      await renderRegister();

      const input = screen.getByTestId('email-input');
      expect(input).toBeInTheDocument();
      expect(input.getAttribute('placeholder')).toBe('Enter your email');
    });

    it('renders password input field', async () => {
      await renderRegister();

      const input = screen.getByTestId('password-input');
      expect(input).toBeInTheDocument();
      expect(input.getAttribute('placeholder')).toBe('Create a password');
    });

    it('renders confirm password input field', async () => {
      await renderRegister();

      const input = screen.getByTestId('confirm-password-input');
      expect(input).toBeInTheDocument();
      expect(input.getAttribute('placeholder')).toBe('Confirm your password');
    });

    it('renders terms checkbox', async () => {
      await renderRegister();

      const checkbox = screen.getByTestId('terms-checkbox');
      expect(checkbox).toBeInTheDocument();
      expect(checkbox.getAttribute('type')).toBe('checkbox');
    });

    it('renders the submit button with "Create account" text', async () => {
      await renderRegister();

      const submitBtn = screen.getByTestId('register-submit-btn');
      expect(submitBtn).toBeInTheDocument();
      expect(submitBtn).toHaveTextContent('Create account');
    });

    it('renders Terms of Service and Privacy Policy links', async () => {
      await renderRegister();

      expect(screen.getByText('Terms of Service')).toBeInTheDocument();
      expect(screen.getByText('Privacy Policy')).toBeInTheDocument();
    });

    it('renders the SailNexus branding', async () => {
      await renderRegister();

      expect(screen.getByText('SailNexus')).toBeInTheDocument();
    });

    it('renders page title', async () => {
      await renderRegister();

      expect(document.title).toBe('Create Account — SailNexus');
    });

    it('renders all field labels', async () => {
      await renderRegister();

      expect(screen.getByLabelText('First name')).toBeInTheDocument();
      expect(screen.getByLabelText('Last name')).toBeInTheDocument();
      expect(screen.getByLabelText('Email address')).toBeInTheDocument();
      expect(screen.getByLabelText('Password')).toBeInTheDocument();
      expect(screen.getByLabelText('Confirm password')).toBeInTheDocument();
    });
  });

  // Navigation Links

  describe('Navigation Links', () => {
    it('has a link to the login page', async () => {
      await renderRegister();

      const loginLink = screen.getByTestId('login-link');
      expect(loginLink).toBeInTheDocument();
      expect(loginLink.getAttribute('href')).toBe('/login');
      expect(loginLink).toHaveTextContent('Sign in instead');
    });

    it('renders "Already have an account?" text', async () => {
      await renderRegister();

      expect(screen.getByText('Already have an account?')).toBeInTheDocument();
    });
  });

  // Form Validation

  describe('Form Validation', () => {
    it('shows error when first name is empty', async () => {
      await renderRegister();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('first-name-error')).toHaveTextContent('First name is required');
      });
    });

    it('shows error when last name is empty', async () => {
      await renderRegister();

      const firstNameInput = screen.getByTestId('first-name-input');
      await fireEvent.input(firstNameInput, { target: { value: 'John' } });

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('last-name-error')).toHaveTextContent('Last name is required');
      });
    });

    it('shows error when email is empty', async () => {
      await renderRegister();

      const firstNameInput = screen.getByTestId('first-name-input');
      await fireEvent.input(firstNameInput, { target: { value: 'John' } });
      const lastNameInput = screen.getByTestId('last-name-input');
      await fireEvent.input(lastNameInput, { target: { value: 'Doe' } });

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('email-error')).toHaveTextContent('Email is required');
      });
    });

    it('shows error for invalid email format', async () => {
      await renderRegister();

      const firstNameInput = screen.getByTestId('first-name-input');
      await fireEvent.input(firstNameInput, { target: { value: 'John' } });
      const lastNameInput = screen.getByTestId('last-name-input');
      await fireEvent.input(lastNameInput, { target: { value: 'Doe' } });
      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'notanemail' } });

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('email-error')).toHaveTextContent('Please enter a valid email address');
      });
    });

    it('shows error when password is empty', async () => {
      await renderRegister();

      const firstNameInput = screen.getByTestId('first-name-input');
      await fireEvent.input(firstNameInput, { target: { value: 'John' } });
      const lastNameInput = screen.getByTestId('last-name-input');
      await fireEvent.input(lastNameInput, { target: { value: 'Doe' } });
      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'john@example.com' } });

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('password-error')).toHaveTextContent('Password is required');
      });
    });

    it('shows error when password is too short', async () => {
      await renderRegister();

      const firstNameInput = screen.getByTestId('first-name-input');
      await fireEvent.input(firstNameInput, { target: { value: 'John' } });
      const lastNameInput = screen.getByTestId('last-name-input');
      await fireEvent.input(lastNameInput, { target: { value: 'Doe' } });
      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'john@example.com' } });
      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'short' } });

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('password-error')).toHaveTextContent('Password must be at least 8 characters');
      });
    });

    it('shows error when password missing uppercase letter', async () => {
      await renderRegister();

      const firstNameInput = screen.getByTestId('first-name-input');
      await fireEvent.input(firstNameInput, { target: { value: 'John' } });
      const lastNameInput = screen.getByTestId('last-name-input');
      await fireEvent.input(lastNameInput, { target: { value: 'Doe' } });
      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'john@example.com' } });
      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'alllowercase1!' } });

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('password-error')).toHaveTextContent('uppercase letter');
      });
    });

    it('shows error when confirm password is empty', async () => {
      await renderRegister();

      const firstNameInput = screen.getByTestId('first-name-input');
      await fireEvent.input(firstNameInput, { target: { value: 'John' } });
      const lastNameInput = screen.getByTestId('last-name-input');
      await fireEvent.input(lastNameInput, { target: { value: 'Doe' } });
      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'john@example.com' } });
      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('confirm-password-error')).toHaveTextContent('Please confirm your password');
      });
    });

    it('shows error when passwords do not match', async () => {
      await renderRegister();

      const firstNameInput = screen.getByTestId('first-name-input');
      await fireEvent.input(firstNameInput, { target: { value: 'John' } });
      const lastNameInput = screen.getByTestId('last-name-input');
      await fireEvent.input(lastNameInput, { target: { value: 'Doe' } });
      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'john@example.com' } });
      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });
      const confirmPasswordInput = screen.getByTestId('confirm-password-input');
      await fireEvent.input(confirmPasswordInput, { target: { value: 'DifferentPass1!' } });

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('confirm-password-error')).toHaveTextContent('Passwords do not match');
      });
    });

    it('shows error when terms are not accepted', async () => {
      await renderRegister();

      const firstNameInput = screen.getByTestId('first-name-input');
      await fireEvent.input(firstNameInput, { target: { value: 'John' } });
      const lastNameInput = screen.getByTestId('last-name-input');
      await fireEvent.input(lastNameInput, { target: { value: 'Doe' } });
      const emailInput = screen.getByTestId('email-input');
      await fireEvent.input(emailInput, { target: { value: 'john@example.com' } });
      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongPass1!' } });
      const confirmPasswordInput = screen.getByTestId('confirm-password-input');
      await fireEvent.input(confirmPasswordInput, { target: { value: 'StrongPass1!' } });

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('terms-error')).toHaveTextContent('You must agree to the terms and conditions');
      });
    });

    it('shows error when first name is too long', async () => {
      await renderRegister();

      const firstNameInput = screen.getByTestId('first-name-input');
      await fireEvent.input(firstNameInput, { target: { value: 'A'.repeat(51) } });

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('first-name-error')).toHaveTextContent('First name is too long (maximum 50 characters)');
      });
    });
  });

  // Password Strength Indicator

  describe('Password Strength Indicator', () => {
    it('does not show strength indicator when password is empty', async () => {
      await renderRegister();

      expect(screen.queryByTestId('password-strength-container')).not.toBeInTheDocument();
    });

    it('shows strength indicator when password has value', async () => {
      await renderRegister();

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'a' } });

      await waitFor(() => {
        expect(screen.getByTestId('password-strength-container')).toBeInTheDocument();
      });
    });

    it('shows "Weak" for a simple password', async () => {
      await renderRegister();

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'abc' } });

      await waitFor(() => {
        expect(screen.getByTestId('password-strength-text')).toHaveTextContent('Weak');
      });
    });

    it('shows "Fair" for a medium password', async () => {
      await renderRegister();

      const passwordInput = screen.getByTestId('password-input');
      // score 3: length >= 8 (1), lowercase (1), uppercase (1) = Fair
      await fireEvent.input(passwordInput, { target: { value: 'abcABCde' } });

      await waitFor(() => {
        expect(screen.getByTestId('password-strength-text')).toHaveTextContent('Fair');
      });
    });

    it('shows "Good" for a good password', async () => {
      await renderRegister();

      const passwordInput = screen.getByTestId('password-input');
      // score 4: length >= 8 (1), lowercase (1), uppercase (1), digit (1) = Good
      await fireEvent.input(passwordInput, { target: { value: 'abcABC12' } });

      await waitFor(() => {
        expect(screen.getByTestId('password-strength-text')).toHaveTextContent('Good');
      });
    });

    it('shows "Strong" for a strong password', async () => {
      await renderRegister();

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'StrongP@ss1!' } });

      await waitFor(() => {
        expect(screen.getByTestId('password-strength-text')).toHaveTextContent('Strong');
      });
    });

    it('renders the strength bar element', async () => {
      await renderRegister();

      const passwordInput = screen.getByTestId('password-input');
      await fireEvent.input(passwordInput, { target: { value: 'test' } });

      await waitFor(() => {
        expect(screen.getByTestId('password-strength-bar')).toBeInTheDocument();
      });
    });
  });

  // Registration Flow

  describe('Registration Flow', () => {
    it('calls authStore.register with form data on valid submit', async () => {
      mockAuthStore.register.mockResolvedValue({ success: true });
      await renderRegister();

      await fillValidForm();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(mockAuthStore.register).toHaveBeenCalledWith({
          firstName: 'John',
          lastName: 'Doe',
          email: 'john@example.com',
          password: 'StrongPass1!',
          confirmPassword: 'StrongPass1!',
          agreeToTerms: true
        });
      });
    });

    it('navigates to login with success message on successful registration', async () => {
      mockAuthStore.register.mockResolvedValue({ success: true });
      await renderRegister();

      await fillValidForm();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(mockGoto).toHaveBeenCalledWith('/login?message=registration-success');
      });
    });

    it('shows general error on failed registration', async () => {
      mockAuthStore.register.mockResolvedValue({ success: false, error: 'Registration failed' });
      await renderRegister();

      await fillValidForm();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('register-error')).toHaveTextContent('Registration failed');
      });
    });

    it('shows email-specific error for duplicate email', async () => {
      mockAuthStore.register.mockResolvedValue({ success: false, error: 'Email already exists' });
      await renderRegister();

      await fillValidForm();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('email-error')).toHaveTextContent('This email is already registered');
      });
    });

    it('shows email-specific error for already registered email (exception)', async () => {
      mockAuthStore.register.mockRejectedValue(new Error('Email already registered'));
      await renderRegister();

      await fillValidForm();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('email-error')).toHaveTextContent('This email is already registered');
      });
    });

    it('shows generic error on unexpected exception', async () => {
      mockAuthStore.register.mockRejectedValue(new Error('Network error'));
      await renderRegister();

      await fillValidForm();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('register-error')).toHaveTextContent('An error occurred. Please try again.');
      });
    });

    it('does not call register when form validation fails', async () => {
      await renderRegister();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await tick();

      expect(mockAuthStore.register).not.toHaveBeenCalled();
    });
  });

  // Loading State

  describe('Loading State', () => {
    it('disables submit button while loading', async () => {
      mockAuthStore.register.mockImplementation(() => new Promise(() => {}));
      await renderRegister();

      await fillValidForm();

      // Form is fully filled so the submit button is enabled — click it
      // directly so the post-click `disabled` flip can be observed.
      const submitBtn = screen.getByTestId('register-submit-btn');
      await fireEvent.click(submitBtn);

      await waitFor(() => {
        expect(submitBtn).toBeDisabled();
      });
    });

    it('shows "Creating account..." while loading', async () => {
      mockAuthStore.register.mockImplementation(() => new Promise(() => {}));
      await renderRegister();

      await fillValidForm();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByText('Creating account...')).toBeInTheDocument();
      });
    });

    it('disables all inputs while loading', async () => {
      mockAuthStore.register.mockImplementation(() => new Promise(() => {}));
      await renderRegister();

      await fillValidForm();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('first-name-input')).toBeDisabled();
        expect(screen.getByTestId('last-name-input')).toBeDisabled();
        expect(screen.getByTestId('email-input')).toBeDisabled();
        expect(screen.getByTestId('password-input')).toBeDisabled();
        expect(screen.getByTestId('confirm-password-input')).toBeDisabled();
        expect(screen.getByTestId('terms-checkbox')).toBeDisabled();
      });
    });
  });

  // Password Visibility Toggle

  describe('Password Visibility Toggle', () => {
    it('toggles password field visibility', async () => {
      await renderRegister();

      const passwordInput = screen.getByTestId('password-input');
      expect(passwordInput.getAttribute('type')).toBe('password');

      const toggleBtn = screen.getByLabelText('Show password');
      await fireEvent.click(toggleBtn);

      expect(passwordInput.getAttribute('type')).toBe('text');
    });

    it('toggles confirm password field visibility', async () => {
      await renderRegister();

      const confirmInput = screen.getByTestId('confirm-password-input');
      expect(confirmInput.getAttribute('type')).toBe('password');

      const toggleBtn = screen.getByLabelText('Show confirm password');
      await fireEvent.click(toggleBtn);

      expect(confirmInput.getAttribute('type')).toBe('text');
    });

    it('updates aria-pressed on password toggle', async () => {
      await renderRegister();

      const toggleBtn = screen.getByLabelText('Show password');
      expect(toggleBtn.getAttribute('aria-pressed')).toBe('false');

      await fireEvent.click(toggleBtn);

      expect(toggleBtn.getAttribute('aria-pressed')).toBe('true');
    });
  });

  // Dark Mode

  describe('Dark Mode', () => {
    it('renders without errors when dark class is on document', async () => {
      document.documentElement.classList.add('dark');

      await renderRegister();

      expect(screen.getByTestId('register-page')).toBeInTheDocument();
      expect(screen.getByText('Create your account')).toBeInTheDocument();
      expect(screen.getByTestId('first-name-input')).toBeInTheDocument();
      expect(screen.getByTestId('register-submit-btn')).toBeInTheDocument();

      document.documentElement.classList.remove('dark');
    });
  });

  // Accessibility

  describe('Accessibility', () => {
    it('general error has role="alert"', async () => {
      mockAuthStore.register.mockResolvedValue({ success: false, error: 'Server error' });
      await renderRegister();

      await fillValidForm();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        const errorMsg = screen.getByTestId('register-error');
        expect(errorMsg.getAttribute('role')).toBe('alert');
      });
    });

    it('sets aria-busy on form while loading', async () => {
      mockAuthStore.register.mockImplementation(() => new Promise(() => {}));
      await renderRegister();

      await fillValidForm();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        const form = document.querySelector('form');
        expect(form?.getAttribute('aria-busy')).toBe('true');
      });
    });

    it('sets aria-describedby on inputs with errors', async () => {
      await renderRegister();

      // Submit via the form element rather than the button (button is
      // `disabled` when the form is invalid, so click would no-op).
      const form = screen.getByTestId('register-submit-btn').closest('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        const firstNameInput = screen.getByTestId('first-name-input');
        expect(firstNameInput.getAttribute('aria-describedby')).toBe('first-name-error');
      });
    });
  });

  // Marketing Section

  describe('Marketing Section', () => {
    it('renders feature list items', async () => {
      await renderRegister();

      expect(screen.getByText('Global Marketplace')).toBeInTheDocument();
      expect(screen.getByText('AI-Powered Insights')).toBeInTheDocument();
      expect(screen.getByText('Save & Compare')).toBeInTheDocument();
      expect(screen.getByText('Price Alerts')).toBeInTheDocument();
    });
  });
});
