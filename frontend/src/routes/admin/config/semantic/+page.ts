import { redirect } from '@sveltejs/kit';

// The semantic configuration lives under the AI configuration tab strip now.
// Preserve old bookmarks by 307'ing through. Remove when no inbound links exist.
export const load = () => {
	throw redirect(307, '/admin/config/ai/semantic');
};
