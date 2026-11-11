import { redirect } from '@sveltejs/kit';
import type { PageLoad } from './$types';

// /subscription is a legacy URL that funnels to /pricing. Prerendered so
// crawlers and direct visitors get a real redirect at HTML-response time
// instead of an empty JS-only "Redirecting…" shell.
export const prerender = true;

export const load: PageLoad = () => {
	redirect(302, '/pricing');
};
