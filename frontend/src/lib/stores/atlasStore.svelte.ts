/**
 * Sailing Atlas store — pillars, topics, per-user progression, and
 * the state the /app/atlas experience needs to render.
 *
 * Svelte 5 runes class pattern (matches journeyStore.svelte.ts). The
 * store is instantiated as a singleton and exported; components pull
 * reactive values directly off the instance.
 *
 * Phase 0 scope: load pillars + per-user progress on mount. Later
 * phases add the codex reader, quiz player, lab progress, live
 * SignalR event ingestion, and the constellation atlas state.
 */

import { apiService } from '../services/apiService';
import type {
  PillarDto,
  TopicDto,
  UserAtlasProgressDto,
  AtlasRankValue,
  GlossaryTermDto
} from '../types/atlas';
import { AtlasRank, AtlasRankNames } from '../types/atlas';
import { logger } from '../utils/logger';

const log = logger.scoped('AtlasStore');

const EMPTY_PROGRESS: UserAtlasProgressDto = {
  xpTotal: 0,
  currentRank: AtlasRank.Deckhand,
  currentRankName: AtlasRankNames[AtlasRank.Deckhand],
  currentRankReachedAt: null,
  xpForNextRank: 200,
  xpIntoCurrentBand: 0,
  nextRankName: AtlasRankNames[AtlasRank.AbleSeaman],
  nextRankRequirements: null,
  entriesRead: 0,
  entriesMastered: 0,
  glossaryTermsLearned: 0,
  labsCompleted: 0,
  labsMastered: 0,
  distinctPillarsTouched: 0,
  streakDays: 0,
  longestStreakDays: 0,
  lastActivityDate: null,
  pillarProgress: []
};

class AtlasStore {
  // Mutable state
  pillars = $state<PillarDto[]>([]);
  topicsByPillar = $state<Record<string, TopicDto[]>>({});
  progress = $state<UserAtlasProgressDto>(EMPTY_PROGRESS);
  glossary = $state<GlossaryTermDto[]>([]);
  /** Slugs of terms the current session has already counted as "learned" client-side. */
  learnedGlossarySlugs = $state<Set<string>>(new Set());

  loading = $state(false);
  loadingProgress = $state(false);
  loadingGlossary = $state(false);
  error = $state<string | null>(null);
  lastLoadedAt = $state<Date | null>(null);

  // Derived
  totalEntriesPublished = $derived(
    this.pillars.reduce((sum, p) => sum + p.entryCount, 0)
  );

  totalEntriesRead = $derived(
    this.pillars.reduce((sum, p) => sum + p.entriesReadByUser, 0)
  );

  totalEntriesMastered = $derived(
    this.pillars.reduce((sum, p) => sum + p.entriesMasteredByUser, 0)
  );

  /** 0-1 fraction of published entries the user has read. */
  overallReadFraction = $derived.by(() => {
    if (this.totalEntriesPublished <= 0) return 0;
    return this.totalEntriesRead / this.totalEntriesPublished;
  });

  currentRank = $derived<AtlasRankValue>(this.progress.currentRank);

  /**
   * Fraction 0-1 toward the next rank (0 at the start of a band,
   * 1 just before it flips). Returns 1 at the max rank.
   */
  rankProgressFraction = $derived.by(() => {
    if (this.progress.xpForNextRank <= 0) return 1;
    return Math.max(
      0,
      Math.min(1, this.progress.xpIntoCurrentBand / this.progress.xpForNextRank)
    );
  });


  /**
   * Bootstrap: load pillars and (if authenticated) the user's progress
   * snapshot. Safe to call multiple times — subsequent calls short-circuit
   * if data is already loaded unless <c>force</c> is passed.
   */
  async load(opts: { force?: boolean; includeProgress?: boolean } = {}): Promise<void> {
    const { force = false, includeProgress = true } = opts;

    if (this.loading) return;
    if (!force && this.pillars.length > 0) return;

    this.loading = true;
    this.error = null;

    try {
      const pillarsPromise = apiService.getAtlasPillars();
      const progressPromise = includeProgress
        ? apiService.getAtlasProgress().catch((err: unknown) => {
            // Progress is optional — anonymous or pre-auth users get an
            // empty snapshot without blocking the pillar render.
            log.error('Atlas progress fetch failed (treating as anonymous)', err);
            return null;
          })
        : Promise.resolve(null);

      const [pillarsResp, progressResp] = await Promise.all([pillarsPromise, progressPromise]);

      if (pillarsResp?.success && pillarsResp.data) {
        this.pillars = pillarsResp.data;
      } else {
        throw new Error(pillarsResp?.message ?? 'Failed to load atlas pillars');
      }

      if (progressResp?.success && progressResp.data) {
        this.progress = progressResp.data;
      } else {
        this.progress = EMPTY_PROGRESS;
      }

      this.lastLoadedAt = new Date();
    } catch (err) {
      const message = err instanceof Error ? err.message : 'Unknown atlas load error';
      this.error = message;
      log.error('Failed to load atlas', err);
    } finally {
      this.loading = false;
    }
  }

  /**
   * Load topics for a single pillar on demand and cache the result.
   * Used by the pillar landing pages in Phase 1+.
   */
  async loadTopicsForPillar(pillarSlug: string, force = false): Promise<TopicDto[]> {
    if (!force && this.topicsByPillar[pillarSlug]) {
      return this.topicsByPillar[pillarSlug];
    }

    try {
      const resp = await apiService.getAtlasTopics(pillarSlug);
      if (resp?.success && resp.data) {
        this.topicsByPillar = { ...this.topicsByPillar, [pillarSlug]: resp.data };
        return resp.data;
      }
      log.warn(`Failed to load topics for pillar ${pillarSlug}`, { message: resp?.message });
      return [];
    } catch (err) {
      log.error(`Error loading topics for pillar ${pillarSlug}`, err);
      return [];
    }
  }

  /**
   * Load the full glossary once. Cheap to call — short-circuits if
   * already loaded. The inline highlighter calls this on app mount.
   */
  async loadGlossary(force = false): Promise<GlossaryTermDto[]> {
    if (!force && this.glossary.length > 0) return this.glossary;
    if (this.loadingGlossary) return this.glossary;
    this.loadingGlossary = true;
    try {
      const resp = await apiService.getAtlasGlossary();
      if (resp?.success && resp.data) {
        this.glossary = resp.data;
      }
      return this.glossary;
    } catch (err) {
      log.error('Failed to load atlas glossary', err);
      return this.glossary;
    } finally {
      this.loadingGlossary = false;
    }
  }

  /**
   * Fire a "user hovered this term long enough to read it" signal
   * to the backend. Returns true if this hover netted a first-time
   * learn (and thus XP + a live broadcast). De-duplicated client-side
   * so the Trie highlighter does not spam the backend.
   */
  async recordGlossaryHover(termSlug: string): Promise<boolean> {
    if (this.learnedGlossarySlugs.has(termSlug)) return false;
    // Optimistically add so repeated hovers in the same session only
    // fire once, even if the backend rate-limits us.
    this.learnedGlossarySlugs.add(termSlug);
    this.learnedGlossarySlugs = new Set(this.learnedGlossarySlugs);
    try {
      const resp = await apiService.recordAtlasGlossaryHover(termSlug);
      return !!(resp?.success && resp.data?.newlyLearned);
    } catch (err) {
      log.error(`Failed to record glossary hover for ${termSlug}`, err);
      return false;
    }
  }

  /**
   * Refresh just the per-user progress row (used after live SignalR
   * XP/rank updates in Phase 3+ or after the user completes a quiz/lab).
   */
  /**
   * Reset all cached atlas data. Idempotent — safe to call when state
   * is already empty. Used on logout to prevent the previous user's
   * progress / learned-terms set from leaking into the next session.
   */
  reset(): void {
    this.pillars = [];
    this.topicsByPillar = {};
    this.progress = EMPTY_PROGRESS;
    this.glossary = [];
    this.learnedGlossarySlugs = new Set();
    this.loading = false;
    this.loadingProgress = false;
    this.loadingGlossary = false;
    this.error = null;
    this.lastLoadedAt = null;
  }

  async refreshProgress(): Promise<void> {
    if (this.loadingProgress) return;
    this.loadingProgress = true;
    try {
      const resp = await apiService.getAtlasProgress();
      if (resp?.success && resp.data) {
        this.progress = resp.data;
      }
    } catch (err) {
      log.error('Atlas progress refresh failed', err);
    } finally {
      this.loadingProgress = false;
    }
  }
}

export const atlasStore = new AtlasStore();
