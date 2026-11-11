<script lang="ts">
  import { page } from '$app/stores';
  import { goto, invalidateAll } from '$app/navigation';
  import { onMount } from 'svelte';
  import { logger } from '$lib/utils/logger';

  const log = logger.scoped('RouteError');

  let traceId = $state<string | null>(null);
  let retrying = $state(false);

  onMount(() => {
    const metaTrace = document.querySelector<HTMLMetaElement>('meta[name="x-trace-id"]');
    traceId = metaTrace?.content ?? null;

    log.error('Route error boundary caught error', $page.error, {
      status: $page.status,
      message: $page.error?.message,
      routeId: $page.route.id,
      url: $page.url.toString(),
      traceId,
    });
  });

  async function tryAgain() {
    retrying = true;
    try {
      await invalidateAll();
    } finally {
      retrying = false;
    }
  }

  function goHome() {
    goto('/');
  }

  // Build a mailto: link with the error context pre-filled. Support staff
  // get the trace id, status, route, and message without the user needing
  // to retype anything from the error screen.
  const supportEmail = 'support@sailnexus.com';
  const supportMailto = $derived.by(() => {
    const subject = `SailNexus error ${$page.status}${traceId ? ` — trace ${traceId}` : ''}`;
    const lines = [
      'Hi SailNexus support,',
      '',
      'I hit an error while using the app. Details below — please let me know if you need anything else.',
      '',
      `Status: ${$page.status}`,
      `Route: ${$page.route.id ?? '(unknown)'}`,
      `URL: ${$page.url.toString()}`,
      `Message: ${$page.error?.message ?? '(none)'}`,
      `Trace ID: ${traceId ?? '(none)'}`,
      `Time: ${new Date().toISOString()}`,
    ];
    return `mailto:${supportEmail}?subject=${encodeURIComponent(subject)}&body=${encodeURIComponent(lines.join('\n'))}`;
  });
</script>

<svelte:head>
  <title>Error {$page.status} — SailNexus</title>
</svelte:head>

<div
  data-route-status={$page.status}
  class="min-h-screen flex items-center justify-center bg-gradient-to-b from-[hsl(214_25%_92%)] via-[hsl(214_22%_90%)] to-[hsl(214_20%_87%)] dark:from-neutral-950 dark:via-neutral-900 dark:to-neutral-950 px-4"
>
  <div class="text-center max-w-md">
    <div class="mb-6">
      <span class="text-7xl font-bold text-ocean-600 dark:text-ocean-400 maritime-font"
        >{$page.status}</span
      >
    </div>

    <h1 class="text-2xl font-semibold text-neutral-900 dark:text-white mb-3">
      {#if $page.status === 404}
        Page Not Found
      {:else if $page.status === 500}
        Server Error
      {:else if $page.status === 403}
        Access Denied
      {:else}
        Something Went Wrong
      {/if}
    </h1>

    <p class="text-neutral-600 dark:text-neutral-400 mb-8 leading-relaxed">
      {#if $page.error?.message}
        {$page.error.message}
      {:else if $page.status === 404}
        The page you are looking for has drifted off course or never existed.
      {:else if $page.status === 403}
        You do not have permission to view this page.
      {:else}
        An unexpected error occurred. Please try again in a moment.
      {/if}
    </p>

    <div class="flex flex-col sm:flex-row gap-3 justify-center">
      <button
        type="button"
        onclick={tryAgain}
        disabled={retrying}
        class="inline-flex items-center justify-center px-6 py-3 rounded-lg bg-ocean-600 hover:bg-ocean-700 dark:bg-ocean-500 dark:hover:bg-ocean-600 text-white font-medium transition-colors disabled:opacity-60 disabled:cursor-not-allowed"
      >
        {retrying ? 'Retrying…' : 'Try Again'}
      </button>

      <button
        type="button"
        onclick={goHome}
        class="inline-flex items-center justify-center px-6 py-3 rounded-lg border border-neutral-300 dark:border-neutral-600 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800 font-medium transition-colors"
      >
        Go Home
      </button>

      <a
        href={supportMailto}
        class="inline-flex items-center justify-center px-6 py-3 rounded-lg border border-neutral-300 dark:border-neutral-600 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800 font-medium transition-colors"
      >
        Contact Support
      </a>
    </div>

    {#if traceId}
      <button
        type="button"
        class="mt-8 text-xs text-neutral-500 dark:text-neutral-500 font-mono hover:text-neutral-700 dark:hover:text-neutral-300 transition-colors"
        title="Copy trace ID to clipboard"
        aria-label="Copy trace ID {traceId} to clipboard"
        onclick={() => {
          if (traceId) void navigator.clipboard?.writeText(traceId);
        }}
      >
        Trace ID: {traceId} <span class="opacity-60">(click to copy)</span>
      </button>
    {/if}
  </div>
</div>
