import {
  Anchor,
  ArrowUpRight,
  Award,
  Banknote,
  Beaker,
  Bell,
  BellRing,
  Bookmark,
  BookMarked,
  BookmarkPlus,
  BookOpen,
  CalendarCheck,
  CalendarClock,
  CalendarDays,
  CalendarX,
  CheckCircle2,
  Circle,
  ClipboardCheck,
  ClipboardList,
  Cloud,
  Compass,
  Crown,
  Edit3,
  Eye,
  Filter,
  Flag,
  Footprints,
  GitCompare,
  Heart,
  HeartOff,
  Mail,
  MailCheck,
  MailOpen,
  Map,
  MapPin,
  MessageCircle,
  MoonStar,
  Radar,
  RefreshCw,
  RotateCw,
  Route,
  Sailboat,
  ScrollText,
  Search,
  Send,
  Share2,
  Sparkles,
  Star,
  TrendingDown,
  Trophy,
  Wallet,
  Waypoints,
  XCircle,
  Zap
} from '@lucide/svelte';

/**
 * Look up a Lucide icon component by string name.
 *
 * Journey content is icon-driven by NAME: the backend's JourneyEventMetadata
 * table, the JourneyInsightsCalculator callouts and the stage definitions in
 * $lib/types/journey all carry a lucide export name. This registry is the
 * closed vocabulary those sources emit. It deliberately does NOT use
 * `import * as Icons from '@lucide/svelte'`: indexing the barrel namespace by
 * an arbitrary string defeats tree-shaking (every one of ~1,600 icons ends up
 * in the production bundle) and, under vitest, forces Vite to compile the
 * whole barrel on the first render — the 17-30 s stall that kept timing the
 * dashboard and journey suites out on the CI runner.
 *
 * Adding an icon name to backend/frontend journey content means adding it
 * here too; an unknown name falls back to the caller's default.
 */
export type IconComponent = typeof Circle;

export const JOURNEY_ICONS: Readonly<Record<string, IconComponent>> = {
  Anchor,
  ArrowUpRight,
  Award,
  Banknote,
  Beaker,
  Bell,
  BellRing,
  Bookmark,
  BookMarked,
  BookmarkPlus,
  BookOpen,
  CalendarCheck,
  CalendarClock,
  CalendarDays,
  CalendarX,
  CheckCircle2,
  Circle,
  ClipboardCheck,
  ClipboardList,
  Cloud,
  Compass,
  Crown,
  Edit3,
  Eye,
  Filter,
  Flag,
  Footprints,
  GitCompare,
  Heart,
  HeartOff,
  Mail,
  MailCheck,
  MailOpen,
  Map,
  MapPin,
  MessageCircle,
  MoonStar,
  Radar,
  RefreshCw,
  RotateCw,
  Route,
  Sailboat,
  ScrollText,
  Search,
  Send,
  Share2,
  Sparkles,
  Star,
  TrendingDown,
  Trophy,
  Wallet,
  Waypoints,
  XCircle,
  Zap
};

/** Get an icon component by name, or return the supplied fallback. */
export function lookupIcon<T extends IconComponent>(name: string | undefined, fallback: T): IconComponent | T {
	if (!name) return fallback;
	return JOURNEY_ICONS[name] ?? fallback;
}
