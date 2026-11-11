<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { goto } from '$app/navigation';
	import { page } from '$app/stores';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { Anchor, Eye, EyeOff, Loader2, CheckCircle, Check, X } from '@lucide/svelte';
	import OAuthButtons from '$lib/components/auth/OAuthButtons.svelte';

	let firstName = $state('');
	let lastName = $state('');
	let email = $state('');
	let password = $state('');
	let confirmPassword = $state('');
	let showPassword = $state(false);
	let showConfirmPassword = $state(false);
	let agreeToTerms = $state(false);
	let isLoading = $state(false);
	let errors = $state<{
		firstName?: string;
		lastName?: string;
		email?: string;
		password?: string;
		confirmPassword?: string;
		terms?: string;
		general?: string;
	}>({});

	// Build a "?plan=...&billing=..." suffix from current URL params, if present.
	// Preserved through register → login → checkout so a /pricing CTA selection
	// survives the auth detour.
	function planQuerySuffix(): string {
		const plan = $page.url.searchParams.get('plan');
		const billing = $page.url.searchParams.get('billing');
		if (!plan) return '';
		const params = new URLSearchParams();
		params.set('plan', plan);
		if (billing) params.set('billing', billing);
		return `?${params.toString()}`;
	}

	// Redirect if already authenticated. If a plan was preselected on /pricing,
	// jump straight to /checkout instead of /app.
	$effect(() => {
		if (authStore.isAuthenticated) {
			const suffix = planQuerySuffix();
			goto(suffix ? `/checkout${suffix}` : '/app');
		}
	});

	// Email regex used both by submit-time validation and on-blur inline check.
	const EMAIL_RE = /^[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}$/;

	// Per-field blur validators surface inline errors *before* the user hits
	// submit. Each is scoped to its own key so other fields' errors aren't
	// wiped. T-0464: previously the email field showed no error until submit
	// (which was silently disabled), leaving the user with no feedback.
	function validateEmailField() {
		if (!email) {
			errors = { ...errors, email: 'Email is required' };
		} else if (!EMAIL_RE.test(email)) {
			errors = { ...errors, email: 'Please enter a valid email address' };
		} else {
			const { email: _omit, ...rest } = errors;
			void _omit;
			errors = rest;
		}
	}

	function clearEmailErrorOnInput() {
		// Don't nag while the user is actively correcting — clear the inline
		// error as soon as they start fixing it. Submit-time validation will
		// re-flag if still invalid.
		if (errors.email) {
			const { email: _omit, ...rest } = errors;
			void _omit;
			errors = rest;
		}
	}

	function validateForm() {
		const newErrors: typeof errors = {};

		if (!firstName.trim()) {
			newErrors.firstName = 'First name is required';
		} else if (firstName.trim().length > 50) {
			newErrors.firstName = 'First name is too long (maximum 50 characters)';
		}

		if (!lastName.trim()) {
			newErrors.lastName = 'Last name is required';
		} else if (lastName.trim().length > 50) {
			newErrors.lastName = 'Last name is too long (maximum 50 characters)';
		}

		if (!email) {
			newErrors.email = 'Email is required';
		} else if (!EMAIL_RE.test(email)) {
			newErrors.email = 'Please enter a valid email address';
		}

		if (!password) {
			newErrors.password = 'Password is required';
		} else if (password.length < 8) {
			newErrors.password = 'Password must be at least 8 characters';
		} else {
			// Check each requirement individually for specific error messages
			const missing: string[] = [];
			if (!/[a-z]/.test(password)) missing.push('lowercase letter');
			if (!/[A-Z]/.test(password)) missing.push('uppercase letter');
			if (!/\d/.test(password)) missing.push('number');
			if (!/[^a-zA-Z\d]/.test(password)) missing.push('special character');
			if (missing.length > 0) {
				newErrors.password = `Password must contain at least one ${missing.join(', ')}`;
			}
		}

		if (!confirmPassword) {
			newErrors.confirmPassword = 'Please confirm your password';
		} else if (password !== confirmPassword) {
			newErrors.confirmPassword = 'Passwords do not match';
		}

		if (!agreeToTerms) {
			newErrors.terms = 'You must agree to the terms and conditions';
		}

		errors = newErrors;
		return Object.keys(newErrors).length === 0;
	}

	async function handleRegister() {
		if (!validateForm()) return;

		isLoading = true;
		errors = {};

		try {
			const result = await authStore.register({
				firstName: firstName.trim(),
				lastName: lastName.trim(),
				email: email.trim(),
				password,
				confirmPassword,
				agreeToTerms
			});

			if (result.success) {
				// Preserve plan/billing across the registration → login hop so
				// /login can forward to /checkout once the user signs in.
				const plan = $page.url.searchParams.get('plan');
				const billing = $page.url.searchParams.get('billing');
				const params = new URLSearchParams();
				params.set('message', 'registration-success');
				if (plan) params.set('plan', plan);
				if (billing) params.set('billing', billing);
				goto(`/login?${params.toString()}`);
			} else {
				const errorMsg = result.error || 'Registration failed. Please try again.';
				const lowerMsg = errorMsg.toLowerCase();
				if (lowerMsg.includes('email') || lowerMsg.includes('already registered') || lowerMsg.includes('already exists') || lowerMsg.includes('duplicate')) {
					errors = { email: lowerMsg.includes('already') || lowerMsg.includes('duplicate') ? 'This email is already registered' : errorMsg };
				} else {
					errors = { general: errorMsg };
				}
			}
		} catch (error: unknown) {
			logger.error('Registration error:', error);

			if (error instanceof Error && (error.message?.toLowerCase().includes('email') || error.message?.toLowerCase().includes('already registered') || error.message?.toLowerCase().includes('already exists') || error.message?.toLowerCase().includes('duplicate'))) {
				errors = { email: 'This email is already registered' };
			} else {
				errors = { general: 'An error occurred. Please try again.' };
			}
		} finally {
			isLoading = false;
		}
	}

	function handleKeyPress(event: KeyboardEvent) {
		if (event.key === 'Enter') {
			handleRegister();
		}
	}

	// Submit gate: mirrors validateForm() so the button is disabled until
	// every required field is non-empty and every validation passes.
	const formValid = $derived.by(() => {
		if (!firstName.trim() || firstName.trim().length > 50) return false;
		if (!lastName.trim() || lastName.trim().length > 50) return false;
		if (!email || !EMAIL_RE.test(email)) return false;
		if (!password || password.length < 8) return false;
		if (!/[a-z]/.test(password)) return false;
		if (!/[A-Z]/.test(password)) return false;
		if (!/\d/.test(password)) return false;
		if (!/[^a-zA-Z\d]/.test(password)) return false;
		if (!confirmPassword || password !== confirmPassword) return false;
		if (!agreeToTerms) return false;
		return true;
	});

	// Password strength indicator
	const passwordStrength = $derived.by(() => {
		if (!password) return { score: 0, text: '', color: '' };

		let score = 0;
		if (password.length >= 8) score++;
		if (/[a-z]/.test(password)) score++;
		if (/[A-Z]/.test(password)) score++;
		if (/\d/.test(password)) score++;
		if (/[^a-zA-Z\d]/.test(password)) score++;

		if (score <= 2) return { score, text: 'Weak', color: 'text-red-600' };
		if (score <= 3) return { score, text: 'Fair', color: 'text-yellow-600' };
		if (score <= 4) return { score, text: 'Good', color: 'text-blue-600' };
		return { score, text: 'Strong', color: 'text-green-600' };
	});

	// Real-time confirm-password match indicator. Hidden while the confirm
	// field is empty so users aren't nagged before they've typed anything.
	const confirmMatchState = $derived.by(() => {
		if (!confirmPassword) return null;
		return password === confirmPassword ? 'match' : 'mismatch';
	});

	// Surface *why* the submit button is disabled (T-0464). Empty string when
	// the form is valid (and the button is therefore enabled). Otherwise a
	// short, human-readable reason rendered next to the button and wired in
	// via aria-describedby so screen readers announce it.
	const disabledReason = $derived.by(() => {
		if (isLoading) return 'Submitting…';
		if (!firstName.trim()) return 'First name is required';
		if (firstName.trim().length > 50) return 'First name is too long';
		if (!lastName.trim()) return 'Last name is required';
		if (lastName.trim().length > 50) return 'Last name is too long';
		if (!email) return 'Email is required';
		if (!EMAIL_RE.test(email)) return 'Please enter a valid email address';
		if (!password) return 'Password is required';
		if (password.length < 8) return 'Password must be at least 8 characters';
		const missing: string[] = [];
		if (!/[a-z]/.test(password)) missing.push('lowercase letter');
		if (!/[A-Z]/.test(password)) missing.push('uppercase letter');
		if (!/\d/.test(password)) missing.push('number');
		if (!/[^a-zA-Z\d]/.test(password)) missing.push('special character');
		if (missing.length > 0) return `Password needs ${missing.join(', ')}`;
		if (!confirmPassword) return 'Please confirm your password';
		if (password !== confirmPassword) return 'Passwords do not match';
		if (!agreeToTerms) return 'You must agree to the terms';
		return '';
	});
</script>

<svelte:head>
	<title>Create Account — SailNexus</title>
	<meta name="description" content="Create your SailNexus account to access global boat listings, AI-powered analytics, and personalized recommendations." />
</svelte:head>

<div class="min-h-screen flex" data-testid="register-page">
	<!-- Left side - Form -->
	<div class="flex-1 flex flex-col justify-center py-12 px-4 sm:px-6 lg:px-20 xl:px-24">
		<div class="mx-auto w-full max-w-sm lg:w-96 hover:shadow-lg transition-shadow duration-300 rounded-xl p-1">
			<!-- Logo -->
			<div class="flex items-center space-x-2 mb-8">
				<Anchor class="w-8 h-8 text-ocean-600 dark:text-ocean-400" />
				<span class="text-2xl font-bold text-gray-900 dark:text-gray-100 maritime-font">SailNexus</span>
			</div>

			<div>
				<h2 class="text-3xl font-bold text-gray-900 dark:text-gray-100 mb-2">Create your account</h2>
				<p class="text-gray-600 dark:text-gray-400 mb-6">Join thousands of sailors finding their perfect boat.</p>
			</div>

			<!-- Error Message -->
			{#if errors.general}
				<div class="bg-red-50 dark:bg-red-900/30 border border-red-200 dark:border-red-800 rounded-lg p-4 mb-6" data-testid="register-error" role="alert">
					<p class="text-sm text-red-600 dark:text-red-400">{errors.general}</p>
				</div>
			{/if}

			<form onsubmit={(e) => { e.preventDefault(); handleRegister(); }} class="space-y-6" novalidate aria-busy={isLoading}>
				<!-- Name Fields -->
				<div class="grid grid-cols-2 gap-4">
					<div>
						<label for="firstName" class="block text-sm font-medium text-gray-700 dark:text-gray-300 mb-1">
							First name
						</label>
						<input
							id="firstName"
							type="text"
							autocomplete="given-name"
							bind:value={firstName}
							onkeypress={handleKeyPress}
							class="w-full px-3 py-2 border border-gray-300 dark:border-gray-600 dark:bg-neutral-800 dark:text-white rounded-lg focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent
								{errors.firstName ? 'border-red-500 focus:ring-red-500' : ''}"
							placeholder="First name"
							disabled={isLoading}
							data-testid="first-name-input"
							aria-describedby={errors.firstName ? 'first-name-error' : undefined}
							aria-invalid={errors.firstName ? 'true' : undefined}
						/>
						{#if errors.firstName}
							<p id="first-name-error" class="mt-1 text-sm text-red-600 dark:text-red-400" data-testid="first-name-error" role="alert">{errors.firstName}</p>
						{/if}
					</div>

					<div>
						<label for="lastName" class="block text-sm font-medium text-gray-700 dark:text-gray-300 mb-1">
							Last name
						</label>
						<input
							id="lastName"
							type="text"
							autocomplete="family-name"
							bind:value={lastName}
							onkeypress={handleKeyPress}
							class="w-full px-3 py-2 border border-gray-300 dark:border-gray-600 dark:bg-neutral-800 dark:text-white rounded-lg focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent
								{errors.lastName ? 'border-red-500 focus:ring-red-500' : ''}"
							placeholder="Last name"
							disabled={isLoading}
							data-testid="last-name-input"
							aria-describedby={errors.lastName ? 'last-name-error' : undefined}
							aria-invalid={errors.lastName ? 'true' : undefined}
						/>
						{#if errors.lastName}
							<p id="last-name-error" class="mt-1 text-sm text-red-600 dark:text-red-400" data-testid="last-name-error" role="alert">{errors.lastName}</p>
						{/if}
					</div>
				</div>

				<!-- Email -->
				<div>
					<label for="email" class="block text-sm font-medium text-gray-700 dark:text-gray-300 mb-1">
						Email address
					</label>
					<input
						id="email"
						type="email"
						inputmode="email"
						autocomplete="email"
						bind:value={email}
						onkeypress={handleKeyPress}
						onblur={validateEmailField}
						oninput={clearEmailErrorOnInput}
						class="w-full px-3 py-2 border border-gray-300 dark:border-gray-600 dark:bg-neutral-800 dark:text-white rounded-lg focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent
							{errors.email ? 'border-red-500 focus:ring-red-500' : ''}"
						placeholder="Enter your email"
						disabled={isLoading}
						data-testid="email-input"
						aria-describedby={errors.email ? 'email-error' : undefined}
						aria-invalid={errors.email ? 'true' : undefined}
					/>
					{#if errors.email}
						<p id="email-error" class="mt-1 text-sm text-red-600 dark:text-red-400" data-testid="email-error" role="alert">{errors.email}</p>
					{/if}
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
							autocomplete="new-password"
							minlength="8"
							bind:value={password}
							onkeypress={handleKeyPress}
							class="w-full px-3 py-2 pr-10 border border-gray-300 dark:border-gray-600 dark:bg-neutral-800 dark:text-white rounded-lg focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent
								{errors.password ? 'border-red-500 focus:ring-red-500' : ''}"
							placeholder="Create a password"
							disabled={isLoading}
							data-testid="password-input"
							aria-describedby={errors.password ? 'password-error password-requirements' : 'password-requirements'}
							aria-invalid={errors.password ? 'true' : undefined}
						/>
						<button
							type="button"
							class="absolute inset-y-0 right-0 pr-3 flex items-center"
							onclick={() => showPassword = !showPassword}
							disabled={isLoading}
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

					<!-- Static requirements hint — visible before/while typing so -->
					<!-- users know the policy without waiting for a server reject. -->
					<p
						id="password-requirements"
						class="mt-1 text-xs text-gray-500 dark:text-gray-400"
						data-testid="password-requirements"
					>
						At least 8 characters, with uppercase, lowercase, number, and symbol.
					</p>

					<!-- Password Strength Indicator -->
					{#if password}
						<div class="mt-2" data-testid="password-strength-container">
							<div class="flex items-center space-x-2">
								<div class="flex-1 bg-gray-200 dark:bg-gray-700 rounded-full h-2" data-testid="password-strength-bar">
									<div
										class="h-2 rounded-full transition-all duration-300 {
											passwordStrength.score <= 2 ? 'bg-red-500' :
											passwordStrength.score <= 3 ? 'bg-yellow-500' :
											passwordStrength.score <= 4 ? 'bg-blue-500' : 'bg-green-500'
										}"
										style="width: {(passwordStrength.score / 5) * 100}%"
									></div>
								</div>
								<span class="text-sm {passwordStrength.color}" data-testid="password-strength-text">{passwordStrength.text}</span>
							</div>
						</div>
					{/if}

					{#if errors.password}
						<p id="password-error" class="mt-1 text-sm text-red-600 dark:text-red-400" data-testid="password-error" role="alert">{errors.password}</p>
					{/if}
				</div>

				<!-- Confirm Password -->
				<div>
					<label for="confirmPassword" class="block text-sm font-medium text-gray-700 dark:text-gray-300 mb-1">
						Confirm password
					</label>
					<div class="relative">
						<input
							id="confirmPassword"
							type={showConfirmPassword ? 'text' : 'password'}
							autocomplete="new-password"
							bind:value={confirmPassword}
							onkeypress={handleKeyPress}
							class="w-full px-3 py-2 pr-10 border border-gray-300 dark:border-gray-600 dark:bg-neutral-800 dark:text-white rounded-lg focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-transparent
								{errors.confirmPassword ? 'border-red-500 focus:ring-red-500' : ''}"
							placeholder="Confirm your password"
							disabled={isLoading}
							data-testid="confirm-password-input"
							aria-describedby={errors.confirmPassword ? 'confirm-password-error' : undefined}
							aria-invalid={errors.confirmPassword ? 'true' : undefined}
						/>
						<button
							type="button"
							class="absolute inset-y-0 right-0 pr-3 flex items-center"
							onclick={() => showConfirmPassword = !showConfirmPassword}
							disabled={isLoading}
							aria-label={showConfirmPassword ? 'Hide confirm password' : 'Show confirm password'}
							aria-pressed={showConfirmPassword}
						>
							{#if showConfirmPassword}
								<EyeOff class="w-5 h-5 text-gray-400 hover:text-gray-600 dark:text-gray-500 dark:hover:text-gray-300" aria-hidden="true" />
							{:else}
								<Eye class="w-5 h-5 text-gray-400 hover:text-gray-600 dark:text-gray-500 dark:hover:text-gray-300" aria-hidden="true" />
							{/if}
						</button>
					</div>

					<!-- Real-time match indicator (T-0142). aria-live announces -->
					<!-- transitions for AT users; hidden while field is empty. -->
					<div
						class="mt-1 min-h-[1.25rem]"
						aria-live="polite"
						aria-atomic="true"
						data-testid="confirm-password-match-indicator"
					>
						{#if confirmMatchState === 'match'}
							<p class="flex items-center text-sm text-green-600 dark:text-green-400" data-testid="confirm-password-match">
								<Check class="w-4 h-4 mr-1" aria-hidden="true" />
								Passwords match
							</p>
						{:else if confirmMatchState === 'mismatch'}
							<p class="flex items-center text-sm text-red-600 dark:text-red-400" data-testid="confirm-password-mismatch">
								<X class="w-4 h-4 mr-1" aria-hidden="true" />
								Passwords don't match
							</p>
						{/if}
					</div>

					{#if errors.confirmPassword}
						<p id="confirm-password-error" class="mt-1 text-sm text-red-600 dark:text-red-400" data-testid="confirm-password-error" role="alert">{errors.confirmPassword}</p>
					{/if}
				</div>

				<!-- Terms Agreement -->
				<div>
					<div class="flex items-start">
						<input
							id="agreeToTerms"
							type="checkbox"
							bind:checked={agreeToTerms}
							class="mt-1 h-4 w-4 text-ocean-600 dark:text-ocean-400 focus:ring-blue-500 border-gray-300 dark:border-gray-600 rounded"
							disabled={isLoading}
							data-testid="terms-checkbox"
							aria-describedby={errors.terms ? 'terms-error' : undefined}
							aria-invalid={errors.terms ? 'true' : undefined}
						/>
						<label for="agreeToTerms" class="ml-2 block text-sm text-gray-700 dark:text-gray-300">
							I agree to the <a href="/terms" class="text-ocean-600 dark:text-ocean-400 hover:text-ocean-500 dark:hover:text-ocean-300 transition-colors duration-200">Terms of Service</a>
							and <a href="/privacy" class="text-ocean-600 dark:text-ocean-400 hover:text-ocean-500 dark:hover:text-ocean-300 transition-colors duration-200">Privacy Policy</a>
						</label>
					</div>
					{#if errors.terms}
						<p id="terms-error" class="mt-1 text-sm text-red-600 dark:text-red-400" data-testid="terms-error" role="alert">{errors.terms}</p>
					{/if}
				</div>

				<!-- Submit Button -->
				<button
					type="submit"
					disabled={!formValid || isLoading}
					aria-disabled={!formValid || isLoading}
					title={disabledReason || undefined}
					aria-describedby={disabledReason ? 'submit-disabled-reason' : undefined}
					class="w-full bg-ocean-600 text-white py-3 px-4 rounded-lg hover:bg-ocean-700 focus:outline-none focus:ring-2 focus:ring-blue-500 focus:ring-offset-2 font-medium transition-all duration-200 active:scale-[0.97] disabled:opacity-50 disabled:cursor-not-allowed flex items-center justify-center"
					data-testid="register-submit-btn"
				>
					{#if isLoading}
						<Loader2 class="w-5 h-5 mr-2 animate-spin" />
						Creating account...
					{:else}
						Create account
					{/if}
				</button>

				<!-- Disabled-reason hint (T-0464). aria-live so AT users hear the -->
				<!-- reason update as fields change; visually hidden when valid. -->
				<div
					class="mt-2 min-h-[1.25rem]"
					aria-live="polite"
					aria-atomic="true"
				>
					{#if disabledReason && !isLoading}
						<p
							id="submit-disabled-reason"
							class="text-sm text-gray-600 dark:text-gray-400"
							data-testid="submit-disabled-reason"
						>
							Fix the errors above to register: {disabledReason}.
						</p>
					{/if}
				</div>
			</form>

			<!-- OAuth providers (rendered when configured) -->
			<OAuthButtons returnTo="/app" />

			<!-- Sign in link -->
			<div class="mt-6">
				<div class="relative">
					<div class="absolute inset-0 flex items-center">
						<div class="w-full border-t border-gray-300 dark:border-gray-600"></div>
					</div>
					<div class="relative flex justify-center text-sm">
						<span class="px-2 bg-[hsl(var(--background))] text-gray-500 dark:text-gray-400">Already have an account?</span>
					</div>
				</div>

				<div class="mt-6">
					<a
						href="/login"
						class="w-full flex justify-center py-3 px-4 border border-ocean-600 dark:border-ocean-400 rounded-lg text-ocean-600 dark:text-ocean-400 hover:bg-ocean-50 dark:hover:bg-ocean-950/30 font-medium transition-all duration-200 hover:-translate-y-0.5 hover:shadow-md active:translate-y-0"
						data-testid="login-link"
					>
						Sign in instead
					</a>
				</div>
			</div>
		</div>
	</div>

	<!-- Right side - Features -->
	<div class="hidden lg:block relative flex-1">
		<div class="absolute inset-0 bg-gradient-to-br from-ocean-600 to-aqua-800">
			<div class="absolute inset-0 bg-wave-pattern opacity-20"></div>

			<div class="relative h-full flex items-center justify-center p-12">
				<div class="text-center text-white max-w-md">
					<h3 class="text-3xl font-bold maritime-font mb-6">Join the Community</h3>
					<p class="text-xl text-ocean-100 mb-8">
						Get access to exclusive features and join thousands of sailors finding their perfect boat.
					</p>

					<div class="space-y-6 text-left">
						<div class="flex items-start space-x-4">
							<CheckCircle class="w-6 h-6 text-green-400 flex-shrink-0 mt-1" />
							<div>
								<h4 class="font-semibold mb-1">Global Marketplace</h4>
								<p class="text-ocean-100 text-sm">Access boat listings from around the world</p>
							</div>
						</div>

						<div class="flex items-start space-x-4">
							<CheckCircle class="w-6 h-6 text-green-400 flex-shrink-0 mt-1" />
							<div>
								<h4 class="font-semibold mb-1">AI-Powered Insights</h4>
								<p class="text-ocean-100 text-sm">Get smart recommendations and market analysis</p>
							</div>
						</div>

						<div class="flex items-start space-x-4">
							<CheckCircle class="w-6 h-6 text-green-400 flex-shrink-0 mt-1" />
							<div>
								<h4 class="font-semibold mb-1">Save & Compare</h4>
								<p class="text-ocean-100 text-sm">Save favorites and compare boats side-by-side</p>
							</div>
						</div>

						<div class="flex items-start space-x-4">
							<CheckCircle class="w-6 h-6 text-green-400 flex-shrink-0 mt-1" />
							<div>
								<h4 class="font-semibold mb-1">Price Alerts</h4>
								<p class="text-ocean-100 text-sm">Get notified of price drops and new listings</p>
							</div>
						</div>
					</div>
				</div>
			</div>
		</div>
	</div>
</div>
