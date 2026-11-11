<script lang="ts">
    import type { SidebarSystemStatus } from '$lib/types/adminSystemStatus';
    import { SystemHealthLevel } from '$lib/types/adminSystemStatus';
    import {
        HEALTHY_RATE,
        fmtMem,
        fmtMs,
        fmtPct,
        pillClass,
        pillAriaLabel,
    } from './adminSidebarSystemStatus.helpers';

    interface Props {
        loading: boolean;
        data: SidebarSystemStatus | null;
    }

    let { loading, data }: Props = $props();

    const pill = $derived(pillClass(loading, data));
    const aria = $derived(pillAriaLabel(loading, data));
</script>

<div class="p-4 border-t border-gray-200 dark:border-neutral-700">
    <div class="bg-gray-100 dark:bg-neutral-800 rounded-lg p-3 space-y-3">
        <div class="flex items-center justify-between">
            <span class="text-xs font-medium text-gray-500 dark:text-neutral-400">System Status</span>
            <span
                class="w-2 h-2 rounded-full {pill}"
                aria-label={aria}
                title={data?.healthReason ?? ''}
            ></span>
        </div>

        {#if loading || !data}
            <div class="space-y-1 text-xs text-gray-500 dark:text-neutral-400">
                <div class="flex justify-between"><span>Scrapers</span><span>—</span></div>
                <div class="flex justify-between"><span>LLM (5m)</span><span>—</span></div>
                <div class="flex justify-between"><span>Managed LLM</span><span>—</span></div>
                <div class="flex justify-between"><span>Enrichment</span><span>—</span></div>
                <div class="flex justify-between"><span>Hangfire</span><span>—</span></div>
            </div>
        {:else}
            <!-- Scrapers -->
            <a
                href="/admin/scrapers"
                class="block group hover:bg-neutral-700/30 rounded -mx-1 px-1 py-0.5 transition-colors"
                aria-label="Scraper details"
            >
                <div class="flex justify-between text-xs">
                    <span class="text-gray-500 dark:text-neutral-400">Scrapers</span>
                    {#if data.scrapers}
                        <span class="text-neutral-300">
                            <span class:text-seafoam-400={data.scrapers.runningNow > 0}>
                                {data.scrapers.runningNow}
                            </span>
                            <span class="text-neutral-500">of {data.scrapers.enabledTotal}</span>
                            {#if data.scrapers.errorsLastHour > 0}
                                <span class="text-coral-400 ml-1">{data.scrapers.errorsLastHour}✗</span>
                            {/if}
                        </span>
                    {:else}
                        <span class="text-neutral-500">—</span>
                    {/if}
                </div>
            </a>

            <!-- LLM 5m -->
            <a
                href="/admin/config/ai"
                class="block group hover:bg-neutral-700/30 rounded -mx-1 px-1 py-0.5 transition-colors"
                aria-label="LLM request log"
            >
                <div class="flex justify-between text-xs">
                    <span class="text-gray-500 dark:text-neutral-400">LLM (5m)</span>
                    {#if data.llm}
                        {#if data.llm.requests5m === 0}
                            <span class="text-neutral-500">idle</span>
                        {:else}
                            <span class="text-neutral-300">
                                {data.llm.requests5m} req
                                <span
                                    class:text-seafoam-400={data.llm.successRate5m >= HEALTHY_RATE}
                                    class:text-coral-400={data.llm.successRate5m < HEALTHY_RATE}
                                >
                                    {fmtPct(data.llm.successRate5m)}
                                </span>
                                {#if data.llm.errors5m > 0}
                                    <span class="text-coral-400 ml-1">{data.llm.errors5m}✗</span>
                                {/if}
                            </span>
                        {/if}
                    {:else}
                        <span class="text-neutral-500">—</span>
                    {/if}
                </div>
                {#if data.llm && data.llm.requests5m > 0}
                    <div class="text-[10px] text-neutral-500">avg {fmtMs(data.llm.avgDurationMs5m)}</div>
                {/if}
            </a>

            <!-- Managed LLM -->
            <a
                href="/admin/config/ai"
                class="block group hover:bg-neutral-700/30 rounded -mx-1 px-1 py-0.5 transition-colors"
                aria-label="Managed LLM instances"
            >
                <div class="flex justify-between text-xs">
                    <span class="text-gray-500 dark:text-neutral-400">Managed LLM</span>
                    {#if data.managedLlm}
                        {#if data.managedLlm.total === 0}
                            <span class="text-neutral-500">none</span>
                        {:else}
                            <span class="text-neutral-300">
                                <span
                                    class:text-seafoam-400={data.managedLlm.healthy === data.managedLlm.total}
                                    class:text-coral-400={data.managedLlm.healthy < data.managedLlm.running}
                                >
                                    {data.managedLlm.healthy}
                                </span>
                                <span class="text-neutral-500">of {data.managedLlm.total} healthy</span>
                            </span>
                        {/if}
                    {:else}
                        <span class="text-neutral-500">—</span>
                    {/if}
                </div>
            </a>

            <!-- Enrichment 1h -->
            <a
                href="/admin/enrichment"
                class="block group hover:bg-neutral-700/30 rounded -mx-1 px-1 py-0.5 transition-colors"
                aria-label="Enrichment jobs"
            >
                <div class="flex justify-between text-xs">
                    <span class="text-gray-500 dark:text-neutral-400">Enrichment</span>
                    {#if data.enrichment}
                        <span class="text-neutral-300">
                            {data.enrichment.running} running
                            {#if data.enrichment.failedLastHour > 0}
                                <span class="text-coral-400 ml-1">{data.enrichment.failedLastHour}✗</span>
                            {/if}
                            {#if data.enrichment.deadLetterCount > 0}
                                <span class="text-coral-400 ml-1">{data.enrichment.deadLetterCount} DLQ</span>
                            {/if}
                        </span>
                    {:else}
                        <span class="text-neutral-500">—</span>
                    {/if}
                </div>
            </a>

            <!-- Hangfire -->
            <a
                href="/admin/system-jobs"
                class="block group hover:bg-neutral-700/30 rounded -mx-1 px-1 py-0.5 transition-colors"
                aria-label="Background jobs"
            >
                <div class="flex justify-between text-xs">
                    <span class="text-gray-500 dark:text-neutral-400">Hangfire</span>
                    {#if data.hangfire}
                        <span class="text-neutral-300">
                            {data.hangfire.enqueued} queued
                            {#if data.hangfire.failed > 0}
                                <span class="text-coral-400 ml-1">{data.hangfire.failed}✗</span>
                            {/if}
                        </span>
                    {:else}
                        <span class="text-neutral-500">—</span>
                    {/if}
                </div>
            </a>

            <!-- Resources -->
            {#if data.resources}
                <div class="pt-2 border-t border-neutral-700/50 space-y-0.5 text-[11px] text-neutral-500">
                    <div class="flex justify-between">
                        <span>Backend</span>
                        <span class="text-neutral-300">
                            CPU {Math.round(data.resources.backendCpuPercent)}%
                            · Mem {fmtMem(data.resources.backendMemoryBytes)}
                        </span>
                    </div>
                    <div class="flex justify-between">
                        <span>Stack</span>
                        <span class="text-neutral-300">
                            CPU {Math.round(data.resources.stackCpuPercent)}%
                            · Mem {fmtMem(data.resources.stackMemoryBytes)}
                        </span>
                    </div>
                </div>
            {/if}
        {/if}

        {#if data?.healthReason && data.health !== SystemHealthLevel.Healthy}
            <div
                class="text-[10px] pt-1"
                class:text-coral-400={data.health === SystemHealthLevel.Critical}
                class:text-amber-400={data.health === SystemHealthLevel.Degraded}
                role="status"
            >
                {data.healthReason}
            </div>
        {/if}
    </div>
</div>
