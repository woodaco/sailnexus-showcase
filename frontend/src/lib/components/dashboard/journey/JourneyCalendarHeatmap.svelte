<script lang="ts">
  /**
   * Activity calendar heatmap — a GitHub-contribution-style grid where each
   * cell is a calendar day and the color intensity encodes event count on
   * that day. Spans from the first event to today (or the most recent event,
   * whichever is later).
   *
   * Intentionally client-side: we already have the full event list in the
   * store, and computing the per-day buckets on the fly is cheap even for
   * thousands of events.
   */

  import { fly } from 'svelte/transition';
  import { Calendar } from '@lucide/svelte';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';

  const events = $derived(journeyStore.chronological);

  interface DayCell {
    dateKey: string; // YYYY-MM-DD
    date: Date;
    count: number;
    intensity: 0 | 1 | 2 | 3 | 4; // heat level
  }

  const grid = $derived.by(() => {
    if (events.length === 0) {
      return { weeks: [] as DayCell[][], months: [] as Array<{ label: string; weekIndex: number }>, maxCount: 0, totalDays: 0 };
    }

    // Span from first event to today (or last event — later).
    const firstMs = new Date(events[0].timestamp).getTime();
    const lastEventMs = new Date(events[events.length - 1].timestamp).getTime();
    const lastMs = Math.max(lastEventMs, Date.now());

    // Snap to calendar day boundaries in local time.
    const startDate = new Date(firstMs);
    startDate.setHours(0, 0, 0, 0);
    const endDate = new Date(lastMs);
    endDate.setHours(23, 59, 59, 999);

    // Align start to the beginning of its week (Sunday = 0).
    const alignedStart = new Date(startDate);
    alignedStart.setDate(alignedStart.getDate() - alignedStart.getDay());

    // Build per-day event count.
    const counts = new Map<string, number>();
    for (const e of events) {
      const d = new Date(e.timestamp);
      const key = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
      counts.set(key, (counts.get(key) ?? 0) + 1);
    }

    let maxCount = 0;
    for (const v of counts.values()) if (v > maxCount) maxCount = v;

    const weeks: DayCell[][] = [];
    const months: Array<{ label: string; weekIndex: number }> = [];
    let currentMonth = -1;
    let week: DayCell[] = [];
    const cursor = new Date(alignedStart);
    let weekIndex = 0;

    while (cursor <= endDate) {
      const dateKey = `${cursor.getFullYear()}-${String(cursor.getMonth() + 1).padStart(2, '0')}-${String(cursor.getDate()).padStart(2, '0')}`;
      const count = cursor < startDate ? 0 : (counts.get(dateKey) ?? 0);
      week.push({
        dateKey,
        date: new Date(cursor),
        count,
        intensity: intensityFor(count, maxCount)
      });

      if (cursor.getMonth() !== currentMonth && cursor.getDate() <= 7 && cursor >= startDate) {
        currentMonth = cursor.getMonth();
        months.push({
          label: cursor.toLocaleDateString(undefined, { month: 'short' }),
          weekIndex
        });
      }

      if (week.length === 7) {
        weeks.push(week);
        week = [];
        weekIndex++;
      }
      cursor.setDate(cursor.getDate() + 1);
    }
    if (week.length > 0) {
      // Pad the final week with empty placeholder cells so the grid stays rectangular.
      while (week.length < 7) {
        week.push({ dateKey: `pad-${week.length}`, date: new Date(0), count: -1, intensity: 0 });
      }
      weeks.push(week);
    }

    const totalDays = [...counts.values()].length;
    return { weeks, months, maxCount, totalDays };
  });

  function intensityFor(count: number, max: number): 0 | 1 | 2 | 3 | 4 {
    if (count <= 0) return 0;
    if (max <= 1) return 2;
    const ratio = count / max;
    if (ratio >= 0.75) return 4;
    if (ratio >= 0.5) return 3;
    if (ratio >= 0.25) return 2;
    return 1;
  }

  function cellClass(cell: DayCell): string {
    if (cell.count < 0) return 'bg-transparent'; // padding cell
    switch (cell.intensity) {
      case 0:
        return 'bg-neutral-200/60 dark:bg-neutral-800/50';
      case 1:
        return 'bg-ocean-200 dark:bg-ocean-900/60';
      case 2:
        return 'bg-ocean-400 dark:bg-ocean-700';
      case 3:
        return 'bg-ocean-500 dark:bg-ocean-500';
      case 4:
        return 'bg-ocean-600 dark:bg-ocean-400';
    }
  }

  function formatCellTooltip(cell: DayCell): string {
    if (cell.count < 0) return '';
    const dateStr = cell.date.toLocaleDateString(undefined, {
      weekday: 'long',
      month: 'long',
      day: 'numeric',
      year: 'numeric'
    });
    const countStr = cell.count === 0 ? 'No entries' : cell.count === 1 ? '1 entry' : `${cell.count} entries`;
    return `${dateStr} · ${countStr}`;
  }
</script>

{#if grid.weeks.length > 0}
  <div
    class="rounded-2xl border border-border/60 dark:border-neutral-700/50
      bg-card dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-1 p-5"
    data-testid="journey-calendar-heatmap"
    in:fly={{ y: 10, duration: 300 }}
  >
    <div class="flex items-center justify-between mb-3 gap-3 flex-wrap">
      <div class="flex items-center gap-2">
        <Calendar class="w-4 h-4 text-ocean-600 dark:text-ocean-400" />
        <h3 class="text-base font-bold text-neutral-900 dark:text-white" style="font-family: 'Cal Sans', Inter, sans-serif;">
          Activity heatmap
        </h3>
      </div>
      <div class="text-[11px] text-neutral-600 dark:text-neutral-400">
        {grid.totalDays} active day{grid.totalDays === 1 ? '' : 's'} · peak of {grid.maxCount} on the busiest day
      </div>
    </div>

    <!-- Month labels strip -->
    <div class="flex items-center gap-1 mb-1 overflow-x-auto">
      <!-- Day labels gutter -->
      <div class="w-8 shrink-0"></div>
      <div class="flex gap-[3px] min-w-0">
        {#each grid.weeks as _, wi}
          {@const monthForWeek = grid.months.find((m) => m.weekIndex === wi)}
          <div class="w-[11px] text-[9px] font-mono text-neutral-600 dark:text-neutral-400 tabular-nums text-center shrink-0">
            {monthForWeek?.label ?? ''}
          </div>
        {/each}
      </div>
    </div>

    <!-- Grid: day labels on the left, weeks as columns on the right -->
    <div class="flex gap-1 overflow-x-auto pb-1">
      <!-- Day-of-week labels column (Mon/Wed/Fri only to save space) -->
      <div class="w-8 shrink-0 flex flex-col gap-[3px]">
        {#each ['', 'Mon', '', 'Wed', '', 'Fri', ''] as label}
          <div class="h-[11px] text-[9px] font-mono text-neutral-600 dark:text-neutral-400 leading-[11px]">
            {label}
          </div>
        {/each}
      </div>

      <!-- Week columns -->
      <div class="flex gap-[3px] min-w-0">
        {#each grid.weeks as week}
          <div class="flex flex-col gap-[3px] shrink-0">
            {#each week as cell (cell.dateKey)}
              <div
                class="w-[11px] h-[11px] rounded-sm {cellClass(cell)} hover:ring-2 hover:ring-ocean-400/50 transition-all"
                title={formatCellTooltip(cell)}
              ></div>
            {/each}
          </div>
        {/each}
      </div>
    </div>

    <!-- Legend -->
    <div class="mt-3 flex items-center justify-end gap-2 text-[10px] text-neutral-600 dark:text-neutral-400">
      <span>Less</span>
      <div class="flex gap-[3px]">
        <div class="w-[11px] h-[11px] rounded-sm bg-neutral-200/60 dark:bg-neutral-800/50"></div>
        <div class="w-[11px] h-[11px] rounded-sm bg-ocean-200 dark:bg-ocean-900/60"></div>
        <div class="w-[11px] h-[11px] rounded-sm bg-ocean-400 dark:bg-ocean-700"></div>
        <div class="w-[11px] h-[11px] rounded-sm bg-ocean-500 dark:bg-ocean-500"></div>
        <div class="w-[11px] h-[11px] rounded-sm bg-ocean-600 dark:bg-ocean-400"></div>
      </div>
      <span>More</span>
    </div>
  </div>
{/if}
