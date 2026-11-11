import type { Scenario, WindPoint } from './types';

export function generateWindGridLatLng(
	center: [number, number],
	spanLat: number,
	spanLng: number,
	gridCount: number,
	forecast: { hour: number; dir: number; speed: number }[]
): WindPoint[] {
	const points: WindPoint[] = [];
	const stepsLat = gridCount;
	const stepsLng = Math.round(gridCount * (spanLng / spanLat));
	const startLat = center[0] - spanLat / 2;
	const startLng = center[1] - spanLng / 2;
	const dLat = spanLat / stepsLat;
	const dLng = spanLng / Math.max(stepsLng, 1);

	for (let i = 1; i < stepsLat; i++) {
		for (let j = 1; j < stepsLng; j++) {
			const lat = startLat + i * dLat;
			const lng = startLng + j * dLng;
			const spatialVar = Math.sin(lat * 2) * 5 + Math.cos(lng * 1.5) * 3;
			const speedVar = Math.sin(lat * 1.2 + lng * 0.8) * 2;
			const conditions = forecast.map((f) => ({
				hour: f.hour,
				dir: (f.dir + spatialVar + 360) % 360,
				speed: Math.max(2, f.speed + speedVar)
			}));
			points.push({ lat, lng, conditions });
		}
	}
	return points;
}

export const SCENARIOS: Scenario[] = [
	{
		id: 1,
		title: 'Coastal Day Hop',
		difficulty: 'Easy',
		description:
			'Plot a route from Marina del Rey to Avalon, Catalina Island, ~30nm across the San Pedro Channel. Steady 10-15kt westerly wind. Stay in safe water and arrive before dark (10 hours of daylight).',
		center: [33.6, -118.4],
		zoom: 10,
		landAreas: [
			{ minLat: 33.7, maxLat: 34.2, minLng: -118.8, maxLng: -118.15 },
			{ minLat: 33.7, maxLat: 33.82, minLng: -118.45, maxLng: -118.28 },
			{ minLat: 33.3, maxLat: 33.5, minLng: -118.6, maxLng: -118.28 }
		],
		shallows: [
			{ center: { lat: 33.36, lng: -118.36 }, radiusNm: 1.5, depth: 3 },
			{ center: { lat: 33.74, lng: -118.2 }, radiusNm: 2, depth: 2 }
		],
		harbors: [
			{ lat: 33.98, lng: -118.46, name: 'Marina del Rey' },
			{ lat: 33.34, lng: -118.33, name: 'Avalon, Catalina' }
		],
		wind: generateWindGridLatLng([33.6, -118.4], 0.9, 0.6, 6, [
			{ hour: 0, dir: 270, speed: 12 },
			{ hour: 5, dir: 265, speed: 14 },
			{ hour: 10, dir: 260, speed: 10 }
		]),
		maxHours: 10,
		timeSteps: [0, 2, 4, 6, 8, 10],
		constraints: { maxDistanceNm: 40, maxTimeHours: 10, fuelLimitHours: 99, minComfort: 40 },
		tips: [
			'Avoid the shallow areas marked in translucent blue circles.',
			'A straight line may cross shallows near the Catalina coast.',
			'With westerly wind heading south, this is mostly a beam reach — fast and comfortable.'
		],
		harborProximityNm: 5
	},
	{
		id: 2,
		title: 'Overnight Passage',
		difficulty: 'Medium',
		description:
			'Route from Santa Barbara to San Diego (~80nm via the Channel Islands route). Wind shifts from NW 12kt to W 20kt at hour 6. Plan for the shift and avoid the islands.',
		center: [33.8, -119.0],
		zoom: 8,
		landAreas: [
			{ minLat: 34.3, maxLat: 34.6, minLng: -120.2, maxLng: -119.0 },
			{ minLat: 33.7, maxLat: 34.3, minLng: -118.8, maxLng: -117.8 },
			{ minLat: 32.5, maxLat: 33.2, minLng: -117.4, maxLng: -117.0 },
			{ minLat: 33.9, maxLat: 34.08, minLng: -119.9, maxLng: -119.5 },
			{ minLat: 33.88, maxLat: 34.03, minLng: -120.2, maxLng: -119.9 },
			{ minLat: 33.2, maxLat: 33.3, minLng: -119.6, maxLng: -119.4 },
			{ minLat: 33.3, maxLat: 33.5, minLng: -118.6, maxLng: -118.28 }
		],
		shallows: [
			{ center: { lat: 33.85, lng: -119.7 }, radiusNm: 3, depth: 4 },
			{ center: { lat: 33.18, lng: -119.5 }, radiusNm: 2, depth: 3 }
		],
		harbors: [
			{ lat: 34.4, lng: -119.69, name: 'Santa Barbara' },
			{ lat: 32.72, lng: -117.17, name: 'San Diego' }
		],
		wind: generateWindGridLatLng([33.8, -119.0], 2.5, 3.5, 7, [
			{ hour: 0, dir: 315, speed: 12 },
			{ hour: 3, dir: 310, speed: 14 },
			{ hour: 6, dir: 280, speed: 18 },
			{ hour: 9, dir: 270, speed: 20 },
			{ hour: 12, dir: 265, speed: 20 },
			{ hour: 15, dir: 270, speed: 18 },
			{ hour: 18, dir: 270, speed: 16 },
			{ hour: 20, dir: 265, speed: 14 }
		]),
		maxHours: 20,
		timeSteps: [0, 3, 6, 9, 12, 15, 18, 20],
		constraints: { maxDistanceNm: 120, maxTimeHours: 20, fuelLimitHours: 8, minComfort: 60 },
		tips: [
			'After hour 6, the wind backs to W 20kt.',
			'A direct course through the Channel Islands may require beating into the new wind.',
			'Routing further south adds distance but lets you reach instead of beat.'
		],
		harborProximityNm: 8
	},
	{
		id: 3,
		title: 'Ocean Crossing',
		difficulty: 'Hard',
		description:
			'~1800nm open Atlantic crossing from Bermuda to Horta, Azores (scaled to ~200nm for the lab). A weather system moves through: light winds build to 25kt N, then ease to 15kt NE. Manage timing, fuel, and crew comfort.',
		center: [35, -47],
		zoom: 5,
		landAreas: [
			{ minLat: 32.2, maxLat: 32.45, minLng: -64.9, maxLng: -64.65 },
			{ minLat: 38.45, maxLat: 38.65, minLng: -28.85, maxLng: -28.55 }
		],
		shallows: [],
		harbors: [
			{ lat: 32.3, lng: -64.78, name: 'Bermuda' },
			{ lat: 38.53, lng: -28.63, name: 'Horta, Azores' }
		],
		wind: generateWindGridLatLng([35, -47], 10, 40, 6, [
			{ hour: 0, dir: 150, speed: 6 },
			{ hour: 4, dir: 120, speed: 8 },
			{ hour: 8, dir: 45, speed: 14 },
			{ hour: 12, dir: 0, speed: 25 },
			{ hour: 16, dir: 10, speed: 22 },
			{ hour: 20, dir: 30, speed: 18 },
			{ hour: 24, dir: 45, speed: 15 },
			{ hour: 30, dir: 50, speed: 12 },
			{ hour: 36, dir: 55, speed: 10 }
		]),
		maxHours: 36,
		timeSteps: [0, 4, 8, 12, 16, 20, 24, 30, 36],
		constraints: { maxDistanceNm: 2200, maxTimeHours: 36, fuelLimitHours: 8, minComfort: 40 },
		tips: [
			'Light winds at the start may require motoring — but you only have 8 hours of fuel.',
			'The N 25kt wind at hour 12 is strong but could power a fast broad reach east.',
			'Timing your departure is key — waiting a few hours changes the equation entirely.'
		],
		harborProximityNm: 30
	}
];
