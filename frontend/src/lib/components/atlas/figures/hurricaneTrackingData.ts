// Static data tables + pure helpers for the Atlantic Hurricane Tracking
// figure. The component itself owns Leaflet map + layer-group state via
// closures; only the constant data and pure math live here.

export const SEASONS = [
	{
		key: 'early' as const,
		label: 'Early Season',
		subtitle: 'Jun–Jul',
		description: 'Storms form in Gulf of Mexico and western Caribbean. Short tracks, less intense but can surprise with rapid intensification close to land.',
		color: '#eab308'
	},
	{
		key: 'peak' as const,
		label: 'Peak Season',
		subtitle: 'Aug–Oct',
		description: 'Cape Verde storms travel the full Atlantic. Classic recurvature track — west across the tropics, then NW and NE. Most major hurricanes form during this window.',
		color: '#ef4444'
	},
	{
		key: 'late' as const,
		label: 'Late Season',
		subtitle: 'Nov–Dec',
		description: 'Activity shifts to the Caribbean and SW Atlantic. Tracks tend southward. Storms can be unpredictable with unusual paths.',
		color: '#8b5cf6'
	}
] as const;

export type SeasonKey = (typeof SEASONS)[number]['key'];

// Saffir-Simpson scale
export const CATEGORIES = [
	{ cat: 'TD',  label: 'Tropical Depression', kt: '<34',    color: '#6ee7b7', windField: 0 },
	{ cat: 'TS',  label: 'Tropical Storm',      kt: '34–63',  color: '#fde68a', windField: 75000 },
	{ cat: '1',   label: 'Category 1',          kt: '64–82',  color: '#fbbf24', windField: 110000 },
	{ cat: '2',   label: 'Category 2',          kt: '83–95',  color: '#f97316', windField: 130000 },
	{ cat: '3',   label: 'Category 3',          kt: '96–112', color: '#ef4444', windField: 150000 },
	{ cat: '4',   label: 'Category 4',          kt: '113–136', color: '#b91c1c', windField: 185000 },
	{ cat: '5',   label: 'Category 5',          kt: '≥137',  color: '#d946ef', windField: 200000 }
];

export interface TrackPoint {
	lat: number;
	lng: number;
	cat: number; // index into CATEGORIES
	label: string;
}

// Real Atlantic coordinates for the Cape-Verde-recurvature reference track
export const TRACK_POINTS: TrackPoint[] = [
	{ lat: 15.0, lng: -24.0, cat: 0, label: 'TD' },       // Near Cape Verde
	{ lat: 15.3, lng: -32.0, cat: 0, label: 'TD' },
	{ lat: 15.8, lng: -40.0, cat: 1, label: 'TS' },
	{ lat: 16.5, lng: -48.0, cat: 2, label: 'Cat 1' },
	{ lat: 17.5, lng: -55.0, cat: 3, label: 'Cat 2' },
	{ lat: 18.5, lng: -62.0, cat: 4, label: 'Cat 3' },
	{ lat: 20.5, lng: -68.0, cat: 5, label: 'Cat 4' },
	{ lat: 23.0, lng: -73.0, cat: 5, label: 'Cat 4' },     // Peak intensity
	{ lat: 26.5, lng: -75.0, cat: 4, label: 'Cat 3' },     // Recurvature begins
	{ lat: 30.0, lng: -74.0, cat: 3, label: 'Cat 2' },
	{ lat: 33.5, lng: -71.0, cat: 2, label: 'Cat 1' },
	{ lat: 37.0, lng: -66.0, cat: 1, label: 'TS' },        // Extratropical
	{ lat: 40.0, lng: -58.0, cat: 1, label: 'TS' },
	{ lat: 43.0, lng: -48.0, cat: 0, label: 'Post-trop' }
];

// Early season Gulf-of-Mexico tracks (static visualization)
export const EARLY_SEASON_TRACKS: { primary: [number, number][]; secondary: [number, number][] } = {
	primary: [
		[22.0, -90.0], [23.5, -89.0], [25.0, -87.5], [26.5, -86.0],
		[28.0, -85.0], [29.5, -84.5], [31.0, -84.0], [32.5, -83.0]
	],
	secondary: [
		[20.0, -86.0], [21.5, -85.5], [23.0, -85.0], [24.5, -84.0],
		[26.0, -83.0], [27.5, -82.0], [29.0, -81.0], [30.5, -80.0]
	]
};

// Late season Caribbean tracks (static visualization)
export const LATE_SEASON_TRACKS: { primary: [number, number][]; secondary: [number, number][] } = {
	primary: [
		[13.0, -72.0], [14.5, -73.5], [16.0, -75.0], [18.0, -76.0],
		[20.0, -76.5], [22.5, -77.0], [25.0, -77.5], [27.5, -77.0],
		[30.0, -75.0]
	],
	secondary: [
		[14.0, -68.0], [15.5, -70.0], [17.0, -72.0], [19.0, -74.0],
		[21.0, -75.5], [23.0, -76.0], [25.0, -75.0]
	]
};

// Linear interpolation along the reference track
export function getTrackPosition(t: number): { lat: number; lng: number; catIndex: number } {
	const idx = t * (TRACK_POINTS.length - 1);
	const i = Math.floor(idx);
	const frac = idx - i;
	const p0 = TRACK_POINTS[Math.min(i, TRACK_POINTS.length - 1)];
	const p1 = TRACK_POINTS[Math.min(i + 1, TRACK_POINTS.length - 1)];
	return {
		lat: p0.lat + (p1.lat - p0.lat) * frac,
		lng: p0.lng + (p1.lng - p0.lng) * frac,
		catIndex: p0.cat
	};
}

// Initial bearing in degrees from p0 → p1 (rhumb-line approximation good
// enough for marker rotation at this scale).
export function bearingDeg(lat1: number, lng1: number, lat2: number, lng2: number): number {
	const toRad = (d: number) => (d * Math.PI) / 180;
	const toDeg = (r: number) => (r * 180) / Math.PI;
	const phi1 = toRad(lat1);
	const phi2 = toRad(lat2);
	const dLng = toRad(lng2 - lng1);
	const y = Math.sin(dLng) * Math.cos(phi2);
	const x = Math.cos(phi1) * Math.sin(phi2) - Math.sin(phi1) * Math.cos(phi2) * Math.cos(dLng);
	return (toDeg(Math.atan2(y, x)) + 360) % 360;
}
