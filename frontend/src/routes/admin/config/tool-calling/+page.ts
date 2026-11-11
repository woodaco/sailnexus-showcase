import { redirect } from '@sveltejs/kit';
import type { PageLoad } from './$types';

export const load: PageLoad = () => {
	throw redirect(301, '/admin/config/ai?tab=tool-calling');
};
