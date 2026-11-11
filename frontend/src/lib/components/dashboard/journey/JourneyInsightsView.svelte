<script lang="ts">
  import { BarChart3, Clock, Calendar, Waves, MapPin, Sparkles } from '@lucide/svelte';
  import { fly } from 'svelte/transition';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import JourneyCalendarHeatmap from './JourneyCalendarHeatmap.svelte';
  import {
    JOURNEY_CATEGORY_LABELS_BY_NAME,
    JOURNEY_CATEGORY_BAR_CLASS_BY_NAME
  } from './journeyConstants';

  const insights = $derived(journeyStore.insights);

  // Category display labels + bar colors come from the canonical
  // `JOURNEY_CATEGORY_META` table in `journeyConstants.ts`. Same source as the
  // filter chip row, so labels stay in lockstep — no more "Broker" vs
  // "Broker contact" drift (T-0454).

  const categoryEntries = $derived.by(() => {
    if (!insights) return [] as Array<{ name: string; count: number; pct: number; colorClass: string }>;
    const total = Object.values(insights.categoryCounts).reduce((a, b) => a + b, 0) || 1;
    return Object.entries(insights.categoryCounts)
      .map(([name, count]) => ({
        name: JOURNEY_CATEGORY_LABELS_BY_NAME[name] ?? name,
        count,
        pct: Math.round((count / total) * 100),
        colorClass: JOURNEY_CATEGORY_BAR_CLASS_BY_NAME[name] ?? 'bg-neutral-500'
      }))
      .sort((a, b) => b.count - a.count);
  });

  // Client-side distributions computed from the event feed's boat context.
  // These don't need a backend round-trip because the boat specs are already
  // embedded in each event's `boat` field.
  interface DistroBucket { label: string; count: number; pct: number }

  const boatStats = $derived.by(() => {
    const byMake = new Map<string, number>();
    const lengths: number[] = [];
    const prices: number[] = [];
    const seenBoats = new Set<number>();

    for (const e of journeyStore.events) {
      const boat = e.boat;
      if (!boat?.boatListingId || seenBoats.has(boat.boatListingId)) continue;
      seenBoats.add(boat.boatListingId);
      if (boat.make) {
        byMake.set(boat.make, (byMake.get(boat.make) ?? 0) + 1);
      }
      if (typeof boat.lengthFeet === 'number' && boat.lengthFeet > 0) {
        lengths.push(boat.lengthFeet);
      }
      if (typeof boat.price === 'number' && boat.price > 0) {
        prices.push(boat.price);
      }
    }

    // Top 5 makes + "Other" bucket.
    const sortedMakes = [...byMake.entries()].sort((a, b) => b[1] - a[1]);
    const topMakes = sortedMakes.slice(0, 5);
    const otherCount = sortedMakes.slice(5).reduce((sum, [, c]) => sum + c, 0);
    const totalMakes = sortedMakes.reduce((sum, [, c]) => sum + c, 0) || 1;
    const makeDistribution: DistroBucket[] = topMakes.map(([label, count]) => ({
      label,
      count,
      pct: Math.round((count / totalMakes) * 100)
    }));
    if (otherCount > 0) {
      makeDistribution.push({
        label: 'Other',
        count: otherCount,
        pct: Math.round((otherCount / totalMakes) * 100)
      });
    }

    // Length buckets (ft): <30, 30-35, 36-40, 41-45, 46-50, 50+
    const lengthBuckets = [
      { label: '< 30 ft', min: 0, max: 30 },
      { label: '30–35 ft', min: 30, max: 36 },
      { label: '36–40 ft', min: 36, max: 41 },
      { label: '41–45 ft', min: 41, max: 46 },
      { label: '46–50 ft', min: 46, max: 51 },
      { label: '50+ ft', min: 51, max: Infinity }
    ];
    const lengthCounts = lengthBuckets.map((b) => ({
      ...b,
      count: lengths.filter((l) => l >= b.min && l < b.max).length
    }));
    const totalLengths = lengths.length || 1;
    const lengthDistribution: DistroBucket[] = lengthCounts.map((b) => ({
      label: b.label,
      count: b.count,
      pct: Math.round((b.count / totalLengths) * 100)
    }));
    const medianLength = lengths.length > 0
      ? lengths.slice().sort((a, b) => a - b)[Math.floor(lengths.length / 2)]
      : null;

    // Price buckets in $
    const priceBuckets = [
      { label: '< $50k', min: 0, max: 50_000 },
      { label: '$50–100k', min: 50_000, max: 100_000 },
      { label: '$100–200k', min: 100_000, max: 200_000 },
      { label: '$200–500k', min: 200_000, max: 500_000 },
      { label: '$500k+', min: 500_000, max: Infinity }
    ];
    const priceCounts = priceBuckets.map((b) => ({
      ...b,
      count: prices.filter((p) => p >= b.min && p < b.max).length
    }));
    const totalPrices = prices.length || 1;
    const priceDistribution: DistroBucket[] = priceCounts.map((b) => ({
      label: b.label,
      count: b.count,
      pct: Math.round((b.count / totalPrices) * 100)
    }));
    const medianPrice = prices.length > 0
      ? prices.slice().sort((a, b) => a - b)[Math.floor(prices.length / 2)]
      : null;

    return {
      makeDistribution,
      lengthDistribution,
      priceDistribution,
      medianLength,
      medianPrice,
      totalBoats: seenBoats.size
    };
  });

  function formatUsd(n: number | null): string {
    if (n == null) return '—';
    if (n >= 1_000_000) return `$${(n / 1_000_000).toFixed(1)}M`;
    if (n >= 1_000) return `$${Math.round(n / 1_000)}k`;
    return `$${n.toLocaleString()}`;
  }

  /**
   * Decision velocity: median days between InterestStatusChanged transitions.
   * Specifically measures how long a boat stays in one status before the user
   * moves it to the next one. A low number = decisive buyer, a high number =
   * deliberate. Computed client-side from the event feed.
   */
  const decisionVelocity = $derived.by(() => {
    const transitionsByBoat = new Map<number, number[]>();
    for (const e of journeyStore.events) {
      if (e.type !== 42) continue; // InterestStatusChanged
      const id = e.boat?.boatListingId;
      if (id == null) continue;
      const arr = transitionsByBoat.get(id) ?? [];
      arr.push(new Date(e.timestamp).getTime());
      transitionsByBoat.set(id, arr);
    }
    // For each boat with 2+ transitions, compute the gaps between consecutive
    // changes and take the median across all boats.
    const allGapDays: number[] = [];
    for (const timestamps of transitionsByBoat.values()) {
      if (timestamps.length < 2) continue;
      timestamps.sort((a, b) => a - b);
      for (let i = 1; i < timestamps.length; i++) {
        allGapDays.push((timestamps[i] - timestamps[i - 1]) / 86_400_000);
      }
    }
    if (allGapDays.length === 0) return null;
    allGapDays.sort((a, b) => a - b);
    const median = allGapDays[Math.floor(allGapDays.length / 2)];
    return Math.max(1, Math.round(median));
  });

  /**
   * Active day-of-week + active hour block — computed from raw event
   * timestamps rather than waiting on a backend aggregate. "Peak" day/hour
   * = the bucket with the most events, normalized to human labels.
   */
  const activeDayOfWeek = $derived.by(() => {
    const counts = new Array(7).fill(0);
    for (const e of journeyStore.events) {
      const d = new Date(e.timestamp);
      counts[d.getDay()]++;
    }
    const peak = counts.indexOf(Math.max(...counts));
    if (counts[peak] === 0) return null;
    return ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'][peak];
  });

  const activeHourBlock = $derived.by(() => {
    // 4-hour buckets: 0-3, 4-7, 8-11, 12-15, 16-19, 20-23.
    const blocks = [0, 0, 0, 0, 0, 0];
    const labels = ['12–4am', '4–8am', '8am–12pm', '12–4pm', '4–8pm', '8pm–12am'];
    for (const e of journeyStore.events) {
      const d = new Date(e.timestamp);
      const idx = Math.floor(d.getHours() / 4);
      blocks[idx]++;
    }
    const peak = blocks.indexOf(Math.max(...blocks));
    if (blocks[peak] === 0) return null;
    return labels[peak];
  });
</script>

<div class="space-y-6" data-testid="journey-insights-view">
  {#if !insights}
    <div class="rounded-2xl border border-border/60 dark:border-neutral-700/50 bg-card dark:bg-neutral-900/60 p-12 text-center">
      <BarChart3 class="w-10 h-10 mx-auto text-neutral-300 dark:text-neutral-700 mb-3" />
      <p class="text-neutral-600 dark:text-neutral-400">Insights will appear here once you've built up some voyage history.</p>
    </div>
  {:else}
    <!-- Big stat grid -->
    {@const cards = [
      { icon: Waves, label: 'Nautical miles', value: Math.round(insights.totalNauticalMiles).toLocaleString(), iconClass: 'text-ocean-600 dark:text-ocean-400' },
      { icon: MapPin, label: 'Ports visited', value: insights.portsVisited.toLocaleString(), iconClass: 'text-rose-600 dark:text-rose-400' },
      { icon: Calendar, label: 'Days at sea', value: insights.daysAtSea.toLocaleString(), iconClass: 'text-emerald-600 dark:text-emerald-400' },
      { icon: Clock, label: 'Log entries', value: insights.totalEvents.toLocaleString(), iconClass: 'text-amber-600 dark:text-amber-400' }
    ]}
    <div class="grid grid-cols-2 md:grid-cols-4 gap-3">
      {#each cards as card, i}
        {@const Icon = card.icon}
        <div
          class="rounded-2xl border border-border/60 dark:border-neutral-700/50
            bg-card dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-1 p-4"
          in:fly={{ y: 10, duration: 300, delay: i * 40 }}
        >
          <div class="flex items-center gap-2 mb-1">
            <Icon class="w-4 h-4 {card.iconClass}" />
            <span class="text-[10px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold">
              {card.label}
            </span>
          </div>
          <div class="text-3xl font-bold text-neutral-900 dark:text-white tabular-nums">{card.value}</div>
        </div>
      {/each}
    </div>

    <!-- Activity calendar heatmap -->
    <JourneyCalendarHeatmap />

    <!-- Quick-hit insight pills: peak day, peak hour, decision velocity.
         Renders only when we have enough signal to make them meaningful. -->
    {#if activeDayOfWeek || activeHourBlock || decisionVelocity != null}
      <div class="flex flex-wrap gap-2">
        {#if activeDayOfWeek}
          <div
            class="flex items-center gap-2 px-3 py-2 rounded-xl
              border border-emerald-200/60 dark:border-emerald-800/40
              bg-gradient-to-br from-emerald-50/70 to-teal-50/50
              dark:from-emerald-950/30 dark:to-teal-950/20"
            in:fly={{ y: 6, duration: 280 }}
          >
            <Calendar class="w-4 h-4 text-emerald-600 dark:text-emerald-400" />
            <div>
              <div class="text-[9px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold">
                Most active day
              </div>
              <div class="text-sm font-bold text-neutral-900 dark:text-white">{activeDayOfWeek}</div>
            </div>
          </div>
        {/if}
        {#if activeHourBlock}
          <div
            class="flex items-center gap-2 px-3 py-2 rounded-xl
              border border-ocean-200/60 dark:border-ocean-800/40
              bg-gradient-to-br from-ocean-50/70 to-sky-50/50
              dark:from-ocean-950/30 dark:to-sky-950/20"
            in:fly={{ y: 6, duration: 280, delay: 40 }}
          >
            <Clock class="w-4 h-4 text-ocean-600 dark:text-ocean-400" />
            <div>
              <div class="text-[9px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold">
                Peak hours
              </div>
              <div class="text-sm font-bold text-neutral-900 dark:text-white">{activeHourBlock}</div>
            </div>
          </div>
        {/if}
        {#if decisionVelocity != null}
          <div
            class="flex items-center gap-2 px-3 py-2 rounded-xl
              border border-rose-200/60 dark:border-rose-800/40
              bg-gradient-to-br from-rose-50/70 to-orange-50/50
              dark:from-rose-950/30 dark:to-orange-950/20"
            in:fly={{ y: 6, duration: 280, delay: 80 }}
          >
            <Sparkles class="w-4 h-4 text-rose-600 dark:text-rose-400" />
            <div>
              <div class="text-[9px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold">
                Decision velocity
              </div>
              <div class="text-sm font-bold text-neutral-900 dark:text-white">
                ~{decisionVelocity}d between status changes
              </div>
            </div>
          </div>
        {/if}
      </div>
    {/if}

    <!-- Boat spec distributions — make / length / price — computed
         client-side from the embedded boat context in each event. Only
         renders if the user has interacted with enough boats to make the
         distributions meaningful. -->
    {#if boatStats.totalBoats >= 3}
      <div class="grid grid-cols-1 lg:grid-cols-3 gap-4">
        <!-- Make distribution -->
        <div
          class="rounded-2xl border border-border/60 dark:border-neutral-700/50
            bg-card dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-1 p-5"
        >
          <div class="flex items-center justify-between mb-3">
            <h3 class="text-sm font-bold text-neutral-900 dark:text-white" style="font-family: 'Cal Sans', Inter, sans-serif;">
              Top makes
            </h3>
            <span class="text-[10px] text-neutral-600 dark:text-neutral-400 font-mono">
              {boatStats.totalBoats} boats
            </span>
          </div>
          {#if boatStats.makeDistribution.length === 0}
            <p class="text-xs text-neutral-600 dark:text-neutral-400">Too few boats to pattern yet.</p>
          {:else}
            <div class="space-y-2">
              {#each boatStats.makeDistribution as bucket}
                <div>
                  <div class="flex items-center justify-between mb-1 text-[11px]">
                    <span class="font-medium text-neutral-700 dark:text-neutral-300 truncate">{bucket.label}</span>
                    <span class="font-mono tabular-nums text-neutral-600 dark:text-neutral-400 shrink-0 ml-2">
                      {bucket.count}
                    </span>
                  </div>
                  <div class="h-1.5 rounded-full bg-neutral-100 dark:bg-neutral-800 overflow-hidden">
                    <div
                      class="h-full rounded-full bg-gradient-to-r from-ocean-500 to-aqua-500 transition-all duration-500"
                      style:width={`${Math.max(4, bucket.pct)}%`}
                    ></div>
                  </div>
                </div>
              {/each}
            </div>
          {/if}
        </div>

        <!-- Length distribution -->
        <div
          class="rounded-2xl border border-border/60 dark:border-neutral-700/50
            bg-card dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-1 p-5"
        >
          <div class="flex items-center justify-between mb-3">
            <h3 class="text-sm font-bold text-neutral-900 dark:text-white" style="font-family: 'Cal Sans', Inter, sans-serif;">
              Boat length
            </h3>
            {#if boatStats.medianLength != null}
              <span class="text-[10px] text-neutral-600 dark:text-neutral-400 font-mono">
                median {Math.round(boatStats.medianLength)} ft
              </span>
            {/if}
          </div>
          <div class="flex items-end gap-1.5 h-20">
            {#each boatStats.lengthDistribution as bucket}
              <div class="flex-1 flex flex-col items-center justify-end">
                <div
                  class="w-full rounded-t-md bg-gradient-to-t from-emerald-500 to-teal-400 transition-all duration-500"
                  style:height={`${Math.max(6, bucket.pct)}%`}
                  title="{bucket.label}: {bucket.count}"
                ></div>
              </div>
            {/each}
          </div>
          <div class="flex items-start gap-1.5 mt-1">
            {#each boatStats.lengthDistribution as bucket}
              <div class="flex-1 text-[9px] text-center text-neutral-600 dark:text-neutral-400 truncate">
                {bucket.label}
              </div>
            {/each}
          </div>
        </div>

        <!-- Price distribution -->
        <div
          class="rounded-2xl border border-border/60 dark:border-neutral-700/50
            bg-card dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-1 p-5"
        >
          <div class="flex items-center justify-between mb-3">
            <h3 class="text-sm font-bold text-neutral-900 dark:text-white" style="font-family: 'Cal Sans', Inter, sans-serif;">
              Price range
            </h3>
            {#if boatStats.medianPrice != null}
              <span class="text-[10px] text-neutral-600 dark:text-neutral-400 font-mono">
                median {formatUsd(boatStats.medianPrice)}
              </span>
            {/if}
          </div>
          <div class="flex items-end gap-1.5 h-20">
            {#each boatStats.priceDistribution as bucket}
              <div class="flex-1 flex flex-col items-center justify-end">
                <div
                  class="w-full rounded-t-md bg-gradient-to-t from-rose-500 to-orange-400 transition-all duration-500"
                  style:height={`${Math.max(6, bucket.pct)}%`}
                  title="{bucket.label}: {bucket.count}"
                ></div>
              </div>
            {/each}
          </div>
          <div class="flex items-start gap-1.5 mt-1">
            {#each boatStats.priceDistribution as bucket}
              <div class="flex-1 text-[9px] text-center text-neutral-600 dark:text-neutral-400 truncate">
                {bucket.label}
              </div>
            {/each}
          </div>
        </div>
      </div>
    {/if}

    <!-- Category breakdown -->
    <div
      class="rounded-2xl border border-border/60 dark:border-neutral-700/50
        bg-card dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-1 p-5"
    >
      <h3 class="text-base font-bold text-neutral-900 dark:text-white mb-4" style="font-family: 'Cal Sans', Inter, sans-serif;">
        Activity breakdown
      </h3>
      {#if categoryEntries.length === 0}
        <p class="text-sm text-neutral-600 dark:text-neutral-400">No activity to show yet.</p>
      {:else}
        <div class="space-y-3">
          {#each categoryEntries as entry}
            <div>
              <div class="flex items-center justify-between mb-1 text-xs">
                <span class="font-medium text-neutral-700 dark:text-neutral-300">{entry.name}</span>
                <span class="font-mono tabular-nums text-neutral-600 dark:text-neutral-400">
                  {entry.count} · {entry.pct}%
                </span>
              </div>
              <div class="h-2 rounded-full bg-neutral-100 dark:bg-neutral-800 overflow-hidden">
                <div
                  class="h-full rounded-full transition-all duration-500 {entry.colorClass}"
                  style:width={`${entry.pct}%`}
                ></div>
              </div>
            </div>
          {/each}
        </div>
      {/if}
    </div>

    <!-- Captain's Log — prose paragraph hero beat -->
    {#if insights.storyParagraph}
      <div
        class="relative overflow-hidden rounded-2xl border border-ocean-200/60 dark:border-ocean-800/50
          bg-gradient-to-br from-ocean-50/80 via-aqua-50/60 to-sky-50/80
          dark:from-ocean-950/40 dark:via-aqua-950/30 dark:to-slate-900/50
          shadow-depth-2 p-6 md:p-8"
      >
        <div class="absolute top-4 left-4 pointer-events-none">
          <div class="w-10 h-10 rounded-xl bg-gradient-to-br from-ocean-500 to-aqua-500 flex items-center justify-center shadow-ocean">
            <Sparkles class="w-5 h-5 text-white" />
          </div>
        </div>
        <div class="pl-14">
          <div class="text-xs uppercase tracking-[0.18em] text-ocean-700 dark:text-ocean-300 font-bold mb-1">
            Captain's Log
          </div>
          <h3
            class="text-xl md:text-2xl font-bold text-neutral-900 dark:text-white mb-3"
            style="font-family: 'Cal Sans', Inter, sans-serif;"
          >
            Summary
          </h3>
          <p class="text-base md:text-lg text-neutral-700 dark:text-neutral-300 leading-relaxed italic" style="font-family: 'Merriweather', Georgia, serif;">
            {insights.storyParagraph}
          </p>
        </div>
      </div>
    {/if}

    <!-- Narrative bullet lines -->
    <div
      class="rounded-2xl border border-border/60 dark:border-neutral-700/50
        bg-card dark:bg-neutral-900/60
        shadow-depth-1 p-5"
    >
      <div class="flex items-center gap-2 mb-3">
        <BarChart3 class="w-4 h-4 text-ocean-600 dark:text-ocean-400" />
        <h3 class="text-base font-bold text-neutral-900 dark:text-white" style="font-family: 'Cal Sans', Inter, sans-serif;">
          Voyage patterns
        </h3>
      </div>
      {#if insights.narrativeLines.length === 0}
        <p class="text-sm text-neutral-600 dark:text-neutral-400">Keep sailing — patterns will emerge as you build your logbook.</p>
      {:else}
        <ul class="space-y-2">
          {#each insights.narrativeLines as line, i}
            <li
              class="flex items-start gap-2 text-sm text-neutral-700 dark:text-neutral-300"
              in:fly={{ x: -10, duration: 280, delay: i * 60 }}
            >
              <span class="mt-1.5 w-1.5 h-1.5 rounded-full bg-gradient-to-br from-ocean-400 to-aqua-500 shrink-0"></span>
              <span>{line}</span>
            </li>
          {/each}
        </ul>
      {/if}
    </div>
  {/if}
</div>
