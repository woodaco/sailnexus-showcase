import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import MfaLoginForm from '../MfaLoginForm.svelte';
import { mfaStore } from '$lib/stores/mfaStore.svelte';

// Mock dependencies
vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

const mockValidateMfa = vi.fn();
const mockValidateRecoveryCode = vi.fn();
const mockCancelMfa = vi.fn();

vi.mock('$lib/stores/mfaStore.svelte', () => ({
  mfaStore: {
    mfaPendingEmail: 'test@example.com',
    validateMfa: (...args: unknown[]) => mockValidateMfa(...args),
    validateRecoveryCode: (...args: unknown[]) => mockValidateRecoveryCode(...args),
    cancelMfa: () => mockCancelMfa()
  }
}));

function renderForm(props: { onSuccess?: () => void; onCancel?: () => void } = {}) {
  const onSuccess = props.onSuccess ?? vi.fn();
  const onCancel = props.onCancel ?? vi.fn();
  const result = render(MfaLoginForm, { props: { onSuccess, onCancel } });
  return { ...result, onSuccess, onCancel };
}

describe('MfaLoginForm', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mockValidateMfa.mockResolvedValue({ success: true });
    mockValidateRecoveryCode.mockResolvedValue({ success: true });
    (mfaStore as unknown as { mfaPendingEmail: string | null }).mfaPendingEmail = 'test@example.com';
  });

  // Rendering

  describe('rendering', () => {
    it('renders the Two-Factor Authentication title', () => {
      renderForm();
      expect(screen.getByText('Two-Factor Authentication')).toBeInTheDocument();
    });

    it('shows email when pendingEmail is available', () => {
      renderForm();
      expect(screen.getByText(/test@example\.com/)).toBeInTheDocument();
    });

    it('shows generic message when pendingEmail is null', () => {
      (mfaStore as unknown as { mfaPendingEmail: string | null }).mfaPendingEmail = null;
      renderForm();
      expect(screen.getByText('Verify your identity to continue')).toBeInTheDocument();
    });

    it('renders the mfa-verification-form test id', () => {
      renderForm();
      expect(screen.getByTestId('mfa-verification-form')).toBeInTheDocument();
    });

    it('renders the TOTP code input with inputmode=numeric', () => {
      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      expect(input).toBeInTheDocument();
      expect(input.getAttribute('inputmode')).toBe('numeric');
    });

    it('renders Verify button that is disabled when code is empty', () => {
      renderForm();
      const verifyBtn = screen.getByTestId('verify-button');
      expect(verifyBtn).toBeInTheDocument();
      expect(verifyBtn).toBeDisabled();
    });

    it('enables Verify button when code is entered', async () => {
      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      const verifyBtn = screen.getByTestId('verify-button');
      expect(verifyBtn).not.toBeDisabled();
    });
  });

  // Validation

  describe('validation', () => {
    it('shows error when submitting empty code', async () => {
      renderForm();
      // Force-enable the form to submit by entering then clearing
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '' } });

      // Submit the form directly
      const form = screen.getByTestId('mfa-verification-form').querySelector('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByText('Please enter the 6-digit code from your authenticator app')).toBeInTheDocument();
      });
    });

    it('shows validation error for short code', async () => {
      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123' } });

      const form = screen.getByTestId('mfa-verification-form').querySelector('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByText('Please enter a valid 6-digit code')).toBeInTheDocument();
      });
    });
  });

  // TOTP Verification

  describe('TOTP verification', () => {
    it('calls validateMfa on successful submission', async () => {
      const { onSuccess } = renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      const form = screen.getByTestId('mfa-verification-form').querySelector('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(mockValidateMfa).toHaveBeenCalledWith('123456', false);
      });

      await waitFor(() => {
        expect(onSuccess).toHaveBeenCalled();
      });
    });

    it('shows error and clears code on failed validation', async () => {
      mockValidateMfa.mockResolvedValue({ success: false, error: 'Invalid code' });

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '999999' } });

      await waitFor(() => {
        expect(screen.getByText('Invalid code')).toBeInTheDocument();
      });

      // Code should be cleared after failure
      expect(input).toHaveValue('');
    });

    it('shows fallback error message when error is empty', async () => {
      mockValidateMfa.mockResolvedValue({ success: false });

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      await waitFor(() => {
        expect(screen.getByText('Validation failed. Please try again.')).toBeInTheDocument();
      });
    });

    it('shows loading state during verification', async () => {
      mockValidateMfa.mockImplementation(() => new Promise(() => {})); // Never resolves

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      const form = screen.getByTestId('mfa-verification-form').querySelector('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByText('Verifying...')).toBeInTheDocument();
      });
    });
  });

  // Recovery Code Mode

  describe('recovery code mode', () => {
    it('toggles to recovery code mode when clicking "Use recovery code"', async () => {
      renderForm();
      const toggleBtn = screen.getByTestId('toggle-recovery-code');
      expect(toggleBtn).toHaveTextContent('Use recovery code');

      await fireEvent.click(toggleBtn);

      expect(screen.getByLabelText('Recovery Code')).toBeInTheDocument();
      expect(screen.getByPlaceholderText('Enter recovery code')).toBeInTheDocument();
    });

    it('toggles back to TOTP mode when clicking "Use authenticator app"', async () => {
      renderForm();
      await fireEvent.click(screen.getByTestId('toggle-recovery-code'));

      expect(screen.getByText('Use authenticator app')).toBeInTheDocument();

      await fireEvent.click(screen.getByTestId('toggle-recovery-code'));

      expect(screen.getByLabelText('Authentication Code')).toBeInTheDocument();
    });

    it('calls validateRecoveryCode in recovery mode', async () => {
      const { onSuccess } = renderForm();
      await fireEvent.click(screen.getByTestId('toggle-recovery-code'));

      const input = screen.getByPlaceholderText('Enter recovery code');
      await fireEvent.input(input, { target: { value: 'RECOVERY-CODE-123' } });

      const form = screen.getByTestId('mfa-verification-form').querySelector('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(mockValidateRecoveryCode).toHaveBeenCalledWith('RECOVERY-CODE-123', false);
      });

      await waitFor(() => {
        expect(onSuccess).toHaveBeenCalled();
      });
    });

    it('clears code when switching between modes', async () => {
      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      // Switch to recovery mode
      await fireEvent.click(screen.getByTestId('toggle-recovery-code'));

      // The recovery input should be empty
      const recoveryInput = screen.getByPlaceholderText('Enter recovery code');
      expect(recoveryInput).toHaveValue('');
    });

    it('clears error when switching modes', async () => {
      mockValidateMfa.mockResolvedValue({ success: false, error: 'Wrong code' });

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      await waitFor(() => {
        expect(screen.getByText('Wrong code')).toBeInTheDocument();
      });

      // Switch to recovery mode - error should clear
      await fireEvent.click(screen.getByTestId('toggle-recovery-code'));

      await waitFor(() => {
        expect(screen.queryByText('Wrong code')).not.toBeInTheDocument();
      });
    });

    it('shows empty code error in recovery mode', async () => {
      renderForm();
      await fireEvent.click(screen.getByTestId('toggle-recovery-code'));

      const form = screen.getByTestId('mfa-verification-form').querySelector('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByText('Please enter your recovery code')).toBeInTheDocument();
      });
    });
  });

  // Lockout Detection

  describe('lockout detection', () => {
    it('shows lockout message when error contains locked', async () => {
      mockValidateMfa.mockResolvedValue({
        success: false,
        error: 'Account is locked. Try again in 15 minutes.',
      });

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      const form = screen.getByTestId('mfa-verification-form').querySelector('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('account-locked')).toBeInTheDocument();
        expect(screen.getByText('Your account has been locked out')).toBeInTheDocument();
      });
    });

    it('disables input and button when locked out', async () => {
      mockValidateMfa.mockResolvedValue({
        success: false,
        error: 'Account locked due to too many failed attempts.',
      });

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      const form = screen.getByTestId('mfa-verification-form').querySelector('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('account-locked')).toBeInTheDocument();
      });

      // Verify input and button are disabled
      const codeInput = screen.getByLabelText('Authentication Code');
      expect(codeInput).toBeDisabled();

      const verifyBtn = screen.getByTestId('verify-button');
      expect(verifyBtn).toBeDisabled();
    });

    it('shows lockout when remaining attempts reach 0', async () => {
      // First failure with 1 attempt remaining
      mockValidateMfa.mockResolvedValueOnce({
        success: false,
        error: '1 attempt remaining',
      });

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '111111' } });

      const form = screen.getByTestId('mfa-verification-form').querySelector('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByText('1 attempts remaining')).toBeInTheDocument();
      });

      // Second failure - remaining should decrement to 0 and trigger lockout
      mockValidateMfa.mockResolvedValueOnce({
        success: false,
        error: 'Invalid code',
      });

      await fireEvent.input(input, { target: { value: '222222' } });
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByTestId('account-locked')).toBeInTheDocument();
      });
    });
  });

  // Remaining Attempts

  describe('remaining attempts', () => {
    it('parses remaining attempts from error message', async () => {
      mockValidateMfa.mockResolvedValue({
        success: false,
        error: 'Invalid code. 3 attempts remaining.',
      });

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      const form = screen.getByTestId('mfa-verification-form').querySelector('form')!;
      await fireEvent.submit(form);

      await waitFor(() => {
        expect(screen.getByText('3 attempts remaining')).toBeInTheDocument();
      });
    });

    it('decrements remaining attempts on subsequent failures', async () => {
      // First failure with 3 attempts remaining
      mockValidateMfa.mockResolvedValueOnce({
        success: false,
        error: '3 attempts remaining',
      });

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '111111' } });

      const form = screen.getByTestId('mfa-verification-form').querySelector('form')!;
      await fireEvent.submit(form);

      // Wait for the error to appear - use the specific <p> element for remaining attempts
      await waitFor(() => {
        const attemptsEl = document.querySelector('p.text-yellow-600, p.text-yellow-400');
        expect(attemptsEl).toBeTruthy();
        expect(attemptsEl!.textContent).toContain('3 attempts remaining');
      });

      // Second failure without explicit attempts count - should decrement
      mockValidateMfa.mockResolvedValueOnce({
        success: false,
        error: 'Invalid code',
      });

      await fireEvent.input(input, { target: { value: '222222' } });
      await fireEvent.submit(form);

      await waitFor(() => {
        const attemptsEl = document.querySelector('p.text-yellow-600, p.text-yellow-400');
        expect(attemptsEl).toBeTruthy();
        expect(attemptsEl!.textContent).toContain('2 attempts remaining');
      });
    });
  });

  // Network Errors

  describe('network errors', () => {
    it('detects network error from TypeError with fetch message', async () => {
      mockValidateMfa.mockRejectedValue(new TypeError('Failed to fetch'));

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      await waitFor(() => {
        expect(screen.getByTestId('network-error')).toBeInTheDocument();
        expect(screen.getByText(/Network error/)).toBeInTheDocument();
      });
    });

    it('shows retry button for network errors', async () => {
      mockValidateMfa.mockRejectedValue(new TypeError('Failed to fetch'));

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      await waitFor(() => {
        expect(screen.getByTestId('retry-button')).toBeInTheDocument();
        expect(screen.getByText('Try again')).toBeInTheDocument();
      });
    });

    it('clears network error when retry is clicked', async () => {
      mockValidateMfa.mockRejectedValue(new TypeError('Failed to fetch'));

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      await waitFor(() => {
        expect(screen.getByTestId('retry-button')).toBeInTheDocument();
      });

      await fireEvent.click(screen.getByTestId('retry-button'));

      await waitFor(() => {
        expect(screen.queryByTestId('network-error')).not.toBeInTheDocument();
        expect(screen.queryByTestId('retry-button')).not.toBeInTheDocument();
      });
    });

    it('handles generic thrown errors', async () => {
      mockValidateMfa.mockRejectedValue(new Error('Server error 500'));

      renderForm();
      const input = screen.getByLabelText('Authentication Code');
      await fireEvent.input(input, { target: { value: '123456' } });

      await waitFor(() => {
        expect(screen.getByText('Server error 500')).toBeInTheDocument();
      });
    });
  });

  // Help Section

  describe('help section', () => {
    it('shows "Having trouble?" toggle in TOTP mode', () => {
      renderForm();
      expect(screen.getByText('Having trouble?')).toBeInTheDocument();
    });

    it('toggles help section on click', async () => {
      renderForm();
      await fireEvent.click(screen.getByText('Having trouble?'));

      await waitFor(() => {
        expect(screen.getByTestId('recovery-instructions')).toBeInTheDocument();
        expect(screen.getByText(/lost access to your authenticator/)).toBeInTheDocument();
      });
    });

    it('has recovery code link in help section', async () => {
      renderForm();
      await fireEvent.click(screen.getByText('Having trouble?'));

      await waitFor(() => {
        expect(screen.getByTestId('recovery-code-link')).toBeInTheDocument();
        expect(screen.getByText('Enter a recovery code')).toBeInTheDocument();
      });
    });

    it('hides "Having trouble?" in recovery code mode', async () => {
      renderForm();
      await fireEvent.click(screen.getByTestId('toggle-recovery-code'));

      // "Having trouble?" should not be visible in recovery mode
      expect(screen.queryByText('Having trouble?')).not.toBeInTheDocument();
    });
  });

  // Back to Login

  describe('back to login', () => {
    it('calls cancelMfa and onCancel when back button is clicked', async () => {
      const { onCancel } = renderForm();
      const backBtn = screen.getByTestId('back-to-login');

      await fireEvent.click(backBtn);

      expect(mockCancelMfa).toHaveBeenCalled();
      expect(onCancel).toHaveBeenCalled();
    });
  });
});
