<script lang="ts">
  /**
   * Ask the Bosun — semantic Q&A over the sailing atlas.
   * Ship's-log styled chat interface with citations panel.
   */
  import { fade, fly } from 'svelte/transition';
  import {
    ArrowLeft,
    Send,
    BookOpen,
    Sparkles,
    Loader2,
    Anchor,
    ExternalLink
  } from '@lucide/svelte';
  import { apiService } from '$lib/services/apiService';

  interface Message {
    role: 'user' | 'bosun';
    text: string;
    citations?: Array<{
      codexEntryId: number;
      slug: string;
      title: string;
      summary: string;
      relevanceScore: number;
    }>;
  }

  let messages = $state<Message[]>([
    {
      role: 'bosun',
      text: "Ahoy. I'm the Bosun — ask me anything about sailing and I'll search the atlas for the best chapters. Try: 'What is a bowline?', 'How do COLREGS work?', or 'Tell me about Joshua Slocum'.",
      citations: [],
    }
  ]);
  let input = $state('');
  let asking = $state(false);
  let chatContainer: HTMLDivElement | undefined = $state();

  async function ask() {
    const question = input.trim();
    if (!question || asking) return;

    input = '';
    messages = [...messages, { role: 'user', text: question }];
    asking = true;

    scrollToBottom();

    try {
      const resp = await apiService.askBosun(question);

      if (resp.success && resp.data) {
        messages = [
          ...messages,
          {
            role: 'bosun',
            text: resp.data.answer,
            citations: resp.data.citations,
          }
        ];
      } else {
        messages = [
          ...messages,
          {
            role: 'bosun',
            text: "I hit a snag searching the atlas. Try again, or rephrase your question.",
          }
        ];
      }
    } catch {
      messages = [
        ...messages,
        {
          role: 'bosun',
          text: "Couldn't reach the atlas. The Bosun needs the server to be running.",
        }
      ];
    } finally {
      asking = false;
      scrollToBottom();
    }
  }

  function scrollToBottom() {
    requestAnimationFrame(() => {
      if (chatContainer) {
        chatContainer.scrollTop = chatContainer.scrollHeight;
      }
    });
  }

  function handleKeyDown(e: KeyboardEvent) {
    if (e.key === 'Enter' && !e.shiftKey) {
      e.preventDefault();
      void ask();
    }
  }
</script>

<svelte:head>
  <title>Ask the Bosun — SailNexus</title>
</svelte:head>

<div class="flex flex-col h-[calc(100vh-4rem)]">
  <!-- Header -->
  <div class="flex items-center gap-4 px-4 py-3 border-b border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900">
    <a
      href="/app/atlas"
      class="inline-flex items-center gap-2 text-sm text-neutral-600 dark:text-neutral-400 hover:text-ocean-600 transition-colors"
    >
      <ArrowLeft class="w-4 h-4" />
    </a>
    <div class="flex items-center gap-2">
      <div class="w-8 h-8 rounded-lg bg-gradient-to-br from-ocean-500 to-aqua-400 flex items-center justify-center">
        <Anchor class="w-4 h-4 text-white" />
      </div>
      <div>
        <h1 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">Ask the Bosun</h1>
        <p class="text-[10px] text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">
          Semantic search over the atlas codex
        </p>
      </div>
    </div>
  </div>

  <!-- Chat messages -->
  <div
    bind:this={chatContainer}
    class="flex-1 overflow-y-auto px-4 py-6 space-y-6"
  >
    {#each messages as msg, i (i)}
      <div
        class="flex {msg.role === 'user' ? 'justify-end' : 'justify-start'}"
        in:fly={{ y: 8, duration: 300 }}
      >
        <div
          class="max-w-[600px] rounded-2xl px-5 py-4 {msg.role === 'user'
            ? 'bg-ocean-600 text-white'
            : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-900 dark:text-neutral-100'}"
        >
          <!-- Render markdown-like bold and newlines -->
          <p class="text-sm leading-relaxed whitespace-pre-wrap">
            {@html msg.text
              .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
              .replace(/\n/g, '<br>')}
          </p>

          {#if msg.citations && msg.citations.length > 0}
            <div class="mt-3 pt-3 border-t border-ocean-400/20 dark:border-neutral-700 space-y-2">
              <div class="text-[10px] uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium">
                Sources
              </div>
              {#each msg.citations as citation}
                <a
                  href={`/app/atlas/entry/${citation.slug}`}
                  class="flex items-start gap-2 text-xs hover:bg-ocean-50 dark:hover:bg-neutral-700 rounded-lg p-2 -mx-2 transition-colors"
                >
                  <BookOpen class="w-3.5 h-3.5 text-ocean-500 flex-shrink-0 mt-0.5" />
                  <div>
                    <span class="font-medium text-ocean-700 dark:text-ocean-300">{citation.title}</span>
                    <span class="text-neutral-500 dark:text-neutral-400 ml-1">
                      <ExternalLink class="w-2.5 h-2.5 inline" />
                    </span>
                  </div>
                </a>
              {/each}
            </div>
          {/if}
        </div>
      </div>
    {/each}

    {#if asking}
      <div class="flex justify-start" in:fade>
        <div class="flex items-center gap-3 px-5 py-4 rounded-2xl bg-neutral-100 dark:bg-neutral-800">
          <Loader2 class="w-4 h-4 text-ocean-500 animate-spin" />
          <div>
            <span class="text-sm text-neutral-600 dark:text-neutral-300">Searching the atlas and composing an answer…</span>
            <span class="block text-[10px] text-neutral-500 dark:text-neutral-400 mt-0.5">This may take a few seconds</span>
          </div>
        </div>
      </div>
    {/if}
  </div>

  <!-- Input -->
  <div class="px-4 py-3 border-t border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900">
    <div class="flex gap-3 max-w-3xl mx-auto">
      <input
        type="text"
        placeholder="Ask about sailing — knots, rules, history, weather…"
        bind:value={input}
        onkeydown={handleKeyDown}
        disabled={asking}
        class="flex-1 px-4 py-3 rounded-xl border border-neutral-200 dark:border-neutral-800 bg-neutral-50 dark:bg-neutral-950 text-neutral-900 dark:text-white placeholder-neutral-400 focus:outline-none focus:border-ocean-500 disabled:opacity-50 transition-colors"
      />
      <button
        type="button"
        onclick={ask}
        disabled={!input.trim() || asking}
        aria-label="Send question"
        class="px-5 py-3 rounded-xl bg-gradient-to-r from-ocean-600 to-aqua-500 text-white font-medium shadow-md hover:shadow-lg hover:-translate-y-0.5 transition-all disabled:opacity-50 disabled:cursor-not-allowed"
      >
        <Send class="w-5 h-5" />
      </button>
    </div>
  </div>
</div>
