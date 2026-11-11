<script lang="ts">
    import { onMount, onDestroy } from 'svelte';
    import * as promotedFixtureService from '$lib/services/promotedFixtureService';
    import {
        PromotedFixtureStatus,
        statusLabel,
        statusColor,
        type PromotedFixture,
        type FixturePromotionCompleteEvent,
        type FixturePromotionInvalidatedEvent,
        type FixturePromotionQueuedEvent
    } from '$lib/types/promotedFixture';
    import type { PagedResult } from '$lib/types/common';
    import { signalrService } from '$lib/services/signalrService.svelte';
    import { logger } from '$lib/utils/logger';
    import { showConfirm } from '$lib/stores/confirmDialog.svelte';

    const log = logger.scoped('PromotedFixturesPanel');

    let loading = $state(true);
    let error = $state<string | null>(null);
    let result = $state<PagedResult<PromotedFixture> | null>(null);

    let filterStatus = $state<PromotedFixtureStatus | ''>('');
    let filterSite = $state<string>('');
    let page = $state(1);
    const pageSize = 20;

    // Action state
    let processingId = $state<number | null>(null);

    async function load() {
        loading = true;
        error = null;
        try {
            result = await promotedFixtureService.getPromotedFixtures({
                status: filterStatus === '' ? undefined : (filterStatus as PromotedFixtureStatus),
                site: filterSite || undefined,
                page,
                pageSize
            });
        } catch (e) {
            error = e instanceof Error ? e.message : 'Failed to load promoted fixtures';
        } finally {
            loading = false;
        }
    }

    function formatBytes(bytes: number): string {
        if (!bytes) return '0 B';
        const units = ['B', 'KB', 'MB'];
        let value = bytes;
        let i = 0;
        while (value >= 1024 && i < units.length - 1) {
            value /= 1024;
            i++;
        }
        return `${value.toFixed(value >= 10 || i === 0 ? 0 : 1)} ${units[i]}`;
    }

    async function handleInvalidate(fixture: PromotedFixture) {
        if (processingId) return;
        const ok = await showConfirm({
            title: 'Archive fixture?',
            message: `Archive fixture "${fixture.site}/${fixture.fixtureName}"?`,
            confirmLabel: 'Archive',
            variant: 'destructive'
        });
        if (!ok) return;
        processingId = fixture.id;
        try {
            await promotedFixtureService.invalidatePromotedFixture(fixture.id, 'manual_admin_action');
            await load();
        } catch (e) {
            error = e instanceof Error ? e.message : 'Failed to invalidate';
        } finally {
            processingId = null;
        }
    }

    async function handleRetry(fixture: PromotedFixture) {
        if (processingId) return;
        processingId = fixture.id;
        try {
            await promotedFixtureService.retryPromotedFixture(fixture.id);
            await load();
        } catch (e) {
            error = e instanceof Error ? e.message : 'Failed to retry';
        } finally {
            processingId = null;
        }
    }

    // SignalR: reload when promotions change state.
    const onQueued = (_evt: FixturePromotionQueuedEvent) => { void load(); };
    const onComplete = (_evt: FixturePromotionCompleteEvent) => { void load(); };
    const onInvalidated = (_evt: FixturePromotionInvalidatedEvent) => { void load(); };

    onMount(async () => {
        await load();
        try {
            const conn = signalrService.scraperConnection;
            if (conn) {
                conn.on('FixturePromotionQueued', onQueued);
                conn.on('FixturePromotionComplete', onComplete);
                conn.on('FixturePromotionInvalidated', onInvalidated);
            }
        } catch (err) {
            log.warn('SignalR subscription unavailable; falling back to manual refresh', { error: String(err) });
        }
    });

    onDestroy(() => {
        try {
            const conn = signalrService.scraperConnection;
            if (conn) {
                conn.off('FixturePromotionQueued', onQueued);
                conn.off('FixturePromotionComplete', onComplete);
                conn.off('FixturePromotionInvalidated', onInvalidated);
            }
        } catch (err) {
            log.debug('SignalR teardown failed', { error: String(err) });
        }
    });
</script>

<div class="space-y-4">
    <div class="flex items-center justify-between">
        <div>
            <h2 class="text-lg font-semibold">Promoted Fixtures</h2>
            <p class="text-sm text-muted-foreground">
                Scrapes promoted into the fixture extraction library from approved moderation.
            </p>
        </div>
        <button type="button"
            class="px-3 py-1.5 text-sm bg-gray-100 hover:bg-gray-200 rounded-lg"
            onclick={() => { void load(); }}
            disabled={loading}
        >
            Refresh
        </button>
    </div>

    <!-- Filters -->
    <div class="flex gap-3 items-center">
        <select
            class="px-3 py-1.5 border rounded-lg text-sm"
            bind:value={filterStatus}
            onchange={() => { page = 1; void load(); }}
        >
            <option value="">All statuses</option>
            <option value={PromotedFixtureStatus.Pending}>Pending</option>
            <option value={PromotedFixtureStatus.Captured}>Captured</option>
            <option value={PromotedFixtureStatus.Failed}>Failed</option>
            <option value={PromotedFixtureStatus.Invalidated}>Invalidated</option>
        </select>

        <input
            type="text"
            class="px-3 py-1.5 border rounded-lg text-sm"
            placeholder="Filter by site (e.g. yachtworld)"
            bind:value={filterSite}
            onkeydown={(e) => { if (e.key === 'Enter') { page = 1; void load(); } }}
        />
    </div>

    {#if error}
        <div class="p-3 bg-red-50 border border-red-200 rounded-lg text-red-700 text-sm">
            {error}
        </div>
    {/if}

    {#if loading && !result}
        <div class="py-12 text-center text-muted-foreground">Loading…</div>
    {:else if result && result.items.length === 0}
        <div class="py-12 text-center text-muted-foreground bg-card rounded-lg shadow-sm border">
            No promoted fixtures yet. Approve a scraped boat with "Promote to fixture" checked.
        </div>
    {:else if result}
        <div class="bg-card rounded-lg shadow-sm border overflow-hidden">
            <table class="w-full text-sm">
                <thead class="bg-gray-50 text-left text-xs uppercase text-muted-foreground">
                    <tr>
                        <th class="px-3 py-2">Fixture</th>
                        <th class="px-3 py-2">Status</th>
                        <th class="px-3 py-2">Listing</th>
                        <th class="px-3 py-2">Size</th>
                        <th class="px-3 py-2">Promoted</th>
                        <th class="px-3 py-2 text-right">Actions</th>
                    </tr>
                </thead>
                <tbody>
                    {#each result.items as item (item.id)}
                        <tr class="border-t hover:bg-gray-50">
                            <td class="px-3 py-2">
                                <div class="font-medium">{item.site}/{item.fixtureName}</div>
                                <a
                                    href={item.sourceUrl}
                                    target="_blank"
                                    rel="noopener"
                                    class="text-xs text-blue-600 hover:underline truncate block max-w-md"
                                >
                                    {item.sourceUrl}
                                </a>
                            </td>
                            <td class="px-3 py-2">
                                <span class={`px-2 py-0.5 rounded text-xs font-medium ${statusColor(item.status)}`}>
                                    {statusLabel(item.status)}
                                </span>
                                {#if item.lastCaptureError}
                                    <div class="text-xs text-red-600 mt-1 max-w-xs truncate" title={item.lastCaptureError}>
                                        {item.lastCaptureError}
                                    </div>
                                {/if}
                                {#if item.invalidationReason}
                                    <div class="text-xs text-muted-foreground mt-1">{item.invalidationReason}</div>
                                {/if}
                            </td>
                            <td class="px-3 py-2">
                                {#if item.boatListingId}
                                    <a
                                        href={`/boats/${item.boatListingId}`}
                                        class="text-blue-600 hover:underline"
                                    >
                                        #{item.boatListingId}
                                    </a>
                                {:else}
                                    <span class="text-gray-400">—</span>
                                {/if}
                            </td>
                            <td class="px-3 py-2 text-muted-foreground">
                                {formatBytes(item.htmlSizeBytes)}
                            </td>
                            <td class="px-3 py-2 text-xs text-muted-foreground">
                                {new Date(item.promotedAt).toLocaleString()}
                            </td>
                            <td class="px-3 py-2 text-right">
                                {#if item.extractionCaptureId}
                                    <a
                                        href={`/api/extraction-captures/${item.extractionCaptureId}/html`}
                                        target="_blank"
                                        rel="noopener"
                                        class="text-xs text-blue-600 hover:underline mr-2"
                                    >
                                        View HTML
                                    </a>
                                {/if}
                                {#if item.status === PromotedFixtureStatus.Failed || item.status === PromotedFixtureStatus.Pending}
                                    <button type="button"
                                        class="text-xs text-blue-600 hover:underline mr-2"
                                        onclick={() => handleRetry(item)}
                                        disabled={processingId === item.id}
                                    >
                                        Retry
                                    </button>
                                {/if}
                                {#if item.status !== PromotedFixtureStatus.Invalidated}
                                    <button type="button"
                                        class="text-xs text-red-600 hover:underline"
                                        onclick={() => handleInvalidate(item)}
                                        disabled={processingId === item.id}
                                    >
                                        Archive
                                    </button>
                                {/if}
                            </td>
                        </tr>
                    {/each}
                </tbody>
            </table>
        </div>

        <!-- Pagination -->
        <div class="flex items-center justify-between text-sm">
            <div class="text-muted-foreground">
                {result.totalCount} total — page {result.page} of {result.totalPages}
            </div>
            <div class="flex gap-2">
                <button type="button"
                    class="px-3 py-1 border rounded disabled:opacity-40"
                    onclick={() => { page = Math.max(1, page - 1); void load(); }}
                    disabled={page <= 1 || loading}
                >
                    Previous
                </button>
                <button type="button"
                    class="px-3 py-1 border rounded disabled:opacity-40"
                    onclick={() => { page = page + 1; void load(); }}
                    disabled={page >= result.totalPages || loading}
                >
                    Next
                </button>
            </div>
        </div>
    {/if}
</div>
