<script lang="ts">
    import { onMount } from 'svelte';
    import { History, AlertTriangle, ChevronLeft, ChevronRight } from '@lucide/svelte';
    import { apiService } from '$lib/services/apiService';
    import type { NotificationEventInboxDto } from '$lib/stores/notificationStore.svelte';
    import type { PagedResult } from '$lib/services/apiService';

    let items: NotificationEventInboxDto[] = $state([]);
    let totalCount = $state(0);
    let page = $state(1);
    let pageSize = $state(25);
    let totalPages = $state(0);
    let loading = $state(true);
    let errorMessage = $state<string | null>(null);

    async function load(targetPage: number) {
        loading = true;
        errorMessage = null;
        try {
            const result: PagedResult<NotificationEventInboxDto> = await apiService.getPaged<NotificationEventInboxDto>(
                '/api/notifications',
                { page: targetPage, pageSize }
            );
            items = result.items ?? [];
            totalCount = result.totalCount ?? 0;
            page = result.page ?? targetPage;
            pageSize = result.pageSize ?? pageSize;
            totalPages = result.totalPages ?? 0;
        } catch (err: unknown) {
            errorMessage = err instanceof Error ? err.message : 'Failed to load alert history';
        } finally {
            loading = false;
        }
    }

    onMount(() => {
        void load(1);
    });

    function severityClass(sev: string) {
        switch (sev) {
            case 'Urgent':
                return 'text-red-600 dark:text-red-400 bg-red-50 dark:bg-red-950 border-red-200 dark:border-red-800';
            case 'Notable':
                return 'text-amber-700 dark:text-amber-300 bg-amber-50 dark:bg-amber-950 border-amber-200 dark:border-amber-800';
            default:
                return 'text-ocean-700 dark:text-ocean-300 bg-ocean-50 dark:bg-ocean-950 border-ocean-200 dark:border-ocean-800';
        }
    }

    function fmtDate(iso: string) {
        try {
            const d = new Date(iso);
            return d.toLocaleString(undefined, {
                month: 'short',
                day: 'numeric',
                hour: '2-digit',
                minute: '2-digit'
            });
        } catch {
            return iso;
        }
    }
</script>

<div role="tabpanel" id="history-tabpanel" aria-labelledby="history-tab">
    {#if loading && items.length === 0}
        <div class="py-16 text-center text-neutral-500 dark:text-neutral-400" data-testid="alert-history-loading">
            Loading alert history…
        </div>
    {:else if errorMessage}
        <div class="max-w-2xl mx-auto py-16 text-center" data-testid="alert-history-error">
            <AlertTriangle class="w-10 h-10 text-red-500 mx-auto mb-3" />
            <p class="text-red-600 dark:text-red-400">{errorMessage}</p>
            <button
                type="button"
                class="mt-4 px-4 py-2 rounded-md border border-neutral-300 dark:border-neutral-700 hover:bg-neutral-50 dark:hover:bg-neutral-800"
                onclick={() => load(page)}
            >
                Retry
            </button>
        </div>
    {:else if items.length === 0}
        <div class="max-w-2xl mx-auto py-16 text-center" data-testid="alert-history-empty">
            <div class="relative mx-auto w-20 h-20 mb-5">
                <div class="absolute inset-0 bg-gradient-to-br from-ocean-400 to-aqua-500 rounded-full opacity-20"></div>
                <div class="absolute inset-2 bg-white dark:bg-neutral-800 rounded-full flex items-center justify-center shadow-lg">
                    <History class="w-9 h-9 text-ocean-500" />
                </div>
            </div>
            <h3 class="text-xl font-bold text-neutral-900 dark:text-white mb-2">
                No alerts have fired yet
            </h3>
            <p class="text-neutral-500 dark:text-neutral-400 max-w-md mx-auto">
                When one of your alerts matches a listing, it'll show up here with the
                full triggering context.
            </p>
        </div>
    {:else}
        <div class="space-y-3" data-testid="alert-history-list">
            {#each items as item (item.id)}
                <a
                    href={item.deepLinkUrl}
                    class="block p-4 rounded-lg border bg-white dark:bg-neutral-900 hover:shadow-md transition-shadow {item.readAt ? 'opacity-70' : ''}"
                    data-testid="alert-history-item"
                >
                    <div class="flex items-start justify-between gap-3">
                        <div class="min-w-0 flex-1">
                            <div class="flex items-center gap-2 mb-1">
                                <span class="px-2 py-0.5 text-xs font-medium rounded border {severityClass(item.severity)}">
                                    {item.severity}
                                </span>
                                <span class="text-xs text-neutral-500 dark:text-neutral-400">
                                    {item.kind}
                                </span>
                            </div>
                            <h4 class="font-semibold text-neutral-900 dark:text-white truncate">
                                {item.title}
                            </h4>
                            <p class="text-sm text-neutral-600 dark:text-neutral-300 mt-1 line-clamp-2">
                                {item.body}
                            </p>
                        </div>
                        <time class="shrink-0 text-xs text-neutral-500 dark:text-neutral-400 whitespace-nowrap">
                            {fmtDate(item.createdUtc)}
                        </time>
                    </div>
                </a>
            {/each}
        </div>

        {#if totalPages > 1}
            <div class="flex items-center justify-between mt-6 px-1" data-testid="alert-history-pagination">
                <p class="text-sm text-neutral-500 dark:text-neutral-400">
                    Showing {(page - 1) * pageSize + 1}–{Math.min(page * pageSize, totalCount)} of {totalCount}
                </p>
                <div class="flex items-center gap-2">
                    <button
                        type="button"
                        class="p-2 rounded-md border border-neutral-300 dark:border-neutral-700 disabled:opacity-40 hover:bg-neutral-50 dark:hover:bg-neutral-800"
                        disabled={page <= 1 || loading}
                        onclick={() => load(page - 1)}
                        aria-label="Previous page"
                    >
                        <ChevronLeft class="w-4 h-4" />
                    </button>
                    <span class="text-sm text-neutral-700 dark:text-neutral-300">
                        Page {page} / {totalPages}
                    </span>
                    <button
                        type="button"
                        class="p-2 rounded-md border border-neutral-300 dark:border-neutral-700 disabled:opacity-40 hover:bg-neutral-50 dark:hover:bg-neutral-800"
                        disabled={page >= totalPages || loading}
                        onclick={() => load(page + 1)}
                        aria-label="Next page"
                    >
                        <ChevronRight class="w-4 h-4" />
                    </button>
                </div>
            </div>
        {/if}
    {/if}
</div>
