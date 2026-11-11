<script lang="ts">
  /**
   * Admin database page coordinator. Owns load + reset/clear lifecycle and
   * the AlertDialog. Status grid + ops panel are extracted under
   * `./_components/`.
   */
  import { logger } from '$lib/utils/logger';
  import { onMount } from 'svelte';
  import { authStore } from '$lib/stores/authStore.svelte';
  import { goto } from '$app/navigation';
  import { apiService } from '$lib/services/apiService';
  import { notifications } from '$lib/stores/toastStore.svelte';
  import {
    RefreshCw,
    AlertTriangle,
    CheckCircle,
    XCircle,
    Shield,
    ShieldOff
  } from '@lucide/svelte';
  import * as AlertDialog from '$lib/components/ui/alert-dialog';
  import { AdminPage, AdminSection } from '$lib/components/admin/shell';
  import DatabaseStatusGrid from './_components/DatabaseStatusGrid.svelte';
  import DatabaseOperationsPanel from './_components/DatabaseOperationsPanel.svelte';
  import type {
    DatabaseStatus,
    EnvironmentInfo,
    VerifyCleanResult,
    ResetComponentResult
  } from './_components/types';

  let status: DatabaseStatus | null = $state(null);
  let envInfo: EnvironmentInfo | null = $state(null);
  let envLoaded = $state(false);
  let loading = $state(false);
  let error = $state<string | null>(null);
  let operationInProgress = $state<string | null>(null);

  const destructiveDisabled = $derived(
    !envLoaded || !(envInfo as EnvironmentInfo | null)?.destructiveOperationsAllowed
  );
  const destructiveDisabledReason = $derived(
    !envLoaded
      ? 'Loading environment configuration...'
      : !(envInfo as EnvironmentInfo | null)?.destructiveOperationsAllowed
        ? 'Disabled in production environment.'
        : ''
  );

  let lastOperationDetails = $state<Record<string, ResetComponentResult> | null>(null);
  let lastOperationName = $state<string | null>(null);
  let redisKeysBefore = $state<number | null>(null);
  let redisKeysAfter = $state<number | null>(null);
  let verifyResult = $state<VerifyCleanResult | null>(null);

  let showConfirmDialog = $state(false);
  let pendingOperation = $state<{
    endpoint: string;
    confirmMessage: string;
    operationName: string;
    forceLogout: boolean;
  } | null>(null);

  onMount(async () => {
    // Auth + role check is handled centrally by /admin/+layout.ts.
    await loadAll();
  });

  async function loadAll() {
    await Promise.all([loadStatus(), loadEnvironment()]);
  }

  async function loadStatus() {
    try {
      loading = true;
      error = null;
      const response = await apiService.request<DatabaseStatus>('/api/admin/database/status', {
        method: 'GET'
      });
      if (response.success && response.data) {
        status = response.data;
      } else {
        throw new Error(response.error || 'Failed to load database status');
      }
    } catch (err) {
      error = err instanceof Error ? err.message : 'Failed to load database status';
    } finally {
      loading = false;
    }
  }

  async function loadEnvironment() {
    try {
      const response = await apiService.request<EnvironmentInfo>(
        '/api/admin/database/environment',
        { method: 'GET' }
      );
      if (response.success && response.data) {
        envInfo = response.data;
      }
    } catch (err) {
      logger.error('Failed to load environment info:', err);
    } finally {
      envLoaded = true;
    }
  }

  function requestOperation(
    endpoint: string,
    confirmMessage: string,
    operationName: string,
    forceLogout = false
  ) {
    if (destructiveDisabled) {
      notifications.add({
        title: 'Operation Not Allowed',
        message: 'Destructive operations are not allowed in this environment.',
        type: 'warning'
      });
      return;
    }
    pendingOperation = { endpoint, confirmMessage, operationName, forceLogout };
    showConfirmDialog = true;
  }

  async function runVerifyClean(): Promise<VerifyCleanResult | null> {
    try {
      const resp = await apiService.request<VerifyCleanResult>(
        '/api/admin/database/verify-clean',
        { method: 'GET' }
      );
      if (resp.success && resp.data) {
        verifyResult = resp.data;
        return resp.data;
      }
    } catch (err) {
      logger.error('verify-clean failed:', err);
    }
    return null;
  }

  async function executeConfirmedOperation() {
    if (!pendingOperation) return;
    const { endpoint, operationName, forceLogout } = pendingOperation;
    showConfirmDialog = false;

    redisKeysBefore = envInfo?.dataStores.redis?.keysCount ?? null;
    redisKeysAfter = null;
    lastOperationDetails = null;
    lastOperationName = operationName;
    verifyResult = null;

    try {
      operationInProgress = operationName;
      error = null;

      const response = await apiService.request<{
        message?: string;
        timestamp?: string;
        details?: Record<string, ResetComponentResult>;
      }>(endpoint, { method: 'POST' });

      if (response.success && response.data) {
        lastOperationDetails = response.data.details ?? null;
        notifications.add({
          title: 'Operation Completed',
          message: response.data.message || 'Operation completed successfully',
          type: 'success'
        });

        if (forceLogout) {
          await authStore.logout();
          goto('/login');
          return;
        }

        await loadAll();
        redisKeysAfter = envInfo?.dataStores.redis?.keysCount ?? null;
        await runVerifyClean();
      } else {
        throw new Error(response.error || 'Operation failed');
      }
    } catch (err) {
      error = err instanceof Error ? err.message : 'Operation failed';
      notifications.add({ title: 'Operation Failed', message: error, type: 'error' });
    } finally {
      operationInProgress = null;
      pendingOperation = null;
    }
  }

  function resetDatabase(type: 'all' | 'main' | 'boats') {
    const confirmMessages = {
      all: 'This will COMPLETELY RESET the entire database including all users, Redis, and Qdrant! You will be logged out. Are you absolutely sure?',
      main: 'This will reset all application data, Redis, and Qdrant but preserve users. You will be logged out. Continue?',
      boats: 'This will clear and reseed all boat data and favorites. Continue?'
    };
    const endpoints = {
      all: '/api/admin/database/reset-all',
      main: '/api/admin/database/reset-main',
      boats: '/api/admin/database/reseed-boats'
    };
    const shouldForceLogout = type === 'all' || type === 'main';
    requestOperation(endpoints[type], confirmMessages[type], `reset-${type}`, shouldForceLogout);
  }

  function clearDataStore(
    type: 'redis' | 'qdrant' | 'patterns' | 'visited-urls' | 'analytics' | 'scraper-data'
  ) {
    const confirmMessages = {
      redis: 'This will clear all Redis cache data. Continue?',
      qdrant: 'This will clear all Qdrant vector collections, patterns, and visited URLs. Continue?',
      patterns: 'This will clear learned extraction patterns. Continue?',
      'visited-urls':
        'This will clear visited URLs, allowing scrapers to re-visit all pages. Continue?',
      analytics: 'This will clear all analytics data (search logs, API usage, metrics). Continue?',
      'scraper-data':
        'This will clear all scraper run data, activity logs, and LLM templates. Continue?'
    };
    const endpoints = {
      redis: '/api/admin/database/clear-redis',
      qdrant: '/api/admin/database/clear-qdrant',
      patterns: '/api/admin/database/clear-patterns',
      'visited-urls': '/api/admin/database/clear-visited-urls',
      analytics: '/api/admin/database/clear-analytics',
      'scraper-data': '/api/admin/database/clear-scraper-data'
    };
    requestOperation(endpoints[type], confirmMessages[type], `clear-${type}`);
  }
</script>

<svelte:head>
  <title>Database — SailNexus</title>
</svelte:head>

<AdminPage
  title="Database administration"
  description="Manage and monitor database systems"
>
  {#snippet actions()}
    <button
      type="button"
      onclick={loadAll}
      disabled={loading}
      class="inline-flex items-center gap-1.5 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
    >
      <RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
      {loading ? 'Refreshing…' : 'Refresh'}
    </button>
  {/snippet}

  <div class="space-y-4">
  {#if verifyResult && !verifyResult.isClean}
    {@const totalRows =
      verifyResult.sqlBoats +
      verifyResult.sqlScrapers +
      verifyResult.sqlFavorites +
      verifyResult.sqlUsers}
    <div class="border border-red-500/40 bg-red-500/10 rounded-xl p-4" role="alert">
      <details>
        <summary class="cursor-pointer flex items-center justify-between gap-3">
          <div class="flex items-center space-x-3">
            <AlertTriangle class="w-6 h-6 text-red-400 flex-shrink-0" />
            <div>
              <h3 class="text-red-200 font-semibold">
                Data still present after reset/clear: {verifyResult.nonEmptyReasons.length} store(s) not empty
              </h3>
              <p class="text-sm text-red-300/80">
                {totalRows.toLocaleString()} SQL row(s),
                {verifyResult.redisKeyCount.toLocaleString()} Redis key(s),
                {verifyResult.qdrantTotalPoints.toLocaleString()} Qdrant point(s) remain.
              </p>
            </div>
          </div>
          <span class="text-xs text-red-300/80 underline">See details</span>
        </summary>
        <ul class="mt-3 ml-9 text-xs text-red-200/90 list-disc list-inside space-y-0.5">
          {#each verifyResult.nonEmptyReasons as reason}
            <li>{reason}</li>
          {/each}
        </ul>
      </details>
    </div>
  {/if}

  {#if envInfo}
    <div
      class="border rounded-xl p-4 {envInfo.destructiveOperationsAllowed
        ? 'border-green-500/30 bg-green-500/5'
        : 'border-red-500/30 bg-red-500/5'}"
    >
      <div class="flex items-center justify-between">
        <div class="flex items-center space-x-3">
          {#if envInfo.destructiveOperationsAllowed}
            <Shield class="w-6 h-6 text-green-400" />
            <div>
              <h3 class="text-green-300 font-medium">Development Mode</h3>
              <p class="text-sm text-green-400/70">
                Destructive operations are enabled. Be careful!
              </p>
            </div>
          {:else}
            <ShieldOff class="w-6 h-6 text-red-400" />
            <div>
              <h3 class="text-red-300 font-medium">Production Protected</h3>
              <p class="text-sm text-red-400/70">
                Destructive operations are disabled to protect your data.
              </p>
            </div>
          {/if}
        </div>
        <span
          class="px-3 py-1 rounded-full text-xs font-mono {envInfo.isDevelopment
            ? 'bg-green-500/20 text-green-300'
            : 'bg-red-500/20 text-red-300'}"
        >
          {envInfo.environment}
        </span>
      </div>
    </div>
  {/if}

  {#if lastOperationDetails || verifyResult}
    <div class="border border-cyan-400/20 rounded-xl p-4 space-y-3">
      <div class="flex items-center justify-between">
        <h3 class="text-cyan-100 font-medium">
          {#if lastOperationName}
            Last operation: <span class="font-mono text-cyan-300">{lastOperationName}</span>
          {:else}
            Verification
          {/if}
        </h3>
        <button
          type="button"
          onclick={runVerifyClean}
          class="text-xs px-3 py-1 rounded bg-cyan-500/10 border border-cyan-400/30 text-cyan-300 hover:bg-cyan-500/20"
        >
          Re-run verify-clean
        </button>
      </div>

      {#if lastOperationDetails}
        <div class="grid grid-cols-1 md:grid-cols-2 gap-2 text-sm">
          {#each Object.entries(lastOperationDetails) as [component, result]}
            <div
              class="flex items-start space-x-2 p-2 rounded border {result.success
                ? 'border-green-500/20 bg-green-500/5'
                : 'border-red-500/30 bg-red-500/5'}"
            >
              {#if result.success}
                <CheckCircle class="w-4 h-4 text-green-400 mt-0.5 flex-shrink-0" />
              {:else}
                <XCircle class="w-4 h-4 text-red-400 mt-0.5 flex-shrink-0" />
              {/if}
              <div class="min-w-0">
                <div class="text-cyan-100 font-mono">{component}</div>
                {#if result.message}
                  <div class="text-cyan-300/70 text-xs">{result.message}</div>
                {/if}
                {#if result.error}
                  <div class="text-red-400/80 text-xs">{result.error}</div>
                {/if}
              </div>
            </div>
          {/each}
        </div>
      {/if}

      {#if redisKeysBefore != null && redisKeysAfter != null}
        <div class="text-sm text-cyan-300/70">
          Redis keys: <span class="font-mono text-cyan-100">{redisKeysBefore.toLocaleString()}</span>
          →
          <span
            class="font-mono {redisKeysAfter < redisKeysBefore ? 'text-green-400' : 'text-yellow-400'}"
          >
            {redisKeysAfter.toLocaleString()}
          </span>
          (Δ {redisKeysAfter - redisKeysBefore})
        </div>
      {/if}

      {#if verifyResult}
        <div
          class="rounded border p-3 {verifyResult.isClean
            ? 'border-green-500/30 bg-green-500/5'
            : 'border-yellow-500/30 bg-yellow-500/5'}"
        >
          <div class="flex items-center space-x-2 mb-2">
            {#if verifyResult.isClean}
              <CheckCircle class="w-4 h-4 text-green-400" />
              <span class="text-green-300 font-medium">All data stores empty</span>
            {:else}
              <AlertTriangle class="w-4 h-4 text-yellow-400" />
              <span class="text-yellow-300 font-medium">
                {verifyResult.nonEmptyReasons.length} store(s) not empty
              </span>
            {/if}
          </div>
          <div class="grid grid-cols-2 md:grid-cols-4 gap-2 text-xs font-mono text-cyan-300/80">
            <div>boats: <span class="text-cyan-100">{verifyResult.sqlBoats}</span></div>
            <div>scrapers: <span class="text-cyan-100">{verifyResult.sqlScrapers}</span></div>
            <div>favorites: <span class="text-cyan-100">{verifyResult.sqlFavorites}</span></div>
            <div>users: <span class="text-cyan-100">{verifyResult.sqlUsers}</span></div>
            <div>
              redis keys:
              <span class="text-cyan-100">{verifyResult.redisKeyCount.toLocaleString()}</span>
            </div>
            <div>
              qdrant colls:
              <span class="text-cyan-100">{verifyResult.qdrantCollectionCount}</span>
            </div>
            <div>
              qdrant points:
              <span class="text-cyan-100">{verifyResult.qdrantTotalPoints.toLocaleString()}</span>
            </div>
          </div>
          {#if verifyResult.nonEmptyReasons.length}
            <ul class="mt-2 text-xs text-yellow-300/90 list-disc list-inside space-y-0.5">
              {#each verifyResult.nonEmptyReasons as reason}
                <li>{reason}</li>
              {/each}
            </ul>
          {/if}
        </div>
      {/if}
    </div>
  {/if}

  {#if error}
    <div class="bg-red-500/10 border border-red-500/30 rounded-lg p-4 flex items-start space-x-3">
      <XCircle class="w-5 h-5 text-red-400 flex-shrink-0 mt-0.5" />
      <div>
        <h3 class="text-sm font-medium text-red-300">Error</h3>
        <p class="text-sm text-red-400/80 mt-1">{error}</p>
      </div>
    </div>
  {/if}

  <DatabaseStatusGrid {status} {envInfo} {loading} />

  <DatabaseOperationsPanel
    {envInfo}
    {envLoaded}
    {destructiveDisabled}
    {destructiveDisabledReason}
    {operationInProgress}
    onClear={clearDataStore}
    onReset={resetDatabase}
  />

  <AlertDialog.Root bind:open={showConfirmDialog}>
    <AlertDialog.Content>
      <AlertDialog.Header>
        <AlertDialog.Title>Confirm Destructive Operation</AlertDialog.Title>
        <AlertDialog.Description>
          {pendingOperation?.confirmMessage ?? ''}
        </AlertDialog.Description>
      </AlertDialog.Header>
      <AlertDialog.Footer>
        <AlertDialog.Cancel
          onclick={() => {
            showConfirmDialog = false;
            pendingOperation = null;
          }}
        >
          Cancel
        </AlertDialog.Cancel>
        <AlertDialog.Action
          class="bg-destructive text-destructive-foreground hover:bg-destructive/90"
          onclick={executeConfirmedOperation}
        >
          Continue
        </AlertDialog.Action>
      </AlertDialog.Footer>
    </AlertDialog.Content>
  </AlertDialog.Root>
  </div>
</AdminPage>
