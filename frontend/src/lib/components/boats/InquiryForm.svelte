<script lang="ts">
  import { logger } from '$lib/utils/logger';
  import { Label } from '$lib/components/ui/label';
  import { Input } from '$lib/components/ui/input';
  import { Textarea } from '$lib/components/ui/textarea';
  import * as Button from '$lib/components/ui/button';
  import { Mail, Loader2, RotateCcw } from '@lucide/svelte';

  const STORAGE_KEY_PREFIX = 'sailnexus:inquiry-draft:';
  const PERSIST_DEBOUNCE_MS = 250;

  interface InquiryDraft {
    name: string;
    email: string;
    phone: string;
    message: string;
    savedAt: number;
  }

  interface Props {
    boatId: number;
    boatTitle?: string;
    onSubmit?: (data: Omit<InquiryDraft, 'savedAt'>) => Promise<void> | void;
  }

  let { boatId, boatTitle = '', onSubmit }: Props = $props();

  const log = logger.scoped('InquiryForm');
  const storageKey = $derived(`${STORAGE_KEY_PREFIX}${boatId}`);

  let name = $state('');
  let email = $state('');
  let phone = $state('');
  let message = $state('');
  let isSubmitting = $state(false);
  let restoredAt = $state<number | null>(null);

  // Hydrate from localStorage
  $effect(() => {
    if (typeof window === 'undefined') return;
    try {
      const raw = window.localStorage.getItem(storageKey);
      if (!raw) return;
      const draft = JSON.parse(raw) as InquiryDraft;
      name = draft.name ?? '';
      email = draft.email ?? '';
      phone = draft.phone ?? '';
      message = draft.message ?? '';
      restoredAt = draft.savedAt ?? null;
    } catch (err) {
      log.warn('Failed to restore inquiry draft', { error: String(err) });
    }
  });

  // Persist on change (debounced via microtask)
  let saveTimer: ReturnType<typeof setTimeout> | null = null;
  $effect(() => {
    if (typeof window === 'undefined') return;
    // touch values to subscribe
    const snapshot: InquiryDraft = {
      name,
      email,
      phone,
      message,
      savedAt: Date.now(),
    };
    if (!snapshot.name && !snapshot.email && !snapshot.phone && !snapshot.message) {
      return;
    }
    if (saveTimer) clearTimeout(saveTimer);
    saveTimer = setTimeout(() => {
      try {
        window.localStorage.setItem(storageKey, JSON.stringify(snapshot));
      } catch (err) {
        log.warn('Failed to persist inquiry draft', { error: String(err) });
      }
    }, PERSIST_DEBOUNCE_MS);
    return () => {
      if (saveTimer) {
        clearTimeout(saveTimer);
        saveTimer = null;
      }
    };
  });

  function clearDraft() {
    if (typeof window !== 'undefined') {
      window.localStorage.removeItem(storageKey);
    }
    name = '';
    email = '';
    phone = '';
    message = '';
    restoredAt = null;
  }

  async function handleSubmit(event: SubmitEvent) {
    event.preventDefault();
    if (!name || !email || !message) return;
    isSubmitting = true;
    try {
      await onSubmit?.({ name, email, phone, message });
      clearDraft();
    } catch (err) {
      log.error('Inquiry submit failed', err);
    } finally {
      isSubmitting = false;
    }
  }
</script>

<form class="space-y-4" onsubmit={handleSubmit}>
  {#if restoredAt}
    <div
      class="flex items-center justify-between rounded-md border border-blue-200 bg-blue-50 px-3 py-2 text-sm text-blue-700 dark:border-blue-900 dark:bg-blue-950/40 dark:text-blue-200"
    >
      <span>Draft restored from {new Date(restoredAt).toLocaleString()}</span>
      <button
        type="button"
        class="inline-flex items-center gap-1 text-blue-700 hover:underline dark:text-blue-200"
        onclick={clearDraft}
      >
        <RotateCcw class="h-3 w-3" /> Discard
      </button>
    </div>
  {/if}

  <div class="space-y-2">
    <Label for="inquiry-name">Your Name *</Label>
    <Input id="inquiry-name" bind:value={name} required />
  </div>

  <div class="space-y-2">
    <Label for="inquiry-email">Email *</Label>
    <Input id="inquiry-email" type="email" bind:value={email} required />
  </div>

  <div class="space-y-2">
    <Label for="inquiry-phone">Phone</Label>
    <Input id="inquiry-phone" type="tel" bind:value={phone} />
  </div>

  <div class="space-y-2">
    <Label for="inquiry-message">Message *</Label>
    <Textarea
      id="inquiry-message"
      bind:value={message}
      rows={5}
      placeholder={boatTitle ? `I'm interested in ${boatTitle}...` : 'Tell the broker what you want to know...'}
      required
    />
  </div>

  <div class="flex justify-end gap-2">
    <Button.Root type="button" variant="outline" onclick={clearDraft} disabled={isSubmitting}>
      Clear
    </Button.Root>
    <Button.Root type="submit" disabled={isSubmitting}>
      {#if isSubmitting}
        <Loader2 class="mr-2 h-4 w-4 animate-spin" /> Sending...
      {:else}
        <Mail class="mr-2 h-4 w-4" /> Send Inquiry
      {/if}
    </Button.Root>
  </div>
</form>
