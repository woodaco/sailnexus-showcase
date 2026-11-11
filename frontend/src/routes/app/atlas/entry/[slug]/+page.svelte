<script lang="ts">
  /**
   * Codex entry reader — two-column layout with sticky sidebar TOC,
   * reading progress bar, bookmark/share actions, and prev/next
   * chapter navigation. Renders a single MDX-ish codex entry with
   * proper typography, citations, prereq/related chips, mark-as-read
   * action, and a quiz launcher.
   *
   * Markdown is rendered at runtime via `marked` since content
   * lives in the database, not in .md files on disk.
   */
  import { onMount, onDestroy } from 'svelte';
  import { page } from '$app/stores';
  import { goto } from '$app/navigation';
  import { fade, fly } from 'svelte/transition';
  import { renderWithGlossary, sanitizeAtlasHtml } from '$lib/utils/glossaryMarkedExtension';
  import {
    ArrowLeft,
    Clock,
    CheckCircle2,
    Star,
    AlertTriangle,
    Loader2,
    Sparkles,
    ChevronRight
  } from '@lucide/svelte';
  import { apiService } from '$lib/services/apiService';
  import { atlasStore } from '$lib/stores/atlasStore.svelte';
  import { authStore } from '$lib/stores/authStore.svelte';
  import { logger } from '$lib/utils/logger';
  import type { CodexEntryDto, MarkReadResultDto } from '$lib/types/atlas';
  import {
    CodexDifficultyTierNames,
    CodexEntryStateKind
  } from '$lib/types/atlas';
  import AtlasQuizPlayer from '$lib/components/atlas/AtlasQuizPlayer.svelte';
  import EntryFigure from '$lib/components/atlas/entry/EntryFigure.svelte';
  import EntrySidebar from '$lib/components/atlas/entry/EntrySidebar.svelte';

  let entry = $state<CodexEntryDto | null>(null);
  let loading = $state(true);
  let error = $state<string | null>(null);
  let marking = $state(false);
  let justMarked = $state(false);
  let xpAwarded = $state(0);
  let showQuiz = $state(false);
  let mountedAt = $state(0);
  let readingProgress = $state(0);
  let activeHeadingId = $state<string | null>(null);
  let articleEl = $state<HTMLElement | null>(null);
  let bookmarking = $state(false);

  const slug = $derived($page.params.slug);
  const isAuthed = $derived(authStore.isAuthenticated);

  const renderedBody = $derived.by(() => {
    if (!entry?.bodyMdx) return '';
    try {
      return renderWithGlossary(entry.bodyMdx, atlasStore.glossary);
    } catch {
      return `<p>${entry.bodyMdx}</p>`;
    }
  });

  // Extract headings from rendered body for TOC
  const tocItems = $derived.by(() => {
    if (!renderedBody) return [];
    const items: { id: string; text: string; level: number }[] = [];
    const regex = /<h([23])[^>]*>(.*?)<\/h[23]>/gi;
    for (const m of renderedBody.matchAll(regex)) {
      const text = m[2].replace(/<[^>]*>/g, '');
      const id = text.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/(^-|-$)/g, '');
      items.push({ id, text, level: parseInt(m[1]) });
    }
    return items;
  });

  // Inject IDs into headings so scroll-spy and TOC links work
  const bodyWithIds = $derived.by(() => {
    if (!renderedBody) return '';
    return renderedBody.replace(/<h([23])([^>]*)>(.*?)<\/h\1>/gi, (_: string, lvl: string, attrs: string, content: string) => {
      const text = content.replace(/<[^>]*>/g, '');
      const id = text.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/(^-|-$)/g, '');
      return `<h${lvl}${attrs} id="${id}">${content}</h${lvl}>`;
    });
  });

  // Final XSS guard at the render point. marked passes inline HTML through,
  // and both the heading-id rewrite above and the catch fallback in
  // renderedBody can reintroduce unsanitized markup, so sanitize immediately
  // before {@html}. Uses the same DOMPurify config as the glossary renderer
  // so the atlas-glossary-link attributes survive.
  const sanitizedBody = $derived(sanitizeAtlasHtml(bodyWithIds));

  const userState = $derived(entry?.userState?.state ?? CodexEntryStateKind.Unread);
  const isRead = $derived(userState >= CodexEntryStateKind.Read);
  const isMastered = $derived(userState === CodexEntryStateKind.Mastered);
  const canTakeQuiz = $derived(!!entry && isAuthed);

  async function loadEntry(entrySlug: string) {
    loading = true;
    error = null;
    showQuiz = false;
    justMarked = false;
    xpAwarded = 0;
    readingProgress = 0;
    activeHeadingId = null;
    try {
      const resp = await apiService.getAtlasEntry(entrySlug);
      if (resp.success && resp.data) {
        entry = resp.data;
        mountedAt = Date.now();
      } else {
        throw new Error(resp.message ?? 'Entry not found');
      }
    } catch (err) {
      error = err instanceof Error ? err.message : 'Failed to load entry';
    } finally {
      loading = false;
    }
  }

  async function markAsRead() {
    if (!entry || !isAuthed || marking || isRead) return;
    marking = true;
    try {
      const seconds = Math.max(0, Math.round((Date.now() - mountedAt) / 1000));
      const resp = await apiService.markAtlasEntryRead(entry.slug, seconds);
      if (resp.success && resp.data) {
        applyMarkReadResult(resp.data);
      }
    } catch (err) {
      logger.error('Failed to mark atlas entry as read', err, { slug: entry?.slug });
    } finally {
      marking = false;
    }
  }

  function applyMarkReadResult(result: MarkReadResultDto) {
    if (entry) {
      entry = {
        ...entry,
        userState: {
          state: result.newState,
          lastQuizScorePct: entry.userState?.lastQuizScorePct ?? null,
          bestQuizScorePct: entry.userState?.bestQuizScorePct ?? 0,
          quizAttempts: entry.userState?.quizAttempts ?? 0,
          isBookmarked: entry.userState?.isBookmarked ?? false,
          firstReadAt: entry.userState?.firstReadAt ?? new Date().toISOString(),
          lastReadAt: new Date().toISOString(),
          masteredAt: entry.userState?.masteredAt ?? null,
          readCount: (entry.userState?.readCount ?? 0) + 1
        }
      };
    }
    xpAwarded = result.xpAwarded;
    justMarked = true;
    // Refresh the store so the rank badge and streak update globally.
    void atlasStore.refreshProgress();
  }

  async function toggleBookmark() {
    if (!entry || !isAuthed || bookmarking) return;
    bookmarking = true;
    try {
      const resp = await apiService.toggleAtlasBookmark(entry.slug);
      if (resp.success && resp.data) {
        entry = {
          ...entry,
          userState: {
            ...(entry.userState ?? {
              state: CodexEntryStateKind.Unread,
              lastQuizScorePct: null,
              bestQuizScorePct: 0,
              quizAttempts: 0,
              isBookmarked: false,
              firstReadAt: null,
              lastReadAt: null,
              masteredAt: null,
              readCount: 0
            }),
            isBookmarked: resp.data.isBookmarked
          }
        };
      }
    } catch (err) {
      logger.error('Failed to toggle atlas bookmark', err, { slug: entry?.slug });
    } finally {
      bookmarking = false;
    }
  }

  async function shareEntry() {
    if (!entry) return;
    const url = window.location.href;
    const title = entry.title;
    if (navigator.share) {
      try {
        await navigator.share({ title, url });
      } catch {
        // User cancelled or share failed — copy to clipboard instead
        await copyToClipboard(url);
      }
    } else {
      await copyToClipboard(url);
    }
  }

  async function copyToClipboard(text: string) {
    try {
      await navigator.clipboard.writeText(text);
    } catch {
      // Fallback: do nothing
    }
  }

  // Reading progress
  function handleScroll() {
    if (!articleEl) return;
    const rect = articleEl.getBoundingClientRect();
    const totalHeight = rect.height;
    const scrolled = -rect.top + window.innerHeight * 0.3;
    readingProgress = Math.min(100, Math.max(0, (scrolled / totalHeight) * 100));
  }

  // Scroll-spy for TOC
  let observer: IntersectionObserver | null = null;

  function setupScrollSpy() {
    if (observer) observer.disconnect();
    if (!articleEl) return;

    observer = new IntersectionObserver(
      (entries) => {
        for (const e of entries) {
          if (e.isIntersecting) {
            activeHeadingId = e.target.id;
          }
        }
      },
      { rootMargin: '-80px 0px -60% 0px', threshold: 0 }
    );

    const headings = articleEl.querySelectorAll('h2[id], h3[id]');
    headings.forEach((h) => observer!.observe(h));
  }

  $effect(() => {
    if (slug) {
      void loadEntry(slug);
    }
  });

  // Re-setup scroll-spy whenever the article content changes
  $effect(() => {
    if (bodyWithIds && articleEl) {
      // Give the DOM a tick to render before querying headings
      requestAnimationFrame(() => setupScrollSpy());
    }
  });

  onMount(() => {
    window.addEventListener('scroll', handleScroll, { passive: true });
    handleScroll();
  });

  onDestroy(() => {
    window.removeEventListener('scroll', handleScroll);
    if (observer) observer.disconnect();
  });

  function difficultyColor(tier: number): string {
    switch (tier) {
      case 1:
        return 'text-emerald-600 dark:text-emerald-400 bg-emerald-50 dark:bg-emerald-950/30';
      case 2:
        return 'text-ocean-600 dark:text-ocean-400 bg-ocean-50 dark:bg-ocean-950/30';
      case 3:
        return 'text-aqua-600 dark:text-aqua-400 bg-aqua-50 dark:bg-aqua-950/30';
      case 4:
        return 'text-coral-600 dark:text-coral-400 bg-coral-50 dark:bg-coral-950/30';
      case 5:
        return 'text-sunset-600 dark:text-sunset-400 bg-sunset-50 dark:bg-sunset-950/30';
      default:
        return 'text-neutral-600 bg-neutral-100';
    }
  }
</script>

<svelte:head>
  <title>{entry?.title ?? 'Loading…'} — SailNexus</title>
  {#if entry}
    <meta name="description" content={entry.summary} />
    <!-- W9-7: Open Graph + Twitter card for social sharing & SEO -->
    <meta property="og:type" content="article" />
    <meta property="og:title" content={entry.title} />
    <meta property="og:description" content={entry.summary} />
    <meta property="og:site_name" content="SailNexus" />
    {#if entry.heroImageUrl}
      <meta property="og:image" content={entry.heroImageUrl} />
    {/if}
    <meta name="twitter:card" content={entry.heroImageUrl ? 'summary_large_image' : 'summary'} />
    <meta name="twitter:title" content={entry.title} />
    <meta name="twitter:description" content={entry.summary} />
    {#if entry.heroImageUrl}
      <meta name="twitter:image" content={entry.heroImageUrl} />
    {/if}
    <!-- JSON-LD structured data for Article rich results -->
    {@html `<script type="application/ld+json">${JSON.stringify({
      '@context': 'https://schema.org',
      '@type': 'Article',
      headline: entry.title,
      description: entry.summary,
      author: { '@type': 'Organization', name: 'SailNexus' },
      publisher: { '@type': 'Organization', name: 'SailNexus' },
      datePublished: entry.publishedDate,
      image: entry.heroImageUrl ?? undefined,
      articleSection: entry.pillarName
    })}<\/script>`}
  {/if}
</svelte:head>

<!-- Reading progress bar -->
<div class="fixed top-0 left-0 right-0 h-1 z-50 pointer-events-none">
  <div class="h-full bg-gradient-to-r from-ocean-500 to-aqua-400 transition-[width] duration-150"
       style="width: {readingProgress}%"></div>
</div>

<div class="max-w-6xl mx-auto px-4 py-8">
  <a
    href={$page.url.searchParams.get('from') === 'constellation' ? '/app/atlas/constellation' : (entry ? `/app/atlas/pillar/${entry.pillarSlug}` : '/app/atlas')}
    class="inline-flex items-center gap-2 text-sm text-neutral-600 dark:text-neutral-400 hover:text-ocean-600 dark:hover:text-ocean-400 transition-colors mb-8"
  >
    <ArrowLeft class="w-4 h-4" />
    {$page.url.searchParams.get('from') === 'constellation' ? 'Back to Constellation Atlas' : (entry ? `Back to ${entry.pillarName}` : 'Back to the Atlas')}
  </a>

  {#if loading && !entry}
    <div class="flex items-center justify-center py-20" in:fade>
      <Loader2 class="w-6 h-6 text-ocean-500 animate-spin mr-2" />
      <span class="text-neutral-600 dark:text-neutral-300">Opening the chapter…</span>
    </div>
  {/if}

  {#if error}
    <div class="flex items-start gap-3 p-4 rounded-xl bg-coral-50 dark:bg-coral-950/30 border border-coral-200 dark:border-coral-900">
      <AlertTriangle class="w-5 h-5 text-coral-600 dark:text-coral-400 flex-shrink-0 mt-0.5" />
      <div>
        <div class="font-medium text-coral-900 dark:text-coral-200">Couldn't load chapter</div>
        <div class="text-sm text-coral-700 dark:text-coral-300 mt-0.5">{error}</div>
      </div>
    </div>
  {/if}

  {#if entry}
    <div class="grid grid-cols-1 lg:grid-cols-[1fr_280px] gap-8">
      <!-- ════════════ LEFT COLUMN: article + engagement ════════════ -->
      <div class="min-w-0 space-y-8">
        <!-- Header -->
        <header in:fly={{ y: 12, duration: 500 }} class="space-y-4">
          <!-- Breadcrumb -->
          <div class="flex items-center gap-1.5 text-xs text-neutral-500 dark:text-neutral-400">
            <a href="/app/atlas" class="hover:text-ocean-600 dark:hover:text-ocean-400">Atlas</a>
            <ChevronRight class="w-3 h-3" />
            <a href={`/app/atlas/pillar/${entry.pillarSlug}`} class="hover:text-ocean-600 dark:hover:text-ocean-400">
              {entry.pillarName}
            </a>
            <ChevronRight class="w-3 h-3" />
            <span>{entry.topicName}</span>
          </div>

          <h1 class="text-4xl sm:text-5xl font-bold text-neutral-900 dark:text-white maritime-font leading-tight">
            {entry.title}
          </h1>
          {#if entry.subtitle}
            <p class="text-xl text-neutral-600 dark:text-neutral-400 italic">{entry.subtitle}</p>
          {/if}
          <p class="text-lg text-neutral-700 dark:text-neutral-300 leading-relaxed">{entry.summary}</p>

          <!-- Meta strip -->
          <div class="flex flex-wrap items-center gap-3 pt-2 border-t border-neutral-200 dark:border-neutral-800">
            <span class="px-3 py-1 rounded-full {difficultyColor(entry.difficulty)} text-xs font-medium">
              {CodexDifficultyTierNames[entry.difficulty]}
            </span>
            <span class="flex items-center gap-1.5 text-sm text-neutral-500 dark:text-neutral-400">
              <Clock class="w-4 h-4" />
              {entry.estimatedMinutes} min read
            </span>
            {#if isMastered}
              <span class="flex items-center gap-1.5 text-sm text-sunset-600 dark:text-sunset-400 font-medium">
                <Star class="w-4 h-4 fill-sunset-600 dark:fill-sunset-400" />
                Mastered
              </span>
            {:else if isRead}
              <span class="flex items-center gap-1.5 text-sm text-ocean-600 dark:text-ocean-400 font-medium">
                <CheckCircle2 class="w-4 h-4" />
                Read
              </span>
            {/if}
          </div>
        </header>

        <!-- Interactive figures mounted by entry slug -->
        <div class="my-6">
          <EntryFigure slug={entry.slug} />
        </div>

        <!-- Body -->
        <article
          bind:this={articleEl}
          class="prose prose-neutral dark:prose-invert max-w-none prose-headings:maritime-font prose-headings:text-neutral-900 dark:prose-headings:text-white prose-h2:text-2xl prose-h3:text-xl prose-a:text-ocean-600 dark:prose-a:text-ocean-400 prose-a:no-underline hover:prose-a:underline prose-strong:text-neutral-900 dark:prose-strong:text-white prose-blockquote:border-ocean-500 prose-code:text-coral-600 dark:prose-code:text-coral-400 prose-code:bg-neutral-100 dark:prose-code:bg-neutral-900 prose-code:px-1 prose-code:py-0.5 prose-code:rounded prose-code:before:content-[''] prose-code:after:content-['']"
        >
          {@html sanitizedBody}
        </article>

        <!-- Mark as read + quiz launcher -->
        {#if isAuthed}
          <section class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-6" in:fly={{ y: 8, duration: 400 }}>
            {#if !isRead}
              <div class="flex items-center justify-between gap-4 flex-wrap">
                <div>
                  <h3 class="text-lg font-semibold text-neutral-900 dark:text-white">Finished reading?</h3>
                  <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-0.5">
                    Mark this chapter as read and earn XP toward your next rank.
                  </p>
                </div>
                <button
                  type="button"
                  onclick={markAsRead}
                  disabled={marking}
                  class="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl bg-gradient-to-r from-ocean-600 to-aqua-500 text-white font-medium shadow-md hover:shadow-lg hover:-translate-y-0.5 transition-all duration-200 disabled:opacity-50 disabled:cursor-not-allowed"
                >
                  {#if marking}
                    <Loader2 class="w-4 h-4 animate-spin" />
                    Saving…
                  {:else}
                    <CheckCircle2 class="w-4 h-4" />
                    Mark as Read
                  {/if}
                </button>
              </div>
            {:else if justMarked && xpAwarded > 0}
              <div class="flex items-center gap-3" in:fade>
                <div class="w-10 h-10 rounded-full bg-gradient-to-br from-ocean-500 to-aqua-400 flex items-center justify-center">
                  <Sparkles class="w-5 h-5 text-white" />
                </div>
                <div>
                  <div class="font-semibold text-neutral-900 dark:text-white">+{xpAwarded} XP earned</div>
                  <div class="text-sm text-neutral-600 dark:text-neutral-400">Chapter logged to your voyage.</div>
                </div>
              </div>
            {:else}
              <div class="flex items-center gap-3">
                <CheckCircle2 class="w-5 h-5 text-ocean-600 dark:text-ocean-400 flex-shrink-0" />
                <div>
                  <div class="font-medium text-neutral-900 dark:text-white">
                    {isMastered ? 'You have mastered this chapter.' : 'You have read this chapter.'}
                  </div>
                  {#if !isMastered && canTakeQuiz}
                    <div class="text-sm text-neutral-600 dark:text-neutral-400 mt-0.5">
                      Pass the quiz to earn the mastery bonus.
                    </div>
                  {/if}
                </div>
              </div>
            {/if}
          </section>
        {/if}

        <!-- Quiz launcher (if entry has a linked quiz) -->
        {#if canTakeQuiz && entry.hasQuiz && entry.quizSlug}
          {#await apiService.getAtlasQuiz(entry.quizSlug) then quizResp}
            {#if quizResp.success && quizResp.data}
              {#if showQuiz}
                <AtlasQuizPlayer
                  quiz={quizResp.data}
                  onComplete={(result) => {
                    if (result.didMasterEntry && entry) {
                      entry = {
                        ...entry,
                        userState: {
                          ...(entry.userState ?? {
                            state: CodexEntryStateKind.Read,
                            lastQuizScorePct: null,
                            bestQuizScorePct: 0,
                            quizAttempts: 0,
                            isBookmarked: false,
                            firstReadAt: null,
                            lastReadAt: null,
                            masteredAt: null,
                            readCount: 0
                          }),
                          state: CodexEntryStateKind.Mastered,
                          masteredAt: new Date().toISOString(),
                          lastQuizScorePct: result.scorePct,
                          bestQuizScorePct: Math.max(
                            result.scorePct,
                            entry.userState?.bestQuizScorePct ?? 0
                          ),
                          quizAttempts: (entry.userState?.quizAttempts ?? 0) + 1
                        }
                      };
                      void atlasStore.refreshProgress();
                    }
                  }}
                />
              {:else if !isMastered}
                <section class="rounded-2xl border border-coral-200 dark:border-coral-900 bg-coral-50/50 dark:bg-coral-950/20 p-6">
                  <div class="flex items-center justify-between gap-4 flex-wrap">
                    <div>
                      <h3 class="text-lg font-semibold text-neutral-900 dark:text-white">Ready for the mastery check?</h3>
                      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-0.5">
                        Pass with {quizResp.data.passingScorePct}% or higher to master this chapter.
                      </p>
                    </div>
                    <button
                      type="button"
                      onclick={() => (showQuiz = true)}
                      class="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl bg-gradient-to-r from-coral-500 to-sunset-500 text-white font-medium shadow-md hover:shadow-lg hover:-translate-y-0.5 transition-all"
                    >
                      <Star class="w-4 h-4" />
                      Take the Quiz
                    </button>
                  </div>
                </section>
              {/if}
            {/if}
          {:catch}
            <!-- No quiz for this entry — silent -->
          {/await}
        {/if}

        <!-- Previous / Next chapter navigation -->
        {#if entry.previousSlug || entry.nextSlug}
          <div class="flex gap-4 mt-8">
            {#if entry.previousSlug}
              <a href="/app/atlas/entry/{entry.previousSlug}" class="flex-1 group p-4 rounded-xl border border-neutral-200 dark:border-neutral-800 hover:border-ocean-300 dark:hover:border-ocean-700 transition-colors">
                <div class="text-xs text-neutral-500 mb-1">&larr; Previous</div>
                <div class="text-sm font-semibold text-neutral-900 dark:text-white group-hover:text-ocean-600">{entry.previousTitle}</div>
              </a>
            {:else}<div class="flex-1"></div>{/if}
            {#if entry.nextSlug}
              <a href="/app/atlas/entry/{entry.nextSlug}" class="flex-1 group p-4 rounded-xl border border-neutral-200 dark:border-neutral-800 hover:border-ocean-300 dark:hover:border-ocean-700 transition-colors text-right">
                <div class="text-xs text-neutral-500 mb-1">Next &rarr;</div>
                <div class="text-sm font-semibold text-neutral-900 dark:text-white group-hover:text-ocean-600">{entry.nextTitle}</div>
              </a>
            {/if}
          </div>
        {/if}
      </div>

      <EntrySidebar
        {entry}
        {isAuthed}
        {bookmarking}
        {tocItems}
        {activeHeadingId}
        {difficultyColor}
        onToggleBookmark={toggleBookmark}
        onShareEntry={shareEntry}
      />
    </div>
  {/if}
</div>

<style>
  /* Nothing — Tailwind + prose handles the reader typography. */
</style>
