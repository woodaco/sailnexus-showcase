/**
 * Regression tests for the enum normalization helpers in
 * `$lib/types/journey`. The backend serializes C# enums as STRING values via
 * JsonStringEnumConverter (see Program.cs), but the frontend uses numeric
 * const objects for fast Set.has() lookups in category filters and color
 * maps. A mismatch here silently filters every event out of the Logbook —
 * which is exactly the bug iteration 2 fixed. Lock it down with tests.
 */

import { describe, it, expect } from 'vitest';
import {
  JourneyEventCategory,
  JourneyEventType,
  InterestStatus,
  toJourneyEventCategory,
  toJourneyEventType,
  toJourneyStageCode,
  toInterestStatus,
  normalizeJourneyEvent,
  type JourneyEvent
} from '$lib/types/journey';

describe('toJourneyEventCategory', () => {
  it('passes numeric values straight through', () => {
    expect(toJourneyEventCategory(JourneyEventCategory.Interest)).toBe(JourneyEventCategory.Interest);
    expect(toJourneyEventCategory(0)).toBe(JourneyEventCategory.Sighting);
    expect(toJourneyEventCategory(8)).toBe(JourneyEventCategory.System);
  });

  it('converts backend enum name strings to numeric values', () => {
    expect(toJourneyEventCategory('Interest')).toBe(JourneyEventCategory.Interest);
    expect(toJourneyEventCategory('Sighting')).toBe(JourneyEventCategory.Sighting);
    expect(toJourneyEventCategory('Hail')).toBe(JourneyEventCategory.Hail);
    expect(toJourneyEventCategory('Commendation')).toBe(JourneyEventCategory.Commendation);
  });

  it('falls back to System for unknown values so bad payloads never silently filter everything', () => {
    expect(toJourneyEventCategory('NotARealCategory')).toBe(JourneyEventCategory.System);
    expect(toJourneyEventCategory(null)).toBe(JourneyEventCategory.System);
    expect(toJourneyEventCategory(undefined)).toBe(JourneyEventCategory.System);
    expect(toJourneyEventCategory({})).toBe(JourneyEventCategory.System);
  });
});

describe('toJourneyEventType', () => {
  it('passes numeric values through', () => {
    expect(toJourneyEventType(12)).toBe(JourneyEventType.BoatViewed);
    expect(toJourneyEventType(42)).toBe(JourneyEventType.InterestStatusChanged);
    expect(toJourneyEventType(43)).toBe(JourneyEventType.DreamBoatListingMatched);
  });

  it('converts enum name strings to numeric values', () => {
    expect(toJourneyEventType('BoatViewed')).toBe(JourneyEventType.BoatViewed);
    expect(toJourneyEventType('BrokerInquirySent')).toBe(JourneyEventType.BrokerInquirySent);
    expect(toJourneyEventType('InterestStatusChanged')).toBe(JourneyEventType.InterestStatusChanged);
    expect(toJourneyEventType('DreamBoatListingMatched')).toBe(JourneyEventType.DreamBoatListingMatched);
  });
});

describe('toJourneyStageCode', () => {
  it('returns null for null/undefined input', () => {
    expect(toJourneyStageCode(null)).toBeNull();
    expect(toJourneyStageCode(undefined)).toBeNull();
  });

  it('converts stage name strings to numeric values', () => {
    expect(toJourneyStageCode('Dreaming')).toBe(0);
    expect(toJourneyStageCode('Hailing')).toBe(5);
    expect(toJourneyStageCode('MadePort')).toBe(8);
  });
});

describe('toInterestStatus', () => {
  it('handles the four iteration-2 states on both wire formats', () => {
    expect(toInterestStatus('Watching')).toBe(InterestStatus.Watching);
    expect(toInterestStatus('Pursuing')).toBe(InterestStatus.Pursuing);
    expect(toInterestStatus('Passed')).toBe(InterestStatus.Passed);
    expect(toInterestStatus('Dream')).toBe(InterestStatus.Dream);
    expect(toInterestStatus(0)).toBe(InterestStatus.Watching);
    expect(toInterestStatus(1)).toBe(InterestStatus.Pursuing);
    expect(toInterestStatus(2)).toBe(InterestStatus.Passed);
    expect(toInterestStatus(3)).toBe(InterestStatus.Dream);
  });

  it('falls back to Watching for garbage input', () => {
    expect(toInterestStatus('NopeNotAStatus')).toBe(InterestStatus.Watching);
    expect(toInterestStatus(null)).toBe(InterestStatus.Watching);
    expect(toInterestStatus({})).toBe(InterestStatus.Watching);
  });
});

describe('normalizeJourneyEvent', () => {
  it('converts a wire-format event (string enums) into a store-ready event with numeric enums', () => {
    const wireEvent = {
      id: 'test-1',
      type: 'BoatViewed',
      category: 'Sighting',
      timestamp: '2026-04-05T12:00:00Z',
      title: 'Viewed a vessel',
      stageAtEvent: 'Exploring',
      metadata: {},
      icon: 'Eye',
      gradientFrom: 'violet-400',
      gradientTo: 'purple-400',
      isMilestone: false
    } as unknown as JourneyEvent;

    const normalized = normalizeJourneyEvent(wireEvent);
    expect(normalized.type).toBe(JourneyEventType.BoatViewed);
    expect(normalized.category).toBe(JourneyEventCategory.Sighting);
    expect(normalized.stageAtEvent).toBe(2); // Exploring
  });

  it('is idempotent — normalizing a numeric event twice leaves it numeric', () => {
    const numericEvent = {
      id: 'test-2',
      type: JourneyEventType.BrokerInquirySent,
      category: JourneyEventCategory.Hail,
      timestamp: '2026-04-05T12:00:00Z',
      title: 'Hailed the broker',
      stageAtEvent: 5,
      metadata: {},
      icon: 'Send',
      gradientFrom: 'orange-400',
      gradientTo: 'red-400',
      isMilestone: false
    } as unknown as JourneyEvent;

    const once = normalizeJourneyEvent(numericEvent);
    const twice = normalizeJourneyEvent(once);
    expect(twice.type).toBe(JourneyEventType.BrokerInquirySent);
    expect(twice.category).toBe(JourneyEventCategory.Hail);
  });

  it('round-trips cleanly so a filter Set<number>.has() matches a normalized event', () => {
    // This is the exact bug that iteration 2 fixed: filter Set contains
    // numbers (0-8), events arrived with string categories, Set.has(string)
    // returned false, every chip filtered every event.
    const wireEvent = {
      id: 'test-3',
      type: 'BoatFavorited',
      category: 'Interest',
      timestamp: '2026-04-05T12:00:00Z',
      title: 'Favorited',
      metadata: {},
      icon: 'Heart',
      gradientFrom: 'rose-400',
      gradientTo: 'pink-400',
      isMilestone: false
    } as unknown as JourneyEvent;

    const normalized = normalizeJourneyEvent(wireEvent);
    const filterSet = new Set<number>([JourneyEventCategory.Interest]);
    expect(filterSet.has(normalized.category)).toBe(true);
  });
});
