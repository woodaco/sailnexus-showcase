import type { HistoricalPortDto } from '$lib/types/atlas';

export const ERA_MIN = -500;
export const ERA_MAX = 2026;

export interface EraDefinition {
  name: string;
  start: number;
  end: number;
  color: string;
  colorDim: string;
  fillColor: string;
  markerRadius: number;
  trailColor: string;
}

export const ERAS: EraDefinition[] = [
  { name: 'Ancient', start: -500, end: 500, color: '#b8860b', colorDim: 'rgba(184,134,11,0.25)', fillColor: '#d4a843', markerRadius: 5, trailColor: '#d4a843' },
  { name: 'Medieval', start: 500, end: 1400, color: '#d97706', colorDim: 'rgba(217,119,6,0.25)', fillColor: '#f59e0b', markerRadius: 6, trailColor: '#f59e0b' },
  { name: 'Discovery', start: 1400, end: 1600, color: '#ea580c', colorDim: 'rgba(234,88,12,0.25)', fillColor: '#fb923c', markerRadius: 7, trailColor: '#fb923c' },
  { name: 'Age of Sail', start: 1600, end: 1850, color: '#e11d48', colorDim: 'rgba(225,29,72,0.25)', fillColor: '#fb7185', markerRadius: 8, trailColor: '#fb7185' },
  { name: 'Modern', start: 1850, end: 2026, color: '#0ea5e9', colorDim: 'rgba(14,165,233,0.25)', fillColor: '#38bdf8', markerRadius: 8, trailColor: '#38bdf8' }
];

/** Narrative descriptions for each era, shown in the context panel. */
export const ERA_DESCRIPTIONS: Record<string, string> = {
  Ancient: 'Phoenician traders, Greek triremes, and Roman grain fleets dominated the Mediterranean. Celestial navigation was in its infancy — sailors hugged coastlines and read the stars.',
  Medieval: 'Viking longships pushed into the North Atlantic while Arab dhows mastered the Indian Ocean monsoon routes. Polynesian navigators settled the last islands of the Pacific using wave patterns and star paths.',
  Discovery: 'European navigators broke into open oceans. Portuguese caravels rounded Africa, Spanish galleons crossed the Atlantic, and the first circumnavigation proved the world was round.',
  'Age of Sail': 'Global trade routes matured under canvas. Clippers raced tea from China, frigates and ships of the line defined naval power, and scientific expeditions charted the last unknown coastlines.',
  Modern: 'Steam displaced sail for commerce, but adventurers and racers kept the traditions alive. Solo circumnavigators, ocean racing, and foiling multihulls pushed sailing into a new age of speed and endurance.'
};

export interface TimelineEvent {
  year: number;
  label: string;
}

/** Key maritime milestones, displayed when the slider is near them. */
export const TIMELINE_EVENTS: TimelineEvent[] = [
  { year: -480, label: 'Battle of Salamis — Greek triremes defeat Persia' },
  { year: -325, label: 'Pytheas of Massalia sails to Thule' },
  { year: -264, label: 'First Punic War — Rome builds a navy' },
  { year: -30, label: 'Roman grain fleets supply the empire' },
  { year: 122, label: 'Periplus documents Indian Ocean trade routes' },
  { year: 530, label: "St. Brendan's legendary Atlantic voyage" },
  { year: 793, label: 'Viking Age begins — raid on Lindisfarne' },
  { year: 870, label: 'Norse settlers reach Iceland' },
  { year: 985, label: 'Erik the Red colonizes Greenland' },
  { year: 1000, label: 'Leif Erikson reaches North America' },
  { year: 1100, label: 'Venetian galleys dominate Mediterranean trade' },
  { year: 1250, label: 'Hanseatic League controls Baltic commerce' },
  { year: 1405, label: "Zheng He's treasure fleet sails from Nanjing" },
  { year: 1434, label: 'Gil Eanes rounds Cape Bojador' },
  { year: 1488, label: 'Dias rounds the Cape of Good Hope' },
  { year: 1492, label: 'Columbus crosses the Atlantic' },
  { year: 1498, label: 'Da Gama reaches India by sea' },
  { year: 1522, label: 'Magellan-Elcano: first circumnavigation' },
  { year: 1588, label: 'Defeat of the Spanish Armada' },
  { year: 1620, label: 'Mayflower crosses the Atlantic' },
  { year: 1768, label: "Cook's first voyage of discovery begins" },
  { year: 1805, label: 'Battle of Trafalgar — Nelson defeats combined fleet' },
  { year: 1851, label: "First America's Cup race" },
  { year: 1869, label: 'Suez Canal opens — reshapes global shipping' },
  { year: 1898, label: 'Joshua Slocum completes first solo circumnavigation' },
  { year: 1969, label: 'Robin Knox-Johnston: first solo non-stop circumnavigation' },
  { year: 2005, label: 'Ellen MacArthur sets solo round-the-world record' },
  { year: 2017, label: "Foiling era begins in America's Cup" }
];

export function getEraForYear(year: number): EraDefinition {
  for (const era of ERAS) {
    if (year >= era.start && year < era.end) return era;
  }
  return ERAS[ERAS.length - 1];
}

export function getEraForPort(port: HistoricalPortDto): EraDefinition {
  const mid = (port.eraStartYear + port.eraEndYear) / 2;
  return getEraForYear(mid);
}

export function formatYear(year: number): string {
  return year < 0 ? `${Math.abs(year)} BC` : `${year} AD`;
}
