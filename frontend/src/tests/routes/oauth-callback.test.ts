import { vi, describe, it, expect, beforeEach, beforeAll, afterEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/svelte';

// S14 / FIND-081 + FIND-089: the OAuth callback page routes an MFA-pending
// exchange to the MFA page (never persisting session tokens), and explains a
// refused email-match link.

const { mockGoto, mockPost, mockAuthStore, mockMfaStore, mockToast } = vi.hoisted(() => ({
	mockGoto: vi.fn(),
	mockPost: vi.fn(),
	mockAuthStore: {
		isAuthenticated: false,
		checkAuth: vi.fn()
	},
	mockMfaStore: {
		setChallenge: vi.fn()
	},
	mockToast: {
		success: vi.fn(),
		error: vi.fn()
	}
}));

vi.mock('$app/navigation', () => ({ goto: mockGoto }));
vi.mock('$app/environment', () => ({ browser: true }));
vi.mock('$lib/stores/authStore.svelte', () => ({ authStore: mockAuthStore }));
vi.mock('$lib/stores/mfaStore.svelte', () => ({ mfaStore: mockMfaStore }));
vi.mock('$lib/stores/toastStore.svelte', () => ({ toastStore: mockToast }));
vi.mock('$lib/services/apiService', () => ({
	apiService: { post: mockPost, setAuthToken: vi.fn() }
}));

let CallbackPage: typeof import('../../routes/auth/oauth/callback/+page.svelte').default;

function setFragment(fragment: string) {
	window.history.replaceState(null, '', `/auth/oauth/callback#${fragment}`);
}

describe('OAuth callback page', () => {
	beforeAll(async () => {
		const mod = await import('../../routes/auth/oauth/callback/+page.svelte');
		CallbackPage = mod.default;
	}, 60000);

	beforeEach(() => {
		vi.clearAllMocks();
		localStorage.clear();
		mockAuthStore.isAuthenticated = false;
		mockGoto.mockResolvedValue(undefined);
	});

	afterEach(() => {
		window.history.replaceState(null, '', '/');
	});

	it('routes an MFA-pending exchange to /mfa without persisting session tokens', async () => {
		setFragment('code=one-time&provider=Google&return_to=%2Fapp');
		mockPost.mockResolvedValue({
			success: true,
			data: {
				accessToken: '',
				refreshToken: '',
				provider: 'Google',
				returnTo: '/app',
				isNewUser: false,
				isNewLink: false,
				requiresMfa: true,
				mfaToken: 'mfa-pending-token',
				email: 'sailor@example.com'
			}
		});

		render(CallbackPage);

		await waitFor(() => expect(mockGoto).toHaveBeenCalledWith('/mfa'));
		expect(mockPost).toHaveBeenCalledWith('/api/auth/oauth/exchange', { code: 'one-time' });
		expect(mockMfaStore.setChallenge).toHaveBeenCalledWith('mfa-pending-token', 'sailor@example.com');
		expect(localStorage.getItem('auth_token')).toBeNull();
		expect(localStorage.getItem('refresh_token')).toBeNull();
		expect(mockAuthStore.checkAuth).not.toHaveBeenCalled();
		expect(window.location.hash).toBe('');
	});

	it('completes a normal sign-in with the exchanged session tokens', async () => {
		setFragment('code=one-time&provider=Google&return_to=%2Fapp%2Fsaved');
		mockPost.mockResolvedValue({
			success: true,
			data: {
				accessToken: 'access',
				refreshToken: 'refresh',
				provider: 'Google',
				returnTo: '/app/saved',
				isNewUser: false,
				isNewLink: false,
				requiresMfa: false,
				mfaToken: null
			}
		});
		mockAuthStore.checkAuth.mockImplementation(async () => {
			mockAuthStore.isAuthenticated = true;
		});

		render(CallbackPage);

		await waitFor(() => expect(mockGoto).toHaveBeenCalledWith('/app/saved'));
		expect(localStorage.getItem('auth_token')).toBe('access');
		expect(mockMfaStore.setChallenge).not.toHaveBeenCalled();
	});

	it('explains a refused email-match link and offers the way back to sign in', async () => {
		setFragment(
			'error=ACCOUNT_EXISTS_SIGN_IN_TO_LINK' +
				'&error_description=An+account+with+this+email+already+exists.+Sign+in%2C+then+link+Google+from+settings.' +
				'&return_to=%2Fapp'
		);

		render(CallbackPage);

		await waitFor(() =>
			expect(screen.getByTestId('oauth-callback-message')).toHaveTextContent(
				'An account with this email already exists. Sign in, then link Google from settings.'
			)
		);
		expect(screen.getByTestId('oauth-callback-return')).toHaveAttribute('href', '/login');
		expect(mockPost).not.toHaveBeenCalled();
	});
});
