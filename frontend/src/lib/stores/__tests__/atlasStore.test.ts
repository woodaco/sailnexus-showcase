// Tests for atlasStore — pillars, topics, glossary, and progress.

import { describe, it, expect, beforeEach, vi } from 'vitest';
import { AtlasRank } from '$lib/types/atlas';
import type {
  PillarDto,
  TopicDto,
  UserAtlasProgressDto,
  GlossaryTermDto
} from '$lib/types/atlas';

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    getAtlasPillars: vi.fn(),
    getAtlasTopics: vi.fn(),
    getAtlasProgress: vi.fn(),
    getAtlasGlossary: vi.fn(),
    recordAtlasGlossaryHover: vi.fn()
  }
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    info: vi.fn(),
    warn: vi.fn(),
    error: vi.fn(),
    debug: vi.fn(),
    scoped: vi.fn(() => ({
      info: vi.fn(),
      warn: vi.fn(),
      error: vi.fn(),
      debug: vi.fn()
    }))
  }
}));

import { apiService } from '$lib/services/apiService';
import { atlasStore } from '../atlasStore.svelte';

const mockedApi = vi.mocked(apiService);

function makePillar(overrides: Partial<PillarDto> = {}): PillarDto {
  return {
    id: 1,
    slug: 'navigation',
    name: 'Navigation',
    tagline: 'Find your way',
    description: 'desc',
    iconName: 'compass',
    gradientFrom: '#000',
    gradientTo: '#fff',
    sortOrder: 1,
    entryCount: 10,
    topicCount: 3,
    entriesReadByUser: 4,
    entriesMasteredByUser: 1,
    constellationIauCode: null,
    constellationDisplayName: null,
    ...overrides
  };
}

function makeTopic(overrides: Partial<TopicDto> = {}): TopicDto {
  return {
    id: 1,
    pillarId: 1,
    pillarSlug: 'navigation',
    slug: 'compass-basics',
    name: 'Compass Basics',
    tagline: 't',
    description: 'd',
    iconName: 'compass',
    sortOrder: 1,
    entryCount: 5,
    ...overrides
  };
}

function makeProgress(overrides: Partial<UserAtlasProgressDto> = {}): UserAtlasProgressDto {
  return {
    xpTotal: 500,
    currentRank: AtlasRank.AbleSeaman,
    currentRankName: 'Able Seaman',
    currentRankReachedAt: '2026-01-01T00:00:00Z',
    xpForNextRank: 1000,
    xpIntoCurrentBand: 250,
    nextRankName: 'Bosun',
    nextRankRequirements: null,
    entriesRead: 4,
    entriesMastered: 1,
    glossaryTermsLearned: 12,
    labsCompleted: 2,
    labsMastered: 0,
    distinctPillarsTouched: 2,
    streakDays: 3,
    longestStreakDays: 5,
    lastActivityDate: '2026-05-01',
    pillarProgress: [],
    ...overrides
  };
}

function makeTerm(overrides: Partial<GlossaryTermDto> = {}): GlossaryTermDto {
  return {
    id: 1,
    slug: 'tack',
    term: 'Tack',
    pronunciation: null,
    shortDefinition: 'Change direction by turning the bow through the wind',
    longDefinition: null,
    aliases: [],
    rarity: 1 as GlossaryTermDto['rarity'],
    linkedCodexEntryId: null,
    linkedCodexEntrySlug: null,
    primaryPillarId: null,
    primaryPillarSlug: 'navigation',
    imageUrl: null,
    ...overrides
  };
}

describe('atlasStore', () => {
  beforeEach(() => {
    atlasStore.reset();
    vi.clearAllMocks();
  });

  describe('initial state', () => {
    it('starts with empty pillars and zero progress', () => {
      expect(atlasStore.pillars).toEqual([]);
      expect(atlasStore.glossary).toEqual([]);
      expect(atlasStore.progress.xpTotal).toBe(0);
      expect(atlasStore.progress.currentRank).toBe(AtlasRank.Deckhand);
      expect(atlasStore.loading).toBe(false);
      expect(atlasStore.error).toBeNull();
    });

    it('overallReadFraction is 0 when nothing is published', () => {
      expect(atlasStore.overallReadFraction).toBe(0);
    });

    it('rankProgressFraction clamps to [0,1]', () => {
      // EMPTY_PROGRESS has xpForNextRank=200, xpIntoCurrentBand=0 → 0
      expect(atlasStore.rankProgressFraction).toBe(0);
    });
  });

  describe('load()', () => {
    it('populates pillars and progress on success', async () => {
      mockedApi.getAtlasPillars.mockResolvedValueOnce({
        success: true,
        data: [makePillar({ id: 1 }), makePillar({ id: 2, slug: 'rigging' })]
      });
      mockedApi.getAtlasProgress.mockResolvedValueOnce({
        success: true,
        data: makeProgress({ xpTotal: 750 })
      });

      await atlasStore.load();

      expect(atlasStore.pillars).toHaveLength(2);
      expect(atlasStore.progress.xpTotal).toBe(750);
      expect(atlasStore.error).toBeNull();
      expect(atlasStore.lastLoadedAt).toBeInstanceOf(Date);
    });

    it('short-circuits when pillars are already loaded and force=false', async () => {
      mockedApi.getAtlasPillars.mockResolvedValueOnce({
        success: true,
        data: [makePillar()]
      });
      mockedApi.getAtlasProgress.mockResolvedValueOnce({
        success: true,
        data: makeProgress()
      });
      await atlasStore.load();
      mockedApi.getAtlasPillars.mockClear();

      await atlasStore.load();

      expect(mockedApi.getAtlasPillars).not.toHaveBeenCalled();
    });

    it('sets error when pillars fetch fails', async () => {
      mockedApi.getAtlasPillars.mockResolvedValueOnce({
        success: false,
        message: 'pillars unavailable'
      } as never);
      mockedApi.getAtlasProgress.mockResolvedValueOnce({
        success: true,
        data: makeProgress()
      });

      await atlasStore.load();

      expect(atlasStore.error).toBe('pillars unavailable');
      expect(atlasStore.pillars).toEqual([]);
      expect(atlasStore.loading).toBe(false);
    });

    it('treats progress fetch failure as anonymous (no error, empty progress)', async () => {
      mockedApi.getAtlasPillars.mockResolvedValueOnce({
        success: true,
        data: [makePillar()]
      });
      mockedApi.getAtlasProgress.mockRejectedValueOnce(new Error('401'));

      await atlasStore.load();

      expect(atlasStore.error).toBeNull();
      expect(atlasStore.pillars).toHaveLength(1);
      expect(atlasStore.progress.xpTotal).toBe(0);
    });
  });

  describe('loadTopicsForPillar()', () => {
    it('caches topics by pillar slug', async () => {
      mockedApi.getAtlasTopics.mockResolvedValueOnce({
        success: true,
        data: [makeTopic({ id: 11 })]
      });

      const result = await atlasStore.loadTopicsForPillar('navigation');

      expect(result).toHaveLength(1);
      expect(atlasStore.topicsByPillar['navigation']).toHaveLength(1);

      // Second call short-circuits without re-fetching.
      mockedApi.getAtlasTopics.mockClear();
      const cached = await atlasStore.loadTopicsForPillar('navigation');
      expect(cached).toHaveLength(1);
      expect(mockedApi.getAtlasTopics).not.toHaveBeenCalled();
    });

    it('returns empty array on API failure', async () => {
      mockedApi.getAtlasTopics.mockResolvedValueOnce({
        success: false,
        message: 'no topics'
      } as never);

      const result = await atlasStore.loadTopicsForPillar('rigging');
      expect(result).toEqual([]);
    });
  });

  describe('recordGlossaryHover()', () => {
    it('records hover and returns true when newly learned', async () => {
      mockedApi.recordAtlasGlossaryHover.mockResolvedValueOnce({
        success: true,
        data: { newlyLearned: true }
      });

      const result = await atlasStore.recordGlossaryHover('tack');

      expect(result).toBe(true);
      expect(atlasStore.learnedGlossarySlugs.has('tack')).toBe(true);
    });

    it('dedupes — second hover for the same slug skips the API call', async () => {
      mockedApi.recordAtlasGlossaryHover.mockResolvedValueOnce({
        success: true,
        data: { newlyLearned: true }
      });
      await atlasStore.recordGlossaryHover('jib');
      mockedApi.recordAtlasGlossaryHover.mockClear();

      const result = await atlasStore.recordGlossaryHover('jib');

      expect(result).toBe(false);
      expect(mockedApi.recordAtlasGlossaryHover).not.toHaveBeenCalled();
    });
  });

  describe('loadGlossary()', () => {
    it('populates glossary on success and short-circuits subsequent calls', async () => {
      mockedApi.getAtlasGlossary.mockResolvedValueOnce({
        success: true,
        data: [makeTerm(), makeTerm({ id: 2, slug: 'jibe', term: 'Jibe' })]
      });

      const first = await atlasStore.loadGlossary();
      expect(first).toHaveLength(2);
      expect(atlasStore.glossary).toHaveLength(2);

      mockedApi.getAtlasGlossary.mockClear();
      await atlasStore.loadGlossary();
      expect(mockedApi.getAtlasGlossary).not.toHaveBeenCalled();
    });
  });

  describe('reset()', () => {
    it('clears all state to defaults', async () => {
      mockedApi.getAtlasPillars.mockResolvedValueOnce({
        success: true,
        data: [makePillar()]
      });
      mockedApi.getAtlasProgress.mockResolvedValueOnce({
        success: true,
        data: makeProgress({ xpTotal: 999 })
      });
      await atlasStore.load();
      expect(atlasStore.pillars.length).toBeGreaterThan(0);

      atlasStore.reset();

      expect(atlasStore.pillars).toEqual([]);
      expect(atlasStore.progress.xpTotal).toBe(0);
      expect(atlasStore.lastLoadedAt).toBeNull();
      expect(atlasStore.learnedGlossarySlugs.size).toBe(0);
    });
  });
});
