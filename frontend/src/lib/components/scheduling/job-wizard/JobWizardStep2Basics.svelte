<script lang="ts">
    import { Input } from '$lib/components/ui/input';
    import { Label } from '$lib/components/ui/label';
    import { Textarea } from '$lib/components/ui/textarea';
    import { Badge } from '$lib/components/ui/badge';
    import { Button } from '$lib/components/ui/button';
    import { FileText, Wand2 } from '@lucide/svelte';
    import type { JobForm } from './types';

    let {
        jobForm = $bindable(),
        formErrors,
        generateJobName
    }: {
        jobForm: JobForm;
        formErrors: Record<string, string>;
        generateJobName: () => void;
    } = $props();
</script>

<div class="space-y-6">
    <div class="text-center mb-6">
        <div class="p-3 bg-gradient-to-br from-blue-600/20 to-purple-600/20 rounded-xl inline-block mb-3">
            <FileText class="w-8 h-8 text-blue-400" />
        </div>
        <h2 class="text-xl font-bold text-blue-300 mb-2">Basic Job Information</h2>
        <p class="text-gray-700 dark:text-slate-300">Provide essential details about your job</p>
    </div>

    <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <div class="space-y-4">
            <div class="space-y-2">
                <Label class="text-blue-300">Job Name</Label>
                <Input
                    bind:value={jobForm.jobName}
                    placeholder="Enter a descriptive job name..."
                    class={`bg-gray-100 dark:bg-slate-700 border-blue-600/30 text-gray-900 dark:text-white ${formErrors.jobName ? 'border-red-500' : ''}`}
                />
                {#if formErrors.jobName}
                    <p class="text-xs text-red-400">{formErrors.jobName}</p>
                {/if}
                <Button
                    size="sm"
                    variant="ghost"
                    onclick={generateJobName}
                    class="text-xs text-blue-400 hover:bg-blue-600/20"
                >
                    <Wand2 class="w-3 h-3 mr-1" />
                    Auto-generate
                </Button>
            </div>

            <div class="space-y-2">
                <Label class="text-blue-300">Description</Label>
                <Textarea
                    bind:value={jobForm.description}
                    placeholder="Describe what this job will do..."
                    class={`bg-gray-100 dark:bg-slate-700 border-blue-600/30 text-gray-900 dark:text-white ${formErrors.description ? 'border-red-500' : ''}`}
                    rows={3}
                />
                {#if formErrors.description}
                    <p class="text-xs text-red-400">{formErrors.description}</p>
                {/if}
            </div>

            <div class="space-y-2">
                <Label class="text-blue-300">Tags (comma-separated)</Label>
                <Input
                    bind:value={jobForm.tags}
                    placeholder="scraping, daily, yachts, automated"
                    class="bg-gray-100 dark:bg-slate-700 border-blue-600/30 text-gray-900 dark:text-white"
                />
                <p class="text-xs text-gray-500 dark:text-slate-400">Help organize and filter your jobs</p>
            </div>
        </div>

        <div class="bg-gray-50 dark:bg-slate-700/30 rounded-lg p-4">
            <h3 class="text-sm font-bold text-purple-300 mb-3">Job Preview</h3>
            <div class="space-y-2 text-sm">
                <div class="flex justify-between">
                    <span class="text-gray-500 dark:text-slate-400">Name:</span>
                    <span class="text-white font-mono">{jobForm.jobName || 'Unnamed Job'}</span>
                </div>
                <div class="flex justify-between">
                    <span class="text-gray-500 dark:text-slate-400">Type:</span>
                    <span class="text-purple-300 font-mono capitalize">{jobForm.creationType}</span>
                </div>
                {#if jobForm.tags}
                    <div class="flex justify-between">
                        <span class="text-gray-500 dark:text-slate-400">Tags:</span>
                        <div class="flex flex-wrap gap-1">
                            {#each jobForm.tags.split(',').slice(0, 3) as tag}
                                <Badge variant="outline" class="bg-blue-600/20 text-blue-300 border-blue-400/30 text-xs">
                                    {tag.trim()}
                                </Badge>
                            {/each}
                        </div>
                    </div>
                {/if}
            </div>
        </div>
    </div>
</div>
