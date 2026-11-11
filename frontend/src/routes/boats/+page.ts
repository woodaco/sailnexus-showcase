import { redirect } from '@sveltejs/kit';
import type { PageLoad } from './$types';

// Prerendered redirect — emits a static redirect HTML at build time so
// crawlers hitting /boats follow the 302 to /boat-listings without any
// JS execution.
export const prerender = true;

/**
 * /boats funnels to the public /boat-listings catalog.
 *
 * The boat-models search endpoint (/api/boats) is auth-gated, so the
 * legacy public /boats page rendered "0 boat models" for anonymous
 * visitors. /boat-listings is the canonical public discovery surface
 * (truly anonymous-accessible) and itself bounces authenticated users
 * into /app/boat-listings, so a 302 here keeps both audiences correct.
 */
export const load: PageLoad = () => {
	redirect(302, '/boat-listings');
};
