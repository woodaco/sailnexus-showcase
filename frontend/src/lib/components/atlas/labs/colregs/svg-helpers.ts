/** COLREGS Scenario Lab — pure SVG drawing helpers. */
import type { Scenario } from './types';

export function vesselPath(type: string): string {
	switch (type) {
		case 'power':
			return 'M0,-14 L6,8 L4,12 L-4,12 L-6,8 Z';
		case 'sail':
			return 'M0,-14 L5,8 L3,12 L-3,12 L-5,8 Z';
		case 'fishing':
			return 'M0,-12 L7,6 L5,11 L-5,11 L-7,6 Z';
		case 'ram':
			return 'M0,-16 L8,8 L6,14 L-6,14 L-8,8 Z';
		case 'nuc':
			return 'M0,-14 L6,8 L4,12 L-4,12 L-6,8 Z';
		default:
			return 'M0,-14 L6,8 L4,12 L-4,12 L-6,8 Z';
	}
}

export function vesselFill(type: string, isUser: boolean): string {
	if (isUser) return '#e2e8f0';
	switch (type) {
		case 'fishing':
			return '#a3e635';
		case 'ram':
			return '#fbbf24';
		case 'nuc':
			return '#f87171';
		default:
			return '#cbd5e1';
	}
}

export function headingArrow(
	x: number,
	y: number,
	heading: number,
	len: number
): { ex: number; ey: number } {
	const rad = ((heading - 90) * Math.PI) / 180;
	return {
		ex: x + Math.cos(rad) * len,
		ey: y + Math.sin(rad) * len
	};
}

export function navLightPositions(heading: number): {
	port: { dx: number; dy: number };
	starboard: { dx: number; dy: number };
} {
	const rad = (heading * Math.PI) / 180;
	const perpRad = rad + Math.PI / 2;
	const offset = 7;
	return {
		port: { dx: -Math.sin(perpRad) * offset, dy: Math.cos(perpRad) * offset },
		starboard: { dx: Math.sin(perpRad) * offset, dy: -Math.cos(perpRad) * offset }
	};
}

export function isChannelScenario(scenario: Scenario): boolean {
	return scenario.id === 12;
}

export function isFogScenario(scenario: Scenario): boolean {
	return scenario.id === 8;
}

export function getManeuverPath(scenario: Scenario): string {
	const v = scenario.vesselB;
	const ha = headingArrow(v.x, v.y, v.heading, 60);

	switch (scenario.id) {
		case 1:
			return `M${v.x},${v.y} Q${v.x + 40},${v.y - 40} ${v.x + 30},${v.y - 80}`;
		case 2:
			return `M${v.x},${v.y} Q${v.x + 50},${v.y} ${v.x + 60},${v.y + 30}`;
		case 3:
			return `M${v.x},${v.y} L${v.x},${v.y - 80}`;
		case 4:
			return `M${v.x},${v.y} Q${v.x + 40},${v.y - 40} ${v.x + 50},${v.y - 80}`;
		case 5:
			return `M${v.x},${v.y} Q${v.x - 20},${v.y - 30} ${v.x - 10},${v.y - 70}`;
		case 6:
			return `M${v.x},${v.y} Q${v.x - 30},${v.y + 10} ${v.x - 50},${v.y + 30}`;
		case 7:
			return `M${v.x},${v.y} Q${v.x - 30},${v.y + 20} ${v.x - 20},${v.y + 50}`;
		case 8:
			return `M${v.x},${v.y} Q${v.x + 30},${v.y} ${v.x + 50},${v.y + 20}`;
		case 9:
			return `M${v.x},${v.y} Q${v.x + 40},${v.y - 20} ${v.x + 60},${v.y - 60}`;
		case 10:
			return `M${v.x},${v.y} Q${v.x - 30},${v.y - 20} ${v.x - 40},${v.y - 60}`;
		case 11:
			return `M${v.x},${v.y} Q${v.x + 40},${v.y - 10} ${v.x + 50},${v.y - 60}`;
		case 12:
			return `M${v.x},${v.y} L${v.x},${v.y - 90}`;
		default:
			return `M${v.x},${v.y} L${ha.ex},${ha.ey}`;
	}
}
