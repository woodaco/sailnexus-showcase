<script lang="ts">
  import { Compass, Sailboat, ArrowRight, Heart, Phone, Calendar } from '@lucide/svelte';
  import { fly } from 'svelte/transition';
  import { goto } from '$app/navigation';

  // How-it-grows steps — shown to Dreamer personas (0 events) so they can
  // visualize what their voyage will look like before they start filling it.
  const steps = [
    { icon: Heart, label: 'Favorite a boat', detail: 'Your first waypoint drops onto the globe.' },
    { icon: Phone, label: 'Contact a broker', detail: 'A new thread opens, locked to that boat.' },
    { icon: Calendar, label: 'Schedule a showing', detail: 'The sailboat sails to the marina.' }
  ];
</script>

<div
  class="relative overflow-hidden rounded-3xl border border-border/60 dark:border-neutral-700/50
    bg-gradient-to-br from-ocean-50/80 via-aqua-50/60 to-sky-50/80
    dark:from-ocean-950/40 dark:via-aqua-950/30 dark:to-slate-900
    p-10 md:p-16 text-center"
  in:fly={{ y: 20, duration: 500 }}
>
  <!-- Decorative blurred blobs -->
  <div
    class="absolute -top-24 -right-24 w-80 h-80 rounded-full
    bg-gradient-to-br from-ocean-300/40 to-aqua-300/30 blur-3xl pointer-events-none"
  ></div>
  <div
    class="absolute -bottom-24 -left-24 w-96 h-96 rounded-full
    bg-gradient-to-tr from-sky-300/30 to-ocean-300/40 blur-3xl pointer-events-none"
  ></div>

  <div class="relative z-10 flex flex-col items-center">
    <div
      class="w-20 h-20 rounded-2xl bg-gradient-to-br from-ocean-500 via-aqua-500 to-ocean-600
        shadow-ocean-lg flex items-center justify-center mb-6"
    >
      <Sailboat class="w-10 h-10 text-white" />
    </div>

    <h2
      class="text-3xl md:text-4xl font-bold mb-3
        bg-gradient-to-r from-ocean-700 via-aqua-600 to-ocean-700
        dark:from-ocean-300 dark:via-aqua-300 dark:to-ocean-300
        bg-clip-text text-transparent"
      style="font-family: 'Cal Sans', Inter, sans-serif;"
    >
      No voyage yet
    </h2>

    <p class="max-w-xl text-neutral-600 dark:text-neutral-400 mb-8 leading-relaxed">
      Every boat you favorite, every broker you contact, every showing and survey will appear
      here as waypoints on your world map, plotted by a sailboat sailing between them. Start exploring
      vessels and your logbook will fill itself.
    </p>

    <div class="flex flex-wrap items-center justify-center gap-3 mb-10">
      <button type="button"
        onclick={() => goto('/app/boat-listings')}
        class="group inline-flex items-center gap-2 px-6 py-3 rounded-xl
          bg-gradient-to-r from-ocean-600 to-aqua-500 hover:from-ocean-700 hover:to-aqua-600
          text-white font-semibold shadow-ocean-lg hover:shadow-ocean-lg
          transition-all duration-300 hover:scale-[1.02] active:scale-[0.98]"
      >
        <Compass class="w-4 h-4" />
        Start exploring boats
        <ArrowRight class="w-4 h-4 transition-transform duration-300 group-hover:translate-x-1" />
      </button>
    </div>

    <!-- How it grows — three-step visual to show the Dreamer persona what
         the voyage becomes as they engage. Not a tutorial — an invitation. -->
    <div class="w-full max-w-3xl border-t border-ocean-200/40 dark:border-ocean-800/30 pt-8">
      <div class="text-xs uppercase tracking-[0.15em] text-ocean-700 dark:text-ocean-300 font-bold mb-5">
        How your voyage grows
      </div>
      <div class="grid grid-cols-1 sm:grid-cols-3 gap-4">
        {#each steps as step, i}
          {@const StepIcon = step.icon}
          <div
            class="relative flex flex-col items-center gap-2 p-4 rounded-xl
              bg-white/60 dark:bg-neutral-900/40 border border-ocean-100 dark:border-ocean-800/30"
            in:fly={{ y: 10, duration: 400, delay: 200 + i * 120 }}
          >
            <div
              class="shrink-0 w-10 h-10 rounded-xl flex items-center justify-center
                bg-gradient-to-br from-ocean-500 to-aqua-500 text-white shadow-depth-1"
            >
              <StepIcon class="w-5 h-5" />
            </div>
            <div class="text-xs font-semibold text-neutral-900 dark:text-white">
              {i + 1}. {step.label}
            </div>
            <div class="text-xs text-neutral-700 dark:text-neutral-300 text-center leading-snug">
              {step.detail}
            </div>
          </div>
        {/each}
      </div>
    </div>
  </div>
</div>
