/**
 * Candidate rows for the admin command palette, flattened from the sidebar
 * menu config.
 *
 * One row per destination: a parent item and its "Overview" child share an
 * href (e.g. /admin/clusters), and the palette keys its result list by entry
 * id. Emitting both produced a duplicate key, Svelte threw
 * `each_key_duplicate` while mounting the overlay, and Cmd-K silently did
 * nothing. The first occurrence in menu order wins, so the parent's name and
 * description are what the operator sees.
 */
import type { AdminMenuGroup, AdminMenuItem } from '$lib/components/admin/sidebar/adminMenuConfig';

export interface PaletteEntry {
	/** Unique per palette — the href itself, since rows are deduped on it. */
	id: string;
	name: string;
	href: string;
	description?: string;
	group: string;
	/**
	 * Names of the ancestor menu items, outermost first. A parent such as
	 * "Moderation" has no href of its own, so without this the word an
	 * operator actually types to reach /admin/moderation would match nothing.
	 */
	parents: string[];
	requiresRole?: string[];
	pending?: boolean;
}

export function buildPaletteEntries(groups: AdminMenuGroup[]): PaletteEntry[] {
	const out: PaletteEntry[] = [];
	const seen = new Set<string>();
	for (const group of groups) {
		collect(group, group.items, [], out, seen);
	}
	return out;
}

function collect(
	group: AdminMenuGroup,
	items: AdminMenuItem[],
	parents: string[],
	out: PaletteEntry[],
	seen: Set<string>
): void {
	for (const item of items) {
		// Items without an href (pure parent rows) are excluded — navigating
		// to them would 404 — but their name travels down as a parent.
		if (item.href && !seen.has(item.href)) {
			seen.add(item.href);
			out.push({
				id: item.href,
				name: item.name,
				href: item.href,
				description: item.description,
				group: group.label,
				parents,
				requiresRole: item.requiresRole ?? group.requiresRole,
				pending: item.pending
			});
		}
		if (item.children) {
			collect(group, item.children, [...parents, item.name], out, seen);
		}
	}
}

/**
 * Relevance of `entry` for the typed query; 0 means "do not list".
 * Every whitespace-separated token must match somewhere. A token that
 * starts the entry's own name outranks one that starts an ancestor's
 * name, which outranks a substring hit anywhere in the searchable text.
 */
export function scoreEntry(entry: PaletteEntry, query: string): number {
	const tokens = query.toLowerCase().split(/\s+/).filter(Boolean);
	if (tokens.length === 0) return 0;
	const name = entry.name.toLowerCase();
	const parents = entry.parents.map((p) => p.toLowerCase());
	const haystack = [entry.name, ...entry.parents, entry.description ?? '', entry.group]
		.join(' ')
		.toLowerCase();
	let total = 0;
	for (const tok of tokens) {
		if (name.startsWith(tok)) total += 100;
		else if (parents.some((p) => p.startsWith(tok))) total += 75;
		else if (name.includes(tok)) total += 50;
		else if (haystack.includes(tok)) total += 10;
		else return 0;
	}
	return total;
}

export interface HighlightPart {
	match: boolean;
	value: string;
}

/**
 * Splits `text` into matched / unmatched runs for the query tokens. Parts
 * are positional (the same word can legitimately appear twice), so callers
 * must key them by index, never by content.
 */
export function highlightParts(text: string, query: string): HighlightPart[] {
	const q = query.trim().toLowerCase();
	if (!q) return [{ match: false, value: text }];
	const tokens = q.split(/\s+/).filter(Boolean);
	const escaped = tokens.map((t) => t.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'));
	const re = new RegExp(`(${escaped.join('|')})`, 'gi');
	const parts: HighlightPart[] = [];
	let last = 0;
	for (const m of text.matchAll(re)) {
		const i = m.index ?? 0;
		if (i > last) parts.push({ match: false, value: text.slice(last, i) });
		parts.push({ match: true, value: m[0] });
		last = i + m[0].length;
	}
	if (last < text.length) parts.push({ match: false, value: text.slice(last) });
	return parts;
}
