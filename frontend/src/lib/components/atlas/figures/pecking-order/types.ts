export interface Level {
	rank: number;
	name: string;
	abbrev: string;
	description: string;
	color: string;
	bgColor: string;
	icon: string;
	lights: string;
}

export const LEVELS: Level[] = [
	{
		rank: 1,
		name: 'Not Under Command',
		abbrev: 'NUC',
		description: 'Vessel unable to maneuver due to exceptional circumstances (e.g., engine failure, steering loss)',
		color: '#fbbf24',
		bgColor: '#78350f',
		icon: '⚠',
		lights: 'Two all-round red lights in a vertical line',
	},
	{
		rank: 2,
		name: 'Restricted in Ability to Maneuver',
		abbrev: 'RAM',
		description: 'Vessel restricted by the nature of her work (e.g., laying cable, dredging, mine clearing)',
		color: '#f59e0b',
		bgColor: '#713f12',
		icon: '⚓',
		lights: 'Red-white-red all-round lights in a vertical line',
	},
	{
		rank: 3,
		name: 'Constrained by Draft',
		abbrev: 'CBD',
		description: 'Vessel severely restricted by her draft in relation to available depth and width of navigable water',
		color: '#fb923c',
		bgColor: '#7c2d12',
		icon: '▼',
		lights: 'Three all-round red lights in a vertical line',
	},
	{
		rank: 4,
		name: 'Engaged in Fishing',
		abbrev: 'FISH',
		description: 'Vessel fishing with nets, lines, or trawls that restrict maneuverability (not trolling)',
		color: '#38bdf8',
		bgColor: '#0c4a6e',
		icon: '🎣',
		lights: 'Red over white all-round lights (trawling: green over white)',
	},
	{
		rank: 5,
		name: 'Sailing Vessel',
		abbrev: 'SAIL',
		description: 'Vessel under sail alone (not using engine), even if engine is available',
		color: '#22d3ee',
		bgColor: '#164e63',
		icon: '⛵',
		lights: 'Optional red over green all-round lights at masthead',
	},
	{
		rank: 6,
		name: 'Power-Driven Vessel',
		abbrev: 'PDV',
		description: 'Vessel propelled by machinery — must give way to all of the above',
		color: '#60a5fa',
		bgColor: '#1e3a5f',
		icon: '🚢',
		lights: 'White masthead light(s), sidelights, sternlight',
	},
];

export const SVG_W = 400;
export const SVG_H = 460;
export const BAR_GAP = 6;
export const TOP_Y = 30;
export const BAR_H = 52;
export const MIN_W = 120;
export const MAX_W = 360;

export const ENCOUNTER_SVG_W = 400;
export const ENCOUNTER_SVG_H = 180;

export type Relation = 'self' | 'gives-way-to-me' | 'i-give-way-to' | null;
