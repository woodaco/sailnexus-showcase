import { haversineNauticalMiles, bearingDegrees } from '../../../dashboard/journey/journeyGeoUtils';
import type { Scenario, Waypoint, RouteEval, LegStats } from './types';

export function interpWind(
	conditions: { hour: number; dir: number; speed: number }[],
	hour: number
): { dir: number; speed: number } {
	if (hour <= conditions[0].hour) return { dir: conditions[0].dir, speed: conditions[0].speed };
	if (hour >= conditions[conditions.length - 1].hour)
		return {
			dir: conditions[conditions.length - 1].dir,
			speed: conditions[conditions.length - 1].speed
		};
	for (let i = 0; i < conditions.length - 1; i++) {
		const a = conditions[i];
		const b = conditions[i + 1];
		if (hour >= a.hour && hour <= b.hour) {
			const t = (hour - a.hour) / (b.hour - a.hour);
			let dd = b.dir - a.dir;
			if (dd > 180) dd -= 360;
			if (dd < -180) dd += 360;
			return {
				dir: (a.dir + dd * t + 360) % 360,
				speed: a.speed + (b.speed - a.speed) * t
			};
		}
	}
	return { dir: conditions[0].dir, speed: conditions[0].speed };
}

export function windColor(speed: number): string {
	if (speed < 8) return '#22c55e';
	if (speed <= 15) return '#4ade80';
	if (speed <= 20) return '#facc15';
	if (speed <= 25) return '#f97316';
	return '#ef4444';
}

export function isOnLand(scenario: Scenario, lat: number, lng: number): boolean {
	for (const area of scenario.landAreas) {
		if (lat >= area.minLat && lat <= area.maxLat && lng >= area.minLng && lng <= area.maxLng) {
			return true;
		}
	}
	return false;
}

export function isInShallows(scenario: Scenario, lat: number, lng: number): boolean {
	for (const s of scenario.shallows) {
		const dist = haversineNauticalMiles({ lat, lng }, s.center);
		if (dist <= s.radiusNm) return true;
	}
	return false;
}

/**
 * Simple polar diagram: returns boat speed given true wind angle off bow and wind speed.
 * Based on realistic sailing performance for a 35-40ft cruiser.
 */
export function polarSpeed(
	twa: number,
	windSpeed: number
): { speed: number; comfort: number; motoring: boolean } {
	const absAngle = Math.abs(twa);
	if (windSpeed < 5) return { speed: 4, comfort: 90, motoring: true };
	if (absAngle < 35) return { speed: 3, comfort: 60, motoring: true };
	const windFactor = Math.min(1.3, Math.max(0.6, windSpeed / 15));
	if (absAngle < 55) {
		const base = 4.5 * windFactor;
		const comf = windSpeed > 20 ? 35 : windSpeed > 15 ? 55 : 75;
		return { speed: Math.min(base, 6.5), comfort: comf, motoring: false };
	}
	if (absAngle < 90) {
		const base = 5.5 * windFactor;
		const comf = windSpeed > 20 ? 50 : windSpeed > 15 ? 70 : 90;
		return { speed: Math.min(base, 7.5), comfort: comf, motoring: false };
	}
	if (absAngle < 120) {
		const base = 6.0 * windFactor;
		const comf = windSpeed > 20 ? 45 : windSpeed > 15 ? 65 : 95;
		return { speed: Math.min(base, 8), comfort: comf, motoring: false };
	}
	if (absAngle < 160) {
		const base = 5.5 * windFactor;
		const comf = windSpeed > 20 ? 55 : windSpeed > 15 ? 75 : 90;
		return { speed: Math.min(base, 7), comfort: comf, motoring: false };
	}
	const base = 4.5 * windFactor;
	const comf = windSpeed > 20 ? 40 : windSpeed > 15 ? 60 : 80;
	return { speed: Math.min(base, 6), comfort: comf, motoring: false };
}

export function findNearestWind(
	scenario: Scenario,
	lat: number,
	lng: number,
	hour: number
): { dir: number; speed: number } {
	let best = scenario.wind[0];
	let bestDist = Infinity;
	for (const wp of scenario.wind) {
		const dLat = wp.lat - lat;
		const dLng = wp.lng - lng;
		const d = dLat * dLat + dLng * dLng;
		if (d < bestDist) {
			bestDist = d;
			best = wp;
		}
	}
	return interpWind(best.conditions, hour);
}

export function computeTWA(heading: number, windFrom: number): number {
	let diff = ((windFrom - heading) + 360) % 360;
	if (diff > 180) diff = 360 - diff;
	return diff;
}

export function formatTime(hours: number): string {
	const h = Math.floor(hours);
	const m = Math.round((hours - h) * 60);
	return `${h}h ${m.toString().padStart(2, '0')}m`;
}

export function compassDir(deg: number): string {
	const dirs = [
		'N', 'NNE', 'NE', 'ENE', 'E', 'ESE', 'SE', 'SSE',
		'S', 'SSW', 'SW', 'WSW', 'W', 'WNW', 'NW', 'NNW'
	];
	return dirs[Math.round(((deg % 360 + 360) % 360) / 22.5) % 16];
}

export function evaluateRoute(scenario: Scenario, waypoints: Waypoint[]): RouteEval | null {
	if (waypoints.length < 2) return null;
	const sc = scenario;
	const legs: LegStats[] = [];
	let cumulativeTime = 0;
	let totalFuelHours = 0;
	let crossesShallows = false;
	const feedback: string[] = [];

	for (let i = 0; i < waypoints.length - 1; i++) {
		const a = waypoints[i];
		const b = waypoints[i + 1];
		const d = haversineNauticalMiles(a, b);
		const brg = bearingDegrees(a, b);

		const samples = [0.25, 0.5, 0.75];
		for (const t of samples) {
			const sLat = a.lat + (b.lat - a.lat) * t;
			const sLng = a.lng + (b.lng - a.lng) * t;
			if (isInShallows(sc, sLat, sLng)) {
				crossesShallows = true;
				const matchedShallow = sc.shallows.find((s) => {
					const dist = haversineNauticalMiles({ lat: sLat, lng: sLng }, s.center);
					return dist <= s.radiusNm;
				});
				feedback.push(
					`Leg ${i + 1} crosses shallow water (${matchedShallow?.depth ?? '?'}m depth) — reroute to deeper water.`
				);
				break;
			}
		}

		for (const t of samples) {
			const sLat = a.lat + (b.lat - a.lat) * t;
			const sLng = a.lng + (b.lng - a.lng) * t;
			if (isOnLand(sc, sLat, sLng)) {
				feedback.push(`Leg ${i + 1} crosses land — reroute around the obstacle.`);
				break;
			}
		}

		const midLat = (a.lat + b.lat) / 2;
		const midLng = (a.lng + b.lng) / 2;
		const nearestWind = findNearestWind(sc, midLat, midLng, cumulativeTime);
		const twa = computeTWA(brg, nearestWind.dir);
		const perf = polarSpeed(twa, nearestWind.speed);
		const legTime = d / Math.max(perf.speed, 1);
		if (perf.motoring) totalFuelHours += legTime;
		cumulativeTime += legTime;

		const color =
			perf.comfort >= 75 ? '#22c55e' : perf.comfort >= 50 ? '#facc15' : '#ef4444';

		legs.push({
			distance: d,
			bearing: brg,
			windAngle: twa,
			windSpeed: nearestWind.speed,
			boatSpeed: perf.speed,
			timeHours: legTime,
			comfort: perf.comfort,
			motoring: perf.motoring,
			color
		});
	}

	const totalDist = legs.reduce((s, l) => s + l.distance, 0);
	const totalTime = legs.reduce((s, l) => s + l.timeHours, 0);
	const avgComfort =
		legs.length > 0 ? legs.reduce((s, l) => s + l.comfort, 0) / legs.length : 0;
	const avgVMG = totalTime > 0 ? totalDist / totalTime : 0;

	let passed = true;

	if (totalDist > sc.constraints.maxDistanceNm) {
		feedback.push(
			`Route is ${totalDist.toFixed(1)}nm — exceeds the ${sc.constraints.maxDistanceNm}nm limit. Try a more direct path.`
		);
		passed = false;
	}
	if (totalTime > sc.constraints.maxTimeHours) {
		feedback.push(
			`ETA is ${formatTime(totalTime)} — exceeds the ${sc.constraints.maxTimeHours}h limit. Find a faster route or better wind angles.`
		);
		passed = false;
	}
	if (totalFuelHours > sc.constraints.fuelLimitHours) {
		feedback.push(
			`Motoring ${totalFuelHours.toFixed(1)}h exceeds the ${sc.constraints.fuelLimitHours}h fuel supply. Reduce calm-wind legs.`
		);
		passed = false;
	}
	if (avgComfort < sc.constraints.minComfort) {
		feedback.push(
			`Comfort score ${avgComfort.toFixed(0)}% is below ${sc.constraints.minComfort}%. Avoid beating in heavy air — try a broader angle.`
		);
		passed = false;
	}
	if (crossesShallows) {
		passed = false;
	}

	const startHarbor = sc.harbors[0];
	const endHarbor = sc.harbors[sc.harbors.length - 1];
	const startDist = haversineNauticalMiles(waypoints[0], startHarbor);
	const endDist = haversineNauticalMiles(waypoints[waypoints.length - 1], endHarbor);
	if (startDist > sc.harborProximityNm) {
		feedback.push(
			`Route doesn't start near ${startHarbor.name}. Place your first waypoint close to the departure harbor.`
		);
		passed = false;
	}
	if (endDist > sc.harborProximityNm) {
		feedback.push(
			`Route doesn't end near ${endHarbor.name}. Place your last waypoint close to the destination harbor.`
		);
		passed = false;
	}

	if (passed && feedback.length === 0) {
		feedback.push('Excellent route planning! All constraints met.');
		if (avgComfort > 80) feedback.push('Outstanding comfort score — crew will be happy.');
		if (totalTime < sc.constraints.maxTimeHours * 0.8)
			feedback.push('Good time margin — smart route optimization.');
	}

	return {
		passed,
		totalDistance: totalDist,
		totalTime,
		avgComfort,
		fuelHours: totalFuelHours,
		avgVMG,
		legs,
		feedback
	};
}
