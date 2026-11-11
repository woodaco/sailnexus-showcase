import { Zap, MoonStar, Compass, Flag, Trophy, Sparkles, Circle } from '@lucide/svelte';
import { lookupIcon } from '../journeyIconLookup';
import {
  JourneyCalloutKind,
  JourneyEventCategory,
  JourneyEventType,
  type JourneyEvent,
  type JourneyEventCategoryValue
} from '$lib/types/journey';

export const SIGNIFICANT_TYPES = new Set<number>([
  JourneyEventType.AccountCreated,
  JourneyEventType.FirstLogin,
  JourneyEventType.BrokerInquirySent,
  JourneyEventType.ShowingRequested,
  JourneyEventType.ShowingCompleted,
  JourneyEventType.SurveyRequested,
  JourneyEventType.SurveyCompleted,
  JourneyEventType.FinancingInquirySent,
  JourneyEventType.BrokerReviewPosted,
  JourneyEventType.MilestoneUnlocked,
  JourneyEventType.StageAdvanced
]);

export function chapterColorForStage(code: number): string {
  switch (code) {
    case 0: return 'bg-slate-400/50';
    case 1: return 'bg-sky-400/60';
    case 2: return 'bg-ocean-400/60';
    case 3: return 'bg-rose-400/60';
    case 4: return 'bg-aqua-400/60';
    case 5: return 'bg-orange-400/60';
    case 6: return 'bg-emerald-400/60';
    case 7: return 'bg-teal-400/60';
    case 8: return 'bg-amber-400/70';
    default: return 'bg-neutral-400/50';
  }
}

export function colorForCategory(cat: JourneyEventCategoryValue): string {
  switch (cat) {
    case JourneyEventCategory.Sighting: return '#38bdf8';
    case JourneyEventCategory.Interest: return '#fb7185';
    case JourneyEventCategory.Hail: return '#fb923c';
    case JourneyEventCategory.Boarding: return '#34d399';
    case JourneyEventCategory.SeaTrial: return '#14b8a6';
    case JourneyEventCategory.Provisioning: return '#a78bfa';
    case JourneyEventCategory.Commitment: return '#fbbf24';
    case JourneyEventCategory.Commendation: return '#facc15';
    default: return '#94a3b8';
  }
}

export function iconForCallout(kind: number, name: string): typeof Sparkles {
  // lookupIcon returns the fallback when the name isn't in the namespace; we
  // need to distinguish "not found" from "found Sparkles by name".
  const named = lookupIcon(name, Sparkles);
  if (named !== Sparkles || name === 'Sparkles') return named;
  switch (kind) {
    case JourneyCalloutKind.Cluster: return Zap;
    case JourneyCalloutKind.Gap: return MoonStar;
    case JourneyCalloutKind.Pivot: return Compass;
    case JourneyCalloutKind.StageEnter: return Flag;
    case JourneyCalloutKind.Milestone: return Trophy;
    default: return Sparkles;
  }
}

export interface EventGlyph {
  color: string;
  size: number;
  Icon: typeof Circle;
  isSignificant: boolean;
}

export function glyphForEvent(ev: JourneyEvent): EventGlyph {
  const isSig = SIGNIFICANT_TYPES.has(ev.type);
  const color = colorForCategory(ev.category);
  const namedIcon = lookupIcon(ev.icon, Circle);
  return {
    color,
    size: isSig ? 12 : 8,
    Icon: namedIcon,
    isSignificant: isSig
  };
}

export function laneForEvent(e: JourneyEvent): 'stage' | 'boat' | 'atlas' {
  if (e.type >= 300) return 'atlas';
  if (e.threadKey?.startsWith('boat:')) return 'boat';
  return 'stage';
}
