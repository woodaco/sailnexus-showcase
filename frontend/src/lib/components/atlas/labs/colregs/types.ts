/** COLREGS Scenario Lab — shared types. */

export interface VesselConfig {
	type: 'power' | 'sail' | 'fishing' | 'ram' | 'nuc';
	x: number;
	y: number;
	heading: number; // degrees, 0 = up/north
	label: string;
	isUser: boolean;
}

export interface Scenario {
	id: number;
	title: string;
	rule: string;
	ruleNumber: string;
	description: string;
	ruleText: string;
	vesselA: VesselConfig;
	vesselB: VesselConfig;
	showWind: boolean;
	windAngle?: number;
	options: string[];
	correctIndex: number;
	explanation: string;
}

export const SVG_W = 600;
export const SVG_H = 400;
