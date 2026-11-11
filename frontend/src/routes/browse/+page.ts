import { redirect } from '@sveltejs/kit';
import type { PageLoad } from './$types';

// Prerendered redirect — emits a static redirect HTML at build time so
// crawlers hitting /browse follow the 302 to /boat-listings without any
// JS execution.
export const prerender = true;

/**
 * /browse is the public funnel entry point for boat discovery.
 *
 * The boat-models surface (/api/boats) is auth-gated, so anonymous
 * visitors land on the public listings catalog (/boat-listings),
 * which is the canonical public-facing discovery page. Authenticated
 * users get bounced into /app/boats from /boat-listings if they
 * prefer the model-centric view.
 */
export const load: PageLoad = () => {
	redirect(302, '/boat-listings');
};
