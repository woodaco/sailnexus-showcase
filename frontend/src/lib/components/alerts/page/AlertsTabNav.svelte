<script lang="ts">
    import { Bell, History } from '@lucide/svelte';
    import { fly } from 'svelte/transition';

    let {
        activeTab,
        historyUnread,
        onTabChange
    }: {
        activeTab: 'alerts' | 'history';
        historyUnread: number;
        onTabChange: (tab: 'alerts' | 'history') => void;
    } = $props();
</script>

<div
    class="flex items-center gap-1 bg-neutral-100 dark:bg-neutral-800 rounded-lg p-1 mb-6 w-fit"
    in:fly={{ y: 20, duration: 400 }}
    role="tablist"
    aria-label="Alert views"
>
    <button
        type="button"
        data-testid="my-alerts-tab"
        onclick={() => onTabChange('alerts')}
        role="tab"
        aria-selected={activeTab === 'alerts'}
        aria-controls="alerts-tabpanel"
        id="alerts-tab"
        class="px-4 py-2 rounded-md text-sm font-medium transition-all duration-200 flex items-center gap-2 hover:scale-[1.02] active:scale-[0.98] {activeTab ===
        'alerts'
            ? 'bg-white dark:bg-neutral-700 text-ocean-600 dark:text-ocean-400 shadow-sm'
            : 'text-neutral-600 dark:text-neutral-400 hover:text-neutral-900 dark:hover:text-white'}"
    >
        <Bell class="w-4 h-4" />
        My Alerts
    </button>
    <button
        type="button"
        data-testid="alert-history-tab"
        onclick={() => onTabChange('history')}
        role="tab"
        aria-selected={activeTab === 'history'}
        aria-controls="history-tabpanel"
        id="history-tab"
        class="px-4 py-2 rounded-md text-sm font-medium transition-all duration-200 flex items-center gap-2 hover:scale-[1.02] active:scale-[0.98] {activeTab ===
        'history'
            ? 'bg-white dark:bg-neutral-700 text-ocean-600 dark:text-ocean-400 shadow-sm'
            : 'text-neutral-600 dark:text-neutral-400 hover:text-neutral-900 dark:hover:text-white'}"
    >
        <History class="w-4 h-4" />
        Alert History
        {#if historyUnread > 0 && activeTab !== 'history'}
            <span
                class="relative flex h-2 w-2"
                aria-label={`${historyUnread} new alert trigger${historyUnread === 1 ? '' : 's'}`}
                data-testid="history-unread-dot"
            >
                <span class="animate-ping absolute inline-flex h-full w-full rounded-full bg-coral-400 opacity-75"></span>
                <span class="relative inline-flex rounded-full h-2 w-2 bg-coral-500"></span>
            </span>
        {/if}
    </button>
</div>
