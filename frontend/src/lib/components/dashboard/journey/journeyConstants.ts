/**
 * Named constants for The Voyage. Extracted from inline magic numbers so the
 * values are discoverable, tweakable, and justified in one place.
 */

import { JourneyEventCategory, type JourneyEventCategoryValue } from '$lib/types/journey';

/**
 * Canonical category metadata for The Voyage — single source of truth for the
 * user-facing label, chip active background, and bar/swatch color of every
 * `JourneyEventCategory`. Previously duplicated across `JourneyEventFilterBar`
 * (filter chips) and `JourneyInsightsView` (Activity breakdown bars), which
 * caused label drift such as "Broker" vs "Broker contact" — T-0454.
 *
 * Both the user-facing labels and the colors live here. Components compose
 * what they need (chips pick `label` + `chipActiveClass`; bars pick
 * `label` + `barClass`) so a new category or a label tweak lands in exactly
 * one place.
 */
export interface JourneyCategoryMeta {
  /** Enum value from `JourneyEventCategory`. */
  id: JourneyEventCategoryValue;
  /** Internal enum name (e.g. 'Hail'). Used for lookups keyed by enum name. */
  name: keyof typeof JourneyEventCategory;
  /** Plain-English label shown to users. */
  label: string;
  /** Tailwind classes for an active filter chip (background + text + shadow). */
  chipActiveClass: string;
  /** Tailwind background class for a horizontal stat bar / swatch. */
  barClass: string;
}

export const JOURNEY_CATEGORY_META: readonly JourneyCategoryMeta[] = [
  {
    id: JourneyEventCategory.Sighting,
    name: 'Sighting',
    label: 'Views',
    chipActiveClass: 'bg-ocean-500 text-white shadow-depth-1',
    barClass: 'bg-ocean-500'
  },
  {
    id: JourneyEventCategory.Interest,
    name: 'Interest',
    label: 'Favorites',
    chipActiveClass: 'bg-rose-500 text-white shadow-depth-1',
    barClass: 'bg-rose-500'
  },
  {
    id: JourneyEventCategory.Hail,
    name: 'Hail',
    label: 'Broker contact',
    chipActiveClass: 'bg-orange-500 text-white shadow-depth-1',
    barClass: 'bg-orange-500'
  },
  {
    id: JourneyEventCategory.Boarding,
    name: 'Boarding',
    label: 'Showings',
    chipActiveClass: 'bg-emerald-500 text-white shadow-depth-1',
    barClass: 'bg-emerald-500'
  },
  {
    id: JourneyEventCategory.SeaTrial,
    name: 'SeaTrial',
    label: 'Survey',
    chipActiveClass: 'bg-teal-500 text-white shadow-depth-1',
    barClass: 'bg-teal-500'
  },
  {
    id: JourneyEventCategory.Provisioning,
    name: 'Provisioning',
    label: 'Financing',
    chipActiveClass: 'bg-violet-500 text-white shadow-depth-1',
    barClass: 'bg-violet-500'
  },
  {
    id: JourneyEventCategory.Commitment,
    name: 'Commitment',
    label: 'Purchase',
    chipActiveClass: 'bg-amber-500 text-white shadow-depth-1',
    barClass: 'bg-amber-500'
  },
  {
    id: JourneyEventCategory.Commendation,
    name: 'Commendation',
    label: 'Milestones',
    chipActiveClass: 'bg-amber-500 text-white shadow-depth-1',
    barClass: 'bg-amber-500'
  },
  {
    id: JourneyEventCategory.System,
    name: 'System',
    label: 'System',
    chipActiveClass: 'bg-slate-500 text-white shadow-depth-1',
    barClass: 'bg-slate-500'
  }
] as const;

/**
 * Categories rendered as filter chips. `Commitment` (Purchase) is omitted from
 * the chip row because purchase events are rare terminal moments better
 * surfaced as milestones, but it remains in the canonical metadata so the
 * Insights breakdown can still label it.
 */
export const JOURNEY_FILTER_CHIP_CATEGORIES: readonly JourneyCategoryMeta[] =
  JOURNEY_CATEGORY_META.filter((c) => c.name !== 'Commitment');

/** Lookup by enum name (e.g. 'Hail' → 'Broker contact'). */
export const JOURNEY_CATEGORY_LABELS_BY_NAME: Readonly<Record<string, string>> =
  Object.freeze(
    Object.fromEntries(JOURNEY_CATEGORY_META.map((c) => [c.name, c.label]))
  );

/** Lookup of bar class by enum name. */
export const JOURNEY_CATEGORY_BAR_CLASS_BY_NAME: Readonly<Record<string, string>> =
  Object.freeze(
    Object.fromEntries(JOURNEY_CATEGORY_META.map((c) => [c.name, c.barClass]))
  );

/** Wall-time length of the confetti burst when playback completes. */
export const CONFETTI_DURATION_MS = 2400;

/** Wall-time the live-arrival splash class stays on the sailboat marker. */
export const LIVE_SPLASH_DURATION_MS = 1200;

/** Max distance a waypoint can be from a gazetteer port to still be "near X". */
export const NEAREST_PORT_THRESHOLD_NM = 150;

/** A point farther than this from any coastal port is treated as inland. */
export const INLAND_CLASSIFICATION_THRESHOLD_NM = 80;

/**
 * A leg's midpoint farther than this from any coastal port is treated as
 * crossing land — forces a flight leg. Looser than the endpoint threshold so
 * minor island crossings don't flip to flight.
 */
export const INLAND_MIDPOINT_THRESHOLD_NM = 140;

/** Above this waypoint count the globe runs priority-preserving sampling. */
export const GLOBE_SAMPLING_THRESHOLD = 800;

/**
 * Default target wall-time for a "Play the Voyage" run at 1x speed. The
 * cursor sweeps the real voyage span (bounds.last - bounds.first) proportional
 * to this value — so a 3-year voyage and a 3-week voyage both finish in ~60s.
 */
export const DEFAULT_PLAYBACK_DURATION_MS = 60_000;

/** Selectable target durations shown in the scrubber's Duration pill group. */
export const PLAYBACK_DURATION_OPTIONS = [
  { label: '30s', ms: 30_000 },
  { label: '1m', ms: 60_000 },
  { label: '2m', ms: 120_000 },
  { label: '5m', ms: 300_000 }
] as const;

/** Selectable speed multipliers, orthogonal to the duration target. */
export const PLAYBACK_SPEED_OPTIONS = [0.5, 1, 2, 4] as const;

/**
 * Wall-time pause as the cursor crosses each waypoint's real timestamp so
 * the event registers visually. This is NOT a pause of the voyage clock — it's
 * a wall-clock hold while the cursor sits on the waypoint, applied transparently
 * by the playback tick. Keeps pacing math clean.
 */
export const ARRIVAL_DWELL_MS = 120;

/** Minimum number of events required for the scrubber/playback to render. */
export const MIN_VOYAGE_EVENTS_FOR_PLAYBACK = 2;

/** Minimum real-time span across a voyage for scrubbing to make sense. */
export const MIN_VOYAGE_SPAN_MS = 1_000;
