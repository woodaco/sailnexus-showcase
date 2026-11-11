/**
 * Constellation Info — educational content displayed in the info panel
 * when a constellation/pillar is selected. Separated from the
 * astronomical data file to keep concerns clean.
 */

import { CONSTELLATION_BY_IAU, type ConstellationData } from './constellationData';

export interface ConstellationFact {
  /** Fun fact or notable detail */
  fact: string;
  /** Category of the fact */
  category: 'astronomy' | 'navigation' | 'culture' | 'history';
}

/** Additional fun facts per constellation (indexed by IAU code). */
export const CONSTELLATION_FACTS: Record<string, ConstellationFact[]> = {
  UMi: [
    { fact: 'Polaris is actually a triple star system — a yellow supergiant orbited by two smaller companions.', category: 'astronomy' },
    { fact: 'Due to precession, Polaris has not always been the pole star. Around 3000 BCE, Thuban in Draco held that honor.', category: 'history' },
  ],
  Vel: [
    { fact: 'Regor (γ Velorum) is the brightest Wolf-Rayet star visible to the naked eye — a rare type of dying massive star.', category: 'astronomy' },
    { fact: 'Vela, Carina, and Puppis were once a single giant constellation: Argo Navis, split by Lacaille in 1763.', category: 'history' },
  ],
  Ori: [
    { fact: 'The Orion Nebula (M42), visible as the fuzzy "star" in Orion\'s sword, is the closest massive star-forming region to Earth at ~1,344 light-years.', category: 'astronomy' },
    { fact: 'Betelgeuse is a red supergiant 700× the diameter of the Sun. When it explodes as a supernova, it will be visible in daylight for weeks.', category: 'astronomy' },
  ],
  UMa: [
    { fact: 'Mizar and Alcor in the Big Dipper\'s handle are a famous naked-eye double star — the "horse and rider" that Arab astronomers used as an eyesight test.', category: 'culture' },
    { fact: 'The Big Dipper pointer stars (Dubhe and Merak) have guided sailors to Polaris for thousands of years — the simplest celestial navigation trick.', category: 'navigation' },
  ],
  Aqr: [
    { fact: 'The Helix Nebula in Aquarius is one of the closest planetary nebulae to Earth, sometimes called the "Eye of God."', category: 'astronomy' },
    { fact: 'In Babylonian astronomy, Aquarius was associated with the flooding of the Euphrates — one of the oldest weather-constellation connections.', category: 'history' },
  ],
  Lib: [
    { fact: 'Libra is the youngest zodiac constellation — it was carved out of Scorpius\'s claws by the Romans.', category: 'history' },
    { fact: 'Zubeneschamali (β Lib) is one of the few stars claimed to appear green to the naked eye, though this is debated.', category: 'astronomy' },
  ],
  Cru: [
    { fact: 'At only 68 square degrees, Crux is the smallest of all 88 constellations — yet one of the most culturally significant.', category: 'astronomy' },
    { fact: 'The Coalsack Nebula next to the Southern Cross is one of the most prominent dark nebulae, visible as a dark patch against the Milky Way.', category: 'astronomy' },
  ],
  Cyg: [
    { fact: 'Cygnus X-1, one of the first widely accepted black holes, lies within Cygnus near the star η Cygni.', category: 'astronomy' },
    { fact: 'Albireo (β Cygni) is one of the finest double stars in the sky — gold and blue components visible in even small telescopes.', category: 'astronomy' },
  ],
  Leo: [
    { fact: 'Regulus is one of the four "Royal Stars" of ancient Persia, used as celestial markers. The others are Aldebaran, Antares, and Fomalhaut.', category: 'history' },
    { fact: 'Leo contains many galaxies visible through amateur telescopes, including the Leo Triplet (M65, M66, NGC 3628).', category: 'astronomy' },
  ],
  Cas: [
    { fact: 'Tycho\'s Supernova of 1572, one of only eight supernovae visible to the naked eye in recorded history, appeared in Cassiopeia.', category: 'history' },
    { fact: 'Navi (γ Cas) was named by astronaut Gus Grissom — "Navi" is "Ivan" (his middle name) spelled backward. Apollo astronauts used it for navigation.', category: 'navigation' },
  ],
  Sco: [
    { fact: 'Antares means "rival of Ares (Mars)" — its red color and brightness mimic the Red Planet when Mars passes nearby.', category: 'culture' },
    { fact: 'Scorpius contains more bright stars (magnitude < 3) than almost any other constellation — its hook-shaped tail is unmistakable.', category: 'astronomy' },
  ],
  Pup: [
    { fact: 'Naos (ζ Puppis) is one of the hottest stars visible to the naked eye, with a surface temperature of ~40,000 K — seven times hotter than the Sun.', category: 'astronomy' },
    { fact: 'Puppis lacks α and β designations because those Bayer letters went to Carina when Argo Navis was split.', category: 'history' },
  ],
  Cen: [
    { fact: 'Alpha Centauri is actually three stars: Rigil Kentaurus and Toliman orbit each other, while Proxima Centauri — the closest star to the Sun at 4.24 ly — orbits them both.', category: 'astronomy' },
    { fact: 'Omega Centauri (NGC 5139) is the largest globular cluster in the Milky Way, containing ~10 million stars visible as a fuzzy "star" to the naked eye.', category: 'astronomy' },
  ],
  Lyr: [
    { fact: 'Vega was the first star (after the Sun) to be photographed and the first to have its spectrum recorded, in 1850 and 1872 respectively.', category: 'history' },
    { fact: 'Due to Earth\'s axial precession, Vega will be the north pole star around 13,700 CE — it last held this role around 12,000 BCE.', category: 'astronomy' },
  ],
  Gem: [
    { fact: 'The Geminid meteor shower, one of the best annual showers peaking in mid-December, radiates from Gemini near Castor.', category: 'astronomy' },
    { fact: 'Ancient sailors considered the appearance of St. Elmo\'s Fire on mastheads a sign that the twins Castor and Pollux were protecting their ship.', category: 'navigation' },
  ],
};

/**
 * Get the complete educational info for a constellation by IAU code
 * (e.g. "UMi", "Ori"). This is the primary constellation each pillar
 * is mapped to on the backend via `Pillar.ConstellationIauCode`.
 */
export function getConstellationInfoByIau(iauCode: string | null | undefined): {
  constellation: ConstellationData;
  facts: ConstellationFact[];
} | null {
  if (!iauCode) return null;
  const constellation = CONSTELLATION_BY_IAU[iauCode];
  if (!constellation) return null;
  return {
    constellation,
    facts: CONSTELLATION_FACTS[constellation.iauCode] ?? []
  };
}
