<script lang="ts">
	import { profileStore } from '$lib/stores/profileStore.svelte';
	import { Mail, ArrowLeft, CheckCircle } from '@lucide/svelte';

	let email = $state('');
	let debouncedEmail = $state('');
	let debounceTimer: ReturnType<typeof setTimeout> | undefined;
	let submitted = $state(false);
	let isLoading = $derived(profileStore.isLoading);

	async function handleSubmit(event: Event) {
		event.preventDefault();

		if (!email.trim() || !isValidEmail) return;

		// Anti-enumeration (T-0129 / T-0673): show the same "check your email"
		// outcome for every submission, regardless of whether the address exists
		// or the call failed. Never surface a success/failure discriminator.
		await profileStore.requestPasswordReset(email);
		submitted = true;
	}

	function validateEmail(value: string): boolean {
		const re = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
		return re.test(value);
	}

	$effect(() => {
		const next = email;
		if (debounceTimer) clearTimeout(debounceTimer);
		debounceTimer = setTimeout(() => {
			debouncedEmail = next;
		}, 300);
		return () => {
			if (debounceTimer) clearTimeout(debounceTimer);
		};
	});

	let isValidEmail = $derived(debouncedEmail.length > 0 && validateEmail(debouncedEmail));
	let showEmailError = $derived(debouncedEmail.length > 0 && !validateEmail(debouncedEmail));
</script>

<svelte:head>
	<title>Forgot Password — SailNexus</title>
</svelte:head>

<div class="min-h-screen flex items-center justify-center bg-gradient-to-br from-ocean-50 via-aqua-50 to-coral-50 dark:from-ocean-950 dark:via-aqua-950 dark:to-coral-950 py-12 px-4 sm:px-6 lg:px-8">
	<div class="max-w-md w-full space-y-8">
		{#if !submitted}
			<!-- Header -->
			<div class="text-center">
				<a href="/login" class="inline-flex items-center text-ocean-600 dark:text-ocean-400 hover:text-ocean-700 dark:hover:text-ocean-300 mb-6" data-testid="forgot-password-back-link">
					<ArrowLeft class="w-4 h-4 mr-2" />
					Back to Login
				</a>
				<h2 class="text-3xl font-bold text-gray-900 dark:text-gray-100 maritime-font">
					Forgot your password?
				</h2>
				<p class="mt-2 text-sm text-gray-600 dark:text-gray-400">
					No worries! Enter your email and we'll send you reset instructions.
				</p>
			</div>

			<!-- Form -->
			<form class="mt-8 space-y-6 bg-card dark:bg-neutral-900 p-8 rounded-xl shadow-lg" onsubmit={handleSubmit} data-testid="forgot-password-form" novalidate aria-busy={isLoading}>
				<div>
					<label for="email" class="block text-sm font-medium text-gray-700 dark:text-gray-300 mb-2">
						Email address
					</label>
					<div class="relative">
						<div class="absolute inset-y-0 left-0 pl-3 flex items-center pointer-events-none">
							<Mail class="h-5 w-5 text-gray-400" />
						</div>
						<input
							id="email"
							name="email"
							type="email"
							bind:value={email}
							required
							aria-invalid={showEmailError ? 'true' : 'false'}
							aria-describedby={showEmailError ? 'email-error' : undefined}
							class="appearance-none rounded-lg relative block w-full px-3 py-3 pl-10 border dark:bg-neutral-800 dark:text-white placeholder-gray-500 text-gray-900 focus:outline-none focus:ring-2 focus:z-10 sm:text-sm {showEmailError
								? 'border-red-500 focus:ring-red-500 focus:border-red-500'
								: 'border-gray-300 dark:border-gray-600 focus:ring-blue-500 focus:border-blue-500'}"
							placeholder="Enter your email address"
							data-testid="forgot-password-email"
						/>
					</div>
					{#if showEmailError}
						<p
							id="email-error"
							class="mt-2 text-sm text-red-600 dark:text-red-400"
							data-testid="forgot-password-email-error"
							role="alert"
						>
							Please enter a valid email address.
						</p>
					{/if}
				</div>

				<div>
					<button
						type="submit"
						disabled={!isValidEmail || isLoading}
						aria-disabled={!isValidEmail || isLoading}
						class="group relative w-full flex justify-center py-3 px-4 border border-transparent text-sm font-medium rounded-lg text-white bg-ocean-600 hover:bg-ocean-700 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-blue-500 disabled:opacity-50 disabled:cursor-not-allowed transition-colors"
						data-testid="forgot-password-submit"
					>
						{#if isLoading}
							<div class="animate-spin rounded-full h-5 w-5 border-b-2 border-white"></div>
						{:else}
							Send Reset Instructions
						{/if}
					</button>
				</div>

				<div class="text-center">
					<p class="text-sm text-gray-600 dark:text-gray-400">
						Remember your password?
						<a href="/login" class="font-medium text-ocean-600 dark:text-ocean-400 hover:text-ocean-500 dark:hover:text-ocean-300">
							Sign in here
						</a>
					</p>
				</div>
			</form>

		{:else}
			<!-- Success State -->
			<div class="text-center bg-card dark:bg-neutral-900 p-8 rounded-xl shadow-lg" data-testid="forgot-password-success">
				<div class="mx-auto flex items-center justify-center h-16 w-16 rounded-full bg-green-100 mb-6">
					<CheckCircle class="h-8 w-8 text-green-600" />
				</div>

				<h2 class="text-2xl font-bold text-gray-900 dark:text-gray-100 mb-4">
					Check your email
				</h2>

				<p class="text-gray-600 dark:text-gray-400 mb-6">
					We've sent password reset instructions to:
				</p>

				<p class="text-lg font-medium text-ocean-600 dark:text-ocean-400 mb-8" data-testid="forgot-password-email-display">
					{email}
				</p>

				<div class="space-y-4">
					<p class="text-sm text-gray-500 dark:text-gray-400">
						Didn't receive the email? Check your spam folder or
						<button type="button"
							onclick={() => { email = ''; debouncedEmail = ''; submitted = false; }}
							class="text-ocean-600 dark:text-ocean-400 hover:text-ocean-500 dark:hover:text-ocean-300 font-medium"
							data-testid="forgot-password-try-again"
						>
							try again
						</button>
					</p>

					<a
						href="/login"
						class="inline-flex items-center text-ocean-600 dark:text-ocean-400 hover:text-ocean-700 dark:hover:text-ocean-300"
					>
						<ArrowLeft class="w-4 h-4 mr-2" />
						Back to Login
					</a>
				</div>
			</div>
		{/if}
	</div>
</div>
