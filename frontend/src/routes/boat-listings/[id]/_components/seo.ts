import type { BoatListing } from '$lib/types/boat';

export function buildJsonLd(
	boat: BoatListing | null,
	canonicalUrl: string,
	absolutePrimaryImage: string,
	pageDescription: string
): string {
	if (!boat) return '';
	const offers: Record<string, unknown> = {
		'@type': 'Offer',
		price: boat.price ?? undefined,
		priceCurrency: 'USD',
		availability: 'https://schema.org/InStock',
		url: canonicalUrl
	};
	if (boat.brokerName || boat.brokerCompany) {
		offers.seller = {
			'@type': 'Organization',
			name: boat.brokerCompany || boat.brokerName
		};
	}
	const ld: Record<string, unknown> = {
		'@context': 'https://schema.org',
		'@type': 'Product',
		name: `${boat.year} ${boat.make} ${boat.model}`.trim(),
		description: boat.description || pageDescription,
		brand: boat.make ? { '@type': 'Brand', name: boat.make } : undefined,
		model: boat.model || undefined,
		productionDate: boat.year ? String(boat.year) : undefined,
		category: 'Boat',
		url: canonicalUrl,
		image: absolutePrimaryImage || undefined,
		offers,
		additionalType: 'https://schema.org/Vehicle'
	};
	const clean = JSON.parse(JSON.stringify(ld));
	return JSON.stringify(clean);
}
