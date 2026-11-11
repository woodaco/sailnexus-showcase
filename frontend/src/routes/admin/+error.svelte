<script lang="ts">
  import { page } from '$app/stores';
  import { goto, invalidateAll } from '$app/navigation';
  import { onMount } from 'svelte';
  import { authStore } from '$lib/stores/authStore.svelte';
  import { logger } from '$lib/utils/logger';

  const log = logger.scoped('AdminRouteError');

  let traceId = $state<string | null>(null);
  let retrying = $state(false);

  const isAuthenticated = $derived(authStore.isAuthenticated);
  const isAuthError = $derived($page.status === 401 || $page.status === 403);

  onMount(() => {
    const metaTrace = document.querySelector<HTMLMetaElement>('meta[name="x-trace-id"]');
    traceId = metaTrace?.content ?? null;

    log.error('Admin route error boundary caught error', $page.error, {
      status: $page.status,
      message: $page.error?.message,
      routeId: $page.route.id,
      url: $page.url.toString(),
      isAuthenticated,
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

  function signIn() {
    const returnTo = encodeURIComponent($page.url.pathname + $page.url.search);
    goto(`/login?returnTo=${returnTo}`);
  }

  function goUserDashboard() {
    goto('/app/dashboard');
  }

  function goHome() {
    goto('/');
  }
</script>

<svelte:head>
  <title>Admin Error {$page.status} — SailNexus</title>
</svelte:head>

<div class="min-h-[60vh] flex items-center justify-center px-4 py-12" data-route-status={$page.status}>
  <div class="text-center max-w-md">
    <div class="mb-6">
      <span class="text-7xl font-bold text-ocean-600 dark:text-ocean-400 maritime-font"
        >{$page.status}</span
      >
    </div>

    <h1 class="text-2xl font-semibold text-neutral-900 dark:text-white mb-3">
      {#if isAuthError}
        Admin Access Required
      {:else if $page.status === 404}
        Admin Page Not Found
      {:else if $page.status === 500}
        Admin Error
      {:else}
        Admin Console Error
      {/if}
    </h1>

    <p class="text-neutral-600 dark:text-neutral-400 mb-8 leading-relaxed">
      {#if isAuthError && !isAuthenticated}
        You need to sign in with an administrator account to access the SailNexus admin console.
      {:else if isAuthError && isAuthenticated}
        Your account does not have administrator privileges. If you believe this is a mistake,
        contact a SailNexus admin to review your role assignment.
      {:else if $page.status === 404}
        The admin page you requested does not exist. It may have been moved or removed from the
        console.
      {:else if $page.status === 500}
        An error occurred while loading this admin page. The incident has been logged — share the
        trace ID below when reporting it.
      {:else if $page.error?.message}
        {$page.error.message}
      {:else}
        An unexpected error occurred in the admin console. Please try again.
      {/if}
    </p>

    <div class="flex flex-col sm:flex-row gap-3 justify-center">
      {#if isAuthError && !isAuthenticated}
        <button
          type="button"
          onclick={signIn}
          class="inline-flex items-center justify-center px-6 py-3 rounded-lg bg-ocean-600 hover:bg-ocean-700 dark:bg-ocean-500 dark:hover:bg-ocean-600 text-white font-medium transition-colors"
        >
          Sign In
        </button>
        <button
          type="button"
          onclick={goHome}
          class="inline-flex items-center justify-center px-6 py-3 rounded-lg border border-neutral-300 dark:border-neutral-600 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800 font-medium transition-colors"
        >
          Go Home
        </button>
      {:else if isAuthError}
        <button
          type="button"
          onclick={goUserDashboard}
          class="inline-flex items-center justify-center px-6 py-3 rounded-lg bg-ocean-600 hover:bg-ocean-700 dark:bg-ocean-500 dark:hover:bg-ocean-600 text-white font-medium transition-colors"
        >
          Go to Dashboard
        </button>
        <button
          type="button"
          onclick={goHome}
          class="inline-flex items-center justify-center px-6 py-3 rounded-lg border border-neutral-300 dark:border-neutral-600 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800 font-medium transition-colors"
        >
          Go Home
        </button>
      {:else}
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
          onclick={goUserDashboard}
          class="inline-flex items-center justify-center px-6 py-3 rounded-lg border border-neutral-300 dark:border-neutral-600 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800 font-medium transition-colors"
        >
          Back to Dashboard
        </button>
      {/if}
    </div>

    {#if traceId}
      <p class="mt-8 text-xs text-neutral-500 dark:text-neutral-500 font-mono">
        Trace ID: {traceId}
      </p>
    {/if}
  </div>
</div>
