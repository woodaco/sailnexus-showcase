import { error } from '@sveltejs/kit';
import type { PageLoad } from './$types';
import type { BoatListing } from '$lib/types/boat';
import type { ListingImage } from '$lib/services/imageService';

interface ListingImagesPayload {
	listingId: number;
	images: ListingImage[];
	totalImages: number;
}

/**
 * Universal load — runs during SSR/prerender on the SvelteKit server and
 * during client-side navigation. Pre-fetches the boat record and gallery
 * images from public, `[AllowAnonymous]`-gated endpoints so the initial
 * HTML response carries the data crawlers and OG card scrapers need
 * (title, description, og:title, og:image, JSON-LD Product).
 *
 * Auth-gated data (deal analysis, location intelligence) is intentionally
 * NOT fetched here — those happen client-side after auth-state hydrates so
 * unauthenticated visitors never fire a guaranteed-401.
 */
export const load: PageLoad = async ({ params, fetch, url }) => {
	const id = Number.parseInt(params.id, 10);
	if (!Number.isFinite(id) || id <= 0) {
		throw error(400, 'Invalid boat listing id');
	}

	const boatResp = await fetch(`/api/listings/${id}`, {
		headers: { Accept: 'application/json' }
	});

	if (boatResp.status === 404) {
		throw error(404, 'Boat listing not found');
	}
	if (!boatResp.ok) {
		// Don't 500 the page — return null so the client can retry/show
		// the existing "Boat Not Found" fallback UI.
		return {
			boatId: id,
			boat: null as BoatListing | null,
			images: [] as ListingImage[],
			canonicalUrl: `${url.origin}/boat-listings/${id}`
		};
	}

	// /api/listings/{id} returns the canonical ApiResponse<BoatListingDetailDto>
	// envelope: { success, data, message, timestamp }. Unwrap .data so the SSR
	// meta tags / JSON-LD read the real boat fields (not the envelope wrapper).
	const boatBody = (await boatResp.json()) as { data?: BoatListing } & Partial<BoatListing>;
	const boat = (boatBody?.data ?? boatBody) as BoatListing;

	// Images are best-effort — never fail the page if the gallery endpoint
	// hiccups; the client will retry via imageService cache.
	let images: ListingImage[] = [];
	try {
		const imgResp = await fetch(`/api/images/listing/${id}`, {
			headers: { Accept: 'application/json' }
		});
		if (imgResp.ok) {
			// Canonical envelope: { success, data: { images } }. Unwrap .data.
			const imgBody = (await imgResp.json()) as { data?: ListingImagesPayload } & Partial<ListingImagesPayload>;
			const payload = (imgBody?.data ?? imgBody) as ListingImagesPayload;
			images = Array.isArray(payload?.images) ? payload.images : [];
		}
	} catch {
		images = [];
	}

	return {
		boatId: id,
		boat,
		images,
		canonicalUrl: `${url.origin}/boat-listings/${id}`
	};
};
