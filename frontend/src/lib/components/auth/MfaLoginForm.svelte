<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Card, CardContent, CardHeader, CardTitle, CardDescription, CardFooter } from '$lib/components/ui/card';
	import * as Alert from '$lib/components/ui/alert';
	import {
		Shield,
		Key,
		AlertTriangle,
		Loader2,
		ArrowLeft,
		RefreshCw
	} from '@lucide/svelte';
	import { mfaStore } from '$lib/stores/mfaStore.svelte';

	// Props
	interface Props {
		onSuccess?: () => void;
		onCancel?: () => void;
	}

	let { onSuccess, onCancel }: Props = $props();

	// State
	let code = $state('');
	let useRecoveryCode = $state(false);
	let error = $state<string | null>(null);
	let isLoading = $state(false);
	let remainingAttempts = $state<number | null>(null);
	let isLockedOut = $state(false);
	let lockoutMinutes = $state(15);
	let showTroubleHelp = $state(false);
	let rememberDevice = $state(false);

	const pendingEmail = $derived(mfaStore.mfaPendingEmail);

	// Detect network errors
	const isNetworkError = $derived(
		error != null && (error.includes('network') || error.includes('Network') || error.includes('fetch') || error.includes('Failed to fetch'))
	);

	async function handleSubmit(e: Event) {
		e.preventDefault();
		error = null;

		if (isLockedOut) {
			error = 'Your account is locked. Please try again later.';
			return;
		}

		if (!code.trim()) {
			error = useRecoveryCode
				? 'Please enter your recovery code'
				: 'Please enter the 6-digit code from your authenticator app';
			return;
		}

		if (!useRecoveryCode && code.length !== 6) {
			error = 'Please enter a valid 6-digit code';
			return;
		}

		isLoading = true;

		try {
			const result = useRecoveryCode
				? await mfaStore.validateRecoveryCode(code, rememberDevice)
				: await mfaStore.validateMfa(code, rememberDevice);

			if (result.success) {
				onSuccess?.();
			} else {
				error = result.error || 'Validation failed. Please try again.';
				code = '';

				// Read remaining attempts from structured response data if available,
				// falling back to parsing from the error message string
				if (typeof result.remainingAttempts === 'number') {
					remainingAttempts = result.remainingAttempts;
				} else {
					const attemptsMatch = (result.error || '').match(/(\d+)\s*attempts?\s*remaining/i);
					if (attemptsMatch) {
						remainingAttempts = parseInt(attemptsMatch[1]);
					} else if (remainingAttempts !== null && remainingAttempts > 0) {
						remainingAttempts = remainingAttempts - 1;
					}
				}

				// Check for lockout
				if (result.error?.toLowerCase().includes('locked') || remainingAttempts === 0) {
					isLockedOut = true;
				}
			}
		} catch (err) {
			if (err instanceof TypeError && (err.message.includes('fetch') || err.message.includes('Failed'))) {
				error = 'Network error: Please check your connection and try again.';
			} else {
				error = err instanceof Error ? err.message : 'An error occurred';
			}
			code = '';
		} finally {
			isLoading = false;
		}
	}

	function handleCancel() {
		mfaStore.cancelMfa();
		onCancel?.();
	}

	function toggleRecoveryCode() {
		useRecoveryCode = !useRecoveryCode;
		code = '';
		error = null;
		showTroubleHelp = false;
	}

	/**
	 * Filters non-numeric characters from the TOTP code input.
	 * Only applies when not using recovery codes (which can contain dashes/letters).
	 * Auto-submits the form when 6 digits have been entered.
	 */
	function handleCodeInput(e: Event) {
		if (useRecoveryCode) return;
		const input = e.target as HTMLInputElement;
		const filtered = input.value.replace(/[^0-9]/g, '').slice(0, 6);
		if (filtered !== input.value) {
			code = filtered;
			input.value = filtered;
		}
		// Auto-submit when 6 digits entered
		if (code.length === 6 && !isLoading && !isLockedOut) {
			const form = input.closest('form');
			if (form) {
				form.requestSubmit();
			}
		}
	}
</script>

<div data-testid="mfa-verification-form">
<Card class="w-full max-w-md mx-auto">
	<CardHeader class="text-center">
		<div class="flex justify-center mb-4">
			<div class="p-3 bg-primary/10 rounded-full">
				<Shield class="h-8 w-8 text-primary" />
			</div>
		</div>
		<CardTitle>Two-Factor Authentication</CardTitle>
		<CardDescription>
			{#if pendingEmail}
				Verify your identity for {pendingEmail}
			{:else}
				Verify your identity to continue
			{/if}
		</CardDescription>
	</CardHeader>

	<form onsubmit={handleSubmit}>
		<CardContent class="space-y-4">
			{#if error}
				<Alert.Root variant="destructive" role="alert">
					<AlertTriangle class="h-4 w-4" />
					<Alert.Description>
						{#if isNetworkError}
							<span data-testid="network-error">{error}</span>
						{:else}
							{error}
						{/if}
					</Alert.Description>
				</Alert.Root>
				{#if isNetworkError}
					<Button
						variant="outline"
						size="sm"
						onclick={() => { error = null; }}
						data-testid="retry-button"
					>
						<RefreshCw class="h-4 w-4 mr-2" />
						Try again
					</Button>
				{/if}
			{/if}

			{#if isLockedOut}
				<div data-testid="account-locked" class="p-4 bg-destructive/10 border border-destructive/30 rounded-lg text-center space-y-2">
					<p class="font-medium text-destructive">Your account has been locked out</p>
					<p class="text-sm text-muted-foreground">Too many failed attempts. Please try again in {lockoutMinutes} minutes.</p>
				</div>
			{/if}

			{#if remainingAttempts !== null && remainingAttempts > 0 && !isLockedOut}
				<p class="text-sm text-center text-yellow-600 dark:text-yellow-400" data-testid="remaining-attempts">
					{remainingAttempts} attempts remaining
				</p>
			{/if}

			{#if useRecoveryCode}
				<div class="space-y-2">
					<div class="flex items-center gap-2">
						<Key class="h-4 w-4 text-muted-foreground" />
						<Label for="recovery-code">Recovery Code</Label>
					</div>
					<Input
						id="recovery-code"
						type="text"
						placeholder="Enter recovery code"
						bind:value={code}
						class="font-mono"
						disabled={isLoading || isLockedOut}
					/>
					<p class="text-xs text-muted-foreground">
						Recovery codes are one-time use. After using this code, you'll have one less recovery code available.
					</p>
				</div>
			{:else}
				<div class="space-y-2">
					<Label for="mfa-code">Authentication Code</Label>
					<Input
						id="mfa-code"
						type="text"
						inputmode="numeric"
						pattern="[0-9]*"
						maxlength={6}
						placeholder="000000"
						bind:value={code}
						oninput={handleCodeInput}
						class="font-mono text-center text-2xl tracking-[0.5em] h-14"
						disabled={isLoading || isLockedOut}
					/>
					<p class="text-xs text-muted-foreground text-center">
						Enter the 6-digit code from your authenticator app
					</p>
				</div>
			{/if}
		</CardContent>

		<CardFooter class="flex flex-col gap-3">
			<div class="flex items-center gap-2">
				<input
					type="checkbox"
					id="remember-device"
					class="rounded border-gray-300 dark:border-gray-600"
					bind:checked={rememberDevice}
					data-testid="remember-device-checkbox"
				/>
				<Label for="remember-device" class="text-sm text-muted-foreground">Remember this device for 30 days</Label>
			</div>

			<Button
				type="submit"
				class="w-full"
				disabled={isLoading || !code.trim() || isLockedOut}
				data-testid="verify-button"
			>
				{#if isLoading}
					<Loader2 class="h-4 w-4 mr-2 animate-spin" />
					Verifying...
				{:else}
					Verify
				{/if}
			</Button>

			<div class="flex items-center justify-between w-full text-sm">
				<button
					type="button"
					class="text-muted-foreground hover:text-foreground transition-colors flex items-center gap-1"
					onclick={handleCancel}
					disabled={isLoading}
					data-testid="back-to-login"
				>
					<ArrowLeft class="h-4 w-4" />
					Back to login
				</button>

				<button
					type="button"
					class="text-primary hover:underline"
					onclick={toggleRecoveryCode}
					disabled={isLoading}
					data-testid="toggle-recovery-code"
				>
					{useRecoveryCode ? 'Use authenticator app' : 'Use recovery code'}
				</button>
			</div>

			{#if !useRecoveryCode}
				<div class="w-full text-center space-y-2">
					<button
						type="button"
						class="text-sm text-muted-foreground hover:text-foreground transition-colors"
						onclick={() => showTroubleHelp = !showTroubleHelp}
						aria-expanded={showTroubleHelp}
						aria-controls="mfa-trouble-help"
					>
						Having trouble?
					</button>
					{#if showTroubleHelp}
						<div id="mfa-trouble-help" data-testid="recovery-instructions" class="p-3 bg-muted/50 rounded-lg text-sm text-muted-foreground text-left space-y-2">
							<p>If you've lost access to your authenticator app, you can use one of your recovery codes to sign in.</p>
							<button
								type="button"
								class="text-primary hover:underline"
								onclick={() => { useRecoveryCode = true; showTroubleHelp = false; }}
								data-testid="recovery-code-link"
							>
								Enter a recovery code
							</button>
						</div>
					{/if}
				</div>
			{/if}
		</CardFooter>
	</form>
</Card>
</div>
