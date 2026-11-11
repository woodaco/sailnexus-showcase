import { redirect } from '@sveltejs/kit';
import { browser } from '$app/environment';
import { authStore } from '$lib/stores/authStore.svelte';

// Auth lives in localStorage (client-only); SSR'ing /admin/* would require a
// cookie-mirror dance with no SEO upside.
export const ssr = false;
export const prerender = false;

/**
 * Admin auth gate. Replaces the 50-iteration polling loop that every admin
 * page used to copy-paste. Runs on every navigation inside /admin.
 */
export const load = async ({ url }) => {
	if (!browser) return {};

	if (!authStore.isReady) {
		await authStore.checkAuth();
	}

	if (!authStore.isAuthenticated) {
		const target = encodeURIComponent(url.pathname + url.search);
		throw redirect(302, `/login?redirect=${target}`);
	}

	if (!authStore.isAdmin()) {
		// W10-8: redirect non-admin users to /app rather than the marketing
		// home. Throwing `redirect` from this load runs before the layout
		// renders, so there's no flash of admin shell.
		throw redirect(302, '/app?error=unauthorized');
	}

	return {};
};
