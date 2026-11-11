<script lang="ts">
    import { Input } from '$lib/components/ui/input';
    import { Label } from '$lib/components/ui/label';
    import * as Select from '$lib/components/ui/select';
    import { Checkbox } from '$lib/components/ui/checkbox';
    import { Zap } from '@lucide/svelte';
    import type { JobPriority } from '$lib/types/scheduling';
    import { getPriorityColor, getPriorityText, type JobForm } from './types';

    let {
        jobForm = $bindable(),
        formErrors
    }: {
        jobForm: JobForm;
        formErrors: Record<string, string>;
    } = $props();
</script>

<div class="space-y-6">
    <div class="text-center mb-6">
        <div class="p-3 bg-gradient-to-br from-orange-600/20 to-red-600/20 rounded-xl inline-block mb-3">
            <Zap class="w-8 h-8 text-orange-400" />
        </div>
        <h2 class="text-xl font-bold text-orange-300 mb-2">Execution Options</h2>
        <p class="text-gray-700 dark:text-slate-300">Configure how your job should execute</p>
    </div>

    <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <div class="space-y-4">
            <div class="space-y-2">
                <Label class="text-orange-300">Priority Level</Label>
                <Select.Root type="single" value={jobForm.priority.toString()} onValueChange={(v: string | undefined) => { if (v) jobForm.priority = parseInt(v) as JobPriority; }}>
                    <Select.Trigger class="bg-gray-100 dark:bg-slate-700 border-orange-600/30">
                        <Select.Value />
                    </Select.Trigger>
                    <Select.Content class="bg-white dark:bg-slate-800 border-orange-500/30">
                        <Select.Item value="1">Low</Select.Item>
                        <Select.Item value="2">Normal</Select.Item>
                        <Select.Item value="3">High</Select.Item>
                        <Select.Item value="4">Critical</Select.Item>
                        <Select.Item value="5">Emergency</Select.Item>
                    </Select.Content>
                </Select.Root>
            </div>

            <div class="grid grid-cols-2 gap-4">
                <div class="space-y-2">
                    <Label class="text-orange-300">Duration (minutes)</Label>
                    <Input
                        type="number"
                        min="1"
                        bind:value={jobForm.estimatedDurationMinutes}
                        class={`bg-gray-100 dark:bg-slate-700 border-orange-600/30 text-gray-900 dark:text-white ${formErrors.estimatedDurationMinutes ? 'border-red-500' : ''}`}
                    />
                    {#if formErrors.estimatedDurationMinutes}
                        <p class="text-xs text-red-400">{formErrors.estimatedDurationMinutes}</p>
                    {/if}
                </div>

                <div class="space-y-2">
                    <Label class="text-orange-300">Timeout (minutes)</Label>
                    <Input
                        type="number"
                        min="1"
                        bind:value={jobForm.timeoutMinutes}
                        class={`bg-gray-100 dark:bg-slate-700 border-orange-600/30 text-gray-900 dark:text-white ${formErrors.timeoutMinutes ? 'border-red-500' : ''}`}
                    />
                    {#if formErrors.timeoutMinutes}
                        <p class="text-xs text-red-400">{formErrors.timeoutMinutes}</p>
                    {/if}
                </div>
            </div>

            <div class="grid grid-cols-2 gap-4">
                <div class="space-y-2">
                    <Label class="text-orange-300">Max Retries</Label>
                    <Input
                        type="number"
                        min="0"
                        max="10"
                        bind:value={jobForm.maxRetryAttempts}
                        class="bg-gray-100 dark:bg-slate-700 border-orange-600/30 text-gray-900 dark:text-white"
                    />
                </div>

                <div class="space-y-2">
                    <Label class="text-orange-300">Retry Delay (minutes)</Label>
                    <Input
                        type="number"
                        min="1"
                        bind:value={jobForm.retryDelayMinutes}
                        class="bg-gray-100 dark:bg-slate-700 border-orange-600/30 text-gray-900 dark:text-white"
                    />
                </div>
            </div>

            <div class="space-y-3">
                <Label class="text-orange-300">Options</Label>
                <div class="space-y-2">
                    <label class="flex items-center space-x-2 cursor-pointer">
                        <Checkbox bind:checked={jobForm.requiresApproval} />
                        <span class="text-sm text-orange-200">Requires approval before execution</span>
                    </label>
                </div>
            </div>
        </div>

        <div class="bg-gray-50 dark:bg-slate-700/30 rounded-lg p-4">
            <h3 class="text-sm font-bold text-orange-300 mb-3">Execution Summary</h3>
            <div class="space-y-2 text-sm">
                <div class="flex justify-between">
                    <span class="text-gray-500 dark:text-slate-400">Priority:</span>
                    <span class="{getPriorityColor(jobForm.priority)} font-mono">
                        {getPriorityText(jobForm.priority)}
                    </span>
                </div>
                <div class="flex justify-between">
                    <span class="text-gray-500 dark:text-slate-400">Duration:</span>
                    <span class="text-cyan-300 font-mono">{jobForm.estimatedDurationMinutes}m</span>
                </div>
                <div class="flex justify-between">
                    <span class="text-gray-500 dark:text-slate-400">Timeout:</span>
                    <span class="text-red-300 font-mono">{jobForm.timeoutMinutes}m</span>
                </div>
                <div class="flex justify-between">
                    <span class="text-gray-500 dark:text-slate-400">Retries:</span>
                    <span class="text-yellow-300 font-mono">{jobForm.maxRetryAttempts}</span>
                </div>
                <div class="flex justify-between">
                    <span class="text-gray-500 dark:text-slate-400">Approval:</span>
                    <span class="{jobForm.requiresApproval ? 'text-yellow-300' : 'text-green-300'} font-mono">
                        {jobForm.requiresApproval ? 'Required' : 'Auto-execute'}
                    </span>
                </div>
            </div>
        </div>
    </div>
</div>
