<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { browser } from '$app/environment';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { mfaStore } from '$lib/stores/mfaStore.svelte';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { LocalStorageKeys } from '$lib/constants/localStorage';
	import { apiService } from '$lib/services/apiService';
	import { Loader2, AlertCircle } from '@lucide/svelte';

	let status = $state<'working' | 'error'>('working');
	let errorMessage = $state<string>('');
	// Where the failed attempt started. Account-linking failures come from a
	// signed-in user on their profile or settings page, so the way out is
	// back there, not the sign-in form.
	let linkFlow = $state(false);
	let returnHref = $state('/login');

	// Clear the URL fragment so the one-time code doesn't linger in browser history.
	function clearFragment() {
		try {
			window.history.replaceState(null, '', window.location.pathname + window.location.search);
		} catch {
			// no-op: some browsers disallow replaceState on certain origins
		}
	}

	onMount(async () => {
		if (!browser) return;

		const fragment = window.location.hash.startsWith('#')
			? window.location.hash.substring(1)
			: window.location.hash;
		const params = new URLSearchParams(fragment);

		const error = params.get('error');
		if (error) {
			status = 'error';
			errorMessage = params.get('error_description') || error;
			linkFlow = params.get('flow') === 'link';
			const returnTo = params.get('return_to');
			if (linkFlow && returnTo && returnTo.startsWith('/') && !returnTo.startsWith('//')) {
				returnHref = returnTo;
			}
			toastStore.error(linkFlow ? 'Account link failed' : 'Sign-in failed', errorMessage);
			return;
		}

		const linked = params.get('linked');
		if (linked) {
			toastStore.success('Account linked', `${linked} account linked successfully.`);
			const returnTo = params.get('return_to') || '/app/settings/security';
			await goto(returnTo);
			return;
		}

		// W2-7: the backend no longer ships tokens in the URL fragment. It
		// gives us a one-time opaque code; we POST it to /api/auth/oauth/exchange
		// to receive the access + refresh tokens in a JSON body.
		const code = params.get('code');
		const returnToFromFragment = params.get('return_to') || '/app';

		if (!code) {
			status = 'error';
			errorMessage = 'Sign-in response was missing the authorization code.';
			return;
		}

		try {
			const response = await apiService.post<{
				accessToken: string;
				refreshToken: string;
				provider: string;
				returnTo: string;
				isNewUser: boolean;
				isNewLink: boolean;
				requiresMfa?: boolean;
				mfaToken?: string | null;
				email?: string | null;
			}>('/api/auth/oauth/exchange', { code });

			// S14: an MFA-enrolled account gets the same MFA-pending shape as a
			// password login — no session tokens, just the limited MFA token.
			// Hand it to the MFA page exactly as authStore.login() does.
			if (response?.success && response.data?.requiresMfa && response.data.mfaToken) {
				mfaStore.setChallenge(response.data.mfaToken, response.data.email ?? '');
				clearFragment();
				await goto('/mfa');
				return;
			}

			if (!response?.success || !response.data?.accessToken) {
				throw new Error(
					response?.errorDetails?.message ?? response?.error ?? 'OAuth exchange did not return an access token.'
				);
			}

			const accessToken = response.data.accessToken;
			const refreshToken = response.data.refreshToken || '';
			const returnTo = response.data.returnTo || returnToFromFragment;

			// Persist the tokens so apiService picks them up, then call /api/auth/me
			// to load the user profile. This is the same shape as finalizeLogin(),
			// just triggered from an external flow.
			localStorage.setItem(LocalStorageKeys.AuthToken, accessToken);
			localStorage.setItem(LocalStorageKeys.RefreshToken, refreshToken);
			apiService.setAuthToken(accessToken);

			// Have the auth store rehydrate from the newly-persisted tokens.
			// checkAuth() reads the localStorage tokens, calls /api/auth/me, and
			// populates authStore.user/isAuthenticated.
			await authStore.checkAuth();
			if (!authStore.isAuthenticated) {
				throw new Error('Could not restore session from received tokens');
			}

			clearFragment();

			await goto(returnTo);
		} catch (err) {
			status = 'error';
			errorMessage = err instanceof Error ? err.message : 'Unknown error finalising sign-in.';
			toastStore.error('Sign-in failed', errorMessage);
		}
	});
</script>

<svelte:head>
	<title>Signing in… — SailNexus</title>
</svelte:head>

<div class="min-h-screen flex items-center justify-center bg-gray-50 dark:bg-neutral-900">
	<div class="max-w-md w-full rounded-xl border border-gray-200 dark:border-gray-700 bg-white dark:bg-neutral-950 p-8 text-center shadow-sm">
		{#if status === 'working'}
			<Loader2 class="w-10 h-10 text-ocean-600 mx-auto mb-4 animate-spin" />
			<h1 class="text-xl font-semibold text-gray-900 dark:text-gray-100 mb-1">Finishing sign-in…</h1>
			<p class="text-sm text-gray-600 dark:text-gray-400">Hold tight while we complete your session.</p>
		{:else}
			<AlertCircle class="w-10 h-10 text-red-600 mx-auto mb-4" />
			<h1 class="text-xl font-semibold text-gray-900 dark:text-gray-100 mb-1" data-testid="oauth-callback-title">
				{linkFlow ? 'Account link failed' : 'Sign-in failed'}
			</h1>
			<p class="text-sm text-gray-600 dark:text-gray-400 mb-6" data-testid="oauth-callback-message">{errorMessage}</p>
			<a
				href={returnHref}
				class="inline-block bg-ocean-600 hover:bg-ocean-700 text-white font-medium px-4 py-2 rounded-lg"
				data-testid="oauth-callback-return"
			>
				{linkFlow ? 'Go back' : 'Back to sign in'}
			</a>
		{/if}
	</div>
</div>
