<script lang="ts">
  /**
   * /learn — the public SEO gateway to the Sailing Atlas.
   * Unauthenticated; showcases the 15 pillars, the rank ladder,
   * and the constellation teaser. CTAs drive signup.
   */
  import { fade, fly } from 'svelte/transition';
  import {
    Compass,
    Sailboat,
    Anchor,
    Star,
    BookOpen,
    Wind,
    Sparkles,
    ArrowRight,
    Award,
    Trophy,
    Globe2
  } from '@lucide/svelte';
  import SeoHead from '$lib/components/common/SeoHead.svelte';

  const RANK_LADDER = [
    'Deckhand',
    'Able Seaman',
    'Bosun',
    'Mate',
    'Skipper',
    'Captain',
    'Master Mariner'
  ];

  // Pillar slugs mirror Data/Mappings/Atlas/PillarMap.cs — the canonical
  // seed taxonomy. Each card is an anchor to /learn/{slug} so the
  // page actually delivers on its "free to browse" promise (T-0467).
  const PILLARS = [
    { slug: 'fundamentals', name: 'Fundamentals', icon: Compass },
    { slug: 'boat-anatomy', name: 'Boat Anatomy', icon: Sailboat },
    { slug: 'seamanship', name: 'Seamanship', icon: Anchor },
    { slug: 'navigation', name: 'Navigation', icon: Compass },
    { slug: 'weather', name: 'Weather', icon: Wind },
    { slug: 'colregs', name: 'COLREGS', icon: BookOpen },
    { slug: 'safety', name: 'Safety', icon: Award },
    { slug: 'passage-making', name: 'Passage-Making', icon: Globe2 },
    { slug: 'racing', name: 'Racing', icon: Trophy },
    { slug: 'boat-systems', name: 'Boat Systems', icon: Anchor },
    { slug: 'history', name: 'History', icon: BookOpen },
    { slug: 'iconic-boats', name: 'Iconic Boats', icon: Sailboat },
    { slug: 'geography', name: 'Geography', icon: Globe2 },
    { slug: 'culture', name: 'Culture', icon: BookOpen },
    { slug: 'regulations', name: 'Regulations', icon: Award },
  ];
</script>

<SeoHead
  title="Learn to Sail — SailNexus"
  description="The complete, interactive atlas of sailing knowledge — 2,000 years of sail, 15 knowledge pillars, interactive labs, and a progression system that turns learning into a voyage."
  canonicalPath="/learn"
/>

<div class="min-h-screen bg-gradient-to-b from-ocean-950 via-slate-900 to-ocean-950 text-white overflow-hidden">
  <!-- Hero -->
  <section class="relative container-wide pt-20 pb-16 text-center">
    <div class="absolute inset-0 pointer-events-none opacity-40">
      {#each Array.from({ length: 40 }) as _, i}
        {@const left = (i * 137.5) % 100}
        {@const top = (i * 73) % 80}
        <span
          class="absolute w-1 h-1 rounded-full bg-aqua-300"
          style="left: {left}%; top: {top}%; animation: pulse {2 + (i % 4)}s ease-in-out infinite; animation-delay: {(i * 120) % 2000}ms;"
        ></span>
      {/each}
    </div>
    <div class="relative">
      <div class="flex items-center justify-center gap-2 mb-6" in:fade={{ duration: 600 }}>
        <Sparkles class="w-5 h-5 text-aqua-400" />
        <span class="text-sm font-medium text-aqua-400 uppercase tracking-wider">
          The Sailing Atlas
        </span>
      </div>
      <h1
        class="text-5xl sm:text-7xl font-bold maritime-font leading-tight mb-6"
        in:fly={{ y: 20, duration: 800 }}
      >
        Two thousand years of sail,
        <br />
        <span class="bg-gradient-to-r from-aqua-300 via-ocean-300 to-coral-300 bg-clip-text text-transparent">
          one living codex
        </span>
      </h1>
      <p
        class="text-xl text-ocean-200 max-w-3xl mx-auto mb-10 leading-relaxed"
        in:fly={{ y: 20, duration: 800, delay: 200 }}
      >
        The interactive encyclopedia of everything a sailor needs to know —
        from points of sail to celestial navigation, from the bowline to
        the Beaufort scale, from Joshua Slocum to the AC75 foilers. Read,
        practice, and earn your rank.
      </p>
      <div class="flex items-center justify-center gap-4 flex-wrap" in:fly={{ y: 20, duration: 800, delay: 400 }}>
        <a
          href="/register"
          class="inline-flex items-center gap-2 px-8 py-4 rounded-2xl bg-gradient-to-r from-ocean-500 to-aqua-400 text-white font-bold text-lg shadow-xl hover:shadow-2xl hover:-translate-y-1 transition-all"
        >
          Start your voyage
          <ArrowRight class="w-5 h-5" />
        </a>
        <a
          href="/login"
          class="inline-flex items-center gap-2 px-8 py-4 rounded-2xl bg-white/10 text-white font-medium text-lg border border-white/20 hover:bg-white/20 transition-all"
        >
          Sign in
        </a>
      </div>
    </div>
  </section>

  <!-- 15 Pillars -->
  <section class="container-wide py-16">
    <h2 class="text-3xl font-bold maritime-font text-center mb-10">
      Fifteen pillars of knowledge
    </h2>
    <p class="text-center text-ocean-200 mb-8 max-w-2xl mx-auto text-sm">
      Click any pillar to start reading. No signup required.
    </p>
    <div class="grid grid-cols-3 sm:grid-cols-5 gap-3">
      {#each PILLARS as pillar, i (pillar.slug)}
        {@const Icon = pillar.icon}
        <a
          href="/learn/{pillar.slug}"
          class="block rounded-xl border border-white/10 bg-white/5 p-4 text-center hover:bg-white/10 hover:border-aqua-400/40 hover:-translate-y-0.5 transition-all no-underline"
          in:fly={{ y: 8, duration: 400, delay: i * 40 }}
        >
          <Icon class="w-6 h-6 mx-auto text-aqua-400 mb-2" />
          <span class="text-xs font-medium text-ocean-100">{pillar.name}</span>
        </a>
      {/each}
    </div>
  </section>

  <!-- Rank ladder -->
  <section class="px-4 sm:px-6 lg:px-8 py-16 max-w-4xl mx-auto">
    <h2 class="text-3xl font-bold maritime-font text-center mb-4">
      Earn your rank
    </h2>
    <p class="text-center text-ocean-200 mb-10 max-w-2xl mx-auto">
      Every chapter read, term learned, quiz passed, and lab completed earns XP.
      Advance from Deckhand to Master Mariner as your knowledge grows.
    </p>
    <div class="flex items-center justify-center gap-2 flex-wrap">
      {#each RANK_LADDER as rank, i (i)}
        <div
          class="px-4 py-2 rounded-full border border-aqua-500/30 bg-aqua-500/10 text-aqua-200 text-sm font-medium"
          in:fly={{ y: 8, duration: 300, delay: i * 80 }}
        >
          {#if i > 0}
            <span class="text-aqua-500 mr-1">→</span>
          {/if}
          {rank}
        </div>
      {/each}
    </div>
  </section>

  <!-- CTA -->
  <section class="px-4 sm:px-6 lg:px-8 py-20 text-center">
    <Star class="w-12 h-12 mx-auto text-sunset-400 fill-sunset-400 mb-4" />
    <h2 class="text-4xl font-bold maritime-font mb-4">
      The atlas is waiting
    </h2>
    <p class="text-xl text-ocean-200 mb-8 max-w-xl mx-auto">
      Every chapter is free to read. Sign up to track progress, earn XP,
      and unlock your rank — or just pick a pillar and start reading.
    </p>
    <div class="flex items-center justify-center gap-4 flex-wrap">
      <a
        href="/learn/fundamentals"
        class="inline-flex items-center gap-2 px-10 py-4 rounded-2xl bg-gradient-to-r from-sunset-500 to-coral-500 text-white font-bold text-lg shadow-xl hover:shadow-2xl hover:-translate-y-1 transition-all"
      >
        Start reading
        <ArrowRight class="w-5 h-5" />
      </a>
      <a
        href="/register"
        class="inline-flex items-center gap-2 px-8 py-4 rounded-2xl bg-white/10 text-white font-medium text-lg border border-white/20 hover:bg-white/20 transition-all"
      >
        Create your account
      </a>
    </div>
  </section>
</div>
