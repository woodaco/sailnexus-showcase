<script lang="ts">
    import { Input } from '$lib/components/ui/input';
    import { Label } from '$lib/components/ui/label';
    import * as Select from '$lib/components/ui/select';
    import { RadioGroup, RadioGroupItem } from '$lib/components/ui/radio-group';
    import { Calendar, Play, Clock, RefreshCw } from '@lucide/svelte';
    import { format } from 'date-fns';
    import CronBuilder from '$lib/components/admin/CronBuilder.svelte';
    import type { RecurrenceType } from '$lib/types/scheduling';
    import type { JobForm } from './types';

    let {
        jobForm = $bindable(),
        formErrors,
        generateCronFromRecurrence
    }: {
        jobForm: JobForm;
        formErrors: Record<string, string>;
        generateCronFromRecurrence: () => void;
    } = $props();
</script>

<div class="space-y-6">
    <div class="text-center mb-6">
        <div class="p-3 bg-gradient-to-br from-purple-600/20 to-pink-600/20 rounded-xl inline-block mb-3">
            <Calendar class="w-8 h-8 text-purple-400" />
        </div>
        <h2 class="text-xl font-bold text-purple-300 mb-2">Schedule Configuration</h2>
        <p class="text-gray-700 dark:text-slate-300">Set when and how often your job should run</p>
    </div>

    <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <div class="space-y-4">
            <div class="space-y-3">
                <Label class="text-purple-300">Schedule Type</Label>
                <RadioGroup bind:value={jobForm.scheduleType} class="space-y-2">
                    <div class="flex items-center space-x-2">
                        <RadioGroupItem value="immediate" id="immediate" />
                        <Label for="immediate" class="text-white cursor-pointer">
                            <div class="flex items-center space-x-2">
                                <Play class="w-4 h-4 text-green-400" />
                                <span>Run Immediately</span>
                            </div>
                        </Label>
                    </div>
                    <div class="flex items-center space-x-2">
                        <RadioGroupItem value="scheduled" id="scheduled" />
                        <Label for="scheduled" class="text-white cursor-pointer">
                            <div class="flex items-center space-x-2">
                                <Clock class="w-4 h-4 text-blue-400" />
                                <span>Schedule for Later</span>
                            </div>
                        </Label>
                    </div>
                    <div class="flex items-center space-x-2">
                        <RadioGroupItem value="recurring" id="recurring" />
                        <Label for="recurring" class="text-white cursor-pointer">
                            <div class="flex items-center space-x-2">
                                <RefreshCw class="w-4 h-4 text-purple-400" />
                                <span>Recurring Schedule</span>
                            </div>
                        </Label>
                    </div>
                </RadioGroup>
            </div>

            {#if jobForm.scheduleType === 'scheduled'}
                <div class="space-y-2">
                    <Label class="text-purple-300">Scheduled Time</Label>
                    <Input
                        type="datetime-local"
                        bind:value={jobForm.scheduledTime}
                        class={`bg-gray-100 dark:bg-slate-700 border-purple-600/30 text-gray-900 dark:text-white ${formErrors.scheduledTime ? 'border-red-500' : ''}`}
                    />
                    {#if formErrors.scheduledTime}
                        <p class="text-xs text-red-400">{formErrors.scheduledTime}</p>
                    {/if}
                </div>
            {/if}

            {#if jobForm.scheduleType === 'recurring'}
                <div class="space-y-4">
                    <div class="grid grid-cols-2 gap-4">
                        <div class="space-y-2">
                            <Label class="text-purple-300">Recurrence</Label>
                            <Select.Root type="single" value={jobForm.recurrenceType.toString()} onValueChange={(v: string | undefined) => { if (v) { jobForm.recurrenceType = parseInt(v) as RecurrenceType; generateCronFromRecurrence(); } }}>
                                <Select.Trigger class="bg-gray-100 dark:bg-slate-700 border-purple-600/30">
                                    <Select.Value />
                                </Select.Trigger>
                                <Select.Content class="bg-white dark:bg-slate-800 border-purple-500/30">
                                    <Select.Item value="1">Daily</Select.Item>
                                    <Select.Item value="2">Weekly</Select.Item>
                                    <Select.Item value="3">Monthly</Select.Item>
                                </Select.Content>
                            </Select.Root>
                        </div>

                        <div class="space-y-2">
                            <Label class="text-purple-300">Every</Label>
                            <Input
                                type="number"
                                min="1"
                                bind:value={jobForm.recurrenceInterval}
                                onchange={generateCronFromRecurrence}
                                class="bg-gray-100 dark:bg-slate-700 border-purple-600/30 text-gray-900 dark:text-white"
                            />
                        </div>
                    </div>

                    <div class="space-y-2">
                        <Label class="text-purple-300">Schedule Builder</Label>
                        <CronBuilder oncronchange={(value) => jobForm.cronExpression = value} />
                        {#if formErrors.cronExpression}
                            <p class="text-xs text-red-400">{formErrors.cronExpression}</p>
                        {/if}
                    </div>

                    <div class="space-y-2">
                        <Label class="text-purple-300">End Date (Optional)</Label>
                        <Input
                            type="date"
                            bind:value={jobForm.endDate}
                            class="bg-gray-100 dark:bg-slate-700 border-purple-600/30 text-gray-900 dark:text-white"
                        />
                    </div>
                </div>
            {/if}
        </div>

        <div class="bg-gray-50 dark:bg-slate-700/30 rounded-lg p-4">
            <h3 class="text-sm font-bold text-purple-300 mb-3">Schedule Preview</h3>
            <div class="space-y-2 text-sm">
                <div class="flex justify-between">
                    <span class="text-gray-500 dark:text-slate-400">Type:</span>
                    <span class="text-white font-mono capitalize">{jobForm.scheduleType}</span>
                </div>
                {#if jobForm.scheduleType === 'immediate'}
                    <div class="flex justify-between">
                        <span class="text-gray-500 dark:text-slate-400">Start:</span>
                        <span class="text-green-300 font-mono">Now</span>
                    </div>
                {:else if jobForm.scheduleType === 'scheduled' && jobForm.scheduledTime}
                    <div class="flex justify-between">
                        <span class="text-gray-500 dark:text-slate-400">Start:</span>
                        <span class="text-blue-300 font-mono">
                            {format(new Date(jobForm.scheduledTime), 'MMM dd, HH:mm')}
                        </span>
                    </div>
                {:else if jobForm.scheduleType === 'recurring'}
                    <div class="flex justify-between">
                        <span class="text-gray-500 dark:text-slate-400">Pattern:</span>
                        <span class="text-purple-300 font-mono">
                            Every {jobForm.recurrenceInterval}
                            {jobForm.recurrenceType === 1 ? 'day(s)' : jobForm.recurrenceType === 2 ? 'week(s)' : 'month(s)'}
                        </span>
                    </div>
                    {#if jobForm.cronExpression}
                        <div class="flex justify-between">
                            <span class="text-gray-500 dark:text-slate-400">Cron:</span>
                            <code class="text-cyan-300 text-xs">{jobForm.cronExpression}</code>
                        </div>
                    {/if}
                {/if}
            </div>
        </div>
    </div>
</div>
