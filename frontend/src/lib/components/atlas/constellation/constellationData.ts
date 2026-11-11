/**
 * Real Astronomical Constellation Data — the single source of truth
 * for all 15 constellations mapped to Atlas pillars.
 *
 * Star positions are J2000.0 epoch from the Hipparcos/Yale Bright Star
 * catalogs. Magnitudes are apparent visual (V-band). Stick-figure edges
 * follow the IAU standard constellation patterns.
 *
 * Pure data — no Three.js or rendering dependencies.
 */

import type { Vec3 } from './constellationLayout';

// Types

export interface ConstellationStar {
  /** Bayer/Flamsteed designation (e.g., "α UMi") */
  designation: string;
  /** Common proper name (e.g., "Polaris"), null if unnamed */
  name: string | null;
  /** Right Ascension in decimal hours (J2000.0) */
  ra: number;
  /** Declination in decimal degrees (J2000.0) */
  dec: number;
  /** Apparent visual magnitude (lower = brighter) */
  magnitude: number;
  /** Spectral type first letter: O, B, A, F, G, K, M */
  spectralClass: string;
}

export interface ConstellationEdge {
  /** Index into the stars array for the first endpoint */
  from: number;
  /** Index into the stars array for the second endpoint */
  to: number;
}

export interface ConstellationData {
  /** IAU three-letter abbreviation */
  iauCode: string;
  /** Full constellation name */
  name: string;
  /** Genitive form (e.g., "Ursae Minoris") */
  genitive: string;
  /** Topic slug this constellation maps to */
  topicSlug: string;
  /** Stars ordered by brightness (brightest first) */
  stars: ConstellationStar[];
  /** Stick-figure edges connecting stars by index */
  edges: ConstellationEdge[];
  /** RA of visual center in decimal hours */
  centerRa: number;
  /** Dec of visual center in decimal degrees */
  centerDec: number;
  /** Brief mythology/history */
  mythology: string;
  /** How this constellation is used in navigation */
  navigationUse: string;
  /** Best viewing season */
  bestSeason: string;
  /** Hemisphere visibility */
  hemisphere: 'northern' | 'southern' | 'both';
}

// Coordinate conversion

/**
 * Convert Right Ascension (hours) and Declination (degrees) to a
 * position on a sphere of the given radius. Uses the standard
 * equatorial-to-Cartesian mapping (right-handed, Y-up).
 */
export function celestialToXyz(
  raHours: number,
  decDegrees: number,
  radius: number
): Vec3 {
  const raRad = raHours * (Math.PI / 12);
  const decRad = decDegrees * (Math.PI / 180);
  return {
    x: Math.cos(decRad) * Math.cos(raRad) * radius,
    y: Math.sin(decRad) * radius,
    z: -Math.cos(decRad) * Math.sin(raRad) * radius
  };
}

// Constellation definitions

// 1. URSA MINOR — Fundamentals (contains Polaris)
const URSA_MINOR: ConstellationData = {
  iauCode: 'UMi',
  name: 'Ursa Minor',
  genitive: 'Ursae Minoris',
  topicSlug: 'points-of-sail',
  stars: [
    { designation: 'α UMi', name: 'Polaris',  ra: 2.5302,  dec: 89.2641, magnitude: 1.98, spectralClass: 'F' },
    { designation: 'β UMi', name: 'Kochab',   ra: 14.8453, dec: 74.1555, magnitude: 2.08, spectralClass: 'K' },
    { designation: 'γ UMi', name: 'Pherkad',  ra: 15.3455, dec: 71.8340, magnitude: 3.00, spectralClass: 'A' },
    { designation: 'ε UMi', name: null,        ra: 16.7660, dec: 82.0372, magnitude: 4.21, spectralClass: 'G' },
    { designation: 'δ UMi', name: null,        ra: 17.5369, dec: 86.5864, magnitude: 4.36, spectralClass: 'A' },
    { designation: 'ζ UMi', name: null,        ra: 15.7344, dec: 77.7945, magnitude: 4.29, spectralClass: 'A' },
    { designation: 'η UMi', name: 'Anwar al Farkadain', ra: 16.2917, dec: 75.7555, magnitude: 4.95, spectralClass: 'F' },
  ],
  edges: [
    { from: 0, to: 4 }, // Polaris → δ
    { from: 4, to: 3 }, // δ → ε
    { from: 3, to: 5 }, // ε → ζ
    { from: 5, to: 1 }, // ζ → Kochab
    { from: 1, to: 2 }, // Kochab → Pherkad
    { from: 2, to: 6 }, // Pherkad → η
    { from: 6, to: 5 }, // η → ζ (closing the bowl)
  ],
  centerRa: 15.0,
  centerDec: 80.0,
  mythology: 'In Greek mythology, Ursa Minor represents Arcas, son of Callisto and Zeus, placed among the stars alongside his mother (Ursa Major). The Phoenicians were the first to use the Little Bear for navigation, calling it the "Dog\'s Tail."',
  navigationUse: 'Polaris, the North Star at the tip of the Little Bear\'s tail, sits less than a degree from the north celestial pole. For millennia sailors have used it to find true north and determine their latitude — your latitude equals Polaris\'s altitude above the horizon.',
  bestSeason: 'Year-round (circumpolar from mid-northern latitudes)',
  hemisphere: 'northern',
};

// 2. VELA — Boat Anatomy & Types (The Sails)
const VELA: ConstellationData = {
  iauCode: 'Vel',
  name: 'Vela',
  genitive: 'Velorum',
  topicSlug: 'rigs-and-sails',
  stars: [
    { designation: 'γ² Vel', name: 'Regor',     ra: 8.1593,  dec: -47.3366, magnitude: 1.78, spectralClass: 'O' },
    { designation: 'δ Vel',  name: 'Alsephina',  ra: 8.7451,  dec: -54.7088, magnitude: 1.96, spectralClass: 'A' },
    { designation: 'κ Vel',  name: 'Markeb',     ra: 9.3682,  dec: -55.0107, magnitude: 2.50, spectralClass: 'B' },
    { designation: 'λ Vel',  name: 'Suhail',     ra: 9.1333,  dec: -43.4326, magnitude: 2.21, spectralClass: 'K' },
    { designation: 'μ Vel',  name: null,          ra: 10.7795, dec: -49.4201, magnitude: 2.69, spectralClass: 'G' },
    { designation: 'N Vel',  name: null,          ra: 9.5111,  dec: -57.0342, magnitude: 3.16, spectralClass: 'K' },
    { designation: 'φ Vel',  name: null,          ra: 9.9469,  dec: -54.5678, magnitude: 3.54, spectralClass: 'B' },
    { designation: 'ψ Vel',  name: null,          ra: 9.5133,  dec: -40.4666, magnitude: 3.60, spectralClass: 'F' },
  ],
  edges: [
    { from: 0, to: 3 }, // Regor → Suhail
    { from: 3, to: 7 }, // Suhail → ψ
    { from: 0, to: 1 }, // Regor → Alsephina
    { from: 1, to: 2 }, // Alsephina → Markeb
    { from: 2, to: 4 }, // Markeb → μ
    { from: 1, to: 6 }, // Alsephina → φ
    { from: 6, to: 5 }, // φ → N
  ],
  centerRa: 9.4,
  centerDec: -50.0,
  mythology: 'Vela represents the sails of the Argo, the legendary ship that carried Jason and the Argonauts on their quest for the Golden Fleece. The original constellation Argo Navis was so vast that Lacaille split it into three: Vela (sails), Carina (keel), and Puppis (stern).',
  navigationUse: 'Vela lies deep in the southern sky and was well known to Polynesian and Arab navigators. Its brightest star Regor (γ Vel) is one of the most luminous stars visible to the naked eye — a Wolf-Rayet binary that ancient navigators used as a waypoint when sailing the Indian Ocean.',
  bestSeason: 'February–April',
  hemisphere: 'southern',
};

// 3. ORION — Seamanship (The Hunter)
const ORION: ConstellationData = {
  iauCode: 'Ori',
  name: 'Orion',
  genitive: 'Orionis',
  topicSlug: 'knots',
  stars: [
    { designation: 'β Ori', name: 'Rigel',      ra: 5.2423,  dec: -8.2016,  magnitude: 0.13, spectralClass: 'B' },
    { designation: 'α Ori', name: 'Betelgeuse',  ra: 5.9195,  dec: 7.4071,   magnitude: 0.50, spectralClass: 'M' },
    { designation: 'γ Ori', name: 'Bellatrix',   ra: 5.4188,  dec: 6.3497,   magnitude: 1.64, spectralClass: 'B' },
    { designation: 'ε Ori', name: 'Alnilam',     ra: 5.6036,  dec: -1.2019,  magnitude: 1.69, spectralClass: 'B' },
    { designation: 'ζ Ori', name: 'Alnitak',     ra: 5.6791,  dec: -1.9425,  magnitude: 1.77, spectralClass: 'O' },
    { designation: 'κ Ori', name: 'Saiph',       ra: 5.7954,  dec: -9.6697,  magnitude: 2.09, spectralClass: 'B' },
    { designation: 'δ Ori', name: 'Mintaka',     ra: 5.5334,  dec: -0.2991,  magnitude: 2.23, spectralClass: 'O' },
    { designation: 'ι Ori', name: 'Hatysa',      ra: 5.5908,  dec: -5.9094,  magnitude: 2.77, spectralClass: 'O' },
  ],
  edges: [
    { from: 1, to: 2 }, // Betelgeuse → Bellatrix
    { from: 2, to: 6 }, // Bellatrix → Mintaka
    { from: 6, to: 3 }, // Mintaka → Alnilam (belt)
    { from: 3, to: 4 }, // Alnilam → Alnitak (belt)
    { from: 4, to: 5 }, // Alnitak → Saiph
    { from: 5, to: 0 }, // Saiph → Rigel
    { from: 0, to: 6 }, // Rigel → Mintaka
    { from: 1, to: 3 }, // Betelgeuse → Alnilam (shoulder to belt center)
    { from: 4, to: 7 }, // Alnitak → Hatysa (sword)
  ],
  centerRa: 5.6,
  centerDec: -1.0,
  mythology: 'Orion the Hunter is perhaps the most recognized constellation across all cultures. In Greek myth he was a giant huntsman whom Zeus placed among the stars. The Egyptians associated the Belt stars with Osiris. Polynesian navigators called the Belt "the Canoe Bailer."',
  navigationUse: 'Orion straddles the celestial equator, making it visible from virtually every inhabited place on Earth. The Belt stars rise due east and set due west — sailors use them as a reliable east-west reference. Extending the Belt line southeastward points to Sirius, the brightest star.',
  bestSeason: 'December–March',
  hemisphere: 'both',
};

// 4. URSA MAJOR — Navigation (The Great Bear / Big Dipper)
const URSA_MAJOR: ConstellationData = {
  iauCode: 'UMa',
  name: 'Ursa Major',
  genitive: 'Ursae Majoris',
  topicSlug: 'charts-and-piloting',
  stars: [
    { designation: 'ε UMa', name: 'Alioth',  ra: 12.9005, dec: 55.9598, magnitude: 1.77, spectralClass: 'A' },
    { designation: 'α UMa', name: 'Dubhe',   ra: 11.0621, dec: 61.7509, magnitude: 1.79, spectralClass: 'K' },
    { designation: 'η UMa', name: 'Alkaid',  ra: 13.7924, dec: 49.3133, magnitude: 1.86, spectralClass: 'B' },
    { designation: 'ζ UMa', name: 'Mizar',   ra: 13.3988, dec: 54.9254, magnitude: 2.27, spectralClass: 'A' },
    { designation: 'β UMa', name: 'Merak',   ra: 11.0307, dec: 56.3824, magnitude: 2.37, spectralClass: 'A' },
    { designation: 'γ UMa', name: 'Phecda',  ra: 11.8972, dec: 53.6948, magnitude: 2.44, spectralClass: 'A' },
    { designation: 'δ UMa', name: 'Megrez',  ra: 12.2571, dec: 57.0326, magnitude: 3.31, spectralClass: 'A' },
  ],
  edges: [
    { from: 1, to: 4 }, // Dubhe → Merak (pointer stars!)
    { from: 4, to: 5 }, // Merak → Phecda
    { from: 5, to: 6 }, // Phecda → Megrez
    { from: 6, to: 1 }, // Megrez → Dubhe (close the bowl)
    { from: 6, to: 0 }, // Megrez → Alioth
    { from: 0, to: 3 }, // Alioth → Mizar
    { from: 3, to: 2 }, // Mizar → Alkaid
  ],
  centerRa: 12.5,
  centerDec: 55.0,
  mythology: 'The Great Bear is one of the oldest recognized star patterns, appearing in the myths of Greeks, Romans, Native Americans, and Hindu traditions. In Greek myth, Callisto was turned into a bear by Hera and placed in the sky by Zeus. The "Big Dipper" asterism forms the bear\'s hindquarters and tail.',
  navigationUse: 'The two stars at the front of the Dipper\'s bowl — Dubhe and Merak — are called the Pointer Stars. A line through them extended five times their separation leads directly to Polaris and true north. This is the single most important navigational trick in the northern sky.',
  bestSeason: 'March–June (circumpolar from mid-northern latitudes)',
  hemisphere: 'northern',
};

// 5. AQUARIUS — Weather & Meteorology (The Water Bearer)
const AQUARIUS: ConstellationData = {
  iauCode: 'Aqr',
  name: 'Aquarius',
  genitive: 'Aquarii',
  topicSlug: 'synoptic',
  stars: [
    { designation: 'β Aqr', name: 'Sadalsuud',   ra: 21.5260, dec: -5.5712,  magnitude: 2.87, spectralClass: 'G' },
    { designation: 'α Aqr', name: 'Sadalmelik',   ra: 22.0964, dec: -0.3197,  magnitude: 2.96, spectralClass: 'G' },
    { designation: 'δ Aqr', name: 'Skat',          ra: 22.9109, dec: -15.8208, magnitude: 3.27, spectralClass: 'A' },
    { designation: 'λ Aqr', name: null,             ra: 22.8770, dec: -7.5797,  magnitude: 3.74, spectralClass: 'M' },
    { designation: 'ε Aqr', name: 'Albali',        ra: 20.7946, dec: -9.4958,  magnitude: 3.77, spectralClass: 'A' },
    { designation: 'γ Aqr', name: 'Sadachbia',     ra: 22.3614, dec: -1.3873,  magnitude: 3.84, spectralClass: 'A' },
    { designation: 'ζ Aqr', name: null,             ra: 22.4809, dec: -0.0175,  magnitude: 3.65, spectralClass: 'F' },
    { designation: 'η Aqr', name: null,             ra: 22.5897, dec: -0.1175,  magnitude: 4.02, spectralClass: 'B' },
    { designation: 'θ Aqr', name: 'Ancha',         ra: 22.2809, dec: -7.7833,  magnitude: 4.16, spectralClass: 'G' },
    { designation: 'τ² Aqr', name: null,            ra: 22.8261, dec: -13.5926, magnitude: 4.01, spectralClass: 'K' },
  ],
  edges: [
    { from: 4, to: 0 }, // Albali → Sadalsuud
    { from: 0, to: 1 }, // Sadalsuud → Sadalmelik
    { from: 1, to: 5 }, // Sadalmelik → Sadachbia
    { from: 5, to: 6 }, // Sadachbia → ζ
    { from: 6, to: 7 }, // ζ → η (the Water Jar)
    { from: 7, to: 8 }, // η → Ancha
    { from: 8, to: 3 }, // Ancha → λ
    { from: 3, to: 2 }, // λ → Skat
    { from: 3, to: 9 }, // λ → τ²
  ],
  centerRa: 22.3,
  centerDec: -5.0,
  mythology: 'Aquarius represents Ganymede, the beautiful youth Zeus carried to Olympus to serve as cup-bearer to the gods. In Babylonian astronomy it was associated with the god Ea and the annual Nile flood. The constellation has been linked to water and weather since antiquity.',
  navigationUse: 'Aquarius lies along the celestial equator in a sparse region of sky. For offshore navigators, its two brightest stars Sadalsuud and Sadalmelik provide declination references near 0° — useful for latitude checks during autumn and winter passages in both hemispheres.',
  bestSeason: 'September–November',
  hemisphere: 'both',
};

// 6. LIBRA — Rules of the Road / COLREGS (The Scales)
const LIBRA: ConstellationData = {
  iauCode: 'Lib',
  name: 'Libra',
  genitive: 'Librae',
  topicSlug: 'give-way-and-stand-on',
  stars: [
    { designation: 'β Lib', name: 'Zubeneschamali', ra: 15.2833, dec: -9.3829,  magnitude: 2.61, spectralClass: 'B' },
    { designation: 'α² Lib', name: 'Zubenelgenubi', ra: 14.8479, dec: -16.0418, magnitude: 2.75, spectralClass: 'A' },
    { designation: 'σ Lib', name: 'Brachium',       ra: 15.0681, dec: -25.2819, magnitude: 3.29, spectralClass: 'M' },
    { designation: 'υ Lib', name: null,              ra: 15.6167, dec: -28.1350, magnitude: 3.58, spectralClass: 'K' },
    { designation: 'τ Lib', name: null,              ra: 15.5382, dec: -29.7777, magnitude: 3.66, spectralClass: 'B' },
    { designation: 'γ Lib', name: 'Zubenelakrab',   ra: 15.5920, dec: -14.7897, magnitude: 3.91, spectralClass: 'K' },
  ],
  edges: [
    { from: 1, to: 0 }, // Zubenelgenubi → Zubeneschamali (the beam)
    { from: 1, to: 2 }, // Zubenelgenubi → Brachium
    { from: 0, to: 5 }, // Zubeneschamali → Zubenelakrab
    { from: 2, to: 3 }, // Brachium → υ
    { from: 3, to: 4 }, // υ → τ
    { from: 5, to: 3 }, // Zubenelakrab → υ
  ],
  centerRa: 15.2,
  centerDec: -18.0,
  mythology: 'Libra is the only zodiac constellation representing an inanimate object — the scales of justice. The Romans saw it as the scales held by Astraea (Virgo). Its two brightest stars bear Arabic names meaning "the southern claw" and "the northern claw," reflecting their earlier association with Scorpius.',
  navigationUse: 'Libra sits on the ecliptic between Virgo and Scorpius. For celestial navigators, Zubenelgenubi at declination -16° provides a useful reference star for latitude determination in the tropics. The constellation marks the autumnal equinox point where the Sun crosses into the southern celestial hemisphere.',
  bestSeason: 'June–July',
  hemisphere: 'both',
};

// 7. CRUX — Safety & Emergency (The Southern Cross)
const CRUX: ConstellationData = {
  iauCode: 'Cru',
  name: 'Crux',
  genitive: 'Crucis',
  topicSlug: 'man-overboard',
  stars: [
    { designation: 'α¹ Cru', name: 'Acrux',   ra: 12.4433, dec: -63.0990, magnitude: 0.76, spectralClass: 'B' },
    { designation: 'β Cru',  name: 'Mimosa',   ra: 12.7953, dec: -59.6885, magnitude: 1.25, spectralClass: 'B' },
    { designation: 'γ Cru',  name: 'Gacrux',   ra: 12.5194, dec: -57.1132, magnitude: 1.63, spectralClass: 'M' },
    { designation: 'δ Cru',  name: 'Imai',     ra: 12.2524, dec: -58.7488, magnitude: 2.80, spectralClass: 'B' },
    { designation: 'ε Cru',  name: 'Ginan',    ra: 12.3495, dec: -60.4013, magnitude: 3.58, spectralClass: 'K' },
  ],
  edges: [
    { from: 0, to: 2 }, // Acrux → Gacrux (long arm of cross)
    { from: 1, to: 3 }, // Mimosa → Imai (short arm of cross)
    { from: 0, to: 4 }, // Acrux → Ginan
  ],
  centerRa: 12.5,
  centerDec: -60.0,
  mythology: 'The Southern Cross is the smallest of all 88 constellations but one of the most culturally significant. Aboriginal Australians see a dark emu shape in the dark nebula beside it. European navigators rediscovered it during the Age of Exploration. It appears on the flags of Australia, New Zealand, Brazil, Papua New Guinea, and Samoa.',
  navigationUse: 'Crux is the southern hemisphere\'s answer to Polaris. Extend the long axis of the cross (Gacrux through Acrux) 4.5 times its length southward to find the south celestial pole — critical for latitude determination south of the equator where Polaris is invisible.',
  bestSeason: 'April–June',
  hemisphere: 'southern',
};

// 8. CYGNUS — Passage-Making (The Swan / Northern Cross)
const CYGNUS: ConstellationData = {
  iauCode: 'Cyg',
  name: 'Cygnus',
  genitive: 'Cygni',
  topicSlug: 'heavy-weather',
  stars: [
    { designation: 'α Cyg', name: 'Deneb',    ra: 20.6905, dec: 45.2804, magnitude: 1.25, spectralClass: 'A' },
    { designation: 'γ Cyg', name: 'Sadr',     ra: 20.3701, dec: 40.2567, magnitude: 2.20, spectralClass: 'F' },
    { designation: 'ε Cyg', name: 'Gienah',   ra: 20.7703, dec: 33.9704, magnitude: 2.48, spectralClass: 'K' },
    { designation: 'δ Cyg', name: null,        ra: 19.7498, dec: 45.1309, magnitude: 2.87, spectralClass: 'B' },
    { designation: 'β Cyg', name: 'Albireo',  ra: 19.5120, dec: 27.9597, magnitude: 3.08, spectralClass: 'K' },
    { designation: 'ζ Cyg', name: null,        ra: 21.2157, dec: 30.2269, magnitude: 3.20, spectralClass: 'G' },
    { designation: 'η Cyg', name: null,        ra: 19.9385, dec: 35.0834, magnitude: 3.89, spectralClass: 'K' },
  ],
  edges: [
    { from: 0, to: 1 }, // Deneb → Sadr (tail to center)
    { from: 1, to: 4 }, // Sadr → Albireo (center to head/beak)
    { from: 3, to: 1 }, // δ → Sadr (left wing tip to center)
    { from: 1, to: 2 }, // Sadr → Gienah (center to right wing)
    { from: 2, to: 5 }, // Gienah → ζ (right wing extension)
    { from: 3, to: 6 }, // δ → η (left wing inner)
  ],
  centerRa: 20.3,
  centerDec: 38.0,
  mythology: 'Cygnus the Swan flies along the Milky Way with wings outstretched. In Greek myth it represents Zeus in swan form, or Orpheus placed among the stars near his lyre (Lyra). The asterism formed by its brightest stars is also called the Northern Cross.',
  navigationUse: 'Deneb, at the tail of the Swan, is one vertex of the Summer Triangle — the most prominent asterism in the northern summer sky. For passage-makers crossing the North Atlantic, Cygnus riding high overhead signals the peak sailing season. Deneb also helps sailors orient the Milky Way band.',
  bestSeason: 'July–October',
  hemisphere: 'northern',
};

// 9. LEO — Racing (The Lion)
const LEO: ConstellationData = {
  iauCode: 'Leo',
  name: 'Leo',
  genitive: 'Leonis',
  topicSlug: 'rules-of-sailing',
  stars: [
    { designation: 'α Leo', name: 'Regulus',   ra: 10.1395, dec: 11.9672,  magnitude: 1.35, spectralClass: 'B' },
    { designation: 'β Leo', name: 'Denebola',  ra: 11.8177, dec: 14.5720,  magnitude: 2.14, spectralClass: 'A' },
    { designation: 'γ¹ Leo', name: 'Algieba',  ra: 10.3328, dec: 19.8415,  magnitude: 2.28, spectralClass: 'K' },
    { designation: 'δ Leo', name: 'Zosma',     ra: 11.2351, dec: 20.5235,  magnitude: 2.56, spectralClass: 'A' },
    { designation: 'ε Leo', name: 'Algenubi',  ra: 9.7641,  dec: 23.7743,  magnitude: 2.98, spectralClass: 'G' },
    { designation: 'ζ Leo', name: 'Adhafera',  ra: 10.2782, dec: 23.4173,  magnitude: 3.44, spectralClass: 'F' },
    { designation: 'η Leo', name: null,         ra: 10.1222, dec: 16.7628,  magnitude: 3.52, spectralClass: 'A' },
    { designation: 'θ Leo', name: 'Chertan',   ra: 11.2374, dec: 15.4296,  magnitude: 3.34, spectralClass: 'A' },
    { designation: 'μ Leo', name: 'Rasalas',   ra: 9.8793,  dec: 26.0068,  magnitude: 3.88, spectralClass: 'K' },
  ],
  edges: [
    { from: 8, to: 4 }, // Rasalas → Algenubi (top of the Sickle)
    { from: 4, to: 5 }, // Algenubi → Adhafera
    { from: 5, to: 2 }, // Adhafera → Algieba
    { from: 2, to: 6 }, // Algieba → η
    { from: 6, to: 0 }, // η → Regulus (completing the Sickle)
    { from: 0, to: 7 }, // Regulus → Chertan
    { from: 7, to: 3 }, // Chertan → Zosma (the back)
    { from: 3, to: 1 }, // Zosma → Denebola (the tail)
  ],
  centerRa: 10.7,
  centerDec: 18.0,
  mythology: 'Leo represents the Nemean Lion slain by Heracles as the first of his twelve labors. The lion\'s hide was impervious to weapons, so Heracles had to strangle it. Zeus placed the lion among the stars to honor the contest. The "Sickle" asterism traces the lion\'s head and mane.',
  navigationUse: 'Regulus sits almost exactly on the ecliptic and is one of the four Royal Stars of Persia used for navigation since antiquity. At magnitude 1.35 and declination +12°, it is an excellent latitude reference for tropical passages. Denebola at the tail helps confirm orientation.',
  bestSeason: 'March–May',
  hemisphere: 'both',
};

// 10. CASSIOPEIA — Boat Systems & Maintenance (The Queen)
const CASSIOPEIA: ConstellationData = {
  iauCode: 'Cas',
  name: 'Cassiopeia',
  genitive: 'Cassiopeiae',
  topicSlug: 'engines-and-electrical',
  stars: [
    { designation: 'α Cas', name: 'Schedar',  ra: 0.6753,  dec: 56.5373, magnitude: 2.23, spectralClass: 'K' },
    { designation: 'β Cas', name: 'Caph',     ra: 0.1526,  dec: 59.1497, magnitude: 2.27, spectralClass: 'F' },
    { designation: 'γ Cas', name: 'Navi',     ra: 0.9453,  dec: 60.7168, magnitude: 2.47, spectralClass: 'B' },
    { designation: 'δ Cas', name: 'Ruchbah',  ra: 1.4305,  dec: 60.2353, magnitude: 2.68, spectralClass: 'A' },
    { designation: 'ε Cas', name: 'Segin',    ra: 1.9065,  dec: 63.6701, magnitude: 3.37, spectralClass: 'B' },
  ],
  edges: [
    { from: 1, to: 0 }, // Caph → Schedar
    { from: 0, to: 2 }, // Schedar → Navi
    { from: 2, to: 3 }, // Navi → Ruchbah
    { from: 3, to: 4 }, // Ruchbah → Segin
  ],
  centerRa: 1.0,
  centerDec: 60.0,
  mythology: 'Cassiopeia was a queen of Ethiopia in Greek mythology, punished for her vanity by being chained to a throne and placed in the sky where she spends half the year upside-down. Her distinctive W (or M) shape makes her one of the easiest constellations to identify.',
  navigationUse: 'Like Ursa Major, Cassiopeia is circumpolar from northern latitudes and never sets. When the Big Dipper is low on the horizon and hard to see, Cassiopeia is high — the two serve as complementary Polaris-finders. A line through the middle of the W points roughly toward Polaris.',
  bestSeason: 'Year-round (circumpolar from mid-northern latitudes)',
  hemisphere: 'northern',
};

// 11. SCORPIUS — History of Sail (The Scorpion)
const SCORPIUS: ConstellationData = {
  iauCode: 'Sco',
  name: 'Scorpius',
  genitive: 'Scorpii',
  topicSlug: 'age-of-sail',
  stars: [
    { designation: 'α Sco', name: 'Antares',   ra: 16.4901, dec: -26.4320, magnitude: 0.96, spectralClass: 'M' },
    { designation: 'λ Sco', name: 'Shaula',    ra: 17.5601, dec: -37.1038, magnitude: 1.63, spectralClass: 'B' },
    { designation: 'θ Sco', name: 'Sargas',    ra: 17.6215, dec: -42.9976, magnitude: 1.87, spectralClass: 'F' },
    { designation: 'δ Sco', name: 'Dschubba',  ra: 16.0055, dec: -22.6217, magnitude: 2.32, spectralClass: 'B' },
    { designation: 'ε Sco', name: 'Larawag',   ra: 16.8362, dec: -34.2926, magnitude: 2.29, spectralClass: 'K' },
    { designation: 'κ Sco', name: null,         ra: 17.7083, dec: -39.0300, magnitude: 2.39, spectralClass: 'B' },
    { designation: 'β¹ Sco', name: 'Acrab',    ra: 16.0912, dec: -19.8054, magnitude: 2.62, spectralClass: 'B' },
    { designation: 'υ Sco', name: 'Lesath',    ra: 17.5307, dec: -37.2958, magnitude: 2.69, spectralClass: 'B' },
    { designation: 'τ Sco', name: null,         ra: 16.5981, dec: -28.2160, magnitude: 2.82, spectralClass: 'B' },
    { designation: 'σ Sco', name: 'Alniyat',   ra: 16.3530, dec: -25.5928, magnitude: 2.88, spectralClass: 'B' },
    { designation: 'μ¹ Sco', name: null,        ra: 16.8645, dec: -38.0474, magnitude: 3.04, spectralClass: 'B' },
    { designation: 'ζ² Sco', name: null,        ra: 16.8980, dec: -42.3618, magnitude: 3.62, spectralClass: 'K' },
    { designation: 'η Sco', name: null,         ra: 17.2025, dec: -43.2393, magnitude: 3.33, spectralClass: 'F' },
  ],
  edges: [
    { from: 6, to: 3 }, // Acrab → Dschubba (head)
    { from: 3, to: 9 }, // Dschubba → Alniyat
    { from: 9, to: 0 }, // Alniyat → Antares (heart)
    { from: 0, to: 8 }, // Antares → τ
    { from: 8, to: 4 }, // τ → Larawag
    { from: 4, to: 10 }, // Larawag → μ¹
    { from: 10, to: 11 }, // μ¹ → ζ²
    { from: 11, to: 12 }, // ζ² → η
    { from: 12, to: 2 }, // η → Sargas (tail curve)
    { from: 2, to: 5 }, // Sargas → κ
    { from: 5, to: 7 }, // κ → Lesath
    { from: 7, to: 1 }, // Lesath → Shaula (stinger)
  ],
  centerRa: 16.9,
  centerDec: -32.0,
  mythology: 'Scorpius is one of the oldest recognized constellations, appearing in Babylonian star catalogs from 3000 BCE. In Greek mythology, the scorpion was sent by Gaia to slay the boastful hunter Orion — which is why the two constellations are placed on opposite sides of the sky and never appear together.',
  navigationUse: 'Antares, the fiery red "heart of the scorpion," is a first-magnitude star near declination -26° that ancient mariners used as a reference for tropical latitudes. The long sweeping tail of Scorpius traces along the Milky Way, helping navigators orient the galactic plane.',
  bestSeason: 'June–August',
  hemisphere: 'southern',
};

// 12. PUPPIS — Iconic Boats & Classes (The Stern)
const PUPPIS: ConstellationData = {
  iauCode: 'Pup',
  name: 'Puppis',
  genitive: 'Puppis',
  topicSlug: 'keel-and-rudder',
  stars: [
    { designation: 'ζ Pup', name: 'Naos',       ra: 8.0596,  dec: -40.0033, magnitude: 2.25, spectralClass: 'O' },
    { designation: 'π Pup', name: 'Ahadi',      ra: 7.2858,  dec: -37.0975, magnitude: 2.70, spectralClass: 'K' },
    { designation: 'ρ Pup', name: 'Tureis',     ra: 8.1257,  dec: -24.3045, magnitude: 2.81, spectralClass: 'F' },
    { designation: 'τ Pup', name: null,          ra: 6.8323,  dec: -50.6145, magnitude: 2.93, spectralClass: 'K' },
    { designation: 'ν Pup', name: null,          ra: 6.6290,  dec: -43.1958, magnitude: 3.17, spectralClass: 'B' },
    { designation: 'σ Pup', name: null,          ra: 7.4865,  dec: -43.3019, magnitude: 3.25, spectralClass: 'K' },
    { designation: 'ξ Pup', name: 'Asmidiske',  ra: 7.8214,  dec: -24.8601, magnitude: 3.34, spectralClass: 'G' },
    { designation: 'L² Pup', name: null,         ra: 7.1386,  dec: -44.6398, magnitude: 3.37, spectralClass: 'M' },
  ],
  edges: [
    { from: 3, to: 4 }, // τ → ν
    { from: 4, to: 7 }, // ν → L²
    { from: 7, to: 5 }, // L² → σ
    { from: 5, to: 1 }, // σ → Ahadi
    { from: 1, to: 0 }, // Ahadi → Naos
    { from: 0, to: 6 }, // Naos → Asmidiske
    { from: 6, to: 2 }, // Asmidiske → Tureis
  ],
  centerRa: 7.5,
  centerDec: -37.0,
  mythology: 'Puppis is the stern (poop deck) of the great ship Argo Navis. When Lacaille divided Argo into three constellations in 1763, Puppis retained the original Greek letter designations — which is why it has no α or β star (those went to Carina). The ship carried the Argonauts on their quest for the Golden Fleece.',
  navigationUse: 'Naos (ζ Puppis) is one of the hottest and most luminous naked-eye stars, a brilliant blue supergiant at declination -40°. Southern-hemisphere sailors use Puppis alongside Vela and Carina to trace the old ship Argo along the Milky Way — a reliable south-southeast pointer.',
  bestSeason: 'January–March',
  hemisphere: 'southern',
};

// 13. CENTAURUS — Geography of Sailing
const CENTAURUS: ConstellationData = {
  iauCode: 'Cen',
  name: 'Centaurus',
  genitive: 'Centauri',
  topicSlug: 'cruising-grounds',
  stars: [
    { designation: 'α Cen', name: 'Rigil Kentaurus', ra: 14.6600, dec: -60.8354, magnitude: -0.27, spectralClass: 'G' },
    { designation: 'β Cen', name: 'Hadar',           ra: 14.0637, dec: -60.3730, magnitude: 0.61,  spectralClass: 'B' },
    { designation: 'θ Cen', name: 'Menkent',         ra: 14.1114, dec: -36.3700, magnitude: 2.06,  spectralClass: 'K' },
    { designation: 'γ Cen', name: null,               ra: 12.6920, dec: -48.9599, magnitude: 2.17,  spectralClass: 'A' },
    { designation: 'ε Cen', name: null,               ra: 13.6649, dec: -53.4664, magnitude: 2.30,  spectralClass: 'B' },
    { designation: 'η Cen', name: null,               ra: 14.5917, dec: -42.1578, magnitude: 2.31,  spectralClass: 'B' },
    { designation: 'ζ Cen', name: null,               ra: 13.9256, dec: -47.2884, magnitude: 2.55,  spectralClass: 'B' },
    { designation: 'δ Cen', name: null,               ra: 12.1393, dec: -50.7225, magnitude: 2.60,  spectralClass: 'B' },
    { designation: 'ι Cen', name: null,               ra: 13.3438, dec: -36.7122, magnitude: 2.75,  spectralClass: 'A' },
  ],
  edges: [
    { from: 0, to: 1 }, // Rigil Kentaurus → Hadar (the pointer pair for Crux)
    { from: 1, to: 4 }, // Hadar → ε
    { from: 4, to: 6 }, // ε → ζ
    { from: 6, to: 3 }, // ζ → γ
    { from: 3, to: 7 }, // γ → δ
    { from: 6, to: 5 }, // ζ → η (front legs)
    { from: 5, to: 2 }, // η → Menkent (head)
    { from: 2, to: 8 }, // Menkent → ι
  ],
  centerRa: 13.5,
  centerDec: -48.0,
  mythology: 'Centaurus represents Chiron, the wisest and most just of the centaurs in Greek mythology. Unlike the wild centaurs, Chiron was a teacher of heroes — Achilles, Jason, and Asclepius all studied under him. He was placed among the stars by Zeus after sacrificing his immortality to free Prometheus.',
  navigationUse: 'Alpha and Beta Centauri are called the "Southern Pointers" — a line through them leads to the Southern Cross. Rigil Kentaurus (α Cen) is the closest star system to the Sun at 4.37 light-years, and at magnitude -0.27 it is the third-brightest star in the sky — unmistakable for southern navigators.',
  bestSeason: 'April–June',
  hemisphere: 'southern',
};

// 14. LYRA — Culture & Literature (The Lyre)
const LYRA: ConstellationData = {
  iauCode: 'Lyr',
  name: 'Lyra',
  genitive: 'Lyrae',
  topicSlug: 'sailing-literature',
  stars: [
    { designation: 'α Lyr', name: 'Vega',     ra: 18.6156, dec: 38.7837, magnitude: 0.03, spectralClass: 'A' },
    { designation: 'γ Lyr', name: 'Sulafat',  ra: 18.9823, dec: 32.6896, magnitude: 3.24, spectralClass: 'B' },
    { designation: 'β Lyr', name: 'Sheliak',  ra: 18.8348, dec: 33.3627, magnitude: 3.45, spectralClass: 'B' },
    { designation: 'δ² Lyr', name: null,       ra: 18.9081, dec: 36.8986, magnitude: 4.22, spectralClass: 'M' },
    { designation: 'ζ¹ Lyr', name: null,       ra: 18.7464, dec: 37.6050, magnitude: 4.37, spectralClass: 'A' },
  ],
  edges: [
    { from: 0, to: 4 }, // Vega → ζ¹
    { from: 0, to: 3 }, // Vega → δ²
    { from: 4, to: 2 }, // ζ¹ → Sheliak
    { from: 3, to: 1 }, // δ² → Sulafat
    { from: 2, to: 1 }, // Sheliak → Sulafat (bottom of parallelogram)
  ],
  centerRa: 18.8,
  centerDec: 35.0,
  mythology: 'Lyra is the lyre of Orpheus, the legendary musician whose playing could charm beasts, coax trees to uproot and follow him, and even move the stones of the underworld. After his death the lyre was placed among the stars. Its brightest star Vega was the north pole star around 12,000 BCE and will be again around 13,700 CE.',
  navigationUse: 'Vega is the fifth-brightest star in the entire sky and a vertex of the Summer Triangle. For navigators, Vega at declination +39° is a key reference star in celestial navigation sight reduction tables. It passes through the zenith for observers near 39°N — roughly the latitude of Lisbon, Washington D.C., and Beijing.',
  bestSeason: 'June–September',
  hemisphere: 'northern',
};

// 15. GEMINI — Regulations & Certifications (The Twins)
const GEMINI: ConstellationData = {
  iauCode: 'Gem',
  name: 'Gemini',
  genitive: 'Geminorum',
  topicSlug: 'lights-and-shapes',
  stars: [
    { designation: 'β Gem', name: 'Pollux',    ra: 7.7553,  dec: 28.0262, magnitude: 1.14, spectralClass: 'K' },
    { designation: 'α Gem', name: 'Castor',    ra: 7.5767,  dec: 31.8883, magnitude: 1.58, spectralClass: 'A' },
    { designation: 'γ Gem', name: 'Alhena',    ra: 6.6285,  dec: 16.3993, magnitude: 1.93, spectralClass: 'A' },
    { designation: 'μ Gem', name: 'Tejat',     ra: 6.3831,  dec: 22.5137, magnitude: 2.88, spectralClass: 'M' },
    { designation: 'ε Gem', name: 'Mebsuta',   ra: 6.7323,  dec: 25.1312, magnitude: 2.98, spectralClass: 'G' },
    { designation: 'ξ Gem', name: 'Alzirr',    ra: 6.7546,  dec: 12.8957, magnitude: 3.36, spectralClass: 'F' },
    { designation: 'δ Gem', name: 'Wasat',     ra: 7.3356,  dec: 21.9824, magnitude: 3.53, spectralClass: 'F' },
    { designation: 'κ Gem', name: null,         ra: 7.7141,  dec: 24.3979, magnitude: 3.57, spectralClass: 'G' },
    { designation: 'η Gem', name: 'Propus',    ra: 6.2479,  dec: 22.5069, magnitude: 3.28, spectralClass: 'M' },
  ],
  edges: [
    { from: 1, to: 0 }, // Castor → Pollux (the twin heads)
    { from: 1, to: 7 }, // Castor → κ
    { from: 7, to: 6 }, // κ → Wasat
    { from: 6, to: 4 }, // Wasat → Mebsuta
    { from: 4, to: 3 }, // Mebsuta → Tejat
    { from: 3, to: 8 }, // Tejat → Propus
    { from: 0, to: 6 }, // Pollux → Wasat
    { from: 6, to: 2 }, // Wasat → Alhena
    { from: 2, to: 5 }, // Alhena → Alzirr
  ],
  centerRa: 7.1,
  centerDec: 23.0,
  mythology: 'Gemini represents the twins Castor and Pollux from Greek mythology — sons of Leda, one mortal and one divine. When Castor was killed, Pollux asked Zeus to let him share his immortality with his brother. They were placed together in the sky as the constellation, and became the patron saints of sailors.',
  navigationUse: 'Ancient sailors invoked Castor and Pollux for protection during storms — the electrical phenomenon "St. Elmo\'s Fire" on mastheads was believed to be their blessing. Pollux at declination +28° and Castor at +32° are excellent latitude references for mid-latitude ocean crossings.',
  bestSeason: 'January–March',
  hemisphere: 'northern',
};

// NEW CONSTELLATIONS (21 additional for topic-level mapping)

// 16. AQUILA — Wind & Physics (The Eagle)
const AQUILA: ConstellationData = {
  iauCode: 'Aql', name: 'Aquila', genitive: 'Aquilae', topicSlug: 'wind-and-physics',
  stars: [
    { designation: 'α Aql', name: 'Altair',   ra: 19.8464, dec: 8.8683,  magnitude: 0.77, spectralClass: 'A' },
    { designation: 'γ Aql', name: 'Tarazed',  ra: 19.7712, dec: 10.6133, magnitude: 2.72, spectralClass: 'K' },
    { designation: 'ζ Aql', name: null,        ra: 19.0903, dec: 13.8633, magnitude: 2.99, spectralClass: 'A' },
    { designation: 'θ Aql', name: null,        ra: 20.1888, dec: -0.8215, magnitude: 3.24, spectralClass: 'B' },
    { designation: 'δ Aql', name: null,        ra: 19.4257, dec: 3.1147,  magnitude: 3.36, spectralClass: 'F' },
    { designation: 'β Aql', name: 'Alshain',  ra: 19.9219, dec: 6.4068,  magnitude: 3.71, spectralClass: 'G' },
  ],
  edges: [
    { from: 1, to: 0 }, { from: 0, to: 5 }, { from: 4, to: 0 }, { from: 2, to: 4 }, { from: 5, to: 3 },
  ],
  centerRa: 19.7, centerDec: 6.0,
  mythology: 'Aquila is the eagle of Zeus that carried Ganymede to Olympus and retrieved Zeus\'s thunderbolts. Altair forms the Summer Triangle with Vega and Deneb.',
  navigationUse: 'Altair at declination +9° is one of the most-used celestial navigation stars — bright, easily identified in the Summer Triangle, and visible from both hemispheres.',
  bestSeason: 'July–October', hemisphere: 'both',
};

// 17. CORVUS — Nomenclature (The Crow)
const CORVUS: ConstellationData = {
  iauCode: 'Crv', name: 'Corvus', genitive: 'Corvi', topicSlug: 'nomenclature',
  stars: [
    { designation: 'γ Crv', name: 'Gienah',   ra: 12.2636, dec: -17.5419, magnitude: 2.59, spectralClass: 'B' },
    { designation: 'β Crv', name: 'Kraz',     ra: 12.5731, dec: -23.3968, magnitude: 2.65, spectralClass: 'G' },
    { designation: 'δ Crv', name: 'Algorab',  ra: 12.4978, dec: -16.5159, magnitude: 2.95, spectralClass: 'A' },
    { designation: 'ε Crv', name: 'Minkar',   ra: 12.1686, dec: -22.6197, magnitude: 3.02, spectralClass: 'K' },
  ],
  edges: [
    { from: 0, to: 2 }, { from: 2, to: 1 }, { from: 1, to: 3 }, { from: 3, to: 0 },
  ],
  centerRa: 12.4, centerDec: -20.0,
  mythology: 'Corvus the Crow was Apollo\'s sacred bird, sent to fetch water but delayed by greed. Apollo punished it with eternal thirst, placing it near the cup Crater but unable to reach it.',
  navigationUse: 'Corvus forms a distinctive small quadrilateral south of Virgo — easy to spot and useful as a stepping stone to find Spica.',
  bestSeason: 'April–June', hemisphere: 'both',
};

// 18. CARINA — Hull Types (The Keel)
const CARINA: ConstellationData = {
  iauCode: 'Car', name: 'Carina', genitive: 'Carinae', topicSlug: 'hull-types',
  stars: [
    { designation: 'α Car', name: 'Canopus',      ra: 6.3992,  dec: -52.6957, magnitude: -0.74, spectralClass: 'F' },
    { designation: 'β Car', name: 'Miaplacidus',  ra: 9.2200,  dec: -69.7172, magnitude: 1.68,  spectralClass: 'A' },
    { designation: 'ε Car', name: 'Avior',         ra: 8.3753,  dec: -59.5095, magnitude: 1.86,  spectralClass: 'K' },
    { designation: 'ι Car', name: 'Aspidiske',     ra: 9.2849,  dec: -59.2753, magnitude: 2.25,  spectralClass: 'F' },
    { designation: 'θ Car', name: null,             ra: 10.7160, dec: -64.3944, magnitude: 2.76,  spectralClass: 'B' },
    { designation: 'υ Car', name: null,             ra: 9.7847,  dec: -65.0722, magnitude: 2.97,  spectralClass: 'A' },
  ],
  edges: [
    { from: 0, to: 2 }, { from: 2, to: 3 }, { from: 3, to: 4 }, { from: 4, to: 5 }, { from: 5, to: 1 }, { from: 2, to: 1 },
  ],
  centerRa: 8.8, centerDec: -62.0,
  mythology: 'Carina is the keel of the Argo, the ship that carried Jason and the Argonauts. Canopus, its alpha star, is the second-brightest star in the entire night sky.',
  navigationUse: 'Canopus at declination -53° is one of the most important navigation stars for southern-hemisphere sailors — the brightest star after Sirius.',
  bestSeason: 'January–April', hemisphere: 'southern',
};

// 19. ERIDANUS — Anchoring (The River)
const ERIDANUS: ConstellationData = {
  iauCode: 'Eri', name: 'Eridanus', genitive: 'Eridani', topicSlug: 'anchoring',
  stars: [
    { designation: 'α Eri', name: 'Achernar',  ra: 1.6285, dec: -57.2367, magnitude: 0.46, spectralClass: 'B' },
    { designation: 'β Eri', name: 'Cursa',     ra: 5.1308, dec: -5.0863,  magnitude: 2.79, spectralClass: 'A' },
    { designation: 'θ Eri', name: 'Acamar',    ra: 2.9711, dec: -40.3047, magnitude: 2.88, spectralClass: 'A' },
    { designation: 'γ Eri', name: 'Zaurak',    ra: 3.9671, dec: -13.5086, magnitude: 2.95, spectralClass: 'M' },
    { designation: 'δ Eri', name: 'Rana',      ra: 3.7209, dec: -9.7633,  magnitude: 3.54, spectralClass: 'K' },
    { designation: 'ε Eri', name: null,         ra: 3.5489, dec: -9.4583,  magnitude: 3.73, spectralClass: 'K' },
    { designation: 'τ¹ Eri', name: null,        ra: 1.7329, dec: -18.5728, magnitude: 4.47, spectralClass: 'F' },
  ],
  edges: [
    { from: 1, to: 3 }, { from: 3, to: 4 }, { from: 4, to: 5 }, { from: 5, to: 2 }, { from: 2, to: 6 }, { from: 6, to: 0 },
  ],
  centerRa: 3.3, centerDec: -30.0,
  mythology: 'Eridanus represents a great celestial river — identified with the Nile, Euphrates, or the mythical river into which Phaethon fell after losing control of the Sun\'s chariot.',
  navigationUse: 'Achernar at declination -57° is the ninth-brightest star and a key southern navigation reference. Cursa near Rigel helps orient Orion\'s neighborhood.',
  bestSeason: 'November–February', hemisphere: 'both',
};

// 20. DELPHINUS — Docking (The Dolphin)
const DELPHINUS: ConstellationData = {
  iauCode: 'Del', name: 'Delphinus', genitive: 'Delphini', topicSlug: 'docking',
  stars: [
    { designation: 'β Del', name: 'Rotanev',   ra: 20.6258, dec: 14.5953, magnitude: 3.63, spectralClass: 'F' },
    { designation: 'α Del', name: 'Sualocin',  ra: 20.6605, dec: 15.9121, magnitude: 3.77, spectralClass: 'B' },
    { designation: 'γ Del', name: null,          ra: 20.7247, dec: 16.1243, magnitude: 3.87, spectralClass: 'K' },
    { designation: 'δ Del', name: null,          ra: 20.7237, dec: 15.0747, magnitude: 4.43, spectralClass: 'A' },
    { designation: 'ε Del', name: 'Aldulfin',   ra: 20.5536, dec: 11.3033, magnitude: 4.03, spectralClass: 'B' },
  ],
  edges: [
    { from: 1, to: 0 }, { from: 0, to: 3 }, { from: 3, to: 2 }, { from: 2, to: 1 }, { from: 4, to: 0 },
  ],
  centerRa: 20.65, centerDec: 14.0,
  mythology: 'Delphinus the Dolphin helped Poseidon find Amphitrite. Dolphins have guided sailors to safe harbor since antiquity.',
  navigationUse: 'A compact diamond-plus-tail shape east of the Summer Triangle. Its unique shape makes it easy to identify for confirmation of other star positions.',
  bestSeason: 'July–November', hemisphere: 'northern',
};

// 21. COLUMBA — Sail Trim (The Dove)
const COLUMBA: ConstellationData = {
  iauCode: 'Col', name: 'Columba', genitive: 'Columbae', topicSlug: 'sail-trim',
  stars: [
    { designation: 'α Col', name: 'Phact',  ra: 5.6607, dec: -34.0741, magnitude: 2.64, spectralClass: 'B' },
    { designation: 'β Col', name: 'Wazn',   ra: 5.8493, dec: -35.7683, magnitude: 3.12, spectralClass: 'K' },
    { designation: 'δ Col', name: null,       ra: 6.3686, dec: -33.4364, magnitude: 3.85, spectralClass: 'G' },
    { designation: 'ε Col', name: null,       ra: 5.5207, dec: -35.4706, magnitude: 3.87, spectralClass: 'K' },
    { designation: 'η Col', name: null,       ra: 5.9858, dec: -42.8153, magnitude: 3.96, spectralClass: 'K' },
  ],
  edges: [
    { from: 0, to: 1 }, { from: 0, to: 3 }, { from: 0, to: 2 }, { from: 1, to: 4 },
  ],
  centerRa: 5.9, centerDec: -36.0,
  mythology: 'Columba represents the dove that Noah sent from the Ark to find dry land, or the dove that guided the Argonauts through the Clashing Rocks.',
  navigationUse: 'Sits south of Orion. Phact at declination -34° serves as a southern-sky reference point.',
  bestSeason: 'January–March', hemisphere: 'southern',
};

// 22. PERSEUS — Buoyage & Lights (The Hero)
const PERSEUS: ConstellationData = {
  iauCode: 'Per', name: 'Perseus', genitive: 'Persei', topicSlug: 'buoyage',
  stars: [
    { designation: 'α Per', name: 'Mirfak',  ra: 3.4054, dec: 49.8612, magnitude: 1.79, spectralClass: 'F' },
    { designation: 'β Per', name: 'Algol',   ra: 3.1361, dec: 40.9556, magnitude: 2.12, spectralClass: 'B' },
    { designation: 'ζ Per', name: null,       ra: 3.9022, dec: 31.8836, magnitude: 2.85, spectralClass: 'B' },
    { designation: 'ε Per', name: 'Adid',    ra: 3.9641, dec: 40.0103, magnitude: 2.88, spectralClass: 'B' },
    { designation: 'γ Per', name: null,       ra: 3.0799, dec: 53.5064, magnitude: 2.93, spectralClass: 'G' },
    { designation: 'δ Per', name: null,       ra: 3.7153, dec: 47.7876, magnitude: 3.01, spectralClass: 'B' },
    { designation: 'ρ Per', name: null,       ra: 3.0862, dec: 38.8405, magnitude: 3.39, spectralClass: 'M' },
  ],
  edges: [
    { from: 4, to: 0 }, { from: 0, to: 5 }, { from: 5, to: 3 }, { from: 0, to: 1 }, { from: 1, to: 6 }, { from: 3, to: 2 },
  ],
  centerRa: 3.5, centerDec: 43.0,
  mythology: 'Perseus slew Medusa and rescued Andromeda. Algol, the "Demon Star," represents Medusa\'s winking eye — it dims regularly as its companion eclipses it.',
  navigationUse: 'Mirfak and the Perseus cluster sit between Cassiopeia and the Pleiades — useful autumn orientation markers.',
  bestSeason: 'October–February', hemisphere: 'northern',
};

// 23. CANIS MAJOR — Celestial Navigation (The Great Dog)
const CANIS_MAJOR: ConstellationData = {
  iauCode: 'CMa', name: 'Canis Major', genitive: 'Canis Majoris', topicSlug: 'celestial',
  stars: [
    { designation: 'α CMa', name: 'Sirius',   ra: 6.7525, dec: -16.7161, magnitude: -1.46, spectralClass: 'A' },
    { designation: 'ε CMa', name: 'Adhara',   ra: 6.9771, dec: -28.9721, magnitude: 1.50,  spectralClass: 'B' },
    { designation: 'δ CMa', name: 'Wezen',    ra: 7.1396, dec: -26.3933, magnitude: 1.84,  spectralClass: 'F' },
    { designation: 'β CMa', name: 'Mirzam',   ra: 6.3783, dec: -17.9558, magnitude: 1.98,  spectralClass: 'B' },
    { designation: 'η CMa', name: 'Aludra',   ra: 7.4016, dec: -29.3031, magnitude: 2.45,  spectralClass: 'B' },
    { designation: 'ζ CMa', name: 'Furud',    ra: 6.3385, dec: -30.0635, magnitude: 3.02,  spectralClass: 'B' },
  ],
  edges: [
    { from: 0, to: 3 }, { from: 0, to: 2 }, { from: 2, to: 1 }, { from: 1, to: 5 }, { from: 2, to: 4 },
  ],
  centerRa: 6.8, centerDec: -24.0,
  mythology: 'Canis Major is Orion\'s hunting dog. Sirius — the Dog Star — is the brightest star in the night sky at magnitude -1.46.',
  navigationUse: 'Sirius is the most important navigational star after Polaris. At declination -17°, visible worldwide. Orion\'s Belt points directly to it.',
  bestSeason: 'December–March', hemisphere: 'both',
};

// 24. AURIGA — Electronics (The Charioteer)
const AURIGA: ConstellationData = {
  iauCode: 'Aur', name: 'Auriga', genitive: 'Aurigae', topicSlug: 'electronics',
  stars: [
    { designation: 'α Aur', name: 'Capella',      ra: 5.2783, dec: 45.9980, magnitude: 0.08, spectralClass: 'G' },
    { designation: 'β Aur', name: 'Menkalinan',   ra: 5.9923, dec: 44.9474, magnitude: 1.90, spectralClass: 'A' },
    { designation: 'θ Aur', name: 'Mahasim',      ra: 5.9953, dec: 37.2127, magnitude: 2.62, spectralClass: 'A' },
    { designation: 'ι Aur', name: 'Hassaleh',     ra: 4.9497, dec: 33.1661, magnitude: 2.69, spectralClass: 'K' },
    { designation: 'ε Aur', name: 'Almaaz',       ra: 5.0320, dec: 43.8232, magnitude: 2.99, spectralClass: 'F' },
    { designation: 'η Aur', name: null,             ra: 5.1081, dec: 41.2346, magnitude: 3.17, spectralClass: 'B' },
  ],
  edges: [
    { from: 0, to: 1 }, { from: 1, to: 2 }, { from: 0, to: 4 }, { from: 4, to: 5 }, { from: 5, to: 3 }, { from: 3, to: 2 },
  ],
  centerRa: 5.5, centerDec: 42.0,
  mythology: 'Auriga the Charioteer holds Capella, the "little she-goat." May represent Erichthonius, inventor of the four-horse chariot — technology and innovation.',
  navigationUse: 'Capella is the sixth-brightest star and circumpolar from mid-northern latitudes. A reliable check star in celestial navigation.',
  bestSeason: 'November–March', hemisphere: 'northern',
};

// 25. HYDRA — Tropical Systems (The Water Serpent)
const HYDRA: ConstellationData = {
  iauCode: 'Hya', name: 'Hydra', genitive: 'Hydrae', topicSlug: 'tropical-systems',
  stars: [
    { designation: 'α Hya', name: 'Alphard',  ra: 9.4598,  dec: -8.6586,  magnitude: 1.98, spectralClass: 'K' },
    { designation: 'γ Hya', name: null,         ra: 13.3153, dec: -23.1715, magnitude: 3.00, spectralClass: 'G' },
    { designation: 'ζ Hya', name: null,         ra: 8.9233,  dec: 5.9456,   magnitude: 3.11, spectralClass: 'G' },
    { designation: 'ν Hya', name: null,         ra: 10.8273, dec: -16.1936, magnitude: 3.11, spectralClass: 'K' },
    { designation: 'π Hya', name: null,         ra: 14.1064, dec: -26.6822, magnitude: 3.27, spectralClass: 'K' },
    { designation: 'ε Hya', name: 'Ashlesha', ra: 8.6279,  dec: 6.4186,   magnitude: 3.38, spectralClass: 'G' },
    { designation: 'δ Hya', name: null,         ra: 8.6275,  dec: 5.7039,   magnitude: 4.14, spectralClass: 'A' },
  ],
  edges: [
    { from: 5, to: 2 }, { from: 2, to: 0 }, { from: 0, to: 3 }, { from: 3, to: 1 }, { from: 1, to: 4 }, { from: 6, to: 5 },
  ],
  centerRa: 10.5, centerDec: -12.0,
  mythology: 'Hydra the water serpent is the largest constellation, stretching across a quarter of the sky. Heracles fought the Lernaean Hydra whose heads regrew when cut.',
  navigationUse: 'Alphard means "the solitary one" — alone in a starless region, easy to identify. At declination -9°, useful near the equator.',
  bestSeason: 'February–June', hemisphere: 'both',
};

// 26. PEGASUS — Weather Routing (The Winged Horse)
const PEGASUS: ConstellationData = {
  iauCode: 'Peg', name: 'Pegasus', genitive: 'Pegasi', topicSlug: 'routing',
  stars: [
    { designation: 'ε Peg', name: 'Enif',    ra: 21.7364, dec: 9.8750,  magnitude: 2.39, spectralClass: 'K' },
    { designation: 'β Peg', name: 'Scheat',  ra: 23.0629, dec: 28.0828, magnitude: 2.42, spectralClass: 'M' },
    { designation: 'α Peg', name: 'Markab',  ra: 23.0793, dec: 15.2053, magnitude: 2.49, spectralClass: 'B' },
    { designation: 'γ Peg', name: 'Algenib', ra: 0.2205,  dec: 15.1836, magnitude: 2.83, spectralClass: 'B' },
    { designation: 'η Peg', name: 'Matar',   ra: 22.7170, dec: 30.2213, magnitude: 2.94, spectralClass: 'G' },
    { designation: 'μ Peg', name: null,        ra: 22.8333, dec: 24.6017, magnitude: 3.48, spectralClass: 'G' },
  ],
  edges: [
    { from: 2, to: 1 }, { from: 2, to: 0 }, { from: 1, to: 4 }, { from: 4, to: 5 },
  ],
  centerRa: 22.5, centerDec: 20.0,
  mythology: 'Pegasus the winged horse sprang from Medusa\'s blood. The Great Square of Pegasus is one of autumn\'s most recognizable asterisms.',
  navigationUse: 'Navigators count stars inside the Great Square to estimate sky transparency — a key weather routing skill.',
  bestSeason: 'September–December', hemisphere: 'northern',
};

// 27. CORONA BOREALIS — Emergency Gear (The Northern Crown)
const CORONA_BOREALIS: ConstellationData = {
  iauCode: 'CrB', name: 'Corona Borealis', genitive: 'Coronae Borealis', topicSlug: 'emergency-gear',
  stars: [
    { designation: 'α CrB', name: 'Alphecca',  ra: 15.5783, dec: 26.7147, magnitude: 2.23, spectralClass: 'A' },
    { designation: 'β CrB', name: 'Nusakan',   ra: 15.4633, dec: 29.1057, magnitude: 3.68, spectralClass: 'F' },
    { designation: 'γ CrB', name: null,          ra: 15.7127, dec: 26.2956, magnitude: 3.84, spectralClass: 'B' },
    { designation: 'δ CrB', name: null,          ra: 15.8268, dec: 26.0686, magnitude: 4.59, spectralClass: 'G' },
    { designation: 'ε CrB', name: null,          ra: 15.9600, dec: 26.8779, magnitude: 4.15, spectralClass: 'K' },
    { designation: 'θ CrB', name: null,          ra: 15.5488, dec: 31.3592, magnitude: 4.14, spectralClass: 'B' },
    { designation: 'ι CrB', name: null,          ra: 16.0240, dec: 29.8511, magnitude: 4.99, spectralClass: 'A' },
  ],
  edges: [
    { from: 5, to: 1 }, { from: 1, to: 0 }, { from: 0, to: 2 }, { from: 2, to: 3 }, { from: 3, to: 4 }, { from: 4, to: 6 },
  ],
  centerRa: 15.7, centerDec: 28.0,
  mythology: 'The crown given by Dionysus to Ariadne after Theseus abandoned her. The protective circle connects to a mariner\'s last line of defense.',
  navigationUse: 'A distinctive semicircle between Boötes and Hercules. Alphecca at declination +27° provides a useful mid-latitude reference.',
  bestSeason: 'May–August', hemisphere: 'northern',
};

// 28. ARIES — Provisioning & Watches (The Ram)
const ARIES: ConstellationData = {
  iauCode: 'Ari', name: 'Aries', genitive: 'Arietis', topicSlug: 'provisioning',
  stars: [
    { designation: 'α Ari', name: 'Hamal',      ra: 2.1198, dec: 23.4624, magnitude: 2.00, spectralClass: 'K' },
    { designation: 'β Ari', name: 'Sheratan',   ra: 1.9107, dec: 20.8082, magnitude: 2.64, spectralClass: 'A' },
    { designation: 'γ¹ Ari', name: 'Mesarthim', ra: 1.8918, dec: 19.2938, magnitude: 3.88, spectralClass: 'B' },
    { designation: '41 Ari', name: null,          ra: 2.8314, dec: 27.2607, magnitude: 3.63, spectralClass: 'B' },
  ],
  edges: [
    { from: 2, to: 1 }, { from: 1, to: 0 }, { from: 0, to: 3 },
  ],
  centerRa: 2.2, centerDec: 22.0,
  mythology: 'Aries is the golden ram whose fleece was the prize sought by Jason and the Argonauts. The ram carried Phrixus to safety across the sea.',
  navigationUse: 'Hamal at declination +23° sits near the March equinox point. A useful northern reference star in autumn.',
  bestSeason: 'October–January', hemisphere: 'northern',
};

// 29. SAGITTARIUS — Great Races (The Archer)
const SAGITTARIUS: ConstellationData = {
  iauCode: 'Sgr', name: 'Sagittarius', genitive: 'Sagittarii', topicSlug: 'great-races',
  stars: [
    { designation: 'ε Sgr', name: 'Kaus Australis', ra: 18.4029, dec: -34.3844, magnitude: 1.85, spectralClass: 'B' },
    { designation: 'σ Sgr', name: 'Nunki',          ra: 18.9211, dec: -26.2967, magnitude: 2.02, spectralClass: 'B' },
    { designation: 'ζ Sgr', name: 'Ascella',        ra: 19.0431, dec: -29.8800, magnitude: 2.59, spectralClass: 'A' },
    { designation: 'δ Sgr', name: 'Kaus Media',     ra: 18.3497, dec: -29.8281, magnitude: 2.70, spectralClass: 'K' },
    { designation: 'λ Sgr', name: 'Kaus Borealis',  ra: 18.4668, dec: -25.4217, magnitude: 2.81, spectralClass: 'K' },
    { designation: 'φ Sgr', name: null,               ra: 18.7610, dec: -26.9908, magnitude: 3.17, spectralClass: 'B' },
    { designation: 'τ Sgr', name: null,               ra: 19.1153, dec: -27.6703, magnitude: 3.32, spectralClass: 'K' },
    { designation: 'γ² Sgr', name: 'Alnasl',        ra: 18.0962, dec: -30.4240, magnitude: 2.99, spectralClass: 'K' },
  ],
  edges: [
    { from: 7, to: 3 }, { from: 3, to: 0 }, { from: 3, to: 4 }, { from: 4, to: 5 }, { from: 5, to: 1 }, { from: 1, to: 2 }, { from: 2, to: 6 },
  ],
  centerRa: 18.7, centerDec: -28.0,
  mythology: 'Sagittarius the Archer aims at Scorpius. The constellation contains the galactic center. Its "Teapot" asterism is one of summer\'s most recognizable patterns.',
  navigationUse: 'Nunki and Kaus Australis bracket the Milky Way\'s densest region. For southern-latitude sailors, the Teapot is a key summer marker.',
  bestSeason: 'June–September', hemisphere: 'both',
};

// 30. BOÖTES — Rigging Care (The Herdsman)
const BOOTES: ConstellationData = {
  iauCode: 'Boo', name: 'Boötes', genitive: 'Boötis', topicSlug: 'rigging-care',
  stars: [
    { designation: 'α Boo', name: 'Arcturus',  ra: 14.2611, dec: 19.1824, magnitude: -0.05, spectralClass: 'K' },
    { designation: 'ε Boo', name: 'Izar',      ra: 14.7497, dec: 27.0742, magnitude: 2.37,  spectralClass: 'K' },
    { designation: 'η Boo', name: 'Muphrid',   ra: 13.9117, dec: 18.3977, magnitude: 2.68,  spectralClass: 'G' },
    { designation: 'γ Boo', name: 'Seginus',   ra: 14.5344, dec: 38.3083, magnitude: 3.03,  spectralClass: 'A' },
    { designation: 'δ Boo', name: null,          ra: 15.2583, dec: 33.3149, magnitude: 3.47,  spectralClass: 'G' },
    { designation: 'β Boo', name: 'Nekkar',    ra: 15.0326, dec: 40.3906, magnitude: 3.50,  spectralClass: 'G' },
    { designation: 'ρ Boo', name: null,          ra: 14.5306, dec: 30.3714, magnitude: 3.58,  spectralClass: 'K' },
  ],
  edges: [
    { from: 0, to: 2 }, { from: 0, to: 1 }, { from: 1, to: 4 }, { from: 4, to: 5 }, { from: 5, to: 3 }, { from: 3, to: 6 }, { from: 6, to: 1 },
  ],
  centerRa: 14.6, centerDec: 30.0,
  mythology: 'Boötes the Herdsman drives the Great Bear around the pole. Arcturus — "bear watcher" — is the brightest star in the northern celestial hemisphere.',
  navigationUse: '"Arc to Arcturus": follow the Big Dipper\'s handle arc to Arcturus. The most famous star-hopping trick after the Polaris pointers.',
  bestSeason: 'April–August', hemisphere: 'northern',
};

// 31. ANDROMEDA — Modern Voyagers
const ANDROMEDA: ConstellationData = {
  iauCode: 'And', name: 'Andromeda', genitive: 'Andromedae', topicSlug: 'modern-voyagers',
  stars: [
    { designation: 'α And', name: 'Alpheratz', ra: 0.1398, dec: 29.0905, magnitude: 2.06, spectralClass: 'B' },
    { designation: 'β And', name: 'Mirach',    ra: 1.1625, dec: 35.6206, magnitude: 2.05, spectralClass: 'M' },
    { designation: 'γ And', name: 'Almach',    ra: 2.0650, dec: 42.3297, magnitude: 2.17, spectralClass: 'K' },
    { designation: 'δ And', name: null,          ra: 0.6558, dec: 30.8608, magnitude: 3.27, spectralClass: 'K' },
    { designation: 'μ And', name: null,          ra: 0.9456, dec: 38.4993, magnitude: 3.87, spectralClass: 'A' },
    { designation: '51 And', name: null,         ra: 1.6313, dec: 48.6281, magnitude: 3.57, spectralClass: 'K' },
  ],
  edges: [
    { from: 0, to: 3 }, { from: 3, to: 1 }, { from: 1, to: 4 }, { from: 1, to: 2 }, { from: 2, to: 5 },
  ],
  centerRa: 1.0, centerDec: 37.0,
  mythology: 'Andromeda was chained to a rock as sacrifice to a sea monster, rescued by Perseus. The Andromeda Galaxy (M31) is the most distant naked-eye object at 2.5 million light-years.',
  navigationUse: 'Alpheratz connects to the Great Square of Pegasus. The Andromeda chain extends northeast, helping orient the autumn sky.',
  bestSeason: 'September–January', hemisphere: 'northern',
};

// 32. LUPUS — Dinghies & Keelboats (The Wolf)
const LUPUS: ConstellationData = {
  iauCode: 'Lup', name: 'Lupus', genitive: 'Lupi', topicSlug: 'dinghies-and-keelboats',
  stars: [
    { designation: 'α Lup', name: null, ra: 14.6989, dec: -47.3878, magnitude: 2.30, spectralClass: 'B' },
    { designation: 'β Lup', name: null, ra: 14.9758, dec: -43.1340, magnitude: 2.68, spectralClass: 'B' },
    { designation: 'γ Lup', name: null, ra: 15.5853, dec: -41.1667, magnitude: 2.78, spectralClass: 'B' },
    { designation: 'δ Lup', name: null, ra: 15.3556, dec: -40.6475, magnitude: 3.22, spectralClass: 'B' },
    { designation: 'ε Lup', name: null, ra: 15.3780, dec: -44.6895, magnitude: 3.37, spectralClass: 'B' },
    { designation: 'ζ Lup', name: null, ra: 15.2053, dec: -52.0992, magnitude: 3.41, spectralClass: 'G' },
    { designation: 'η Lup', name: null, ra: 16.0019, dec: -38.3969, magnitude: 3.41, spectralClass: 'B' },
    { designation: 'κ¹ Lup', name: null, ra: 15.1989, dec: -48.7378, magnitude: 3.72, spectralClass: 'B' },
  ],
  edges: [
    { from: 0, to: 1 }, { from: 1, to: 2 }, { from: 2, to: 6 }, { from: 2, to: 3 }, { from: 3, to: 4 }, { from: 4, to: 0 }, { from: 4, to: 5 }, { from: 5, to: 7 },
  ],
  centerRa: 15.2, centerDec: -44.0,
  mythology: 'Lupus the Wolf was impaled on a spear by Centaurus as an offering at the Altar (Ara). The wolf embodies the agile, competitive spirit of dinghy racing.',
  navigationUse: 'Lies south of Libra in the Milky Way. Its bright blue stars are distinctive against the dense star fields.',
  bestSeason: 'May–July', hemisphere: 'southern',
};

// 33. CAPRICORNUS — Famous Passages (The Sea-Goat)
const CAPRICORNUS: ConstellationData = {
  iauCode: 'Cap', name: 'Capricornus', genitive: 'Capricorni', topicSlug: 'famous-passages',
  stars: [
    { designation: 'δ Cap', name: 'Deneb Algedi', ra: 21.7840, dec: -16.1272, magnitude: 2.87, spectralClass: 'A' },
    { designation: 'β Cap', name: 'Dabih',         ra: 20.3504, dec: -14.7814, magnitude: 3.08, spectralClass: 'F' },
    { designation: 'α² Cap', name: 'Algedi',      ra: 20.2940, dec: -12.5082, magnitude: 3.57, spectralClass: 'G' },
    { designation: 'γ Cap', name: 'Nashira',       ra: 21.6681, dec: -16.6622, magnitude: 3.68, spectralClass: 'F' },
    { designation: 'ζ Cap', name: null,              ra: 21.4446, dec: -22.4114, magnitude: 3.74, spectralClass: 'G' },
    { designation: 'ω Cap', name: null,              ra: 20.8634, dec: -26.9190, magnitude: 4.11, spectralClass: 'M' },
  ],
  edges: [
    { from: 2, to: 1 }, { from: 1, to: 5 }, { from: 5, to: 4 }, { from: 4, to: 3 }, { from: 3, to: 0 }, { from: 0, to: 2 },
  ],
  centerRa: 21.0, centerDec: -18.0,
  mythology: 'Capricornus the Sea-Goat is half goat, half fish — Pan dove into the Nile to escape Typhon. The sea-goat embodies the dual nature of ocean passages.',
  navigationUse: 'Lies on the ecliptic. Deneb Algedi at declination -16° provides a tropical-latitude reference.',
  bestSeason: 'August–October', hemisphere: 'both',
};

// 34. TAURUS — Modern Media (The Bull)
const TAURUS: ConstellationData = {
  iauCode: 'Tau', name: 'Taurus', genitive: 'Tauri', topicSlug: 'modern-media',
  stars: [
    { designation: 'α Tau', name: 'Aldebaran', ra: 4.5987, dec: 16.5093, magnitude: 0.85, spectralClass: 'K' },
    { designation: 'β Tau', name: 'Elnath',    ra: 5.4382, dec: 28.6074, magnitude: 1.65, spectralClass: 'B' },
    { designation: 'η Tau', name: 'Alcyone',   ra: 3.7914, dec: 24.1052, magnitude: 2.87, spectralClass: 'B' },
    { designation: 'ζ Tau', name: null,          ra: 5.6275, dec: 21.1425, magnitude: 3.00, spectralClass: 'B' },
    { designation: 'θ² Tau', name: 'Chamukuy', ra: 4.4769, dec: 15.8706, magnitude: 3.40, spectralClass: 'A' },
    { designation: 'λ Tau', name: null,          ra: 4.0112, dec: 12.4903, magnitude: 3.47, spectralClass: 'B' },
    { designation: 'ε Tau', name: 'Ain',       ra: 4.4769, dec: 19.1802, magnitude: 3.54, spectralClass: 'K' },
    { designation: 'δ¹ Tau', name: null,         ra: 4.3822, dec: 17.5425, magnitude: 3.76, spectralClass: 'K' },
  ],
  edges: [
    { from: 0, to: 4 }, { from: 4, to: 7 }, { from: 7, to: 5 }, { from: 0, to: 6 }, { from: 6, to: 2 }, { from: 1, to: 3 }, { from: 3, to: 0 },
  ],
  centerRa: 4.7, centerDec: 19.0,
  mythology: 'Taurus the Bull was Zeus carrying Europa across the sea. The Hyades form the bull\'s face and the Pleiades ride its shoulder — one of the most photographed objects in astronomy.',
  navigationUse: 'Aldebaran is the 14th-brightest star and a primary celestial navigation reference. The Pleiades have guided sailors since the Phoenicians.',
  bestSeason: 'November–March', hemisphere: 'both',
};

// 35. VIRGO — Licensing & Certifications (The Maiden)
const VIRGO: ConstellationData = {
  iauCode: 'Vir', name: 'Virgo', genitive: 'Virginis', topicSlug: 'licensing-and-certifications',
  stars: [
    { designation: 'α Vir', name: 'Spica',         ra: 13.4199, dec: -11.1614, magnitude: 0.97, spectralClass: 'B' },
    { designation: 'γ Vir', name: 'Porrima',       ra: 12.6944, dec: -1.4494,  magnitude: 2.74, spectralClass: 'F' },
    { designation: 'ε Vir', name: 'Vindemiatrix',  ra: 13.0363, dec: 10.9592,  magnitude: 2.83, spectralClass: 'G' },
    { designation: 'ζ Vir', name: 'Heze',          ra: 13.5783, dec: -0.5958,  magnitude: 3.37, spectralClass: 'A' },
    { designation: 'δ Vir', name: 'Minelauva',     ra: 12.9267, dec: 3.3975,   magnitude: 3.38, spectralClass: 'M' },
    { designation: 'β Vir', name: 'Zavijava',      ra: 11.8448, dec: 1.7647,   magnitude: 3.61, spectralClass: 'F' },
    { designation: 'η Vir', name: 'Zaniah',        ra: 12.3319, dec: -0.6668,  magnitude: 3.89, spectralClass: 'A' },
  ],
  edges: [
    { from: 0, to: 3 }, { from: 3, to: 1 }, { from: 1, to: 4 }, { from: 4, to: 2 }, { from: 1, to: 6 }, { from: 6, to: 5 },
  ],
  centerRa: 13.0, centerDec: 0.0,
  mythology: 'Virgo represents Astraea, goddess of justice, or Demeter. She holds Spica — a sheaf of wheat. Virgo\'s precision fits maritime licensing.',
  navigationUse: '"Speed on to Spica" from Arcturus. At declination -11°, Spica is visible globally and is one of the 57 navigational stars.',
  bestSeason: 'April–July', hemisphere: 'both',
};

// 36. ARA — Flag State & Insurance (The Altar)
const ARA: ConstellationData = {
  iauCode: 'Ara', name: 'Ara', genitive: 'Arae', topicSlug: 'flag-state-and-insurance',
  stars: [
    { designation: 'β Ara', name: null,   ra: 17.4217, dec: -55.5298, magnitude: 2.85, spectralClass: 'K' },
    { designation: 'α Ara', name: 'Choo', ra: 17.5307, dec: -49.8762, magnitude: 2.95, spectralClass: 'B' },
    { designation: 'ζ Ara', name: null,    ra: 16.9772, dec: -55.9901, magnitude: 3.13, spectralClass: 'K' },
    { designation: 'γ Ara', name: null,    ra: 17.4233, dec: -56.3776, magnitude: 3.34, spectralClass: 'B' },
    { designation: 'δ Ara', name: null,    ra: 17.5185, dec: -60.6836, magnitude: 3.62, spectralClass: 'B' },
    { designation: 'θ Ara', name: null,    ra: 18.1103, dec: -50.0914, magnitude: 3.66, spectralClass: 'B' },
  ],
  edges: [
    { from: 1, to: 0 }, { from: 0, to: 3 }, { from: 3, to: 2 }, { from: 0, to: 4 }, { from: 1, to: 5 },
  ],
  centerRa: 17.4, centerDec: -54.0,
  mythology: 'Ara the Altar is where the Olympian gods swore their oath before the battle against the Titans. Binding oaths connect to flag state registration and maritime law.',
  navigationUse: 'Lies in the Milky Way south of Scorpius. Visible only from tropical and southern latitudes.',
  bestSeason: 'June–August', hemisphere: 'southern',
};

// Master lookup

/** All constellation data indexed by topic slug for direct lookup (36 total). */
export const CONSTELLATION_MAP: Record<string, ConstellationData> = {
  // Fundamentals (pillar 1)
  'points-of-sail': URSA_MINOR,
  'wind-and-physics': AQUILA,
  'nomenclature': CORVUS,
  // Boat Anatomy (pillar 2)
  'hull-types': CARINA,
  'keel-and-rudder': PUPPIS,
  'rigs-and-sails': VELA,
  // Seamanship (pillar 3)
  'knots': ORION,
  'anchoring': ERIDANUS,
  'docking': DELPHINUS,
  'sail-trim': COLUMBA,
  // Navigation (pillar 4)
  'charts-and-piloting': URSA_MAJOR,
  'buoyage': PERSEUS,
  'celestial': CANIS_MAJOR,
  'electronics': AURIGA,
  // Weather (pillar 5)
  'synoptic': AQUARIUS,
  'tropical-systems': HYDRA,
  'routing': PEGASUS,
  // COLREGS (pillar 6)
  'give-way-and-stand-on': LIBRA,
  'lights-and-shapes': GEMINI,
  // Safety (pillar 7)
  'man-overboard': CRUX,
  'emergency-gear': CORONA_BOREALIS,
  // Passage-Making (pillar 8)
  'heavy-weather': CYGNUS,
  'provisioning': ARIES,
  // Racing (pillar 9)
  'rules-of-sailing': LEO,
  'great-races': SAGITTARIUS,
  // Boat Systems (pillar 10)
  'engines-and-electrical': CASSIOPEIA,
  'rigging-care': BOOTES,
  // History (pillar 11)
  'age-of-sail': SCORPIUS,
  'modern-voyagers': ANDROMEDA,
  // Iconic Boats (pillar 12)
  'dinghies-and-keelboats': LUPUS,
  // Geography (pillar 13)
  'cruising-grounds': CENTAURUS,
  'famous-passages': CAPRICORNUS,
  // Culture (pillar 14)
  'sailing-literature': LYRA,
  'modern-media': TAURUS,
  // Regulations (pillar 15)
  'licensing-and-certifications': VIRGO,
  'flag-state-and-insurance': ARA,
};

/** All constellations as an array for iteration. */
export const ALL_CONSTELLATIONS: ConstellationData[] = Object.values(CONSTELLATION_MAP);

/** Lookup by IAU code. */
export const CONSTELLATION_BY_IAU: Record<string, ConstellationData> = Object.fromEntries(
  ALL_CONSTELLATIONS.map((c) => [c.iauCode, c])
);

/**
 * Maps pillar slug → topic slugs that have constellations.
 * Used to filter/highlight constellation groups when a pillar chip is clicked.
 */
export const PILLAR_CONSTELLATIONS: Record<string, string[]> = {
  'fundamentals': ['points-of-sail', 'wind-and-physics', 'nomenclature'],
  'boat-anatomy': ['hull-types', 'keel-and-rudder', 'rigs-and-sails'],
  'seamanship': ['knots', 'anchoring', 'docking', 'sail-trim'],
  'navigation': ['charts-and-piloting', 'buoyage', 'celestial', 'electronics'],
  'weather': ['synoptic', 'tropical-systems', 'routing'],
  'colregs': ['give-way-and-stand-on', 'lights-and-shapes'],
  'safety': ['man-overboard', 'emergency-gear'],
  'passage-making': ['heavy-weather', 'provisioning'],
  'racing': ['rules-of-sailing', 'great-races'],
  'boat-systems': ['engines-and-electrical', 'rigging-care'],
  'history': ['age-of-sail', 'modern-voyagers'],
  'iconic-boats': ['dinghies-and-keelboats'],
  'geography': ['cruising-grounds', 'famous-passages'],
  'culture': ['sailing-literature', 'modern-media'],
  'regulations': ['licensing-and-certifications', 'flag-state-and-insurance'],
};
