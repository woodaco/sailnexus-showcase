<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import { Mail, Send, MessageSquare, Building2 } from '@lucide/svelte';
  import SeoHead from '$lib/components/common/SeoHead.svelte';
  import { apiService, ApiError } from '$lib/services/apiService';

  const CATEGORIES = [
    { value: 'General', label: 'General inquiry' },
    { value: 'Sales', label: 'Sales / pricing' },
    { value: 'Support', label: 'Support request' },
    { value: 'Partnership', label: 'Partnership' },
    { value: 'Press', label: 'Press' },
    { value: 'Feedback', label: 'Feedback' }
  ];

  let name = $state('');
  let email = $state('');
  let category = $state('General');
  let subject = $state('');
  let message = $state('');

  let submitting = $state(false);
  let submitted = $state(false);
  let errorMsg = $state('');

  async function handleSubmit(event: SubmitEvent) {
    event.preventDefault();
    if (submitting) return;
    errorMsg = '';
    submitting = true;
    try {
      // Anonymous + rate-limited intake — persists server-side so the team can
      // triage in the admin console (replaces the old mailto hand-off).
      const res = await apiService.post<{ id: number; message: string }>('/api/contact', {
        name,
        email,
        subject,
        message,
        category
      });
      if (res.success) {
        submitted = true;
      } else {
        errorMsg =
          res.error || 'We couldn’t send your message right now. Please try again shortly.';
      }
    } catch (e) {
      errorMsg =
        e instanceof ApiError
          ? e.message
          : 'We couldn’t send your message right now. Please try again shortly.';
    } finally {
      submitting = false;
    }
  }
</script>

<SeoHead
  title="Contact — SailNexus"
  description="Get in touch with the SailNexus team — sales, support, partnerships, and press inquiries."
  canonicalPath="/contact"
/>

<div class="container-wide py-8 max-w-5xl">
  <div class="mb-8">
    <h1 class="text-3xl font-bold text-neutral-900 dark:text-white maritime-font">Contact Us</h1>
    <p class="text-neutral-600 dark:text-neutral-300 mt-2">
      Questions, feedback, or partnership ideas — we read every message.
    </p>
  </div>

  <div class="grid gap-6 md:grid-cols-3">
    <Card>
      <div class="p-6">
        <div class="flex items-center space-x-2 mb-2">
          <MessageSquare class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
          <h2 class="font-semibold text-neutral-900 dark:text-white">General</h2>
        </div>
        <p class="text-sm text-neutral-600 dark:text-neutral-300 mb-2">
          Anything that doesn't fit the other lanes.
        </p>
        <a
          class="text-sm text-ocean-600 dark:text-ocean-400 hover:underline"
          href="mailto:hello@sailnexus.com">hello@sailnexus.com</a
        >
      </div>
    </Card>

    <Card>
      <div class="p-6">
        <div class="flex items-center space-x-2 mb-2">
          <Building2 class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
          <h2 class="font-semibold text-neutral-900 dark:text-white">Sales</h2>
        </div>
        <p class="text-sm text-neutral-600 dark:text-neutral-300 mb-2">
          Pricing, plans, and enterprise.
        </p>
        <a
          class="text-sm text-ocean-600 dark:text-ocean-400 hover:underline"
          href="mailto:sales@sailnexus.com">sales@sailnexus.com</a
        >
      </div>
    </Card>

    <Card>
      <div class="p-6">
        <div class="flex items-center space-x-2 mb-2">
          <Mail class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
          <h2 class="font-semibold text-neutral-900 dark:text-white">Support</h2>
        </div>
        <p class="text-sm text-neutral-600 dark:text-neutral-300 mb-2">
          Account, billing, or technical help.
        </p>
        <a
          class="text-sm text-ocean-600 dark:text-ocean-400 hover:underline"
          href="mailto:support@sailnexus.com">support@sailnexus.com</a
        >
      </div>
    </Card>
  </div>

  <div class="mt-6">
    <Card>
      <div class="p-6">
        <h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-1">Send a message</h2>
        <p class="text-sm text-neutral-500 dark:text-neutral-400 mb-6">
          We read every message and reply within one business day.
        </p>

        {#if submitted}
          <div
            class="rounded-md border border-emerald-300 dark:border-emerald-700 bg-emerald-50 dark:bg-emerald-900/30 p-4"
            role="status"
          >
            <p class="text-sm font-medium text-emerald-800 dark:text-emerald-300">
              Thanks for reaching out — we’ve received your message and will get back to you soon.
            </p>
          </div>
        {:else}
          <form class="space-y-4" onsubmit={handleSubmit}>
            <div class="grid gap-4 md:grid-cols-2">
              <label class="block">
                <span class="text-sm font-medium text-neutral-700 dark:text-neutral-200">Name</span>
                <input
                  type="text"
                  required
                  bind:value={name}
                  class="mt-1 w-full rounded-md border border-neutral-300 dark:border-neutral-700 bg-white dark:bg-neutral-900 px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-ocean-500"
                  placeholder="Your name"
                />
              </label>
              <label class="block">
                <span class="text-sm font-medium text-neutral-700 dark:text-neutral-200">Email</span>
                <input
                  type="email"
                  required
                  bind:value={email}
                  class="mt-1 w-full rounded-md border border-neutral-300 dark:border-neutral-700 bg-white dark:bg-neutral-900 px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-ocean-500"
                  placeholder="you@example.com"
                />
              </label>
            </div>

            <div class="grid gap-4 md:grid-cols-2">
              <label class="block">
                <span class="text-sm font-medium text-neutral-700 dark:text-neutral-200">Category</span>
                <select
                  bind:value={category}
                  class="mt-1 w-full rounded-md border border-neutral-300 dark:border-neutral-700 bg-white dark:bg-neutral-900 px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-ocean-500"
                >
                  {#each CATEGORIES as c}
                    <option value={c.value}>{c.label}</option>
                  {/each}
                </select>
              </label>
              <label class="block">
                <span class="text-sm font-medium text-neutral-700 dark:text-neutral-200">Subject</span>
                <input
                  type="text"
                  required
                  bind:value={subject}
                  class="mt-1 w-full rounded-md border border-neutral-300 dark:border-neutral-700 bg-white dark:bg-neutral-900 px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-ocean-500"
                  placeholder="What’s this about?"
                />
              </label>
            </div>

            <label class="block">
              <span class="text-sm font-medium text-neutral-700 dark:text-neutral-200">Message</span>
              <textarea
                required
                rows="6"
                minlength="10"
                bind:value={message}
                class="mt-1 w-full rounded-md border border-neutral-300 dark:border-neutral-700 bg-white dark:bg-neutral-900 px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-ocean-500"
                placeholder="How can we help?"
              ></textarea>
            </label>

            {#if errorMsg}
              <p class="text-sm text-red-600 dark:text-red-400" role="alert">{errorMsg}</p>
            {/if}

            <div class="flex items-center justify-between">
              <p class="text-xs text-neutral-500 dark:text-neutral-400">
                We reply within one business day.
              </p>
              <button
                type="submit"
                disabled={submitting}
                class="inline-flex items-center gap-2 rounded-md bg-ocean-600 hover:bg-ocean-700 disabled:opacity-60 disabled:cursor-not-allowed text-white px-4 py-2 text-sm font-medium focus:outline-none focus:ring-2 focus:ring-ocean-500"
              >
                <Send class="w-4 h-4" />
                {submitting ? 'Sending…' : 'Send message'}
              </button>
            </div>
          </form>
        {/if}
      </div>
    </Card>
  </div>
</div>
