<script lang="ts">
	import { page } from '$app/stores';
	import { goto } from '$app/navigation';
	import { browser } from '$app/environment';
	import { profileStore } from '$lib/stores/profileStore.svelte';
	import { Lock, Eye, EyeOff, CheckCircle, AlertCircle } from '@lucide/svelte';

	let password = $state('');
	let confirmPassword = $state('');
	let showPassword = $state(false);
	let showConfirmPassword = $state(false);
	let resetSuccess = $state(false);

	// `token` + `email` are only read from the URL in the browser. During
	// prerender, url.searchParams is unavailable (the emitted HTML can't
	// depend on a query string), so we default to '' and let the
	// post-hydration value take over once the page becomes interactive.
	// W2-1: email is required by the backend to resolve the user the
	// reset token was issued for.
	const token = $derived(browser ? ($page.url.searchParams.get('token') || '') : '');
	const email = $derived(browser ? ($page.url.searchParams.get('email') || '') : '');
	const isLoading = $derived(profileStore.isLoading);

	/**
	 * Handles password input events to ensure $state updates reliably.
	 *
	 * Svelte 5's bind:value relies on internal value tracking. When Playwright's
	 * FillAsync sets element.value directly and dispatches a synthetic input event,
	 * the bind:value handler may not always propagate the change to $state if
	 * Svelte's internal tracking thinks the value hasn't changed. This explicit
	 * oninput handler ensures the $state variable is always updated from the DOM
	 * value, which triggers $derived (passwordStrength) and {#if} block re-renders.
	 */
	function handlePasswordInput(e: Event) {
		const input = e.target as HTMLInputElement;
		password = input.value;
	}

	function handleConfirmPasswordInput(e: Event) {
		const input = e.target as HTMLInputElement;
		confirmPassword = input.value;
	}

	async function handleSubmit(event: Event) {
		event.preventDefault();

		if (!isValidForm) return;

		const result = await profileStore.resetPassword(token, email, password);
		if (result.success) {
			resetSuccess = true;
			// Redirect to login after 3 seconds
			setTimeout(() => {
				goto('/login');
			}, 3000);
		}
	}

	function getPasswordStrength(pwd: string): { score: number; label: string; color: string } {
		let score = 0;

		if (pwd.length >= 8) score++;
		if (/[a-z]/.test(pwd)) score++;
		if (/[A-Z]/.test(pwd)) score++;
		if (/[0-9]/.test(pwd)) score++;
		if (/[^A-Za-z0-9]/.test(pwd)) score++;

		const levels = [
			{ label: 'Very Weak', color: 'text-red-600' },
			{ label: 'Weak', color: 'text-red-500' },
			{ label: 'Fair', color: 'text-yellow-500' },
			{ label: 'Good', color: 'text-green-500' },
			{ label: 'Strong', color: 'text-green-600' }
		];

		return { score, ...levels[Math.min(score, levels.length - 1)] };
	}

	let passwordStrength = $derived.by(() => getPasswordStrength(password));
	let passwordsMatch = $derived(password === confirmPassword && confirmPassword.length > 0);
	// Mirror /register exactly: 8+ chars and all four character classes
	// (lower, upper, digit, symbol). The score>=3 gate previously let through
	// passwords the server rejects with an opaque "Password reset failed".
	let isValidForm = $derived.by(() =>
		password.length >= 8 &&
		/[a-z]/.test(password) &&
		/[A-Z]/.test(password) &&
		/[0-9]/.test(password) &&
		/[^A-Za-z0-9]/.test(password) &&
		passwordsMatch &&
		token.length > 0 &&
		email.length > 0
	);

	let tokenValid = $state(true);
	$effect(() => {
		// W2-1: treat missing email the same as a missing token — both are
		// required for the reset to succeed, so the SPA should surface the
		// invalid-link UI rather than silently submit a broken request.
		if (!token || !email) {
			tokenValid = false;
		}
	});
</script>

<svelte:head>
	<title>Reset Password — SailNexus</title>
</svelte:head>

<div class="min-h-screen flex items-center justify-center bg-gradient-to-br from-ocean-50 via-aqua-50 to-coral-50 dark:from-ocean-950 dark:via-aqua-950 dark:to-coral-950 py-12 px-4 sm:px-6 lg:px-8">
	<div class="max-w-md w-full space-y-8">
		{#if !tokenValid}
			<!-- Invalid Token -->
			<div class="text-center bg-card dark:bg-neutral-900 p-8 rounded-xl shadow-lg" data-testid="reset-password-invalid-token">
				<div class="mx-auto flex items-center justify-center h-16 w-16 rounded-full bg-red-100 mb-6">
					<AlertCircle class="h-8 w-8 text-red-600" />
				</div>

				<h2 class="text-2xl font-bold text-gray-900 dark:text-gray-100 mb-4">
					Invalid Reset Link
				</h2>

				<p class="text-gray-600 dark:text-gray-400 mb-6">
					This password reset link is invalid or has expired.
				</p>

				<div class="space-y-4">
					<a
						href="/forgot-password"
						class="w-full bg-ocean-600 text-white py-3 px-4 rounded-lg hover:bg-ocean-700 transition-colors inline-block text-center"
					>
						Request New Reset Link
					</a>

					<a
						href="/login"
						class="block text-ocean-600 dark:text-ocean-400 hover:text-ocean-700 dark:hover:text-ocean-300"
					>
						Back to Login
					</a>
				</div>
			</div>

		{:else if !resetSuccess}
			<!-- Reset Form -->
			<div class="text-center">
				<h2 class="text-3xl font-bold text-gray-900 dark:text-gray-100 maritime-font">
					Reset your password
				</h2>
				<p class="mt-2 text-sm text-gray-600 dark:text-gray-400">
					Enter your new password below
				</p>
			</div>

			<form class="mt-8 space-y-6 bg-card dark:bg-neutral-900 p-8 rounded-xl shadow-lg" onsubmit={handleSubmit} data-testid="reset-password-form" novalidate aria-busy={isLoading}>
				<!-- New Password -->
				<div>
					<label for="password" class="block text-sm font-medium text-gray-700 dark:text-gray-300 mb-2">
						New Password
					</label>
					<div class="relative">
						<div class="absolute inset-y-0 left-0 pl-3 flex items-center pointer-events-none">
							<Lock class="h-5 w-5 text-gray-400" />
						</div>
						<input
							id="password"
							name="password"
							type={showPassword ? 'text' : 'password'}
							value={password}
							oninput={handlePasswordInput}
							required
							class="appearance-none rounded-lg relative block w-full px-3 py-3 pl-10 pr-10 border border-gray-300 dark:border-gray-600 dark:bg-neutral-800 dark:text-white placeholder-gray-500 text-gray-900 focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-blue-500 focus:z-10 sm:text-sm"
							placeholder="Enter new password"
							data-testid="reset-password-input"
						/>
						<button
							type="button"
							onclick={() => showPassword = !showPassword}
							class="absolute inset-y-0 right-0 pr-3 flex items-center"
						>
							{#if showPassword}
								<EyeOff class="h-5 w-5 text-gray-400 dark:text-gray-500" />
							{:else}
								<Eye class="h-5 w-5 text-gray-400 dark:text-gray-500" />
							{/if}
						</button>
					</div>

					{#if password.length > 0}
						<div class="mt-2">
							<div class="flex items-center space-x-2 text-sm">
								<div class="flex-1">
									<div class="w-full bg-gray-200 dark:bg-gray-700 rounded-full h-2">
										<div
											class="h-2 rounded-full transition-all duration-300"
											class:bg-red-500={passwordStrength.score <= 2}
											class:bg-yellow-500={passwordStrength.score === 3}
											class:bg-green-500={passwordStrength.score >= 4}
											style="width: {(passwordStrength.score / 5) * 100}%"
										></div>
									</div>
								</div>
								<span class="{passwordStrength.color} font-medium" data-testid="reset-password-strength-label">
									{passwordStrength.label}
								</span>
							</div>
						</div>
					{/if}
				</div>

				<!-- Confirm Password -->
				<div>
					<label for="confirmPassword" class="block text-sm font-medium text-gray-700 dark:text-gray-300 mb-2">
						Confirm New Password
					</label>
					<div class="relative">
						<div class="absolute inset-y-0 left-0 pl-3 flex items-center pointer-events-none">
							<Lock class="h-5 w-5 text-gray-400" />
						</div>
						<input
							id="confirmPassword"
							name="confirmPassword"
							type={showConfirmPassword ? 'text' : 'password'}
							value={confirmPassword}
							oninput={handleConfirmPasswordInput}
							required
							class="appearance-none rounded-lg relative block w-full px-3 py-3 pl-10 pr-10 border border-gray-300 dark:border-gray-600 dark:bg-neutral-800 dark:text-white placeholder-gray-500 text-gray-900 focus:outline-none focus:ring-2 focus:ring-blue-500 focus:border-blue-500 focus:z-10 sm:text-sm"
							placeholder="Confirm new password"
							data-testid="reset-password-confirm-input"
							aria-describedby={confirmPassword.length > 0 && !passwordsMatch ? 'reset-password-confirm-error' : undefined}
							aria-invalid={confirmPassword.length > 0 && !passwordsMatch ? 'true' : undefined}
						/>
						<button
							type="button"
							onclick={() => showConfirmPassword = !showConfirmPassword}
							class="absolute inset-y-0 right-0 pr-3 flex items-center"
						>
							{#if showConfirmPassword}
								<EyeOff class="h-5 w-5 text-gray-400 dark:text-gray-500" />
							{:else}
								<Eye class="h-5 w-5 text-gray-400 dark:text-gray-500" />
							{/if}
						</button>
					</div>

					{#if confirmPassword.length > 0}
						<div class="mt-2 text-sm" data-testid="reset-password-match-indicator">
							{#if passwordsMatch}
								<span class="text-green-600 dark:text-green-400 flex items-center">
									<CheckCircle class="h-4 w-4 mr-1" />
									Passwords match
								</span>
							{:else}
								<span id="reset-password-confirm-error" class="text-red-600 dark:text-red-400 flex items-center" role="alert">
									<AlertCircle class="h-4 w-4 mr-1" />
									Passwords don't match
								</span>
							{/if}
						</div>
					{/if}
				</div>

				<!-- Password Requirements -->
				<div class="text-sm text-gray-600 dark:text-gray-400" data-testid="reset-password-requirements">
					<p class="font-medium mb-2">Password must contain:</p>
					<ul class="space-y-1">
						<li class="flex items-center">
							<span class="w-2 h-2 rounded-full mr-2"
								class:bg-green-500={password.length >= 8}
								class:bg-gray-300={password.length < 8}
							></span>
							At least 8 characters
						</li>
						<li class="flex items-center">
							<span class="w-2 h-2 rounded-full mr-2"
								class:bg-green-500={/[A-Z]/.test(password)}
								class:bg-gray-300={!/[A-Z]/.test(password)}
							></span>
							One uppercase letter
						</li>
						<li class="flex items-center">
							<span class="w-2 h-2 rounded-full mr-2"
								class:bg-green-500={/[a-z]/.test(password)}
								class:bg-gray-300={!/[a-z]/.test(password)}
							></span>
							One lowercase letter
						</li>
						<li class="flex items-center">
							<span class="w-2 h-2 rounded-full mr-2"
								class:bg-green-500={/[0-9]/.test(password)}
								class:bg-gray-300={!/[0-9]/.test(password)}
							></span>
							One number
						</li>
						<li class="flex items-center">
							<span class="w-2 h-2 rounded-full mr-2"
								class:bg-green-500={/[^A-Za-z0-9]/.test(password)}
								class:bg-gray-300={!/[^A-Za-z0-9]/.test(password)}
							></span>
							One special character
						</li>
					</ul>
				</div>

				<div>
					<button
						type="submit"
						disabled={!isValidForm || isLoading}
						aria-disabled={!isValidForm || isLoading}
						class="group relative w-full flex justify-center py-3 px-4 border border-transparent text-sm font-medium rounded-lg text-white bg-ocean-600 hover:bg-ocean-700 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-blue-500 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
						data-testid="reset-password-submit"
					>
						{#if isLoading}
							<div class="animate-spin rounded-full h-5 w-5 border-b-2 border-white"></div>
						{:else}
							Reset Password
						{/if}
					</button>
				</div>
			</form>

		{:else}
			<!-- Success State -->
			<div class="text-center bg-card dark:bg-neutral-900 p-8 rounded-xl shadow-lg" data-testid="reset-password-success">
				<div class="mx-auto flex items-center justify-center h-16 w-16 rounded-full bg-green-100 mb-6">
					<CheckCircle class="h-8 w-8 text-green-600" />
				</div>

				<h2 class="text-2xl font-bold text-gray-900 dark:text-gray-100 mb-4">
					Password Reset Successful!
				</h2>

				<p class="text-gray-600 dark:text-gray-400 mb-6">
					Your password has been successfully reset. You will be redirected to the login page in a few seconds.
				</p>

				<a
					href="/login"
					class="w-full bg-ocean-600 text-white py-3 px-4 rounded-lg hover:bg-ocean-700 transition-colors inline-block text-center"
				>
					Go to Login
				</a>
			</div>
		{/if}
	</div>
</div>
