/**
 * Frontend mirror of the backend SailNexus.DTOs.Atlas.* + SailNexus.Models.Atlas.*
 * contracts. Keep in lockstep with:
 *   - Models/Atlas/AtlasEnums.cs
 *   - DTOs/Atlas/PillarDto.cs
 *   - DTOs/Atlas/TopicDto.cs
 *   - DTOs/Atlas/CodexEntryDto.cs
 *   - DTOs/Atlas/UserAtlasProgressDto.cs
 *
 * All enums are serialized as numeric values on the wire; string-keyed
 * display names are provided for UI labels.
 */

// Enums

export const CodexDifficultyTier = {
  Deckhand: 1,
  AbleSeaman: 2,
  Bosun: 3,
  Mate: 4,
  Master: 5
} as const;
export type CodexDifficultyTierValue =
  (typeof CodexDifficultyTier)[keyof typeof CodexDifficultyTier];

export const CodexDifficultyTierNames: Record<number, string> = {
  1: 'Deckhand',
  2: 'Able Seaman',
  3: 'Bosun',
  4: 'Mate',
  5: 'Master'
};

export const AtlasRank = {
  Deckhand: 0,
  AbleSeaman: 1,
  Bosun: 2,
  Mate: 3,
  Skipper: 4,
  Captain: 5,
  MasterMariner: 6
} as const;
export type AtlasRankValue = (typeof AtlasRank)[keyof typeof AtlasRank];

export const AtlasRankNames: Record<number, string> = {
  0: 'Deckhand',
  1: 'Able Seaman',
  2: 'Bosun',
  3: 'Mate',
  4: 'Skipper',
  5: 'Captain',
  6: 'Master Mariner'
};

export const CodexVisualKind = {
  Text: 0,
  Diagram: 1,
  Animation: 2,
  ThreeD: 3,
  Video: 4,
  Map: 5,
  InteractiveLab: 6
} as const;
export type CodexVisualKindValue = (typeof CodexVisualKind)[keyof typeof CodexVisualKind];

export const CodexEntryStateKind = {
  Unread: 0,
  InProgress: 1,
  Read: 2,
  Mastered: 3
} as const;
export type CodexEntryStateKindValue =
  (typeof CodexEntryStateKind)[keyof typeof CodexEntryStateKind];

// DTOs

export interface PillarDto {
  id: number;
  slug: string;
  name: string;
  tagline: string;
  description: string;
  iconName: string;
  gradientFrom: string;
  gradientTo: string;
  sortOrder: number;
  entryCount: number;
  topicCount: number;
  entriesReadByUser: number;
  entriesMasteredByUser: number;
  constellationIauCode: string | null;
  constellationDisplayName: string | null;
}

export interface TopicDto {
  id: number;
  pillarId: number;
  pillarSlug: string;
  slug: string;
  name: string;
  tagline: string;
  description: string;
  iconName: string;
  sortOrder: number;
  entryCount: number;
}

export interface PillarProgressDto {
  pillarId: number;
  pillarSlug: string;
  pillarName: string;
  entriesRead: number;
  entriesMastered: number;
  entriesTotal: number;
  xpEarned: number;
}

export interface NextRankRequirementsDto {
  xpRemaining: number;
  entriesReadRemaining: number;
  labsCompletedRemaining: number;
  distinctPillarsRemaining: number;
}

export interface UserAtlasProgressDto {
  xpTotal: number;
  currentRank: AtlasRankValue;
  currentRankName: string;
  currentRankReachedAt: string | null;
  xpForNextRank: number;
  xpIntoCurrentBand: number;
  nextRankName: string | null;
  /**
   * Per-gate breakdown of what the user still needs to advance. Null at
   * max rank. Every counter is zero when its gate is already satisfied,
   * so the UI surfaces whichever is non-zero as the primary blocker.
   */
  nextRankRequirements: NextRankRequirementsDto | null;
  entriesRead: number;
  entriesMastered: number;
  glossaryTermsLearned: number;
  labsCompleted: number;
  labsMastered: number;
  distinctPillarsTouched: number;
  streakDays: number;
  longestStreakDays: number;
  lastActivityDate: string | null;
  pillarProgress: PillarProgressDto[];
}

// Codex entry DTOs

export interface CodexCitationDto {
  source: string;
  url?: string | null;
  year?: number | null;
  author?: string | null;
}

export interface UserCodexEntryStateDto {
  state: CodexEntryStateKindValue;
  lastQuizScorePct: number | null;
  bestQuizScorePct: number;
  quizAttempts: number;
  isBookmarked: boolean;
  firstReadAt: string | null;
  lastReadAt: string | null;
  masteredAt: string | null;
  readCount: number;
}

export interface CodexEntryDto {
  id: number;
  slug: string;
  pillarId: number;
  pillarSlug: string;
  pillarName: string;
  topicId: number;
  topicSlug: string;
  topicName: string;
  title: string;
  subtitle: string | null;
  summary: string;
  bodyMdx: string;
  difficulty: CodexDifficultyTierValue;
  estimatedMinutes: number;
  visualKind: CodexVisualKindValue;
  heroImageUrl: string | null;
  heroImageAttribution: string | null;
  interactiveLabId: number | null;
  interactiveLabSlug: string | null;
  /** Slug of the quiz attached to this entry, when one exists. (W9-3) */
  quizSlug: string | null;
  /** True when a published quiz exists for this entry. (W9-3) */
  hasQuiz: boolean;
  tags: string[];
  prerequisiteSlugs: string[];
  relatedEntrySlugs: string[];
  boatAnchorSpecs: string[];
  citations: CodexCitationDto[];
  publishedDate: string | null;
  version: number;
  userState: UserCodexEntryStateDto | null;
  previousSlug: string | null;
  previousTitle: string | null;
  nextSlug: string | null;
  nextTitle: string | null;
}

export interface CodexEntryCardDto {
  id: number;
  slug: string;
  title: string;
  subtitle: string | null;
  summary: string;
  pillarId: number;
  pillarSlug: string;
  topicId: number;
  topicSlug: string;
  difficulty: CodexDifficultyTierValue;
  estimatedMinutes: number;
  visualKind: CodexVisualKindValue;
  heroImageUrl: string | null;
  hasInteractiveLab: boolean;
  userState: CodexEntryStateKindValue;
}

export interface MarkReadResultDto {
  codexEntryId: number;
  codexEntrySlug: string;
  newState: CodexEntryStateKindValue;
  xpAwarded: number;
  isFirstRead: boolean;
  didRankAdvance: boolean;
  newRank: AtlasRankValue | null;
  progress: UserAtlasProgressDto;
}

// Glossary

export const GlossaryRarity = {
  Common: 0,
  Uncommon: 1,
  Rare: 2,
  Legendary: 3
} as const;
export type GlossaryRarityValue = (typeof GlossaryRarity)[keyof typeof GlossaryRarity];

export interface GlossaryTermDto {
  id: number;
  slug: string;
  term: string;
  pronunciation: string | null;
  shortDefinition: string;
  longDefinition: string | null;
  aliases: string[];
  rarity: GlossaryRarityValue;
  linkedCodexEntryId: number | null;
  linkedCodexEntrySlug: string | null;
  primaryPillarId: number | null;
  primaryPillarSlug: string | null;
  imageUrl: string | null;
}

// Quizzes

export interface QuizQuestionDto {
  id: number;
  prompt: string;
  choices: string[];
  imageUrl: string | null;
}

export interface QuizDto {
  id: number;
  slug: string;
  title: string;
  description: string | null;
  codexEntryId: number | null;
  codexEntrySlug: string | null;
  questionsPerAttempt: number;
  passingScorePct: number;
  questions: QuizQuestionDto[];
}

export interface QuizSubmissionDto {
  answers: Record<number, number>;
}

export interface QuizAnswerResultDto {
  questionId: number;
  prompt: string;
  submittedChoiceIndex: number;
  correctChoiceIndex: number;
  isCorrect: boolean;
  explanation: string | null;
}

export interface QuizGradeResultDto {
  quizId: number;
  quizSlug: string;
  totalQuestions: number;
  correctAnswers: number;
  scorePct: number;
  passingScorePct: number;
  passed: boolean;
  isNewBest: boolean;
  didMasterEntry: boolean;
  xpAwarded: number;
  answers: QuizAnswerResultDto[];
}

// Constellation graph (Phase 4)

export interface ConstellationEntryDto {
  id: number;
  slug: string;
  title: string;
  pillarId: number;
  pillarSlug: string;
  topicId: number;
  topicSlug: string;
  difficulty: CodexDifficultyTierValue;
  estimatedMinutes: number;
  userState: CodexEntryStateKindValue;
  prerequisiteSlugs: string[];
}

// History Atlas (Phase 6)

export interface HistoricalPortDto {
  id: number;
  slug: string;
  name: string;
  latitude: number;
  longitude: number;
  eraStartYear: number;
  eraEndYear: number;
  summary: string;
  linkedCodexEntryId: number | null;
  linkedCodexEntrySlug: string | null;
  culturalArtworkUrl: string | null;
  culturalArtworkAttribution: string | null;
}

export interface VoyageWaypointDto {
  id: number;
  sortOrder: number;
  name: string;
  latitude: number;
  longitude: number;
  eventDescription: string | null;
  eventDate: string | null;
  kind: number;
}

export enum VoyageWaypointKind {
  Departure = 0,
  Port = 1,
  Discovery = 2,
  Event = 3,
  Arrival = 4,
}

export interface FamousVoyageDto {
  id: number;
  slug: string;
  title: string;
  startYear: number;
  endYear: number;
  personName: string;
  vesselName: string;
  trackGeoJson: string;
  summary: string;
  linkedCodexEntryId: number | null;
  linkedCodexEntrySlug: string | null;
  distanceNauticalMiles: number | null;
  crewSize: number | null;
  vesselType: string | null;
  vesselDescription: string | null;
  waypoints: VoyageWaypointDto[];
}

export interface HistoryAtlasDataDto {
  ports: HistoricalPortDto[];
  voyages: FamousVoyageDto[];
}

// Boat Lore (Phase 2 — boat-matched curriculum)

export interface BoatLoreSectionDto {
  kind: string;
  label: string;
  anchorValue: string;
  entries: CodexEntryCardDto[];
}

export interface BoatLoreDto {
  boatId: number;
  make: string | null;
  model: string | null;
  allEntries: CodexEntryCardDto[];
  sections: BoatLoreSectionDto[];
}

// Interactive Labs (Wave 9)

export const InteractiveLabCompletionState = {
  NotStarted: 0,
  InProgress: 1,
  Completed: 2,
  Mastered: 3
} as const;
export type InteractiveLabCompletionStateValue =
  (typeof InteractiveLabCompletionState)[keyof typeof InteractiveLabCompletionState];

export const InteractiveLabKind = {
  PointsOfSail: 0,
  KnotTyer: 1,
  ColregsScenario: 2,
  SailTrim: 3,
  WeatherRouting: 4,
  CelestialNav: 5,
  DockingSim: 6,
  Anchoring: 7,
  HeavyWeatherDecision: 8,
  BuoyageRecognition: 9
} as const;
export type InteractiveLabKindValue =
  (typeof InteractiveLabKind)[keyof typeof InteractiveLabKind];

export interface AtlasLabUserStateDto {
  state: InteractiveLabCompletionStateValue;
  attempts: number;
  bestScorePct: number;
  lastScorePct: number;
  firstStartedAt: string | null;
  firstCompletedAt: string | null;
  masteredAt: string | null;
  lastAttemptAt: string | null;
}

export interface AtlasLabSummaryDto {
  id: number;
  slug: string;
  title: string;
  summary: string;
  pillarId: number;
  pillarSlug: string;
  pillarName: string;
  kind: InteractiveLabKindValue;
  difficulty: CodexDifficultyTierValue;
  estimatedMinutes: number;
  xpReward: number;
  heroImageUrl: string | null;
  userState: AtlasLabUserStateDto | null;
}

export interface AtlasLabDetailDto {
  id: number;
  slug: string;
  title: string;
  description: string;
  pillarId: number;
  pillarSlug: string;
  pillarName: string;
  kind: InteractiveLabKindValue;
  difficulty: CodexDifficultyTierValue;
  estimatedMinutes: number;
  xpReward: number;
  xpReplayBonus: number;
  configJson: string;
  heroImageUrl: string | null;
  userState: AtlasLabUserStateDto | null;
}

/** Result of recording an interactive lab completion. */
export interface LabCompletionResultDto {
  labId: number;
  labSlug: string;
  scorePct: number;
  bestScorePct: number;
  attempts: number;
  newState: number;
  xpAwarded: number;
  isFirstCompletion: boolean;
  didMaster: boolean;
  didRankAdvance: boolean;
  newRank: AtlasRankValue | null;
  progress: UserAtlasProgressDto;
}

/** Result of recording a historical port dock or famous voyage exploration. */
export interface HistoryInteractionResultDto {
  isFirstVisit: boolean;
  xpAwarded: number;
}
