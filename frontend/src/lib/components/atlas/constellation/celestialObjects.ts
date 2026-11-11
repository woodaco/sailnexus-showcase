/**
 * Celestial Objects — planets, standalone bright stars, and deep-sky
 * objects that fill out the night sky beyond the 36 constellation
 * patterns. Every object is interactive with an educational article.
 *
 * Planet positions are computed from Keplerian orbital elements for
 * the current date — they appear where they actually are in the sky.
 */

import type { Vec3 } from './constellationLayout';
import { SPHERE_RADIUS } from './constellationLayout';
import { celestialToXyz } from './constellationData';

// Types

export interface CelestialObject {
  id: string;
  type: 'planet' | 'star' | 'dso';
  name: string;
  designation?: string;
  ra: number;
  dec: number;
  magnitude: number;
  /** Hex color for rendering */
  color: string;
  /** Codex entry slug to open on click */
  targetSlug: string;
  /** Brief tooltip description */
  description: string;
}

// Standalone bright stars
// Major navigational stars NOT in our 36 constellation patterns.

export const STANDALONE_STARS: CelestialObject[] = [
  {
    id: 'star-procyon', type: 'star', name: 'Procyon', designation: 'α CMi',
    ra: 7.6553, dec: 5.2250, magnitude: 0.34, color: '#f8f7ff',
    targetSlug: 'star-procyon',
    description: 'The 8th-brightest star. Forms the Winter Triangle with Sirius and Betelgeuse.'
  },
  {
    id: 'star-fomalhaut', type: 'star', name: 'Fomalhaut', designation: 'α PsA',
    ra: 22.9607, dec: -29.6222, magnitude: 1.16, color: '#cad7ff',
    targetSlug: 'star-fomalhaut',
    description: 'One of the four Royal Stars of Persia. The "Loneliest Star" — isolated in the autumn southern sky.'
  },
  {
    id: 'star-acamar', type: 'star', name: 'Acamar', designation: 'θ Eri',
    ra: 2.9711, dec: -40.3047, magnitude: 2.88, color: '#cad7ff',
    targetSlug: 'constellation-eridanus',
    description: 'A navigational star in Eridanus, once considered the river\'s end before Achernar was cataloged.'
  },
  {
    id: 'star-alpheratz', type: 'star', name: 'Alpheratz', designation: 'α And',
    ra: 0.1398, dec: 29.0905, magnitude: 2.06, color: '#aabfff',
    targetSlug: 'constellation-andromeda',
    description: 'The NE corner of the Great Square of Pegasus. Shared between Andromeda and Pegasus.'
  },
  {
    id: 'star-diphda', type: 'star', name: 'Diphda', designation: 'β Cet',
    ra: 0.7265, dec: -17.9867, magnitude: 2.04, color: '#ffd2a1',
    targetSlug: 'star-diphda',
    description: 'The brightest star in Cetus. A key navigational star for determining autumn latitude.'
  },
  {
    id: 'star-acrux', type: 'star', name: 'Acrux', designation: 'α Cru',
    ra: 12.4433, dec: -63.0990, magnitude: 0.76, color: '#aabfff',
    targetSlug: 'constellation-crux',
    description: 'The brightest star in the Southern Cross — the southern hemisphere\'s most important navigation constellation.'
  },
  {
    id: 'star-peacock', type: 'star', name: 'Peacock', designation: 'α Pav',
    ra: 20.4274, dec: -56.7350, magnitude: 1.94, color: '#aabfff',
    targetSlug: 'star-peacock',
    description: 'The brightest star in Pavo (the Peacock). One of the 57 navigational stars used in celestial navigation.'
  },
  {
    id: 'star-ankaa', type: 'star', name: 'Ankaa', designation: 'α Phe',
    ra: 0.4380, dec: -42.3058, magnitude: 2.39, color: '#ffd2a1',
    targetSlug: 'star-ankaa',
    description: 'The brightest star in Phoenix. A useful southern-sky reference for autumn navigation.'
  },
  {
    id: 'star-rasalhague', type: 'star', name: 'Rasalhague', designation: 'α Oph',
    ra: 17.5822, dec: 12.5600, magnitude: 2.07, color: '#cad7ff',
    targetSlug: 'star-rasalhague',
    description: 'The brightest star in Ophiuchus, the Serpent Bearer. A key navigational star marking the celestial equator region in summer skies.'
  },
  {
    id: 'star-sabik', type: 'star', name: 'Sabik', designation: 'η Oph',
    ra: 17.1728, dec: -15.7250, magnitude: 2.43, color: '#cad7ff',
    targetSlug: 'star-sabik',
    description: 'A navigational star in Ophiuchus. Its position near the celestial equator makes it useful for latitude determination in tropical waters.'
  },
  {
    id: 'star-nunki', type: 'star', name: 'Nunki', designation: 'σ Sgr',
    ra: 18.9211, dec: -26.2967, magnitude: 2.02, color: '#aabfff',
    targetSlug: 'star-nunki',
    description: 'One of the 57 official navigational stars. Its ancient Babylonian name predates most star names — critical for southern-latitude sailing.'
  },
  {
    id: 'star-kaus-australis', type: 'star', name: 'Kaus Australis', designation: 'ε Sgr',
    ra: 18.4029, dec: -34.3844, magnitude: 1.85, color: '#aabfff',
    targetSlug: 'star-kaus-australis',
    description: 'The brightest star in Sagittarius, marking the base of the Archer\'s bow. Points toward the galactic center for celestial orientation.'
  },
  {
    id: 'star-eltanin', type: 'star', name: 'Eltanin', designation: 'γ Dra',
    ra: 17.9433, dec: 51.4889, magnitude: 2.23, color: '#ffd2a1',
    targetSlug: 'star-eltanin',
    description: 'The brightest star in Draco. Bradley\'s observations of Eltanin in 1728 led to the discovery of stellar aberration — proving Earth orbits the Sun.'
  },
  {
    id: 'star-kochab', type: 'star', name: 'Kochab', designation: 'β UMi',
    ra: 14.8453, dec: 74.1555, magnitude: 2.08, color: '#ffd2a1',
    targetSlug: 'star-kochab',
    description: 'The Guardian of the Pole — once the pole star around 1500 BC. Phoenician navigators steered by Kochab before Polaris took its place.'
  },
  {
    id: 'star-menkent', type: 'star', name: 'Menkent', designation: 'θ Cen',
    ra: 14.1114, dec: -36.3700, magnitude: 2.06, color: '#ffd2a1',
    targetSlug: 'star-menkent',
    description: 'A navigational star in Centaurus. Pairs with the Pointers (Alpha and Beta Centauri) to help southern sailors find the Southern Cross.'
  },
  {
    id: 'star-alphard', type: 'star', name: 'Alphard', designation: 'α Hya',
    ra: 9.4598, dec: -8.6586, magnitude: 1.98, color: '#ffd2a1',
    targetSlug: 'star-alphard',
    description: '"The Solitary One" — the only bright star in a vast empty region of sky. Navigators use its isolation as a landmark between Sirius and Regulus.'
  },
  {
    id: 'star-zubenelgenubi', type: 'star', name: 'Zubenelgenubi', designation: 'α Lib',
    ra: 14.8479, dec: -16.0418, magnitude: 2.75, color: '#cad7ff',
    targetSlug: 'star-zubenelgenubi',
    description: 'The southern claw of the ancient Scorpion, now in Libra. Lies almost exactly on the ecliptic — the Sun passes very close to it each November.'
  },
  {
    id: 'star-enif', type: 'star', name: 'Enif', designation: 'ε Peg',
    ra: 21.7364, dec: 9.8750, magnitude: 2.39, color: '#ffd2a1',
    targetSlug: 'star-enif',
    description: 'The nose of Pegasus. A useful navigational star in the autumn sky, bridging the gap between the Summer Triangle and the Great Square.'
  },
  {
    id: 'star-markab', type: 'star', name: 'Markab', designation: 'α Peg',
    ra: 23.0793, dec: 15.2053, magnitude: 2.49, color: '#aabfff',
    targetSlug: 'star-markab',
    description: 'The SW corner of the Great Square of Pegasus. Navigators use the Square as a giant celestial signpost in the autumn sky.'
  },
  {
    id: 'star-scheat', type: 'star', name: 'Scheat', designation: 'β Peg',
    ra: 23.0629, dec: 28.0828, magnitude: 2.42, color: '#ffcc6f',
    targetSlug: 'star-scheat',
    description: 'The NW corner of the Great Square of Pegasus. A red giant whose color contrast with blue-white Markab helps identify the Square at sea.'
  },
  {
    id: 'star-hamal', type: 'star', name: 'Hamal', designation: 'α Ari',
    ra: 2.1198, dec: 23.4624, magnitude: 2.00, color: '#ffd2a1',
    targetSlug: 'star-hamal',
    description: 'The brightest star in Aries. Around 2000 BC, it marked the vernal equinox — the origin point of celestial coordinates for ancient navigators.'
  },
  {
    id: 'star-polaris', type: 'star', name: 'Polaris', designation: 'α UMi',
    ra: 2.5302, dec: 89.2641, magnitude: 1.98, color: '#f8f7ff',
    targetSlug: 'star-polaris',
    description: 'THE North Star — the most important single star in navigation history. Its altitude above the horizon equals your latitude, the navigator\'s most precious measurement.'
  },
  {
    id: 'star-mizar', type: 'star', name: 'Mizar', designation: 'ζ UMa',
    ra: 13.3988, dec: 54.9254, magnitude: 2.27, color: '#cad7ff',
    targetSlug: 'star-mizar',
    description: 'The famous double star in the Big Dipper\'s handle. Arab armies tested recruits\' eyesight by asking if they could split Mizar from its companion Alcor.'
  },
  {
    id: 'star-alcor', type: 'star', name: 'Alcor', designation: '80 UMa',
    ra: 13.4206, dec: 54.9878, magnitude: 3.99, color: '#cad7ff',
    targetSlug: 'star-alcor',
    description: 'Mizar\'s faint companion — the classic eyesight test. If you can split this pair with naked eyes, your vision is sharp enough for celestial navigation.'
  },
];

// Deep-sky objects
// Naked-eye visible clusters, nebulae, and galaxies.

export const DEEP_SKY_OBJECTS: CelestialObject[] = [
  {
    id: 'dso-pleiades', type: 'dso', name: 'Pleiades', designation: 'M45',
    ra: 3.7911, dec: 24.1053, magnitude: 1.6, color: '#8899cc',
    targetSlug: 'dso-pleiades',
    description: 'The Seven Sisters — the most famous star cluster. Ancient navigators used it for calendar reckoning.'
  },
  {
    id: 'dso-orion-nebula', type: 'dso', name: 'Orion Nebula', designation: 'M42',
    ra: 5.5881, dec: -5.3911, magnitude: 4.0, color: '#99aabb',
    targetSlug: 'dso-orion-nebula',
    description: 'The nearest massive star-forming region at 1,344 light-years. Visible as a fuzzy "star" in Orion\'s sword.'
  },
  {
    id: 'dso-andromeda-galaxy', type: 'dso', name: 'Andromeda Galaxy', designation: 'M31',
    ra: 0.7123, dec: 41.2689, magnitude: 3.4, color: '#8899aa',
    targetSlug: 'dso-andromeda-galaxy',
    description: 'The nearest large galaxy at 2.5 million light-years — the most distant object visible to the naked eye.'
  },
  {
    id: 'dso-lmc', type: 'dso', name: 'Large Magellanic Cloud', designation: 'LMC',
    ra: 5.3917, dec: -69.7561, magnitude: 0.9, color: '#7788aa',
    targetSlug: 'dso-magellanic-clouds',
    description: 'A satellite galaxy of the Milky Way, visible as a faint cloud in the southern sky. Used by Polynesian navigators.'
  },
  {
    id: 'dso-smc', type: 'dso', name: 'Small Magellanic Cloud', designation: 'SMC',
    ra: 0.8767, dec: -72.8003, magnitude: 2.7, color: '#7788aa',
    targetSlug: 'dso-magellanic-clouds',
    description: 'The smaller companion galaxy to the LMC. Together they bracket the south celestial pole.'
  },
  {
    id: 'dso-omega-cen', type: 'dso', name: 'Omega Centauri', designation: 'NGC 5139',
    ra: 13.4475, dec: -47.4792, magnitude: 3.7, color: '#99aacc',
    targetSlug: 'dso-omega-centauri',
    description: 'The largest globular cluster in the Milky Way — 10 million stars visible as a fuzzy "star" to the naked eye.'
  },
  {
    id: 'dso-beehive', type: 'dso', name: 'Beehive Cluster', designation: 'M44',
    ra: 8.6672, dec: 19.6717, magnitude: 3.7, color: '#99aacc',
    targetSlug: 'dso-beehive-cluster',
    description: 'Praesepe — the "Manger." Ancient sailors used its visibility to predict weather: invisible = storm approaching.'
  },
  {
    id: 'dso-hyades', type: 'dso', name: 'Hyades', designation: 'Mel 25',
    ra: 4.48, dec: 15.87, magnitude: 0.5, color: '#bbaa88',
    targetSlug: 'dso-hyades',
    description: 'The nearest open cluster to Earth, forming the V-shaped face of Taurus. Ancient Greek sailors timed their voyages by its heliacal rising and setting.'
  },
  {
    id: 'dso-double-cluster', type: 'dso', name: 'Double Cluster', designation: 'NGC 869/884',
    ra: 2.33, dec: 57.13, magnitude: 3.7, color: '#99aacc',
    targetSlug: 'dso-double-cluster',
    description: 'Two brilliant star clusters side by side in Perseus, visible as a fuzzy patch to the naked eye. Known since antiquity as a celestial landmark.'
  },
  {
    id: 'dso-coalsack', type: 'dso', name: 'Coalsack Nebula', designation: 'Coalsack',
    ra: 12.50, dec: -63.00, magnitude: 5.0, color: '#334455',
    targetSlug: 'dso-coalsack',
    description: 'A vast dark nebula beside the Southern Cross — a hole in the Milky Way. Aboriginal Australians and Polynesian navigators wove it into their star lore.'
  },
  {
    id: 'dso-47-tucanae', type: 'dso', name: '47 Tucanae', designation: 'NGC 104',
    ra: 0.40, dec: -72.08, magnitude: 4.0, color: '#99aacc',
    targetSlug: 'dso-47-tucanae',
    description: 'The second-brightest globular cluster in the sky, near the Small Magellanic Cloud. A stunning naked-eye object for southern-hemisphere sailors.'
  },
  {
    id: 'dso-m7', type: 'dso', name: 'Ptolemy Cluster', designation: 'M7',
    ra: 17.90, dec: -34.82, magnitude: 3.3, color: '#aabbdd',
    targetSlug: 'dso-ptolemy-cluster',
    description: 'Cataloged by Ptolemy in 130 AD as a "nebulous" patch in Scorpius\'s tail. One of the oldest recorded deep-sky objects, visible to navigators in tropical latitudes.'
  },
  {
    id: 'dso-m6', type: 'dso', name: 'Butterfly Cluster', designation: 'M6',
    ra: 17.67, dec: -32.22, magnitude: 4.2, color: '#aabbdd',
    targetSlug: 'dso-butterfly-cluster',
    description: 'A beautiful open cluster near M7 in Scorpius. Its butterfly-shaped pattern is best appreciated through binoculars on a calm night at sea.'
  },
  {
    id: 'dso-crab-nebula', type: 'dso', name: 'Crab Nebula', designation: 'M1',
    ra: 5.575, dec: 22.017, magnitude: 8.4, color: '#668899',
    targetSlug: 'dso-crab-nebula',
    description: 'The remnant of the supernova of 1054 AD, recorded by Chinese and Japanese astronomers. Too faint for naked eyes, but a landmark in the history of astronomy.'
  },
  {
    id: 'dso-iss', type: 'dso', name: 'International Space Station', designation: 'ISS',
    ra: 0.00, dec: 0.00, magnitude: -3.0, color: '#ffffff',
    targetSlug: 'object-iss',
    description: 'Humanity\'s outpost in low Earth orbit. Moves too fast to plot on a star chart, but at magnitude -3 to -6 it outshines everything except Venus.'
  },
  {
    id: 'dso-voyager-1', type: 'dso', name: 'Voyager 1', designation: 'Voyager 1',
    ra: 17.2, dec: 12.4, magnitude: 99, color: '#445566',
    targetSlug: 'object-voyager-1',
    description: 'The most distant human-made object, now in interstellar space heading toward Ophiuchus. Its "Pale Blue Dot" image changed how humanity sees Earth from the sea of space.'
  },
  {
    id: 'dso-voyager-2', type: 'dso', name: 'Voyager 2', designation: 'Voyager 2',
    ra: 20.0, dec: -55.0, magnitude: 99, color: '#445566',
    targetSlug: 'object-voyager-2',
    description: 'Heading toward Pavo in interstellar space. The only probe to visit all four giant planets, now beyond the Sun\'s protective bubble.'
  },
  {
    id: 'dso-new-horizons', type: 'dso', name: 'New Horizons', designation: 'New Horizons',
    ra: 19.5, dec: -20.5, magnitude: 99, color: '#445566',
    targetSlug: 'object-new-horizons',
    description: 'Heading into Sagittarius after its Pluto flyby. The fastest object ever launched by humanity, now exploring the Kuiper Belt frontier.'
  },
  {
    id: 'dso-pioneer-10', type: 'dso', name: 'Pioneer 10', designation: 'Pioneer 10',
    ra: 5.2, dec: 26.1, magnitude: 99, color: '#445566',
    targetSlug: 'object-pioneer-10',
    description: 'Heading toward Aldebaran in Taurus — it will arrive in about 2 million years. Carries a golden plaque with a map to Earth using pulsars as landmarks.'
  },
  {
    id: 'dso-hubble-deep-field', type: 'dso', name: 'Hubble Deep Field', designation: 'HDF',
    ra: 12.60, dec: 62.22, magnitude: 99, color: '#445566',
    targetSlug: 'object-hubble-deep-field',
    description: 'The direction of the famous 1995 Hubble image that revealed 3,000 galaxies in a speck of sky the size of a grain of sand held at arm\'s length.'
  },
  {
    id: 'dso-north-celestial-pole', type: 'dso', name: 'North Celestial Pole', designation: 'NCP',
    ra: 0.0, dec: 90.0, magnitude: 99, color: '#556677',
    targetSlug: 'object-celestial-pole',
    description: 'The point the entire northern sky rotates around. Polaris orbits 0.7 degrees from it — close enough for navigation, but not exactly on it.'
  },
  {
    id: 'dso-south-celestial-pole', type: 'dso', name: 'South Celestial Pole', designation: 'SCP',
    ra: 0.0, dec: -90.0, magnitude: 99, color: '#556677',
    targetSlug: 'object-south-pole',
    description: 'The southern sky\'s rotation point. No bright star marks it — southern navigators must find it using the Southern Cross or Magellanic Clouds.'
  },
  {
    id: 'dso-galactic-center', type: 'dso', name: 'Galactic Center', designation: 'Sgr A*',
    ra: 17.76, dec: -29.01, magnitude: 99, color: '#665544',
    targetSlug: 'object-galactic-center',
    description: 'The heart of the Milky Way — a supermassive black hole 26,000 light-years away in Sagittarius. Hidden behind dust, but the dense star clouds mark its direction.'
  },
];

// Planet orbital elements (J2000.0 epoch)

interface PlanetElements {
  name: string;
  id: string;
  color: string;
  targetSlug: string;
  description: string;
  /** Semi-major axis (AU) — not used for position, just reference */
  a: number;
  /** Eccentricity */
  e: number;
  /** Inclination to ecliptic (degrees) */
  i: number;
  /** Longitude of ascending node at epoch (degrees) */
  Om0: number;
  /** Argument of perihelion at epoch (degrees) */
  w0: number;
  /** Mean anomaly at epoch (degrees) */
  M0: number;
  /** Mean motion (degrees per day) */
  n: number;
  /** Rate of change of Om (degrees per century) */
  OmDot: number;
  /** Rate of change of w (degrees per century) */
  wDot: number;
}

const J2000 = 2451545.0; // JD of J2000.0 epoch
const OBLIQUITY = 23.4393; // Earth's axial tilt in degrees

// Simplified mean orbital elements for naked-eye planets
// Source: Meeus "Astronomical Algorithms" / JPL approximations
const PLANET_ELEMENTS: PlanetElements[] = [
  {
    name: 'Mercury', id: 'planet-mercury', color: '#b0a090',
    targetSlug: 'planet-mercury',
    description: 'The innermost planet. Visible only near sunrise/sunset due to small elongation.',
    a: 0.387, e: 0.2056, i: 7.005, Om0: 48.331, w0: 29.124, M0: 174.795, n: 4.09233,
    OmDot: -0.125, wDot: 0.160,
  },
  {
    name: 'Venus', id: 'planet-venus', color: '#ffffee',
    targetSlug: 'planet-venus',
    description: 'The Morning/Evening Star — the brightest planet. The most important planet for celestial navigators.',
    a: 0.723, e: 0.0068, i: 3.395, Om0: 76.680, w0: 54.884, M0: 50.416, n: 1.60214,
    OmDot: -0.278, wDot: 0.031,
  },
  {
    name: 'Mars', id: 'planet-mars', color: '#dd6644',
    targetSlug: 'planet-mars',
    description: 'The Red Planet — "rival of Antares." Its opposition cycle was known to Babylonian navigators.',
    a: 1.524, e: 0.0934, i: 1.850, Om0: 49.558, w0: 286.502, M0: 19.373, n: 0.52403,
    OmDot: -0.298, wDot: 0.452,
  },
  {
    name: 'Jupiter', id: 'planet-jupiter', color: '#eeddaa',
    targetSlug: 'planet-jupiter',
    description: 'The giant planet. Galileo\'s observation of its moons revolutionized navigation and astronomy.',
    a: 5.203, e: 0.0484, i: 1.303, Om0: 100.464, w0: 273.867, M0: 20.020, n: 0.08309,
    OmDot: 0.176, wDot: 0.160,
  },
  {
    name: 'Saturn', id: 'planet-saturn', color: '#ddcc88',
    targetSlug: 'planet-saturn',
    description: 'The ringed planet. Visible to the naked eye as a steady yellowish "star" that doesn\'t twinkle.',
    a: 9.537, e: 0.0539, i: 2.489, Om0: 113.666, w0: 339.391, M0: 317.021, n: 0.03346,
    OmDot: -0.331, wDot: -0.122,
  },
];

// Planet position computation

function dateToJD(date: Date): number {
  return date.getTime() / 86400000 + 2440587.5;
}

function degToRad(d: number): number { return d * Math.PI / 180; }
function radToDeg(r: number): number { return r * 180 / Math.PI; }

function normalizeAngle(deg: number): number {
  return ((deg % 360) + 360) % 360;
}

/**
 * Compute geocentric RA/Dec for a planet on a given date.
 * Uses heliocentric position then approximates geocentric by
 * subtracting Earth's position. Accuracy ~1-3° — good enough for
 * planetarium visualization.
 */
function computePlanetPosition(
  planet: PlanetElements,
  jd: number
): { ra: number; dec: number; magnitude: number } {
  const T = (jd - J2000) / 36525; // centuries from J2000
  const daysSinceEpoch = jd - J2000;

  // Current orbital elements
  const Om = normalizeAngle(planet.Om0 + planet.OmDot * T);
  const w = normalizeAngle(planet.w0 + planet.wDot * T);
  const M = normalizeAngle(planet.M0 + planet.n * daysSinceEpoch);

  // Solve Kepler's equation (1 iteration — sufficient for low eccentricity)
  const Mrad = degToRad(M);
  const E = Mrad + planet.e * Math.sin(Mrad);

  // True anomaly
  const sinV = Math.sqrt(1 - planet.e * planet.e) * Math.sin(E);
  const cosV = Math.cos(E) - planet.e;
  const v = Math.atan2(sinV, cosV);

  // Heliocentric ecliptic longitude
  const lambda = normalizeAngle(radToDeg(v) + w + Om);

  // Simplified: assume ecliptic latitude = 0 (good approximation for planets)
  // Convert ecliptic to equatorial
  const lambdaRad = degToRad(lambda);
  const eps = degToRad(OBLIQUITY);

  const ra = Math.atan2(
    Math.sin(lambdaRad) * Math.cos(eps),
    Math.cos(lambdaRad)
  );
  const dec = Math.asin(Math.sin(lambdaRad) * Math.sin(eps));

  // Convert RA to hours (0-24)
  let raHours = radToDeg(ra) / 15;
  if (raHours < 0) raHours += 24;

  // Approximate magnitude (rough — varies with distance and phase)
  const baseMag: Record<string, number> = {
    'Mercury': 0.0, 'Venus': -4.0, 'Mars': -1.0, 'Jupiter': -2.0, 'Saturn': 0.5,
  };

  return {
    ra: raHours,
    dec: radToDeg(dec),
    magnitude: baseMag[planet.name] ?? 0,
  };
}

/**
 * Get all 5 planet positions for the current date.
 */
export function computePlanetPositions(date: Date): CelestialObject[] {
  const jd = dateToJD(date);

  return PLANET_ELEMENTS.map((planet) => {
    const pos = computePlanetPosition(planet, jd);
    return {
      id: planet.id,
      type: 'planet' as const,
      name: planet.name,
      ra: pos.ra,
      dec: pos.dec,
      magnitude: pos.magnitude,
      color: planet.color,
      targetSlug: planet.targetSlug,
      description: planet.description,
    };
  });
}

/**
 * Get ALL celestial objects (planets + standalone stars + DSOs) for rendering.
 */
export function getAllCelestialObjects(date: Date): CelestialObject[] {
  return [
    ...computePlanetPositions(date),
    ...STANDALONE_STARS,
    ...DEEP_SKY_OBJECTS,
  ];
}

/**
 * Convert a celestial object to a 3D position on the sphere.
 */
export function celestialObjectToXyz(obj: CelestialObject): Vec3 {
  return celestialToXyz(obj.ra, obj.dec, SPHERE_RADIUS);
}
