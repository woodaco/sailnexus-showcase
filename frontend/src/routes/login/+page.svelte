<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { goto } from '$app/navigation';
	import { page } from '$app/stores';
	import { browser } from '$app/environment';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { onDestroy } from 'svelte';
	import { Anchor, Eye, EyeOff, Loader2, CheckCircle, Clock } from '@lucide/svelte';
	import OAuthButtons from '$lib/components/auth/OAuthButtons.svelte';
	import FormError from '$lib/components/ui/form/FormError.svelte';
	import { RateLimitError } from '$lib/services/apiService';

	const LOGIN_ENDPOINT = '/api/auth/login';

	let email = $state('');
	let password = $state('');
	let rememberMe = $state(false);
	let showPassword = $state(false);
	let isLoading = $state(false);
	let errors = $state<{email?: string; password?: string; general?: string}>({});
	let showSuccessMessage = $state(false);

	// Rate-limit state. When non-zero, the login form is locked out and a
	// live-updating countdown is rendered. Driven by setInterval(1000).
	let rateLimitSecondsRemaining = $state(0);
	let rateLimitTimerId: ReturnType<typeof setInterval> | null = null;

	function clearRateLimitTimer() {
		if (rateLimitTimerId !== null) {
			clearInterval(rateLimitTimerId);
			rateLimitTimerId = null;
		}
	}

	function startRateLimitCountdown(retryAt: number) {
		clearRateLimitTimer();
		const tick = () => {
			const remaining = Math.max(0, Math.ceil((retryAt - Date.now()) / 1000));
			rateLimitSecondsRemaining = remaining;
			if (remaining <= 0) {
				clearRateLimitTimer();
			}
		};
		tick();
		if (rateLimitSecondsRemaining > 0) {
			rateLimitTimerId = setInterval(tick, 1000);
		}
	}

	// Derived flag: are we currently locked out by rate-limit?
	const isRateLimited = $derived(rateLimitSecondsRemaining > 0);

	// Submit gate: mirrors validateForm() so the button is disabled until
	// the email is well-formed and the password meets the minimum length.
	// W2-17: aligned with backend policy (Program.cs Identity options:
	// RequiredLength=8 in dev/test, 12 in production via
	// AddProductionSecurityPolicies). Submitting <8 here would always
	// fail server-side anyway; the prior bound of 6 was misleading UX.
	const formValid = $derived(
		!!email &&
		/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email) &&
		!!password &&
		password.length >= 8
	);

	onDestroy(() => {
		clearRateLimitTimer();
	});

	// Check for registration success message
	$effect(() => {
		const message = $page.url.searchParams.get('message');
		if (message === 'registration-success') {
			showSuccessMessage = true;
		}
	});

	// Build a "?plan=...&billing=..." suffix from current URL params, if present.
	// When /pricing redirects an unauthenticated user through /register → /login,
	// the plan selection is preserved in the URL and forwarded to /checkout
	// after sign-in.
	function planQuerySuffix(): string {
		const plan = $page.url.searchParams.get('plan');
		const billing = $page.url.searchParams.get('billing');
		if (!plan) return '';
		const params = new URLSearchParams();
		params.set('plan', plan);
		if (billing) params.set('billing', billing);
		return `?${params.toString()}`;
	}

	// Safely extract the post-login redirect target. Accepts the canonical
	// `?redirect=` param plus the legacy `?returnTo=` / `?returnUrl=` aliases
	// that older call-sites still emit (BoatCard, /app/+error.svelte,
	// /checkout/success, baseApiService session-expired). Only honor relative,
	// same-site paths starting with a single "/" — never "//host" or absolute
	// URLs — so the param can't be abused as an open redirect.
	function safeRedirectTarget(): string | null {
		const raw =
			$page.url.searchParams.get('redirect') ??
			$page.url.searchParams.get('returnTo') ??
			$page.url.searchParams.get('returnUrl');
		if (!raw) return null;
		if (!raw.startsWith('/') || raw.startsWith('//')) return null;
		return raw;
	}

	function postAuthDestination(): string {
		const suffix = planQuerySuffix();
		if (suffix) return `/checkout${suffix}`;
		const redirectTarget = safeRedirectTarget();
		if (redirectTarget) return redirectTarget;
		return '/app';
	}

	// Redirect if already authenticated (e.g., user navigates to /login while logged in)
	// Only redirect if auth is ready (initial check complete) to avoid racing with login()
	$effect(() => {
		if (authStore.isReady && authStore.isAuthenticated && !isLoading) {
			goto(postAuthDestination());
		}
	});

	function validateForm() {
		const newErrors: typeof errors = {};

		if (!email) {
			newErrors.email = 'Email is required';
		} else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
			newErrors.email = 'Please enter a valid email address';
		}

		if (!password) {
			newErrors.password = 'Password is required';
		} else if (password.length < 8) {
			// W2-17: aligned with backend Identity policy.
			newErrors.password = 'Password must be at least 8 characters';
		}

		errors = newErrors;
		return Object.keys(newErrors).length === 0;
	}

	async function handleLogin() {
		if (isRateLimited) return;
		if (!validateForm()) return;

		isLoading = true;
		errors = {};

		try {
			const result = await authStore.login({
				email,
				password,
				rememberMe
			});

			if (result.success) {
				await goto(postAuthDestination());
			} else if (result.requiresMfa) {
				// MFA is required - redirect to MFA verification page
				// Await the navigation to ensure the MFA page mounts with correct state
				await goto('/mfa');
				return; // Don't reset isLoading - let the MFA page take over
			} else {
				// Check for a 429 stashed by apiService.request during the call
				// chain. consumeLatest is scoped to the login endpoint so other
				// 429s (e.g. a rate-limited verify call) don't trigger this UI.
				const rl = RateLimitError.consumeLatest(LOGIN_ENDPOINT);
				if (rl) {
					startRateLimitCountdown(rl.retryAt);
					errors = {};
				} else {
					errors = { general: result.error || 'Invalid email or password. Please try again.' };
				}
				// On auth failure, clear only the password (a credential).
				// Leave email intact so the user can retry without retyping
				// their identifier.
				password = '';
			}
		} catch (error) {
			// Defensive: if a future change makes apiService throw RateLimitError
			// directly instead of stashing it, handle that here too.
			if (error instanceof RateLimitError) {
				startRateLimitCountdown(error.retryAt);
				errors = {};
			} else {
				logger.error('[Login] Error:', error);
				errors = { general: 'An error occurred. Please try again.' };
			}
		} finally {
			isLoading = false;
		}
	}

	function handleKeyPress(event: KeyboardEvent) {
		if (event.key === 'Enter') {
			handleLogin();
		}
	}
</script>

<svelte:head>
	<title>Sign In — SailNexus</title>
	<meta name="description" content="Sign in to your SailNexus account to access saved boats, alerts, and personalized recommendations." />
</svelte:head>

<div class="min-h-screen flex">
	<!-- Left side - Form -->
	<div class="flex-1 flex flex-col justify-center py-12 px-4 sm:px-6 lg:px-20 xl:px-24">
		<div class="mx-auto w-full max-w-sm lg:w-96 hover:shadow-lg transition-shadow duration-300 rounded-xl p-1">
			<!-- Logo -->
			<div class="flex items-center space-x-2 mb-8">
				<Anchor class="w-8 h-8 text-ocean-600 dark:text-ocean-400" />
				<span class="text-2xl font-bold text-gray-900 dark:text-gray-100 maritime-font">SailNexus</span>
			</div>

			<div>
				<h2 class="text-3xl font-bold text-gray-900 dark:text-gray-100 mb-2">Welcome back</h2>
				<p class="text-gray-600 dark:text-gray-400 mb-6">Sign in to your account to continue your boat search.</p>
			</div>

			<!-- Success Message -->
			{#if showSuccessMessage}
				<div class="bg-green-50 dark:bg-green-900/30 border border-green-200 dark:border-green-800 rounded-lg p-4 mb-6">
					<div class="flex items-center">
						<CheckCircle class="w-5 h-5 text-green-600 mr-2" />
						<p class="text-sm text-green-700 dark:text-green-300">Account created successfully! Please sign in with your credentials.</p>
					</div>
				</div>
			{/if}

			<!-- Error Message -->
			{#if errors.general}
				<div class="bg-red-50 dark:bg-red-900/30 border border-red-200 dark:border-red-800 rounded-lg p-4 mb-6" data-testid="error-message" role="alert">
					<p class="text-sm text-red-600 dark:text-red-400">{errors.general}</p>
				</div>
			{/if}

			<!-- Rate Limit Message -->
			{#if isRateLimited}
				<div
					class="bg-amber-50 dark:bg-amber-900/30 border border-amber-200 dark:border-amber-800 rounded-lg p-4 mb-6"
					data-testid="rate-limit-message"
					role="alert"
					aria-live="polite"
				>
					<div class="flex items-start">
						<Clock class="w-5 h-5 text-amber-600 dark:text-amber-400 mr-2 mt-0.5 flex-shrink-0" aria-hidden="true" />
						<div>
							<p class="text-sm font-medium text-amber-800 dark:text-amber-200">
								Too many login attempts.
							</p>
							<p class="text-sm text-amber-700 dark:text-amber-300 mt-1">
								Try again in
								<span data-testid="rate-limit-countdown" class="font-semibold tabular-nums">
									{rateLimitSecondsRemaining}
								</span>
								{rateLimitSecondsRemaining === 1 ? 'second' : 'seconds'}.
							</p>
						</div>
					</div>
				</div>
			{/if}

			<form novalidate onsubmit={(e) => { e.preventDefault(); handleLogin(); }} class="space-y-6" aria-busy={isLoading}>
				<!-- Email -->
				<div>
					<label for="email" class="block text-sm font-medium text-gray-700 dark:text-gray-300 mb-1">
						Email address
					</label>
					<input
						id="email"
						type="email"
						autocomplete="email"
						bind:value={email}
						onkeypress={handleKeyPress}
						class="w-full px-3 py-2 border border-gray-300 dark:border-gray-600 rounded-lg bg-white dark:bg-neutral-800 text-gray-900 dark:text-white focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent
							{errors.email ? 'border-red-500 focus:ring-red-500' : ''}"
						placeholder="Enter your email"
						disabled={isLoading || isRateLimited}
						data-testid="email-input"
						aria-describedby={errors.email ? 'login-email-error' : undefined}
						aria-invalid={errors.email ? 'true' : undefined}
					/>
					<FormError
						id="login-email-error"
						message={errors.email}
						testid="email-validation-error"
					/>
				</div>

				<!-- Password -->
				<div>
					<label for="password" class="block text-sm font-medium text-gray-700 dark:text-gray-300 mb-1">
						Password
					</label>
					<div class="relative">
						<input
							id="password"
							type={showPassword ? 'text' : 'password'}
							autocomplete="current-password"
							bind:value={password}
							onkeypress={handleKeyPress}
							class="w-full px-3 py-2 pr-10 border border-gray-300 dark:border-gray-600 rounded-lg bg-white dark:bg-neutral-800 text-gray-900 dark:text-white focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent
								{errors.password ? 'border-red-500 focus:ring-red-500' : ''}"
							placeholder="Enter your password"
							disabled={isLoading || isRateLimited}
							data-testid="password-input"
							aria-describedby={errors.password ? 'login-password-error' : undefined}
							aria-invalid={errors.password ? 'true' : undefined}
						/>
						<button
							type="button"
							class="absolute inset-y-0 right-0 pr-3 flex items-center"
							onclick={() => showPassword = !showPassword}
							onkeydown={(e) => {
								if (e.key === 'Enter' || e.key === ' ') {
									e.preventDefault();
									showPassword = !showPassword;
								}
							}}
							disabled={isLoading || isRateLimited}
							aria-label={showPassword ? 'Hide password' : 'Show password'}
							aria-pressed={showPassword}
						>
							{#if showPassword}
								<EyeOff class="w-5 h-5 text-gray-400 hover:text-gray-600 dark:text-gray-500 dark:hover:text-gray-300" aria-hidden="true" />
							{:else}
								<Eye class="w-5 h-5 text-gray-400 hover:text-gray-600 dark:text-gray-500 dark:hover:text-gray-300" aria-hidden="true" />
							{/if}
						</button>
					</div>
					<FormError
						id="login-password-error"
						message={errors.password}
						testid="password-validation-error"
					/>
				</div>

				<!-- Remember me and Forgot password -->
				<div class="flex items-center justify-between">
					<div class="flex items-center">
						<input
							id="remember-me"
							type="checkbox"
							bind:checked={rememberMe}
							class="h-4 w-4 text-ocean-600 dark:text-ocean-400 focus:ring-blue-500 border-gray-300 dark:border-gray-600 rounded"
							data-testid="remember-me"
						/>
						<label for="remember-me" class="ml-2 block text-sm text-gray-700 dark:text-gray-300">
							Remember me
						</label>
					</div>

					<a href="/forgot-password" class="text-sm text-ocean-600 dark:text-ocean-400 hover:text-ocean-500 dark:hover:text-ocean-300 transition-colors duration-200" data-testid="forgot-password-link">
						Forgot your password?
					</a>
				</div>

				<!-- Submit Button -->
				<button
					type="submit"
					disabled={!formValid || isLoading || isRateLimited}
					aria-disabled={!formValid || isLoading || isRateLimited}
					class="w-full bg-ocean-600 text-white py-3 px-4 rounded-lg hover:bg-ocean-700 focus:outline-none focus:ring-2 focus:ring-blue-500 focus:ring-offset-2 font-medium transition-all duration-200 active:scale-[0.97] disabled:opacity-50 disabled:cursor-not-allowed flex items-center justify-center"
					data-testid="login-button"
				>
					{#if isLoading}
						<Loader2 class="w-5 h-5 mr-2 animate-spin" />
						Signing in...
					{:else if isRateLimited}
						<Clock class="w-5 h-5 mr-2" aria-hidden="true" />
						Wait {rateLimitSecondsRemaining}s
					{:else}
						Sign in
					{/if}
				</button>
			</form>

			<!-- OAuth providers (rendered when configured). returnTo is read
				only in the browser — accessing url.searchParams during
				prerender crashes the build because the resulting HTML
				would only be valid for one query string. -->
			<OAuthButtons returnTo={browser ? ($page.url.searchParams.get('returnTo') || '/app') : '/app'} />

			<!-- Sign up link -->
			<div class="mt-6">
				<div class="relative">
					<div class="absolute inset-0 flex items-center">
						<div class="w-full border-t border-gray-300 dark:border-gray-600"></div>
					</div>
					<div class="relative flex justify-center text-sm">
						<span class="px-2 bg-[hsl(var(--background))] text-gray-500 dark:text-gray-400">Don't have an account?</span>
					</div>
				</div>

				<div class="mt-6">
					<a
						href="/register"
						class="w-full flex justify-center py-3 px-4 border border-ocean-600 dark:border-ocean-400 rounded-lg text-ocean-600 dark:text-ocean-400 hover:bg-ocean-50 dark:hover:bg-ocean-950/30 font-medium transition-all duration-200 hover:-translate-y-0.5 hover:shadow-md active:translate-y-0"
						data-testid="register-link"
					>
						Create new account
					</a>
				</div>
			</div>
		</div>
	</div>

	<!-- Right side - Image/Marketing -->
	<div class="hidden lg:block relative flex-1">
		<div class="absolute inset-0 bg-gradient-to-br from-ocean-600 to-aqua-800">
			<!-- Background pattern or image could go here -->
			<div class="absolute inset-0 bg-wave-pattern opacity-20"></div>

			<div class="relative h-full flex items-center justify-center p-12">
				<div class="text-center text-white">
					<h3 class="text-3xl font-bold maritime-font mb-6">Find Your Perfect Sailboat</h3>
					<p class="text-xl text-ocean-100 mb-8">
						Access the world's most comprehensive sailboat marketplace with AI-powered search and analytics.
					</p>
					<div class="space-y-4 text-ocean-100">
						<div class="flex items-center space-x-3">
							<div class="w-2 h-2 bg-ocean-300 rounded-full"></div>
							<span>Global boat listings</span>
						</div>
						<div class="flex items-center space-x-3">
							<div class="w-2 h-2 bg-ocean-300 rounded-full"></div>
							<span>AI-powered market insights</span>
						</div>
						<div class="flex items-center space-x-3">
							<div class="w-2 h-2 bg-ocean-300 rounded-full"></div>
							<span>Blue water sailing assessments</span>
						</div>
					</div>
				</div>
			</div>
		</div>
	</div>
</div>
