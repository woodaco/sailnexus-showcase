<script lang="ts">
    import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
    import { Badge } from '$lib/components/ui/badge';
    import { Button } from '$lib/components/ui/button';
    import { Input } from '$lib/components/ui/input';
    import { Label } from '$lib/components/ui/label';
    import { Textarea } from '$lib/components/ui/textarea';
    import { Checkbox } from '$lib/components/ui/checkbox';
    import { CheckCircle, Info, AlertTriangle, RefreshCw, Save } from '@lucide/svelte';
    import { getPriorityColor, getPriorityText, type JobForm } from './types';

    let {
        jobForm = $bindable(),
        formErrors,
        isSubmitting,
        createJob
    }: {
        jobForm: JobForm;
        formErrors: Record<string, string>;
        isSubmitting: boolean;
        createJob: () => void;
    } = $props();
</script>

<div class="space-y-6">
    <div class="text-center mb-6">
        <div class="p-3 bg-gradient-to-br from-green-600/20 to-blue-600/20 rounded-xl inline-block mb-3">
            <CheckCircle class="w-8 h-8 text-green-400" />
        </div>
        <h2 class="text-xl font-bold text-green-300 mb-2">Review & Create</h2>
        <p class="text-gray-700 dark:text-slate-300">Final review before creating your job</p>
    </div>

    <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <Card class="bg-gradient-to-br from-slate-700 to-slate-600 border border-green-500/30">
            <CardHeader>
                <CardTitle class="text-green-300 flex items-center space-x-2">
                    <Info class="w-5 h-5" />
                    <span>Job Summary</span>
                </CardTitle>
            </CardHeader>
            <CardContent class="space-y-3 text-sm">
                <div class="flex justify-between">
                    <span class="text-gray-500 dark:text-slate-400">Name:</span>
                    <span class="text-white font-medium">{jobForm.jobName}</span>
                </div>
                <div class="flex justify-between">
                    <span class="text-gray-500 dark:text-slate-400">Scraper:</span>
                    <span class="text-blue-300 font-mono">{jobForm.scraperName}</span>
                </div>
                <div class="flex justify-between">
                    <span class="text-gray-500 dark:text-slate-400">Schedule:</span>
                    <span class="text-purple-300 font-mono capitalize">{jobForm.scheduleType}</span>
                </div>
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
                {#if jobForm.tags}
                    <div class="pt-2">
                        <div class="flex flex-wrap gap-1">
                            {#each jobForm.tags.split(',').slice(0, 4) as tag}
                                <Badge variant="outline" class="bg-blue-600/20 text-blue-300 border-blue-400/30 text-xs">
                                    {tag.trim()}
                                </Badge>
                            {/each}
                        </div>
                    </div>
                {/if}
            </CardContent>
        </Card>

        <Card class="bg-gradient-to-br from-slate-700 to-slate-600 border border-purple-500/30">
            <CardHeader>
                <CardTitle class="text-purple-300 flex items-center space-x-2">
                    <AlertTriangle class="w-5 h-5" />
                    <span>Notifications</span>
                </CardTitle>
            </CardHeader>
            <CardContent class="space-y-3">
                <div class="space-y-2">
                    <label class="flex items-center space-x-2 cursor-pointer">
                        <Checkbox bind:checked={jobForm.notifyOnStart} />
                        <span class="text-sm text-purple-200">Notify when job starts</span>
                    </label>
                    <label class="flex items-center space-x-2 cursor-pointer">
                        <Checkbox bind:checked={jobForm.notifyOnSuccess} />
                        <span class="text-sm text-purple-200">Notify on successful completion</span>
                    </label>
                    <label class="flex items-center space-x-2 cursor-pointer">
                        <Checkbox bind:checked={jobForm.notifyOnFailure} />
                        <span class="text-sm text-purple-200">Notify on failure</span>
                    </label>
                </div>

                <div class="space-y-2">
                    <Label class="text-purple-300">Webhook URL (Optional)</Label>
                    <Input
                        bind:value={jobForm.webhookUrl}
                        placeholder="https://your-webhook.com/notify"
                        class="bg-gray-100 dark:bg-slate-700 border-purple-600/30 text-gray-900 dark:text-white"
                    />
                </div>

                <div class="space-y-2">
                    <Label class="text-purple-300">Metadata (JSON)</Label>
                    <Textarea
                        bind:value={jobForm.metadata}
                        placeholder={'{"key": "value"}'}
                        class={`bg-gray-100 dark:bg-slate-700 border-purple-600/30 text-gray-900 dark:text-white font-mono ${formErrors.metadata ? 'border-red-500' : ''}`}
                        rows={2}
                    />
                    {#if formErrors.metadata}
                        <p class="text-xs text-red-400">{formErrors.metadata}</p>
                    {/if}
                </div>
            </CardContent>
        </Card>
    </div>

    <div class="flex justify-center pt-6">
        <Button
            size="lg"
            onclick={createJob}
            disabled={isSubmitting}
            class="bg-gradient-to-r from-green-600 to-blue-600 hover:from-green-500 hover:to-blue-500 text-lg px-8"
        >
            {#if isSubmitting}
                <RefreshCw class="w-5 h-5 mr-3 animate-spin" />
                Creating Job...
            {:else}
                <Save class="w-5 h-5 mr-3" />
                Create Job
            {/if}
        </Button>
    </div>
</div>
