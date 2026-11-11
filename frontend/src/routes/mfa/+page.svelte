<script lang="ts">
	import { goto } from '$app/navigation';
	import { onMount } from 'svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { mfaStore } from '$lib/stores/mfaStore.svelte';
	import { MfaLoginForm } from '$lib/components/auth';
	import { Loader2 } from '@lucide/svelte';

	// Track whether the component has been initialized to avoid premature redirects.
	// The $effect guard should only redirect after we've confirmed the MFA state
	// is definitively not set (both in-memory and in sessionStorage).
	let initialized = $state(false);

	// Flag to prevent concurrent navigations between the $effect guard and
	// handleMfaSuccess. Only one navigation should be active at a time.
	// Without this, the $effect and handleMfaSuccess race: when validateMfa
	// updates authStore state (requiresMfa=false, isAuthenticated=true), the
	// $effect is scheduled as a microtask and may fire before handleMfaSuccess
	// runs, causing two competing navigations.
	let navigating = false;

	// On mount, attempt to restore MFA state from sessionStorage.
	// This handles cases where the in-memory state is lost during navigation
	// (e.g., SvelteKit hydration, page transitions, or Svelte 5 reactivity timing).
	onMount(() => {
		mfaStore.restoreMfaState();
		initialized = true;
	});

	// Derived state: whether MFA is required (checks both in-memory and restored state)
	const mfaRequired = $derived(mfaStore.requiresMfa);

	/**
	 * Navigates away from the MFA page using goto() with a window.location.href fallback.
	 *
	 * IMPORTANT: Uses goto() as the primary navigation method because it performs
	 * SvelteKit client-side navigation WITHOUT a full page reload. This preserves
	 * Playwright's execution context. Using window.location.href as the primary
	 * method causes "Execution context was destroyed" errors in E2E tests because
	 * it triggers a full page load that destroys the JavaScript execution context
	 * mid-interaction.
	 *
	 * The window.location.href fallback only fires after a generous timeout (1.5s)
	 * to handle rare edge cases where goto() fails silently.
	 */
	function navigateAway(target: string) {
		if (navigating) return;
		navigating = true;

		goto(target).catch(() => {
			// Fallback if goto fails during component lifecycle transitions
			if (typeof window !== 'undefined') {
				window.location.href = target;
			}
		});

		// Safety fallback: if goto doesn't navigate within 1.5s, force it.
		// This handles edge cases where goto's promise resolves but the URL
		// doesn't actually change (e.g., route guard interference or
		// concurrent goto calls cancelling each other).
		setTimeout(() => {
			if (typeof window !== 'undefined' && window.location.pathname.startsWith('/mfa')) {
				window.location.href = target;
			}
		}, 1500);
	}

	// Guard: redirect if not in MFA flow or already authenticated.
	// Only runs after initialization to prevent premature redirects.
	// IMPORTANT: Check mfaRequired FIRST. When MFA is required, the user is mid-flow
	// and must complete verification before being considered authenticated.
	// The isAuthenticated flag may be stale (e.g., from localStorage checkAuth) and
	// should not override the MFA requirement.
	$effect(() => {
		if (!initialized) return;

		if (mfaRequired) {
			// User is in MFA flow - stay on this page and show the form.
			// Do NOT redirect even if isAuthenticated appears true
			// (it could be stale state from localStorage).
			return;
		}

		const target = authStore.isAuthenticated ? '/app' : '/login';
		navigateAway(target);
	});

	function handleMfaSuccess() {
		// Navigate to the app dashboard after successful MFA verification.
		// The $effect guard will also detect the state change (requiresMfa=false,
		// isAuthenticated=true) and try to navigate, but navigateAway() uses a
		// `navigating` flag to ensure only the first caller actually navigates.
		navigateAway('/app');
	}

	function handleMfaCancel() {
		goto('/login');
	}
</script>

<svelte:head>
	<title>Verify Identity — SailNexus</title>
	<meta name="description" content="Complete two-factor authentication to access your SailNexus account." />
</svelte:head>

<div class="min-h-screen flex items-center justify-center bg-gray-50 dark:bg-neutral-950 py-12 px-4 sm:px-6 lg:px-8" data-testid="mfa-page">
	{#if mfaRequired}
		<MfaLoginForm onSuccess={handleMfaSuccess} onCancel={handleMfaCancel} />
	{:else if !initialized}
		<div class="flex flex-col items-center justify-center text-center" role="status" aria-live="polite">
			<Loader2 class="h-8 w-8 animate-spin text-gray-500 dark:text-gray-400" aria-hidden="true" />
			<p class="mt-3 text-gray-500 dark:text-gray-400">Verifying…</p>
		</div>
	{:else}
		<div class="flex flex-col items-center justify-center text-center" role="status" aria-live="polite">
			<Loader2 class="h-8 w-8 animate-spin text-gray-500 dark:text-gray-400" aria-hidden="true" />
			<p class="mt-3 text-gray-500 dark:text-gray-400">Redirecting…</p>
		</div>
	{/if}
</div>
