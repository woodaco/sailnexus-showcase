<script lang="ts" module>
	import { apiService } from '$lib/services/apiService';
	import { logger } from '$lib/utils/logger';

	const moduleLog = logger.scoped('OAuthButtons');

	type OAuthProvider = { name: string; displayName: string };

	// Module-scoped cache: shared across every mount of OAuthButtons in this
	// session. /login + /register both render the component and the fetch is
	// expensive when the backend is mid-restart (T-0385). Caching the resolved
	// list ensures repeat mounts do not re-fire /api/auth/oauth/providers and
	// confines backend-down retry behaviour to a single in-flight promise.
	let cachedProviders: OAuthProvider[] | null = null;
	let inflightFetch: Promise<OAuthProvider[]> | null = null;

	async function loadOauthProviders(): Promise<OAuthProvider[]> {
		if (cachedProviders) return cachedProviders;
		if (inflightFetch) return inflightFetch;
		inflightFetch = (async () => {
			try {
				const res = await apiService.get<OAuthProvider[]>('/api/auth/oauth/providers');
				const list = Array.isArray(res?.data) ? res.data : [];
				cachedProviders = list;
				return list;
			} catch (err) {
				// Graceful degrade: render the form without OAuth on transient
				// failure (502/503/504 during backend restart). One warn, no
				// retry storm — apiService already retries 502 internally.
				moduleLog.warn('providers endpoint degraded, hiding OAuth buttons', { error: String(err) });
				cachedProviders = [];
				return [];
			} finally {
				inflightFetch = null;
			}
		})();
		return inflightFetch;
	}
</script>

<script lang="ts">
	import { onMount } from 'svelte';

	interface Props {
		returnTo?: string;
	}

	let { returnTo = '/app' }: Props = $props();

	let providers = $state<OAuthProvider[]>([]);
	let loaded = $state(false);

	onMount(async () => {
		providers = await loadOauthProviders();
		loaded = true;
	});

	function hrefFor(providerName: string): string {
		const slug = providerName.toLowerCase();
		return `/api/auth/oauth/${slug}/challenge?returnTo=${encodeURIComponent(returnTo)}`;
	}

	function hasGoogle() {
		return providers.some((p) => p.name.toLowerCase() === 'google');
	}
	function hasApple() {
		return providers.some((p) => p.name.toLowerCase() === 'apple');
	}
</script>

{#if loaded && providers.length > 0}
	<div class="mt-6">
		<div class="relative">
			<div class="absolute inset-0 flex items-center">
				<div class="w-full border-t border-gray-300 dark:border-gray-600"></div>
			</div>
			<div class="relative flex justify-center text-sm">
				<span class="px-2 bg-[hsl(var(--background))] text-gray-500 dark:text-gray-400">Or continue with</span>
			</div>
		</div>

		<div class="mt-6 space-y-3">
			{#if hasGoogle()}
				<a
					href={hrefFor('Google')}
					data-testid="oauth-google-button"
					class="w-full inline-flex items-center justify-center gap-3 py-3 px-4 rounded-lg border border-gray-300 dark:border-gray-600 bg-white dark:bg-neutral-900 text-gray-800 dark:text-gray-100 font-medium hover:bg-gray-50 dark:hover:bg-neutral-800 transition-colors"
				>
					<!-- Google "G" brand glyph (fair-use reproduction; colors match Google's Identity guidelines). -->
					<svg class="w-5 h-5" viewBox="0 0 48 48" aria-hidden="true" xmlns="http://www.w3.org/2000/svg">
						<path fill="#EA4335" d="M24 9.5c3.54 0 6.71 1.22 9.21 3.6l6.85-6.85C35.9 2.38 30.47 0 24 0 14.62 0 6.51 5.38 2.56 13.22l7.98 6.19C12.43 13.72 17.74 9.5 24 9.5z"/>
						<path fill="#4285F4" d="M46.98 24.55c0-1.57-.15-3.09-.38-4.55H24v9.02h12.94c-.58 2.96-2.26 5.48-4.78 7.18l7.73 6c4.51-4.18 7.09-10.36 7.09-17.65z"/>
						<path fill="#FBBC05" d="M10.53 28.59c-.48-1.45-.76-2.99-.76-4.59s.27-3.14.76-4.59l-7.98-6.19C.92 16.46 0 20.12 0 24c0 3.88.92 7.54 2.56 10.78l7.97-6.19z"/>
						<path fill="#34A853" d="M24 48c6.48 0 11.93-2.13 15.89-5.81l-7.73-6c-2.15 1.45-4.92 2.3-8.16 2.3-6.26 0-11.57-4.22-13.47-9.91l-7.98 6.19C6.51 42.62 14.62 48 24 48z"/>
						<path fill="none" d="M0 0h48v48H0z"/>
					</svg>
					<span>Continue with Google</span>
				</a>
			{/if}

			{#if hasApple()}
				<a
					href={hrefFor('Apple')}
					data-testid="oauth-apple-button"
					class="w-full inline-flex items-center justify-center gap-3 py-3 px-4 rounded-lg bg-black text-white font-medium hover:bg-neutral-800 transition-colors"
				>
					<!-- Apple logo (fair-use brand glyph). -->
					<svg class="w-5 h-5" viewBox="0 0 24 24" aria-hidden="true" xmlns="http://www.w3.org/2000/svg" fill="currentColor">
						<path d="M16.365 1.43c0 1.14-.418 2.22-1.21 3.05-.86.9-2.27 1.6-3.43 1.51-.15-1.11.43-2.28 1.17-3.03.83-.84 2.27-1.48 3.47-1.53zM20.5 17.42c-.56 1.23-.83 1.78-1.55 2.87-1 1.52-2.41 3.41-4.16 3.42-1.56.02-1.96-1.02-4.08-1.01-2.12.01-2.56 1.04-4.12 1.03-1.75-.01-3.09-1.73-4.09-3.25C.22 18.15-.23 13.66 1.42 10.97c1.18-1.92 3.04-3.05 4.78-3.05 1.78 0 2.9 1 4.37 1 1.43 0 2.3-1 4.37-1 1.55 0 3.2.85 4.38 2.31-3.85 2.11-3.22 7.62 1.18 9.19z"/>
					</svg>
					<span>Continue with Apple</span>
				</a>
			{/if}
		</div>
	</div>
{/if}
