<script lang="ts">
    import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
    import { Badge } from '$lib/components/ui/badge';
    import { Button } from '$lib/components/ui/button';
    import { Sparkles, Zap, FileText, Settings, ArrowRight } from '@lucide/svelte';
    import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
    import type { ScheduleTemplate } from '$lib/types/scheduling';
    import type { JobForm, QuickPreset } from './types';

    let {
        jobForm = $bindable(),
        selectedTemplate = $bindable(),
        quickPresets,
        applyQuickPreset
    }: {
        jobForm: JobForm;
        selectedTemplate: ScheduleTemplate | null;
        quickPresets: QuickPreset[];
        applyQuickPreset: (preset: QuickPreset) => void;
    } = $props();
</script>

<div class="space-y-6">
    <div class="text-center mb-8">
        <div class="p-4 bg-gradient-to-br from-indigo-600/20 to-purple-600/20 rounded-xl inline-block mb-4">
            <Sparkles class="w-12 h-12 text-indigo-400 mx-auto" />
        </div>
        <h2 class="text-2xl font-bold text-indigo-300 mb-2">Let's Create Your Job</h2>
        <p class="text-gray-700 dark:text-slate-300">Choose how you'd like to set up your scheduled job</p>
    </div>

    <div class="grid grid-cols-1 md:grid-cols-3 gap-4">
        <Card class="bg-gradient-to-br from-slate-700 to-slate-600 border border-green-500/30 hover:border-green-400/50 transition-all duration-300 group cursor-pointer {jobForm.creationType === 'quick' ? 'ring-2 ring-green-400' : ''}"
              onclick={() => jobForm.creationType = 'quick'}>
            <CardHeader class="text-center pb-2">
                <div class="p-3 bg-gradient-to-br from-green-600 to-green-700 rounded-xl mx-auto w-fit mb-3 group-hover:scale-110 transition-transform">
                    <Zap class="w-6 h-6 text-white" />
                </div>
                <CardTitle class="text-green-300">Quick Setup</CardTitle>
                <p class="text-sm text-gray-700 dark:text-slate-300">Use predefined templates for common tasks</p>
            </CardHeader>
            <CardContent class="pt-2">
                <div class="flex items-center space-x-2 justify-center">
                    <Badge variant="outline" class="bg-green-600/20 text-green-300 border-green-400/30">
                        Fastest
                    </Badge>
                </div>
            </CardContent>
        </Card>

        <Card class="bg-gradient-to-br from-slate-700 to-slate-600 border border-purple-500/30 hover:border-purple-400/50 transition-all duration-300 group cursor-pointer {jobForm.creationType === 'template' ? 'ring-2 ring-purple-400' : ''}"
              onclick={() => jobForm.creationType = 'template'}>
            <CardHeader class="text-center pb-2">
                <div class="p-3 bg-gradient-to-br from-purple-600 to-purple-700 rounded-xl mx-auto w-fit mb-3 group-hover:scale-110 transition-transform">
                    <FileText class="w-6 h-6 text-white" />
                </div>
                <CardTitle class="text-purple-300">From Template</CardTitle>
                <p class="text-sm text-gray-700 dark:text-slate-300">Start with an existing job template</p>
            </CardHeader>
            <CardContent class="pt-2">
                <div class="flex items-center space-x-2 justify-center">
                    <Badge variant="outline" class="bg-purple-600/20 text-purple-300 border-purple-400/30">
                        Structured
                    </Badge>
                </div>
            </CardContent>
        </Card>

        <Card class="bg-gradient-to-br from-slate-700 to-slate-600 border border-blue-500/30 hover:border-blue-400/50 transition-all duration-300 group cursor-pointer {jobForm.creationType === 'manual' ? 'ring-2 ring-blue-400' : ''}"
              onclick={() => jobForm.creationType = 'manual'}>
            <CardHeader class="text-center pb-2">
                <div class="p-3 bg-gradient-to-br from-blue-600 to-blue-700 rounded-xl mx-auto w-fit mb-3 group-hover:scale-110 transition-transform">
                    <Settings class="w-6 h-6 text-white" />
                </div>
                <CardTitle class="text-blue-300">Manual Setup</CardTitle>
                <p class="text-sm text-gray-700 dark:text-slate-300">Configure everything from scratch</p>
            </CardHeader>
            <CardContent class="pt-2">
                <div class="flex items-center space-x-2 justify-center">
                    <Badge variant="outline" class="bg-blue-600/20 text-blue-300 border-blue-400/30">
                        Full Control
                    </Badge>
                </div>
            </CardContent>
        </Card>
    </div>

    {#if jobForm.creationType === 'quick'}
        <div class="mt-8">
            <h3 class="text-lg font-bold text-green-300 mb-4">Choose a Quick Setup</h3>
            <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
                {#each quickPresets as preset}
                    {@const PresetIconComponent = preset.icon}
                    <Card class="bg-gradient-to-r from-slate-700 to-slate-600 border border-green-500/30 hover:border-green-400/50 transition-all duration-300 group cursor-pointer"
                          onclick={() => applyQuickPreset(preset)}>
                        <CardContent class="p-4">
                            <div class="flex items-center space-x-4">
                                <div class="p-2 bg-gradient-to-br from-green-600 to-green-700 rounded-lg group-hover:scale-110 transition-transform">
                                    <PresetIconComponent class="w-5 h-5 text-white" />
                                </div>
                                <div class="flex-1">
                                    <h4 class="font-bold text-white group-hover:text-green-200 transition-colors">
                                        {preset.name}
                                    </h4>
                                    <p class="text-sm text-gray-700 dark:text-slate-300">{preset.description}</p>
                                </div>
                                <ArrowRight class="w-4 h-4 text-green-400 opacity-0 group-hover:opacity-100 transition-opacity" />
                            </div>
                        </CardContent>
                    </Card>
                {/each}
            </div>
        </div>
    {/if}

    {#if jobForm.creationType === 'template'}
        <div class="mt-8">
            <h3 class="text-lg font-bold text-purple-300 mb-4">Select Template</h3>
            {#if schedulingStore.templates.length === 0}
                <div class="text-center py-8">
                    <FileText class="w-12 h-12 text-slate-400 mx-auto mb-4" />
                    <p class="text-gray-500 dark:text-slate-400 mb-4">No templates available</p>
                    <Button
                        variant="outline"
                        onclick={() => jobForm.creationType = 'manual'}
                        class="border-purple-400/30"
                    >
                        Create Manually Instead
                    </Button>
                </div>
            {:else}
                <div class="space-y-2 max-h-64 overflow-y-auto">
                    {#each schedulingStore.templates as template}
                        <Card class="bg-gradient-to-r from-slate-700 to-slate-600 border border-purple-500/30 hover:border-purple-400/50 transition-all duration-300 group cursor-pointer {jobForm.selectedTemplateId === template.id ? 'ring-2 ring-purple-400' : ''}"
                              onclick={() => { jobForm.selectedTemplateId = template.id; selectedTemplate = template; }}>
                            <CardContent class="p-3">
                                <div class="flex items-center space-x-3">
                                    <div class="w-2 h-2 bg-purple-400 rounded-full"></div>
                                    <div class="flex-1">
                                        <h4 class="font-medium text-white">{template.name}</h4>
                                        <p class="text-xs text-slate-300 truncate">{template.description}</p>
                                    </div>
                                    <Badge variant="outline" class="bg-purple-600/20 text-purple-300 border-purple-400/30 text-xs">
                                        {template.category}
                                    </Badge>
                                </div>
                            </CardContent>
                        </Card>
                    {/each}
                </div>
            {/if}
        </div>
    {/if}
</div>
