/**
 * Unit-formatting helpers for boat-spec rendering.
 *
 * Convention across the app: the primary unit is US/imperial (the unit the
 * marketplace ships with), the secondary unit shown in muted parentheses is
 * metric. Each helper returns `null` when the input is null/undefined/NaN so
 * callers can `{#if formatted}` cleanly without try/catch.
 *
 * Primary units:
 *   length (LOA, LWL, beam, draft, freeboard, bridgedeck) -> feet
 *   short-length (small clearances)                       -> inches
 *   weight (displacement, ballast)                        -> pounds
 *   sail area                                             -> square feet
 *   volume (fuel, water, holding)                         -> US gallons
 *   speed (hull speed)                                    -> knots
 */

export interface FormattedUnit {
	/** Primary value, e.g. "42.5 ft" */
	primary: string;
	/** Converted secondary value in metric, e.g. "12.95 m" */
	secondary: string;
	/** Combined "primary (secondary)" string for default rendering */
	display: string;
}

type Numeric = number | string | null | undefined;

/**
 * Unit-tagged scalar matching the backend `Measurement` record. When the
 * backend provides one of these, the frontend knows the source unit
 * authoritatively and never has to guess.
 */
export interface Measurement {
	value: number | string;
	unit: string;
}

export type UnitPreference = 'imperial' | 'metric';

const UNITS_STORAGE_KEY = 'units';

/** Read user's preferred primary unit from localStorage. SSR-safe. */
export function getUnitPreference(): UnitPreference {
	if (typeof localStorage === 'undefined') return 'imperial';
	const v = localStorage.getItem(UNITS_STORAGE_KEY);
	return v === 'metric' ? 'metric' : 'imperial';
}

export function setUnitPreference(pref: UnitPreference): void {
	if (typeof localStorage === 'undefined') return;
	localStorage.setItem(UNITS_STORAGE_KEY, pref);
}

// Exact conversion factors. Sourced from NIST SP 811 / ISO 80000-3.
const FEET_TO_METERS = 0.3048;
const INCHES_TO_CENTIMETERS = 2.54;
const POUNDS_TO_KILOGRAMS = 0.45359237;
const SQFT_TO_SQMETERS = 0.09290304;
const US_GALLONS_TO_LITERS = 3.785411784;
const KNOTS_TO_KMH = 1.852;
const HORSEPOWER_TO_KILOWATTS = 0.7457;

function toNumber(value: Numeric): number | null {
	if (value === null || value === undefined) return null;
	const n = typeof value === 'number' ? value : Number(value);
	if (!Number.isFinite(n)) return null;
	return n;
}

function fmt(n: number, maxFractionDigits = 2): string {
	// Locale-aware grouping; trim trailing zeros for cleaner display.
	const rounded = Number(n.toFixed(maxFractionDigits));
	return rounded.toLocaleString(undefined, {
		maximumFractionDigits: maxFractionDigits
	});
}

function pair(primary: string, secondary: string): FormattedUnit {
	return {
		primary,
		secondary,
		display: `${primary} (${secondary})`
	};
}

/** Feet -> "42.5 ft (12.95 m)" */
export function formatFeet(value: Numeric): FormattedUnit | null {
	const ft = toNumber(value);
	if (ft === null) return null;
	const meters = ft * FEET_TO_METERS;
	return pair(`${fmt(ft, 2)} ft`, `${fmt(meters, 2)} m`);
}

/** Inches -> "18 in (45.7 cm)" */
export function formatInches(value: Numeric): FormattedUnit | null {
	const inches = toNumber(value);
	if (inches === null) return null;
	const cm = inches * INCHES_TO_CENTIMETERS;
	return pair(`${fmt(inches, 1)} in`, `${fmt(cm, 1)} cm`);
}

/** Pounds -> "12,000 lbs (5,443 kg)" */
export function formatPounds(value: Numeric): FormattedUnit | null {
	const lbs = toNumber(value);
	if (lbs === null) return null;
	const kg = lbs * POUNDS_TO_KILOGRAMS;
	return pair(
		`${fmt(lbs, 0)} lbs`,
		`${fmt(kg, 0)} kg`
	);
}

/** Square feet -> "650 sq ft (60.4 m²)" */
export function formatSquareFeet(value: Numeric): FormattedUnit | null {
	const sqft = toNumber(value);
	if (sqft === null) return null;
	const sqm = sqft * SQFT_TO_SQMETERS;
	return pair(`${fmt(sqft, 0)} sq ft`, `${fmt(sqm, 1)} m²`);
}

/** US gallons -> "40 gal (151 L)" */
export function formatGallons(value: Numeric): FormattedUnit | null {
	const gal = toNumber(value);
	if (gal === null) return null;
	const liters = gal * US_GALLONS_TO_LITERS;
	return pair(`${fmt(gal, 0)} gal`, `${fmt(liters, 0)} L`);
}

/** Knots -> "7.2 kn (13.3 km/h)" */
export function formatKnots(value: Numeric): FormattedUnit | null {
	const kn = toNumber(value);
	if (kn === null) return null;
	const kmh = kn * KNOTS_TO_KMH;
	return pair(`${fmt(kn, 2)} kn`, `${fmt(kmh, 1)} km/h`);
}

/** Horsepower -> "30 HP (22 kW)" — kept here for one-stop unit formatting. */
export function formatHorsepower(value: Numeric): FormattedUnit | null {
	const hp = toNumber(value);
	if (hp === null) return null;
	const kw = hp * HORSEPOWER_TO_KILOWATTS;
	return pair(`${fmt(hp, 0)} HP`, `${fmt(kw, 1)} kW`);
}

/**
 * Swap primary/secondary on a `FormattedUnit`. Used when the user prefers
 * metric: the helper builds imperial-primary, then we flip.
 */
function swap(f: FormattedUnit): FormattedUnit {
	return {
		primary: f.secondary,
		secondary: f.primary,
		display: `${f.secondary} (${f.primary})`
	};
}

/**
 * Format a unit-tagged `Measurement` from the backend, honouring the user's
 * preferred primary unit. Recognised source units: `ft`, `m`, `cm`, `in`,
 * `lbs`, `kg`, `sqft`/`sq ft`, `m²`/`m2`, `gal`, `L`, `kn`, `HP`, `kW`.
 *
 * Unrecognised units fall through to a "value unit" string with no
 * conversion (best we can do without losing data).
 */
export function formatMeasurement(
	m: Measurement | null | undefined,
	pref: UnitPreference = getUnitPreference()
): FormattedUnit | null {
	if (!m) return null;
	const n = toNumber(m.value);
	if (n === null) return null;
	const unit = m.unit.trim().toLowerCase();
	const flip = pref === 'metric';

	let formatted: FormattedUnit | null = null;
	switch (unit) {
		case 'ft':
		case 'feet':
			formatted = formatFeet(n);
			break;
		case 'm':
		case 'meter':
		case 'meters':
		case 'metre':
		case 'metres':
			formatted = formatFeet(n / FEET_TO_METERS);
			break;
		case 'in':
		case 'inch':
		case 'inches':
			formatted = formatInches(n);
			break;
		case 'cm':
			formatted = formatInches(n / INCHES_TO_CENTIMETERS);
			break;
		case 'lbs':
		case 'lb':
		case 'pounds':
			formatted = formatPounds(n);
			break;
		case 'kg':
		case 'kilogram':
		case 'kilograms':
			formatted = formatPounds(n / POUNDS_TO_KILOGRAMS);
			break;
		case 'sqft':
		case 'sq ft':
		case 'sq.ft':
		case 'ft²':
		case 'ft2':
			formatted = formatSquareFeet(n);
			break;
		case 'm²':
		case 'm2':
		case 'sqm':
		case 'sq m':
			formatted = formatSquareFeet(n / SQFT_TO_SQMETERS);
			break;
		case 'gal':
		case 'gallons':
			formatted = formatGallons(n);
			break;
		case 'l':
		case 'liter':
		case 'liters':
		case 'litre':
		case 'litres':
			formatted = formatGallons(n / US_GALLONS_TO_LITERS);
			break;
		case 'kn':
		case 'knot':
		case 'knots':
			formatted = formatKnots(n);
			break;
		case 'hp':
			formatted = formatHorsepower(n);
			break;
		case 'kw':
			formatted = formatHorsepower(n / HORSEPOWER_TO_KILOWATTS);
			break;
		default: {
			const same = `${fmt(n, 2)} ${m.unit}`;
			return { primary: same, secondary: same, display: same };
		}
	}

	if (!formatted) return null;
	return flip ? swap(formatted) : formatted;
}
