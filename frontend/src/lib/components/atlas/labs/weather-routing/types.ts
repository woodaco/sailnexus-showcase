export interface WindPoint {
	lat: number;
	lng: number;
	conditions: { hour: number; dir: number; speed: number }[];
}

export interface Waypoint {
	lat: number;
	lng: number;
}

export interface ShallowArea {
	center: { lat: number; lng: number };
	radiusNm: number;
	depth: number;
}

export interface Harbor {
	lat: number;
	lng: number;
	name: string;
}

/** Bounding polygon for land detection — simple lat/lng rectangles. */
export interface LandBounds {
	minLat: number;
	maxLat: number;
	minLng: number;
	maxLng: number;
}

export interface Scenario {
	id: number;
	title: string;
	difficulty: string;
	description: string;
	center: [number, number];
	zoom: number;
	landAreas: LandBounds[];
	shallows: ShallowArea[];
	harbors: Harbor[];
	wind: WindPoint[];
	maxHours: number;
	timeSteps: number[];
	constraints: {
		maxDistanceNm: number;
		maxTimeHours: number;
		fuelLimitHours: number;
		minComfort: number;
	};
	tips: string[];
	/** Maximum nm from a harbor to consider a waypoint "near" it. */
	harborProximityNm: number;
}

export interface LegStats {
	distance: number;
	bearing: number;
	windAngle: number;
	windSpeed: number;
	boatSpeed: number;
	timeHours: number;
	comfort: number;
	motoring: boolean;
	color: string;
}

export interface RouteEval {
	passed: boolean;
	totalDistance: number;
	totalTime: number;
	avgComfort: number;
	fuelHours: number;
	avgVMG: number;
	legs: LegStats[];
	feedback: string[];
}
