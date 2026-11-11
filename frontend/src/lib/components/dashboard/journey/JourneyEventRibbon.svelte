<script lang="ts">
  /**
   * The Event Ribbon — the visual spine of The Voyage.
   *
   * X-axis is event-index (0 .. N-1), NOT calendar time. That kills the "blank
   * gap" problem for voyages with bursts of activity separated by real dead
   * weeks: every event is evenly spaced on the track, the cursor sweeps the
   * ribbon at a constant visual rate, and scrubbing snaps to event boundaries.
   *
   * Three modes:
   *   - compact  — single row of event glyphs, category-colored (default)
   *   - layered  — stage lane + boat-thread lane + atlas lane
   *   - detailed — zoomable textual labels for power users
   *
   * Stage chapter bands and narrative callouts live above the track. Playback
   * is handed off to {@link createJourneyPlayback}; this component owns the
   * visual only.
   */

  import { onMount, onDestroy } from 'svelte';
  import { ChevronLeft, ChevronRight, Sparkles } from '@lucide/svelte';
    import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import {
    type JourneyCallout,
    type JourneyEvent
  } from '$lib/types/journey';
  import {
    createJourneyPlayback,
    type JourneyPlaybackHandle
  } from './JourneyPlayback';
  import {
    CONFETTI_DURATION_MS,
    MIN_VOYAGE_EVENTS_FOR_PLAYBACK
  } from './journeyConstants';
  import RibbonControls from './ribbon/RibbonControls.svelte';
  import {
    chapterColorForStage,
    iconForCallout,
    glyphForEvent,
    laneForEvent
  } from './ribbon/ribbonGlyphs';

  type RibbonMode = 'compact' | 'layered' | 'detailed';

  let mode = $state<RibbonMode>('compact');
  let trackEl = $state<HTMLDivElement | null>(null);
  let playback: JourneyPlaybackHandle | null = null;
  let dragging = $state(false);
  let hoverEventIdx = $state<number | null>(null);
  let confettiActive = $state(false);
  let zoomRange = $state<[number, number] | null>(null); // for detailed mode
  const GLYPH_MIN = 6;

  const events = $derived(journeyStore.chronological);
  const callouts = $derived(journeyStore.callouts);
  const stages = $derived(journeyStore.stages);
  const cursorIdx = $derived(journeyStore.cursorEventIndex);
  const legFrac = $derived(journeyStore.legProgress);
  const playbackKind = $derived(journeyStore.playback.kind);
  const isPlaying = $derived(playbackKind === 'playing');
  const isEnded = $derived(playbackKind === 'ended');
  const speed = $derived(journeyStore.playbackSpeed);
  const targetDurationMs = $derived(journeyStore.playbackTargetDurationMs);
  const highlightedIds = $derived(journeyStore.highlightedEventIds);
  const hasHighlight = $derived(highlightedIds.size > 0);

  const visibleRange = $derived.by<[number, number]>(() => {
    if (mode === 'detailed' && zoomRange) return zoomRange;
    return [0, events.length - 1];
  });

  const visibleEvents = $derived.by(() => {
    const [from, to] = visibleRange;
    if (from < 0 || to < from) return [] as Array<{ event: JourneyEvent; idx: number }>;
    const items: Array<{ event: JourneyEvent; idx: number }> = [];
    for (let i = from; i <= to; i++) items.push({ event: events[i], idx: i });
    return items;
  });

  const cursorFraction = $derived.by(() => {
    if (events.length < 2) return 0;
    const [from, to] = visibleRange;
    const denom = Math.max(1, to - from);
    if (cursorIdx >= events.length - 1) return 1;
    if (cursorIdx < from) return 0;
    if (cursorIdx > to) return 1;
    return (cursorIdx - from + legFrac) / denom;
  });

  const chapterBands = $derived.by(() => {
    if (events.length < 2 || stages.length === 0) return [] as Array<{
      start: number; end: number; code: number; name: string; colorClass: string;
    }>;
    const reached = stages
      .filter((s) => s.isReached && s.enteredAt != null)
      .sort((a, b) => new Date(a.enteredAt!).getTime() - new Date(b.enteredAt!).getTime());
    if (reached.length === 0) return [];
    const [from, to] = visibleRange;
    const denom = Math.max(1, to - from);
    const entryIdxs: Array<{ code: number; name: string; idx: number }> = [];
    for (const stage of reached) {
      const stageMs = new Date(stage.enteredAt!).getTime();
      let entryIdx = 0;
      for (let i = 0; i < events.length; i++) {
        if (new Date(events[i].timestamp).getTime() >= stageMs) {
          entryIdx = i;
          break;
        }
        entryIdx = events.length - 1;
      }
      entryIdxs.push({ code: stage.code, name: stage.name, idx: entryIdx });
    }
    const bands: Array<{ start: number; end: number; code: number; name: string; colorClass: string }> = [];
    for (let i = 0; i < entryIdxs.length; i++) {
      const a = entryIdxs[i].idx;
      const b = i + 1 < entryIdxs.length ? entryIdxs[i + 1].idx : events.length - 1;
      const startVis = Math.max(from, a);
      const endVis = Math.min(to, b);
      if (endVis <= startVis) continue;
      bands.push({
        start: (startVis - from) / denom,
        end: (endVis - from) / denom,
        code: entryIdxs[i].code,
        name: entryIdxs[i].name,
        colorClass: chapterColorForStage(entryIdxs[i].code)
      });
    }
    return bands;
  });


  const calloutChips = $derived.by(() => {
    if (!callouts || events.length === 0) return [];
    const [from, to] = visibleRange;
    const denom = Math.max(1, to - from);
    const tsToIdx = new Map<number, number>();
    for (let i = 0; i < events.length; i++) tsToIdx.set(new Date(events[i].timestamp).getTime(), i);
    const result: Array<{
      callout: JourneyCallout;
      fraction: number;
      icon: typeof Sparkles;
    }> = [];
    for (const c of callouts) {
      const ms = new Date(c.timestamp).getTime();
      // Find nearest event index by timestamp proximity.
      let idx = 0;
      for (let i = 0; i < events.length; i++) {
        const ets = new Date(events[i].timestamp).getTime();
        if (ets <= ms) idx = i;
        else break;
      }
      if (idx < from || idx > to) continue;
      result.push({
        callout: c,
        fraction: (idx - from) / denom,
        icon: iconForCallout(c.kind, c.icon)
      });
    }
    return result;
  });




  const cursorLabel = $derived.by(() => {
    if (events.length === 0) return '';
    const ev = events[Math.max(0, Math.min(events.length - 1, cursorIdx))];
    const d = new Date(ev.timestamp);
    return d.toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: 'numeric' });
  });

  const voyageRange = $derived.by(() => {
    if (events.length === 0) return '';
    const first = new Date(events[0].timestamp).toLocaleDateString(undefined, { month: 'short', year: 'numeric' });
    const last = new Date(events[events.length - 1].timestamp).toLocaleDateString(undefined, { month: 'short', year: 'numeric' });
    return first === last ? first : `${first} — ${last}`;
  });

  onMount(() => {
    playback = createJourneyPlayback(journeyStore);
    playback.onComplete(() => {
      // Respect prefers-reduced-motion — no confetti burst for users who
      // opt out of decorative motion. The Replay button still appears.
      const reduce = typeof window !== 'undefined'
        && window.matchMedia?.('(prefers-reduced-motion: reduce)').matches === true;
      if (reduce) return;
      confettiActive = true;
      setTimeout(() => { confettiActive = false; }, CONFETTI_DURATION_MS);
    });
  });

  onDestroy(() => {
    playback?.destroy();
    playback = null;
  });

  function idxFromPointer(ev: PointerEvent): number | null {
    if (!trackEl) return null;
    const rect = trackEl.getBoundingClientRect();
    const fraction = Math.max(0, Math.min(1, (ev.clientX - rect.left) / rect.width));
    const [from, to] = visibleRange;
    const range = Math.max(0, to - from);
    return Math.round(from + fraction * range);
  }

  function scrubToIndex(idx: number) {
    if (!playback || events.length === 0) return;
    const clamped = Math.max(0, Math.min(events.length - 1, idx));
    const ms = new Date(events[clamped].timestamp).getTime();
    playback.scrubTo(ms);
  }

  function handlePointerDown(ev: PointerEvent) {
    if (!trackEl || events.length < 2) return;
    dragging = true;
    trackEl.setPointerCapture(ev.pointerId);
    const idx = idxFromPointer(ev);
    if (idx !== null) scrubToIndex(idx);
  }

  function handlePointerMove(ev: PointerEvent) {
    if (!trackEl) return;
    const idx = idxFromPointer(ev);
    hoverEventIdx = idx;
    if (!dragging) return;
    if (idx !== null) scrubToIndex(idx);
  }

  function handlePointerUp(ev: PointerEvent) {
    if (!dragging || !trackEl) return;
    dragging = false;
    try {
      trackEl.releasePointerCapture(ev.pointerId);
    } catch {
      // Pointer was already released by the browser; no-op.
    }
    // Settle into paused so Play resumes from the dropped event.
    if (journeyStore.playback.kind === 'scrubbing') {
      journeyStore.setPlaybackState({
        kind: 'paused',
        cursorMs: journeyStore.playback.cursorMs
      });
    }
  }

  function handlePointerLeave() {
    hoverEventIdx = null;
  }

  function togglePlayback() {
    if (!playback) return;
    if (isPlaying) playback.pause();
    else playback.play();
  }

  function replay() { playback?.replay(); }
  function changeSpeed(next: number) { journeyStore.setPlaybackSpeed(next); }
  function changeTargetDuration(ms: number) { journeyStore.setPlaybackTargetDuration(ms); }

  function stepBy(delta: number) {
    scrubToIndex(cursorIdx + delta);
  }

  function handleKeyDown(ev: KeyboardEvent) {
    if (events.length < MIN_VOYAGE_EVENTS_FOR_PLAYBACK || !playback) return;
    if (ev.key === ' ' || ev.key === 'Spacebar') {
      ev.preventDefault();
      togglePlayback();
    } else if (ev.key === '[') {
      ev.preventDefault();
      stepBy(-1);
    } else if (ev.key === ']') {
      ev.preventDefault();
      stepBy(1);
    } else if (ev.key === 'Home') {
      ev.preventDefault();
      scrubToIndex(0);
    } else if (ev.key === 'End') {
      ev.preventDefault();
      scrubToIndex(events.length - 1);
    } else if (ev.key === 'ArrowLeft') {
      ev.preventDefault();
      const ms = journeyStore.playback.cursorMs;
      const finite = Number.isFinite(ms) ? ms : new Date(events[events.length - 1].timestamp).getTime();
      playback.scrubTo(Math.max(new Date(events[0].timestamp).getTime(), finite - 86_400_000));
    } else if (ev.key === 'ArrowRight') {
      ev.preventDefault();
      const ms = journeyStore.playback.cursorMs;
      const finite = Number.isFinite(ms) ? ms : new Date(events[0].timestamp).getTime();
      playback.scrubTo(Math.min(new Date(events[events.length - 1].timestamp).getTime(), finite + 86_400_000));
    }
  }

  function setMode(next: RibbonMode) {
    mode = next;
    if (next !== 'detailed') zoomRange = null;
    else if (!zoomRange && events.length > 0) {
      // Center the zoom on the cursor.
      const width = Math.min(20, events.length);
      const half = Math.floor(width / 2);
      const from = Math.max(0, cursorIdx - half);
      const to = Math.min(events.length - 1, from + width - 1);
      zoomRange = [from, to];
    }
  }

  function zoomShift(delta: number) {
    if (!zoomRange) return;
    const [from, to] = zoomRange;
    const width = to - from;
    const nextFrom = Math.max(0, Math.min(events.length - 1 - width, from + delta));
    zoomRange = [nextFrom, nextFrom + width];
  }

  // Boat-thread colors for Layered mode.
  const boatThreadColors = $derived.by<Map<string, string>>(() => {
    const map = new Map<string, string>();
    const palette = ['#38bdf8', '#fb7185', '#fb923c', '#34d399', '#14b8a6', '#a78bfa', '#f472b6', '#fbbf24', '#60a5fa', '#f87171'];
    let i = 0;
    for (const e of events) {
      if (!e.threadKey || !e.threadKey.startsWith('boat:')) continue;
      if (!map.has(e.threadKey)) {
        map.set(e.threadKey, palette[i % palette.length]);
        i++;
      }
    }
    return map;
  });

</script>

{#if events.length >= MIN_VOYAGE_EVENTS_FOR_PLAYBACK}
  <div
    class="relative rounded-2xl border border-border/60 dark:border-neutral-700/50
      bg-card/80 dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-2
      p-4 md:p-5"
    data-testid="journey-event-ribbon"
  >
    {#if confettiActive}
      <div class="pointer-events-none absolute inset-0 overflow-hidden rounded-2xl z-20">
        {#each Array.from({ length: 40 }) as _, i}
          {@const xPct = (i * 2.5) % 100}
          {@const delay = (i * 35) % 800}
          {@const hue = (i * 37) % 360}
          <span
            class="absolute top-1/2 w-2 h-3 rounded-sm"
            style="left: {xPct}%; background: hsl({hue}, 85%, 60%); animation: journey-confetti-burst 2s ease-out {delay}ms forwards; transform-origin: center;"
          ></span>
        {/each}
      </div>
    {/if}

    <!-- Header row -->
    <RibbonControls
      {mode}
      {isPlaying}
      {isEnded}
      {speed}
      {targetDurationMs}
      onTogglePlay={togglePlayback}
      onReplay={replay}
      onStep={stepBy}
      onSetMode={setMode}
      onChangeSpeed={changeSpeed}
      onChangeTargetDuration={changeTargetDuration}
    />

    <!-- Label row -->
    <div class="flex items-center justify-between mb-2 text-xs">
      <span class="font-mono tabular-nums text-ocean-700 dark:text-ocean-300 font-bold">
        {cursorLabel}
      </span>
      <span class="font-mono uppercase tracking-wider text-neutral-600 dark:text-neutral-400">
        {voyageRange}
      </span>
    </div>

    <!-- Callout chips row -->
    {#if calloutChips.length > 0 && mode !== 'detailed'}
      <div class="relative h-6 mb-1">
        {#each calloutChips as cc (cc.callout.timestamp + cc.callout.title)}
          {@const CallIcon = cc.icon}
          <div
            class="absolute -translate-x-1/2 pointer-events-auto"
            style:left={`${cc.fraction * 100}%`}
            title={`${cc.callout.title}${cc.callout.body ? ' — ' + cc.callout.body : ''}`}
          >
            <div
              class="inline-flex items-center gap-1 px-1.5 py-0.5 rounded-full
                bg-slate-900/80 border border-{cc.callout.accent}/60
                text-[9px] uppercase tracking-wider text-{cc.callout.accent} font-bold
                whitespace-nowrap shadow-[0_2px_8px_rgba(0,0,0,0.3)]"
            >
              <CallIcon class="w-2.5 h-2.5" />
              <span class="hidden md:inline">{cc.callout.title}</span>
            </div>
          </div>
        {/each}
      </div>
    {/if}

    <!-- The track -->
    <div
      bind:this={trackEl}
      role="slider"
      tabindex="0"
      aria-valuemin="0"
      aria-valuemax={events.length - 1}
      aria-valuenow={cursorIdx}
      aria-valuetext={cursorLabel}
      aria-label="Voyage event timeline"
      class="relative select-none cursor-pointer touch-none
        {mode === 'layered' ? 'h-28' : 'h-16'}
        bg-gradient-to-r from-neutral-100 via-ocean-50/40 to-neutral-100
        dark:from-neutral-900 dark:via-ocean-950/40 dark:to-neutral-900
        rounded-xl border border-border/60 dark:border-neutral-700/50
        overflow-hidden"
      onpointerdown={handlePointerDown}
      onpointermove={handlePointerMove}
      onpointerup={handlePointerUp}
      onpointercancel={handlePointerUp}
      onpointerleave={handlePointerLeave}
      onkeydown={handleKeyDown}
    >
      <!-- Filled progress overlay -->
      <div
        class="absolute top-0 bottom-0 left-0 pointer-events-none
          bg-gradient-to-r from-transparent via-ocean-400/10 to-ocean-400/25"
        style:width={`${cursorFraction * 100}%`}
      ></div>

      <!-- Chapter bands -->
      {#if chapterBands.length > 0}
        <div class="absolute bottom-0 left-0 right-0 h-1.5 pointer-events-none">
          {#each chapterBands as ch}
            <div
              class="absolute top-0 bottom-0 {ch.colorClass}"
              style:left={`${ch.start * 100}%`}
              style:width={`${(ch.end - ch.start) * 100}%`}
              title={ch.name}
            ></div>
          {/each}
        </div>
      {/if}

      <!-- Compact: single row of glyphs -->
      {#if mode === 'compact'}
        {#each visibleEvents as { event, idx }}
          {@const g = glyphForEvent(event)}
          {@const fraction = idx === visibleRange[0] ? 0 : (idx - visibleRange[0]) / Math.max(1, visibleRange[1] - visibleRange[0])}
          {@const dim = hasHighlight && !highlightedIds.has(event.id) ? 0.35 : 1}
          <div
            class="absolute top-1/2 -translate-x-1/2 -translate-y-1/2 pointer-events-none"
            style:left={`${fraction * 100}%`}
            style:opacity={dim}
          >
            <div
              class="rounded-full border-2 border-white/90 shadow-[0_0_8px_currentColor]"
              style:width={`${Math.max(GLYPH_MIN, g.size)}px`}
              style:height={`${Math.max(GLYPH_MIN, g.size)}px`}
              style:background={g.color}
              style:color={g.color}
            ></div>
          </div>
        {/each}
      {/if}

      <!-- Layered: three horizontal lanes -->
      {#if mode === 'layered'}
        {#each ['stage', 'boat', 'atlas'] as lane, laneIdx}
          {@const laneTop = laneIdx === 0 ? '14%' : laneIdx === 1 ? '45%' : '75%'}
          <div
            class="absolute left-0 right-0 h-[1px] bg-neutral-300/40 dark:bg-neutral-600/40 pointer-events-none"
            style:top={laneTop}
          ></div>
          <span
            class="absolute left-2 -translate-y-1/2 text-[9px] uppercase tracking-wider
              text-neutral-600 dark:text-neutral-400 font-bold pointer-events-none z-10"
            style:top={laneTop}
          >
            {lane === 'stage' ? 'Events' : lane === 'boat' ? 'Boats' : 'Atlas'}
          </span>
        {/each}
        {#each visibleEvents as { event, idx }}
          {@const fraction = idx === visibleRange[0] ? 0 : (idx - visibleRange[0]) / Math.max(1, visibleRange[1] - visibleRange[0])}
          {@const lane = laneForEvent(event)}
          {@const g = glyphForEvent(event)}
          {@const topPct = lane === 'stage' ? '14%' : lane === 'boat' ? '45%' : '75%'}
          {@const threadColor = event.threadKey ? boatThreadColors.get(event.threadKey) : null}
          {@const color = lane === 'boat' && threadColor ? threadColor : g.color}
          {@const dim = hasHighlight && !highlightedIds.has(event.id) ? 0.35 : 1}
          <div
            class="absolute -translate-x-1/2 -translate-y-1/2 pointer-events-none"
            style:left={`${fraction * 100}%`}
            style:top={topPct}
            style:opacity={dim}
          >
            <div
              class="rounded-full border-2 border-white/90 shadow-[0_0_8px_currentColor]"
              style:width={`${Math.max(GLYPH_MIN, g.size)}px`}
              style:height={`${Math.max(GLYPH_MIN, g.size)}px`}
              style:background={color}
              style:color={color}
            ></div>
          </div>
        {/each}
      {/if}

      <!-- Detailed: labeled glyphs with event titles -->
      {#if mode === 'detailed'}
        {#each visibleEvents as { event, idx }, i}
          {@const fraction = visibleEvents.length === 1 ? 0.5 : i / (visibleEvents.length - 1)}
          {@const g = glyphForEvent(event)}
          {@const dim = hasHighlight && !highlightedIds.has(event.id) ? 0.35 : 1}
          <div
            class="absolute top-1/2 -translate-x-1/2 -translate-y-1/2 pointer-events-none"
            style:left={`${fraction * 100}%`}
            style:opacity={dim}
          >
            <div
              class="rounded-full border-2 border-white/90 shadow-[0_0_8px_currentColor]"
              style:width={`${Math.max(GLYPH_MIN, g.size + 2)}px`}
              style:height={`${Math.max(GLYPH_MIN, g.size + 2)}px`}
              style:background={g.color}
              style:color={g.color}
            ></div>
            <span
              class="absolute top-full left-1/2 -translate-x-1/2 mt-1
                text-[9px] font-semibold text-neutral-700 dark:text-neutral-300
                whitespace-nowrap max-w-[120px] truncate"
            >
              {event.title}
            </span>
          </div>
        {/each}
      {/if}

      <!-- Hover indicator -->
      {#if hoverEventIdx !== null && !dragging && events.length > 1}
        {@const hoverFrac = (hoverEventIdx - visibleRange[0]) / Math.max(1, visibleRange[1] - visibleRange[0])}
        <div
          class="absolute top-0 bottom-0 w-[2px] bg-white/40 pointer-events-none"
          style:left={`${hoverFrac * 100}%`}
        ></div>
      {/if}

      <!-- Handle -->
      <div
        class="absolute top-0 bottom-0 pointer-events-none transition-transform duration-75"
        style:left={`${cursorFraction * 100}%`}
      >
        <div
          class="absolute top-0 bottom-0 w-[3px] -translate-x-1/2
            bg-gradient-to-b from-ocean-300 via-ocean-500 to-ocean-700
            shadow-[0_0_16px_rgba(56,189,248,0.8)]"
        ></div>
        <div
          class="absolute top-1/2 left-0 -translate-x-1/2 -translate-y-1/2
            w-4 h-4 rounded-full bg-white border-2 border-ocean-500
            shadow-[0_0_20px_rgba(56,189,248,0.8)]"
        ></div>
      </div>
    </div>

    <!-- Footer: zoom controls for detailed mode + keyboard hints -->
    <div class="mt-2 flex items-center justify-between text-xs text-neutral-700 dark:text-neutral-300">
      <span>
        <kbd class="px-1.5 py-0.5 rounded bg-neutral-200 dark:bg-neutral-700 text-neutral-900 dark:text-neutral-100 font-mono text-xs">Space</kbd>
        play ·
        <kbd class="px-1.5 py-0.5 rounded bg-neutral-200 dark:bg-neutral-700 text-neutral-900 dark:text-neutral-100 font-mono text-xs">[</kbd>
        <kbd class="px-1.5 py-0.5 rounded bg-neutral-200 dark:bg-neutral-700 text-neutral-900 dark:text-neutral-100 font-mono text-xs">]</kbd>
        step event ·
        <kbd class="px-1.5 py-0.5 rounded bg-neutral-200 dark:bg-neutral-700 text-neutral-900 dark:text-neutral-100 font-mono text-xs">Home</kbd>
        <kbd class="px-1.5 py-0.5 rounded bg-neutral-200 dark:bg-neutral-700 text-neutral-900 dark:text-neutral-100 font-mono text-xs">End</kbd>
        jump
      </span>

      {#if mode === 'detailed' && zoomRange}
        <div class="flex items-center gap-1">
          <button
            type="button"
            onclick={() => zoomShift(-1)}
            class="p-1 rounded bg-neutral-100 dark:bg-neutral-800 hover:bg-neutral-200 dark:hover:bg-neutral-700
              transition-colors"
            aria-label="Scroll detailed view earlier"
          ><ChevronLeft class="w-3 h-3" /></button>
          <span class="font-mono tabular-nums">
            entries {zoomRange[0] + 1}–{zoomRange[1] + 1} of {events.length}
          </span>
          <button
            type="button"
            onclick={() => zoomShift(1)}
            class="p-1 rounded bg-neutral-100 dark:bg-neutral-800 hover:bg-neutral-200 dark:hover:bg-neutral-700
              transition-colors"
            aria-label="Scroll detailed view later"
          ><ChevronRight class="w-3 h-3" /></button>
        </div>
      {:else}
        <span class="tabular-nums">
          entry {cursorIdx + 1} / {events.length}
        </span>
      {/if}
    </div>
  </div>
{/if}

<style>
  @keyframes journey-confetti-burst {
    0% { transform: translateY(0) rotate(0deg) scale(1); opacity: 1; }
    100% { transform: translateY(-180px) rotate(720deg) scale(0.4); opacity: 0; }
  }
</style>
