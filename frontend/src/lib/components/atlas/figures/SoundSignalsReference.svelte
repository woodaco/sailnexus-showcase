<script lang="ts">
  /**
   * Sound Signals Reference — COLREGS Rules 34/35
   *
   * Visual reference card showing common sound signals as waveform-
   * like bars (short blast = dot, prolonged blast = long bar). Each
   * signal has a "play" button that uses the Web Audio API to produce
   * a realistic synthetic horn sound pattern.
   *
   * Short blast ~1 second at ~300Hz, Prolonged blast ~4-6 seconds at ~300Hz
   * Uses multiple oscillators with detuning and gain envelopes for a
   * realistic foghorn character.
   */

  import { onDestroy } from 'svelte';

  type BlastType = 'short' | 'prolonged';

  interface Signal {
    name: string;
    rule: string;
    blasts: BlastType[];
    meaning: string;
    category: 'maneuvering' | 'fog';
  }

  const SIGNALS: Signal[] = [
    {
      name: 'One Short Blast',
      rule: 'Rule 34(a)',
      blasts: ['short'],
      meaning: 'I am altering my course to starboard',
      category: 'maneuvering',
    },
    {
      name: 'Two Short Blasts',
      rule: 'Rule 34(a)',
      blasts: ['short', 'short'],
      meaning: 'I am altering my course to port',
      category: 'maneuvering',
    },
    {
      name: 'Three Short Blasts',
      rule: 'Rule 34(a)',
      blasts: ['short', 'short', 'short'],
      meaning: 'I am operating astern propulsion',
      category: 'maneuvering',
    },
    {
      name: 'Five+ Short Blasts',
      rule: 'Rule 34(d)',
      blasts: ['short', 'short', 'short', 'short', 'short'],
      meaning: 'Danger / doubt signal — "I do not understand your intentions"',
      category: 'maneuvering',
    },
    {
      name: 'One Prolonged Blast',
      rule: 'Rule 35(a)',
      blasts: ['prolonged'],
      meaning: 'Power-driven vessel making way in restricted visibility',
      category: 'fog',
    },
    {
      name: 'One Prolonged + Two Short',
      rule: 'Rule 35(c)',
      blasts: ['prolonged', 'short', 'short'],
      meaning: 'Sailing vessel / NUC / RAM / fishing / towing in restricted visibility',
      category: 'fog',
    },
    {
      name: 'Two Prolonged Blasts',
      rule: 'Rule 35(b)',
      blasts: ['prolonged', 'prolonged'],
      meaning: 'Power-driven vessel underway but stopped and making no way through the water',
      category: 'fog',
    },
    {
      name: 'Rapid Bell Ringing',
      rule: 'Rule 35(f)',
      blasts: ['short', 'short', 'short', 'short', 'short', 'short', 'short'],
      meaning: 'Vessel at anchor (under 100m) — rapid ringing of bell for 5 seconds, every minute',
      category: 'fog',
    },
    {
      name: 'Bell + Three Strokes',
      rule: 'Rule 35(h)',
      blasts: ['short', 'short', 'short', 'short', 'short', 'short', 'short'],
      meaning: 'Vessel aground — three separate and distinct strokes on the bell before and after rapid bell ringing',
      category: 'fog',
    },
    {
      name: 'Two Prolonged + One Short',
      rule: 'Rule 34(c)',
      blasts: ['prolonged', 'prolonged', 'short'],
      meaning: 'I intend to overtake you on your starboard side (in a narrow channel)',
      category: 'maneuvering',
    },
    {
      name: 'Two Prolonged + Two Short',
      rule: 'Rule 34(c)',
      blasts: ['prolonged', 'prolonged', 'short', 'short'],
      meaning: 'I intend to overtake you on your port side (in a narrow channel)',
      category: 'maneuvering',
    },
  ];

  // Web Audio API playback with realistic horn sound
  let audioCtx: AudioContext | null = null;
  let playingIdx = $state<number | null>(null);
  let playTimeoutIds: number[] = [];

  function getAudioContext(): AudioContext {
    if (!audioCtx) {
      audioCtx = new AudioContext();
    }
    return audioCtx;
  }

  /**
   * Play a single horn blast using multiple detuned oscillators for
   * a richer, more realistic foghorn timbre. ~300Hz fundamental.
   */
  function playHornBlast(ctx: AudioContext, startTime: number, duration: number, frequency: number) {
    const masterGain = ctx.createGain();
    masterGain.connect(ctx.destination);

    // Gain envelope: attack, sustain, release
    masterGain.gain.setValueAtTime(0, startTime);
    masterGain.gain.linearRampToValueAtTime(0.25, startTime + 0.05);
    masterGain.gain.setValueAtTime(0.25, startTime + duration - 0.08);
    masterGain.gain.linearRampToValueAtTime(0, startTime + duration);

    // Fundamental oscillator (sawtooth for horn character)
    const osc1 = ctx.createOscillator();
    const gain1 = ctx.createGain();
    osc1.type = 'sawtooth';
    osc1.frequency.value = frequency;
    gain1.gain.value = 0.4;
    osc1.connect(gain1);
    gain1.connect(masterGain);
    osc1.start(startTime);
    osc1.stop(startTime + duration);

    // Second oscillator slightly detuned for thickness
    const osc2 = ctx.createOscillator();
    const gain2 = ctx.createGain();
    osc2.type = 'sawtooth';
    osc2.frequency.value = frequency * 1.003;
    gain2.gain.value = 0.3;
    osc2.connect(gain2);
    gain2.connect(masterGain);
    osc2.start(startTime);
    osc2.stop(startTime + duration);

    // Sub-harmonic for depth
    const osc3 = ctx.createOscillator();
    const gain3 = ctx.createGain();
    osc3.type = 'sine';
    osc3.frequency.value = frequency * 0.5;
    gain3.gain.value = 0.2;
    osc3.connect(gain3);
    gain3.connect(masterGain);
    osc3.start(startTime);
    osc3.stop(startTime + duration);

    // Slight vibrato for realism
    const lfo = ctx.createOscillator();
    const lfoGain = ctx.createGain();
    lfo.frequency.value = 5;
    lfoGain.gain.value = 3;
    lfo.connect(lfoGain);
    lfoGain.connect(osc1.frequency);
    lfoGain.connect(osc2.frequency);
    lfo.start(startTime);
    lfo.stop(startTime + duration);
  }

  function playSignal(idx: number) {
    if (playingIdx !== null) return;
    const signal = SIGNALS[idx];
    const ctx = getAudioContext();
    playingIdx = idx;

    let time = ctx.currentTime + 0.05;
    const shortDur = 1.0;
    const longDur = 4.5;
    const gap = 0.6;
    const freq = 294; // ~D4, close to a real foghorn

    let totalDuration = 0;
    for (let i = 0; i < signal.blasts.length; i++) {
      const dur = signal.blasts[i] === 'short' ? shortDur : longDur;
      playHornBlast(ctx, time, dur, freq);
      time += dur + gap;
      totalDuration += dur + gap;
    }

    const tid = window.setTimeout(() => {
      playingIdx = null;
    }, totalDuration * 1000 + 200);
    playTimeoutIds.push(tid);
  }

  onDestroy(() => {
    playTimeoutIds.forEach((id) => clearTimeout(id));
    if (audioCtx) {
      void audioCtx.close();
    }
  });

  // SVG bar constants
  const BAR_SHORT_W = 18;
  const BAR_LONG_W = 52;
  const BAR_H = 16;
  const BAR_GAP = 6;

  function blastBarWidth(type: BlastType): number {
    return type === 'short' ? BAR_SHORT_W : BAR_LONG_W;
  }

  function totalBarWidth(blasts: BlastType[]): number {
    return blasts.reduce((sum, b) => sum + blastBarWidth(b), 0) + (blasts.length - 1) * BAR_GAP;
  }

  function blastDurationLabel(type: BlastType): string {
    return type === 'short' ? '~1s' : '~4-6s';
  }
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="text-center mb-2">
    <h3 class="text-sm font-bold text-neutral-900 dark:text-white tracking-wide uppercase">
      Sound Signals Reference
    </h3>
    <p class="text-xs text-neutral-500 dark:text-neutral-400 mt-0.5">
      Short blast &asymp; 1 second &bull; Prolonged blast &asymp; 4&ndash;6 seconds &bull; Click play to hear each signal
    </p>
  </div>

  <!-- Maneuvering signals -->
  <div class="space-y-1.5">
    <div class="text-xs font-semibold text-neutral-500 dark:text-neutral-400 uppercase tracking-wider px-1">
      Maneuvering &amp; Warning
    </div>
    {#each SIGNALS.filter(s => s.category === 'maneuvering') as signal, rawIdx}
      {@const idx = SIGNALS.indexOf(signal)}
      <div class="flex items-center gap-3 px-3 py-2.5 rounded-xl bg-neutral-50 dark:bg-neutral-900/50 border border-neutral-100 dark:border-neutral-800 group">
        <!-- Play button -->
        <button
          type="button"
          onclick={() => playSignal(idx)}
          disabled={playingIdx !== null}
          class="flex-shrink-0 w-8 h-8 rounded-full flex items-center justify-center transition-all duration-200
            {playingIdx === idx
              ? 'bg-ocean-600 text-white scale-110 shadow-md shadow-ocean-600/30'
              : 'bg-neutral-200 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-ocean-100 dark:hover:bg-ocean-900 hover:text-ocean-600 dark:hover:text-ocean-400'}
            disabled:opacity-40 disabled:cursor-not-allowed"
          aria-label="Play {signal.name}"
        >
          {#if playingIdx === idx}
            <!-- Playing indicator -->
            <svg width="14" height="14" viewBox="0 0 14 14"><rect x="2" y="2" width="3.5" height="10" rx="1" fill="currentColor"><animate attributeName="height" values="10;4;10" dur="0.5s" repeatCount="indefinite" /></rect><rect x="8.5" y="2" width="3.5" height="10" rx="1" fill="currentColor"><animate attributeName="height" values="4;10;4" dur="0.5s" repeatCount="indefinite" /></rect></svg>
          {:else}
            <!-- Play triangle -->
            <svg width="12" height="14" viewBox="0 0 12 14"><polygon points="0,0 12,7 0,14" fill="currentColor" /></svg>
          {/if}
        </button>

        <!-- Visual blast pattern -->
        <div class="flex-shrink-0">
          <svg width={totalBarWidth(signal.blasts) + 4} height={BAR_H + 4} viewBox="0 0 {totalBarWidth(signal.blasts) + 4} {BAR_H + 4}">
            {#each signal.blasts as blast, bi}
              {@const prevWidth = signal.blasts.slice(0, bi).reduce((s, b) => s + blastBarWidth(b) + BAR_GAP, 0)}
              <rect
                x={prevWidth + 2}
                y="2"
                width={blastBarWidth(blast)}
                height={BAR_H}
                rx="3"
                fill={signal.category === 'maneuvering' ? '#0ea5e9' : '#f59e0b'}
                opacity={playingIdx === idx ? '1' : '0.7'}
              >
                {#if playingIdx === idx}
                  <animate attributeName="opacity" values="1;0.4;1" dur="0.4s" repeatCount="indefinite" begin="{bi * 0.3}s" />
                {/if}
              </rect>
            {/each}
          </svg>
        </div>

        <!-- Text -->
        <div class="min-w-0 flex-1">
          <div class="flex items-baseline gap-2">
            <span class="text-sm font-semibold text-neutral-900 dark:text-white">{signal.name}</span>
            <span class="text-[10px] text-neutral-400 font-medium">{signal.rule}</span>
          </div>
          <p class="text-xs text-neutral-600 dark:text-neutral-400 mt-0.5 leading-snug">{signal.meaning}</p>
        </div>
      </div>
    {/each}
  </div>

  <!-- Fog signals -->
  <div class="space-y-1.5 mt-3">
    <div class="text-xs font-semibold text-neutral-500 dark:text-neutral-400 uppercase tracking-wider px-1">
      Restricted Visibility (Fog)
    </div>
    {#each SIGNALS.filter(s => s.category === 'fog') as signal, rawIdx}
      {@const idx = SIGNALS.indexOf(signal)}
      <div class="flex items-center gap-3 px-3 py-2.5 rounded-xl bg-neutral-50 dark:bg-neutral-900/50 border border-neutral-100 dark:border-neutral-800 group">
        <!-- Play button -->
        <button
          type="button"
          onclick={() => playSignal(idx)}
          disabled={playingIdx !== null}
          class="flex-shrink-0 w-8 h-8 rounded-full flex items-center justify-center transition-all duration-200
            {playingIdx === idx
              ? 'bg-sunset-500 text-white scale-110 shadow-md shadow-sunset-500/30'
              : 'bg-neutral-200 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-sunset-100 dark:hover:bg-sunset-900 hover:text-sunset-600 dark:hover:text-sunset-400'}
            disabled:opacity-40 disabled:cursor-not-allowed"
          aria-label="Play {signal.name}"
        >
          {#if playingIdx === idx}
            <svg width="14" height="14" viewBox="0 0 14 14"><rect x="2" y="2" width="3.5" height="10" rx="1" fill="currentColor"><animate attributeName="height" values="10;4;10" dur="0.5s" repeatCount="indefinite" /></rect><rect x="8.5" y="2" width="3.5" height="10" rx="1" fill="currentColor"><animate attributeName="height" values="4;10;4" dur="0.5s" repeatCount="indefinite" /></rect></svg>
          {:else}
            <svg width="12" height="14" viewBox="0 0 12 14"><polygon points="0,0 12,7 0,14" fill="currentColor" /></svg>
          {/if}
        </button>

        <!-- Visual blast pattern -->
        <div class="flex-shrink-0">
          <svg width={totalBarWidth(signal.blasts) + 4} height={BAR_H + 4} viewBox="0 0 {totalBarWidth(signal.blasts) + 4} {BAR_H + 4}">
            {#each signal.blasts as blast, bi}
              {@const prevWidth = signal.blasts.slice(0, bi).reduce((s, b) => s + blastBarWidth(b) + BAR_GAP, 0)}
              <rect
                x={prevWidth + 2}
                y="2"
                width={blastBarWidth(blast)}
                height={BAR_H}
                rx="3"
                fill="#f59e0b"
                opacity={playingIdx === idx ? '1' : '0.7'}
              >
                {#if playingIdx === idx}
                  <animate attributeName="opacity" values="1;0.4;1" dur="0.4s" repeatCount="indefinite" begin="{bi * 0.3}s" />
                {/if}
              </rect>
            {/each}
          </svg>
        </div>

        <!-- Text -->
        <div class="min-w-0 flex-1">
          <div class="flex items-baseline gap-2">
            <span class="text-sm font-semibold text-neutral-900 dark:text-white">{signal.name}</span>
            <span class="text-[10px] text-neutral-400 font-medium">{signal.rule}</span>
          </div>
          <p class="text-xs text-neutral-600 dark:text-neutral-400 mt-0.5 leading-snug">{signal.meaning}</p>
        </div>
      </div>
    {/each}
  </div>

  <!-- Legend -->
  <div class="flex items-center justify-center gap-6 pt-2 border-t border-neutral-100 dark:border-neutral-800">
    <div class="flex items-center gap-2">
      <div class="w-4 h-3 rounded-sm bg-sky-500 opacity-70"></div>
      <span class="text-[10px] text-neutral-500 dark:text-neutral-400">Short blast (&asymp;1s)</span>
    </div>
    <div class="flex items-center gap-2">
      <div class="w-10 h-3 rounded-sm bg-sky-500 opacity-70"></div>
      <span class="text-[10px] text-neutral-500 dark:text-neutral-400">Prolonged blast (&asymp;4&ndash;6s)</span>
    </div>
    <div class="flex items-center gap-2">
      <svg width="16" height="16" viewBox="0 0 16 16" class="text-neutral-400"><polygon points="3,1 13,8 3,15" fill="currentColor" /></svg>
      <span class="text-[10px] text-neutral-500 dark:text-neutral-400">Click to play horn sound</span>
    </div>
  </div>
</figure>
