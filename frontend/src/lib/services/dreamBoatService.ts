/**
 * Pure helpers for the dream-boat list rendered on the voyage page.
 *
 * Extracted from journeyStore.svelte.ts (Phase F2). The loader still
 * lives on the store because it owns the `dreamBoats` reactive state
 * and shares the journey events feed; this module just holds the
 * matching/aggregation logic so it can be unit-tested in isolation
 * and reused by other voyage views.
 *
 * Stateless. No imports from `../stores/*`.
 */
import type { JourneyEvent } from '../types/journey';
import type { DreamBoatEntry } from '../stores/journeyStore.svelte';

/**
 * Raw item shape returned by /api/favorites/models — the flat camelCase
 * projection of the backend `FavoriteBoatModelDto`. Only the fields the
 * dream-boat card needs are typed; everything else passes through.
 */
export interface DreamBoatRawItem {
	/** UserFavoriteBoat record ID (not the boat ID). */
	id: number;
	/** The boat model ID. */
	boatId: number;
	make?: string | null;
	model?: string | null;
	yearIntroduced?: number | null;
	primaryImageUrl?: string | null;
	/** ISO timestamp the favorite was added (`DateAdded`). */
	dateAdded: string;
}

/**
 * Build the make+model lookup key. Lowercased on both sides so a stray
 * casing difference between the favorites payload and the journey
 * event metadata doesn't drop matches on the floor.
 */
function dreamBoatKey(make: string, model: string | null): string {
	return `${make.toLowerCase()}|${(model ?? '').toLowerCase()}`;
}

/**
 * Walk the journey event feed and bucket every DreamBoatListingMatched
 * event (type 43) by its make+model key. The bucket holds the recent
 * listings the user can click into from the dream-boat card.
 */
export function indexDreamMatchesByKey(
	events: JourneyEvent[]
): Map<string, DreamBoatEntry['recentMatches']> {
	const matchesByKey = new Map<string, DreamBoatEntry['recentMatches']>();
	for (const e of events) {
		if (e.type !== 43) continue; // DreamBoatListingMatched
		const md = e.metadata as Record<string, unknown> | undefined;
		const make = ((md?.dreamMake ?? e.boat?.make ?? '') as string);
		const model = ((md?.dreamModel ?? e.boat?.model ?? '') as string);
		const key = dreamBoatKey(make, model);
		const list = matchesByKey.get(key) ?? [];
		if (e.boat) {
			list.push({
				boatListingId: e.boat.boatListingId,
				title: e.boat.title ?? 'New listing',
				price: e.boat.price ?? null,
				currency: e.boat.currency ?? null,
				thumbnailUrl: e.boat.thumbnailUrl ?? null,
				location: e.location?.displayName ?? null,
				listedAt: e.timestamp,
			});
		}
		matchesByKey.set(key, list);
	}
	return matchesByKey;
}

/**
 * Convert the favorites-of-models payload + a pre-built match index
 * into the DreamBoatEntry array the Dream Boats view binds to.
 * Limits each card's match list to the 3 most recent so the UI
 * doesn't scroll forever.
 */
export function buildDreamBoatEntries(
	rawItems: DreamBoatRawItem[],
	matchesByKey: Map<string, DreamBoatEntry['recentMatches']>
): DreamBoatEntry[] {
	return rawItems.map((item) => {
		const make = item.make ?? '';
		const model = item.model ?? null;
		const key = dreamBoatKey(make, model);
		return {
			id: item.id,
			userFavoriteBoatId: item.id,
			boatId: item.boatId,
			make,
			model,
			year: item.yearIntroduced ?? null,
			thumbnailUrl: item.primaryImageUrl ?? null,
			alertEnabled: true,
			createdAt: item.dateAdded,
			recentMatches: (matchesByKey.get(key) ?? []).slice(0, 3),
		};
	});
}
