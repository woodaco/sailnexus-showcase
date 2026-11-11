<script lang="ts">
  /**
   * Modal for creating a public, immutable, anonymized snapshot of the
   * user's voyage. The backend mints a signed token; we render the resulting
   * /voyage/public/{token} URL with copy + social-share affordances.
   */

  import { fly, fade } from 'svelte/transition';
  import { Share2, Copy, Check, Loader2, X, ExternalLink, Twitter, Mail } from '@lucide/svelte';
  import { apiService } from '$lib/services/apiService';
  import { toastStore } from '$lib/stores/toastStore.svelte';
  import type { VoyageShareResponse } from '$lib/types/journey';
  import { logger } from '$lib/utils/logger';
  import { focusTrap } from '$lib/actions/focusTrap';

  const log = logger.scoped('JourneyShareModal');

  interface Props {
    open: boolean;
    onClose: () => void;
  }

  const { open, onClose }: Props = $props();

  let displayName = $state('');
  let creating = $state(false);
  let result = $state<VoyageShareResponse | null>(null);
  let error = $state<string | null>(null);
  let copied = $state(false);

  const publicUrl = $derived.by(() => {
    if (!result) return '';
    if (typeof window === 'undefined') return result.publicUrl;
    return new URL(result.publicUrl, window.location.origin).toString();
  });

  async function createShare() {
    creating = true;
    error = null;
    try {
      const resp = await apiService.createVoyageShare(displayName || null);
      if (resp.success && resp.data) {
        result = resp.data;
      } else {
        error = resp.message || 'Unable to create snapshot';
      }
    } catch (err) {
      error = err instanceof Error ? err.message : 'Unknown error';
    } finally {
      creating = false;
    }
  }

  async function copyUrl() {
    if (!publicUrl) return;
    try {
      await navigator.clipboard.writeText(publicUrl);
      copied = true;
      setTimeout(() => { copied = false; }, 1600);
      toastStore.success('Link copied', 'Paste it anywhere to share your voyage.');
    } catch (err) {
      log.warn('clipboard.writeText failed', { error: String(err) });
      toastStore.info('Copy failed', 'Select the URL and copy manually.');
    }
  }

  function openTwitter() {
    if (!publicUrl) return;
    const text = encodeURIComponent("Here's my sailboat-buying voyage");
    const url = encodeURIComponent(publicUrl);
    window.open(`https://twitter.com/intent/tweet?text=${text}&url=${url}`, '_blank', 'noopener');
  }

  function openEmail() {
    if (!publicUrl) return;
    const subject = encodeURIComponent("My sailboat-buying voyage");
    const body = encodeURIComponent(`Here's the journey I've been on:\n\n${publicUrl}`);
    window.location.href = `mailto:?subject=${subject}&body=${body}`;
  }

  function reset() {
    result = null;
    error = null;
    displayName = '';
  }

  function close() {
    reset();
    onClose();
  }
</script>

{#if open}
  <div
    class="fixed inset-0 z-[9999] flex items-center justify-center p-4 bg-slate-950/80 backdrop-blur-sm"
    transition:fade={{ duration: 180 }}
    role="presentation"
    onclick={close}
    onkeydown={(e) => { if (e.key === 'Escape') close(); }}
  >
    <div
      class="relative w-full max-w-lg rounded-2xl
        bg-gradient-to-br from-slate-900 via-ocean-950 to-slate-900
        border border-ocean-500/30 shadow-[0_24px_60px_rgba(0,0,0,0.5)]
        overflow-hidden"
      role="dialog"
      aria-modal="true"
      aria-labelledby="journey-share-modal-title"
      tabindex="-1"
      in:fly={{ y: 16, duration: 260 }}
      onclick={(e) => e.stopPropagation()}
      onkeydown={(e) => e.stopPropagation()}
      use:focusTrap={open}
    >
      <button
        type="button"
        onclick={close}
        class="absolute top-3 right-3 w-8 h-8 rounded-full
          bg-white/5 hover:bg-white/10 text-ocean-200 hover:text-white
          transition-colors flex items-center justify-center
          focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none"
        aria-label="Close"
      >
        <X class="w-4 h-4" />
      </button>

      <div class="p-6 md:p-8">
        <div class="flex items-center gap-3 mb-4">
          <div class="w-10 h-10 rounded-xl bg-gradient-to-br from-ocean-500 to-aqua-500 flex items-center justify-center text-white shadow-depth-1">
            <Share2 class="w-5 h-5" />
          </div>
          <div>
            <h2
              id="journey-share-modal-title"
              class="text-xl font-bold text-white"
              style="font-family: 'Cal Sans', Inter, sans-serif;"
            >
              Share your voyage
            </h2>
            <p class="text-xs text-ocean-200">
              Anonymized snapshot. No email, no phone numbers.
            </p>
          </div>
        </div>

        {#if !result}
          <div class="space-y-4">
            <div>
              <label for="share-display-name" class="block text-[11px] uppercase tracking-wider text-ocean-200 font-bold mb-1.5">
                Display name (optional)
              </label>
              <input
                id="share-display-name"
                type="text"
                bind:value={displayName}
                maxlength="100"
                placeholder="Captain Ahab"
                class="w-full px-3 py-2 rounded-lg bg-slate-800/80 border border-ocean-500/30
                  text-white placeholder:text-ocean-500/50
                  focus:outline-none focus:ring-2 focus:ring-ocean-400 focus:border-ocean-400"
              />
              <p class="text-[11px] text-ocean-200 mt-1">
                Shown at the top of your public snapshot. Leave blank for "Anonymous Captain".
              </p>
            </div>

            <div class="rounded-xl bg-ocean-950/50 border border-ocean-500/20 p-3 text-[11px] text-ocean-100 leading-relaxed">
              What's shared: your stage, stats, significant events (type + date + city),
              top boats (make / model / year only), milestones, and your story paragraph.
              <br>
              What's not: email, phone, broker contact content, your search queries, or any raw
              user input.
            </div>

            {#if error}
              <p class="text-sm text-rose-400" role="alert">{error}</p>
            {/if}

            <button
              type="button"
              onclick={createShare}
              disabled={creating}
              class="w-full inline-flex items-center justify-center gap-2 px-4 py-2.5 rounded-xl
                bg-gradient-to-r from-ocean-600 to-aqua-500 hover:from-ocean-700 hover:to-aqua-600
                text-white font-semibold text-sm shadow-ocean-lg
                transition-all duration-300 hover:scale-[1.01] active:scale-[0.99]
                disabled:opacity-60 disabled:cursor-not-allowed
                focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none"
            >
              {#if creating}
                <Loader2 class="w-4 h-4 animate-spin" />
                <span>Creating snapshot…</span>
              {:else}
                <Share2 class="w-4 h-4" />
                <span>Create shareable link</span>
              {/if}
            </button>
          </div>
        {:else}
          <div class="space-y-4">
            <div class="rounded-xl bg-gradient-to-br from-emerald-900/30 to-teal-900/30 border border-emerald-500/40 p-3">
              <div class="flex items-center gap-2 text-emerald-300 text-xs font-semibold uppercase tracking-wider mb-1">
                <Check class="w-3.5 h-3.5" />
                Snapshot created
              </div>
              <p class="text-[11px] text-emerald-100">
                Expires {new Date(result.expiresAt).toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: 'numeric' })}.
                Anyone with this link can view it.
              </p>
            </div>

            <div>
              <div class="flex items-center gap-2 mb-1.5">
                <ExternalLink class="w-3.5 h-3.5 text-ocean-300" />
                <span class="text-[11px] uppercase tracking-wider text-ocean-200 font-bold">
                  Public URL
                </span>
              </div>
              <div class="flex items-center gap-2">
                <input
                  type="text"
                  readonly
                  value={publicUrl}
                  class="flex-1 px-3 py-2 rounded-lg bg-slate-800/80 border border-ocean-500/30
                    text-white text-xs font-mono
                    focus:outline-none focus:ring-2 focus:ring-ocean-400"
                />
                <button
                  type="button"
                  onclick={copyUrl}
                  class="shrink-0 inline-flex items-center gap-1.5 px-3 py-2 rounded-lg
                    bg-ocean-600 hover:bg-ocean-700 text-white text-xs font-semibold
                    transition-colors
                    focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none"
                >
                  {#if copied}
                    <Check class="w-3.5 h-3.5" />
                    <span>Copied</span>
                  {:else}
                    <Copy class="w-3.5 h-3.5" />
                    <span>Copy</span>
                  {/if}
                </button>
              </div>
            </div>

            <div class="flex items-center gap-2">
              <button
                type="button"
                onclick={openTwitter}
                class="flex-1 inline-flex items-center justify-center gap-2 px-3 py-2 rounded-lg
                  bg-[#1da1f2]/15 hover:bg-[#1da1f2]/25 border border-[#1da1f2]/40
                  text-[#7ec8ff] hover:text-white text-xs font-semibold
                  transition-colors"
              >
                <Twitter class="w-3.5 h-3.5" />
                <span>Share on Twitter</span>
              </button>
              <button
                type="button"
                onclick={openEmail}
                class="flex-1 inline-flex items-center justify-center gap-2 px-3 py-2 rounded-lg
                  bg-ocean-500/10 hover:bg-ocean-500/20 border border-ocean-500/40
                  text-ocean-200 hover:text-white text-xs font-semibold
                  transition-colors"
              >
                <Mail class="w-3.5 h-3.5" />
                <span>Email link</span>
              </button>
            </div>

            <div class="flex items-center justify-between pt-2 text-[11px] text-ocean-200">
              <button
                type="button"
                onclick={reset}
                class="underline hover:text-ocean-200 transition-colors"
              >
                Create another
              </button>
              <button
                type="button"
                onclick={close}
                class="underline hover:text-ocean-200 transition-colors"
              >
                Done
              </button>
            </div>
          </div>
        {/if}
      </div>
    </div>
  </div>
{/if}
