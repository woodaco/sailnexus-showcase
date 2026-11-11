<script lang="ts">
    import { Input } from '$lib/components/ui/input';
    import { Label } from '$lib/components/ui/label';
    import { Textarea } from '$lib/components/ui/textarea';
    import * as Select from '$lib/components/ui/select';
    import { Settings } from '@lucide/svelte';
    import type { JobForm, AvailableScraper } from './types';

    let {
        jobForm = $bindable(),
        formErrors,
        availableScrapers
    }: {
        jobForm: JobForm;
        formErrors: Record<string, string>;
        availableScrapers: AvailableScraper[];
    } = $props();
</script>

<div class="space-y-6">
    <div class="text-center mb-6">
        <div class="p-3 bg-gradient-to-br from-green-600/20 to-blue-600/20 rounded-xl inline-block mb-3">
            <Settings class="w-8 h-8 text-green-400" />
        </div>
        <h2 class="text-xl font-bold text-green-300 mb-2">Scraper Configuration</h2>
        <p class="text-gray-700 dark:text-slate-300">Choose and configure the data scraper</p>
    </div>

    <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <div class="space-y-4">
            <div class="space-y-2">
                <Label class="text-green-300">Select Scraper</Label>
                <Select.Root type="single" value={jobForm.scraperConfigurationId.toString()} onValueChange={(v: string | undefined) => { if (v) { jobForm.scraperConfigurationId = parseInt(v); jobForm.scraperName = availableScrapers.find(s => s.id === parseInt(v))?.name || ''; } }}>
                    <Select.Trigger class={`bg-gray-100 dark:bg-slate-700 border-green-600/30 ${formErrors.scraperConfigurationId ? 'border-red-500' : ''}`}>
                        <Select.Value placeholder="Choose a scraper..." />
                    </Select.Trigger>
                    <Select.Content class="bg-white dark:bg-slate-800 border-green-500/30">
                        {#each availableScrapers as scraper}
                            <Select.Item value={scraper.id.toString()}>
                                {scraper.name}
                            </Select.Item>
                        {/each}
                    </Select.Content>
                </Select.Root>
                {#if formErrors.scraperConfigurationId}
                    <p class="text-xs text-red-400">{formErrors.scraperConfigurationId}</p>
                {/if}
            </div>

            {#if jobForm.scraperConfigurationId > 0}
                {@const selectedScraper = availableScrapers.find(s => s.id === jobForm.scraperConfigurationId)}
                <div class="p-3 bg-green-900/20 border border-green-500/30 rounded-lg">
                    <p class="text-sm text-green-200">{selectedScraper?.description}</p>
                </div>
            {/if}

            {#if jobForm.scraperConfigurationId === 4}
                <div class="space-y-2">
                    <Label class="text-green-300">Target URL</Label>
                    <Input
                        bind:value={jobForm.targetUrl}
                        placeholder="https://example.com"
                        class={`bg-gray-100 dark:bg-slate-700 border-green-600/30 text-gray-900 dark:text-white ${formErrors.targetUrl ? 'border-red-500' : ''}`}
                    />
                    {#if formErrors.targetUrl}
                        <p class="text-xs text-red-400">{formErrors.targetUrl}</p>
                    {/if}
                </div>

                <div class="space-y-2">
                    <Label class="text-green-300">Custom Settings (JSON)</Label>
                    <Textarea
                        bind:value={jobForm.customSettings}
                        placeholder="Custom scraper settings in JSON format"
                        class={`bg-gray-100 dark:bg-slate-700 border-green-600/30 text-gray-900 dark:text-white font-mono ${formErrors.customSettings ? 'border-red-500' : ''}`}
                        rows={4}
                    />
                    {#if formErrors.customSettings}
                        <p class="text-xs text-red-400">{formErrors.customSettings}</p>
                    {/if}
                </div>
            {/if}
        </div>

        <div class="bg-gray-50 dark:bg-slate-700/30 rounded-lg p-4">
            <h3 class="text-sm font-bold text-green-300 mb-3">Scraper Information</h3>
            {#if jobForm.scraperConfigurationId > 0}
                {@const selectedScraper = availableScrapers.find(s => s.id === jobForm.scraperConfigurationId)}
                <div class="space-y-2 text-sm">
                    <div class="flex justify-between">
                        <span class="text-gray-500 dark:text-slate-400">Scraper:</span>
                        <span class="text-white font-mono">{selectedScraper?.name}</span>
                    </div>
                    <div class="flex justify-between">
                        <span class="text-gray-500 dark:text-slate-400">Type:</span>
                        <span class="text-green-300 font-mono">
                            {jobForm.scraperConfigurationId === 4 ? 'Custom' : 'Predefined'}
                        </span>
                    </div>
                    {#if jobForm.targetUrl}
                        <div class="flex flex-col">
                            <span class="text-gray-500 dark:text-slate-400">Target URL:</span>
                            <span class="text-blue-300 font-mono text-xs break-all">{jobForm.targetUrl}</span>
                        </div>
                    {/if}
                </div>
            {:else}
                <p class="text-gray-500 dark:text-slate-400 text-sm">Select a scraper to see details</p>
            {/if}
        </div>
    </div>
</div>
