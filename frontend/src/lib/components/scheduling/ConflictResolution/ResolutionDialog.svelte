<script lang="ts">
    import { Shield, RefreshCw, CheckCircle, AlertTriangle, Info } from '@lucide/svelte';
    import { Button } from '$lib/components/ui/button';
    import * as Dialog from '$lib/components/ui/dialog';
    import * as Select from '$lib/components/ui/select';
    import { Textarea } from '$lib/components/ui/textarea';
    import { ConflictResolutionMethod } from '$lib/types/scheduling';
    import type { ScheduleConflict, ConflictSeverity, ConflictType } from '$lib/types/scheduling';

    interface Props {
        open: boolean;
        conflict: ScheduleConflict;
        resolving: boolean;
        getConflictTypeText: (type: ConflictType) => string;
        getSeverityText: (severity: ConflictSeverity) => string;
        onClose: () => void;
        onResolve: (args: {
            resolutionMethod: ConflictResolutionMethod;
            resolutionNotes: string;
            newScheduleTime: string;
            newPriority: number;
        }) => void;
    }

    let { open, conflict, resolving, getConflictTypeText, getSeverityText, onClose, onResolve }: Props = $props();

    let resolutionMethod = $state<ConflictResolutionMethod>(1);
    // Re-sync when a different conflict opens.
    $effect(() => {
        resolutionMethod = conflict.canAutoResolve ? 2 : 1;
    });
    let resolutionNotes = $state('');
    let newScheduleTime = $state('');
    let newPriority = $state(3);
</script>

<Dialog.Root {open} onOpenChange={() => onClose()}>
    <Dialog.Content class="bg-gradient-to-br from-slate-800 via-slate-700 to-red-900/80 border-2 border-red-500/30 text-white max-w-2xl">
        <Dialog.Header class="relative">
            <div class="flex items-center space-x-4 mb-4">
                <div class="p-3 bg-gradient-to-br from-red-600 to-orange-600 rounded-xl shadow-lg">
                    <Shield class="w-6 h-6 text-white" />
                </div>
                <div>
                    <Dialog.Title class="text-2xl font-bold text-transparent bg-gradient-to-r from-red-300 to-orange-300 bg-clip-text">
                        Resolve Conflict
                    </Dialog.Title>
                    <p class="text-red-200 font-mono text-sm">
                        {getConflictTypeText(conflict.conflictType)} • {getSeverityText(conflict.severity)} Severity
                    </p>
                </div>
            </div>
        </Dialog.Header>

        <div class="space-y-6 py-4">
            <!-- Conflict Summary -->
            <div class="p-4 bg-gray-100 dark:bg-slate-700/50 rounded-lg border border-red-500/20">
                <p class="text-sm text-gray-700 dark:text-slate-300 mb-2">{conflict.description}</p>
                <div class="text-xs text-gray-500 dark:text-slate-400">
                    <span>Impact Score: {conflict.impactScore}/10 • </span>
                    <span>Jobs Affected: {conflict.primaryJobName || `#${conflict.primaryJobId}`}, {conflict.conflictingJobName || `#${conflict.conflictingJobId}`}</span>
                </div>
            </div>

            <!-- Resolution Method -->
            <div class="space-y-2">
                <label for="resolution-method" class="text-sm font-medium text-orange-300">Resolution Method</label>
                <Select.Root type="single" value={resolutionMethod.toString()} onValueChange={(v: string | undefined) => resolutionMethod = parseInt(v || '1') as ConflictResolutionMethod}>
                    <Select.Trigger id="resolution-method" class="w-full bg-gray-100 dark:bg-slate-700 border-red-600/30">
                        <Select.Value />
                    </Select.Trigger>
                    <Select.Content class="bg-white dark:bg-slate-800 border-red-500/30">
                        <Select.Item value="1">Manual Resolution</Select.Item>
                        <Select.Item value="2">Auto Reschedule</Select.Item>
                        <Select.Item value="3">Priority Boost</Select.Item>
                        <Select.Item value="4">Resource Reallocation</Select.Item>
                        <Select.Item value="5">Delay Execution</Select.Item>
                        <Select.Item value="6">Cancel Conflicting Job</Select.Item>
                    </Select.Content>
                </Select.Root>
            </div>

            {#if resolutionMethod === ConflictResolutionMethod.AutoPriorityAdjust || resolutionMethod === ConflictResolutionMethod.AutoMerge}
                <div class="space-y-2">
                    <label for="new-schedule-time" class="text-sm font-medium text-orange-300">New Schedule Time</label>
                    <input
                        id="new-schedule-time"
                        type="datetime-local"
                        bind:value={newScheduleTime}
                        class="w-full px-3 py-2 bg-gray-100 dark:bg-slate-700 border border-red-600/30 rounded-lg text-gray-900 dark:text-white focus:border-red-400 transition-colors"
                    />
                    <p class="text-xs text-gray-500 dark:text-slate-400">Select a new time to reschedule the conflicting job</p>
                </div>
            {/if}

            {#if resolutionMethod === ConflictResolutionMethod.AutoCancel}
                <div class="space-y-2">
                    <label for="new-priority" class="text-sm font-medium text-orange-300">New Priority Level</label>
                    <select
                        id="new-priority"
                        bind:value={newPriority}
                        class="w-full px-3 py-2 bg-gray-100 dark:bg-slate-700 border border-red-600/30 rounded-lg text-gray-900 dark:text-white focus:border-red-400 transition-colors"
                    >
                        <option value={1}>Low</option>
                        <option value={2}>Normal</option>
                        <option value={3}>High</option>
                        <option value={4}>Critical</option>
                        <option value={5}>Emergency</option>
                    </select>
                    <p class="text-xs text-gray-500 dark:text-slate-400">Boost the primary job's priority to resolve the conflict</p>
                </div>
            {/if}

            {#if resolutionMethod === ConflictResolutionMethod.AutoSplit}
                <div class="p-3 bg-blue-900/20 border border-blue-500/30 rounded-lg">
                    <div class="flex items-start space-x-2">
                        <Info class="w-5 h-5 text-blue-400 flex-shrink-0 mt-0.5" />
                        <div class="text-sm text-blue-200">
                            <p class="font-medium mb-1">Resource Reallocation</p>
                            <p class="text-xs">The system will automatically reassign resources to resolve this conflict. This may affect other scheduled jobs.</p>
                        </div>
                    </div>
                </div>
            {/if}

            {#if resolutionMethod === ConflictResolutionMethod.AutoCancel}
                <div class="p-3 bg-red-900/20 border border-red-500/30 rounded-lg">
                    <div class="flex items-start space-x-2">
                        <AlertTriangle class="w-5 h-5 text-red-400 flex-shrink-0 mt-0.5" />
                        <div class="text-sm text-red-200">
                            <p class="font-medium mb-1">Warning: Cancel Conflicting Job</p>
                            <p class="text-xs">This will cancel the conflicting job: <strong>{conflict.conflictingJobName || `#${conflict.conflictingJobId}`}</strong>. This action cannot be undone.</p>
                        </div>
                    </div>
                </div>
            {/if}

            <div class="space-y-2">
                <label for="resolution-notes" class="text-sm font-medium text-orange-300">Resolution Notes</label>
                <Textarea
                    id="resolution-notes"
                    bind:value={resolutionNotes}
                    placeholder="Enter notes about the resolution approach..."
                    class="bg-slate-700 border-red-600/30 text-white focus:border-red-400"
                    rows={3}
                />
            </div>

            {#if conflict.suggestions.length > 0}
                <div class="p-3 bg-cyan-900/20 border border-cyan-500/30 rounded-lg">
                    <h4 class="text-sm font-medium text-cyan-300 mb-2">Suggested Actions:</h4>
                    <ul class="space-y-1">
                        {#each conflict.suggestions as suggestion}
                            <li class="text-xs text-cyan-200 flex items-start space-x-2">
                                <span class="text-cyan-400 mt-0.5">•</span>
                                <span>{suggestion}</span>
                            </li>
                        {/each}
                    </ul>
                </div>
            {/if}
        </div>

        <Dialog.Footer class="flex justify-end space-x-4 pt-6">
            <Button
                variant="outline"
                onclick={() => onClose()}
                class="border-slate-500"
                disabled={resolving}
            >
                Cancel
            </Button>
            <Button
                onclick={() => onResolve({ resolutionMethod, resolutionNotes, newScheduleTime, newPriority })}
                disabled={resolving}
                class="bg-gradient-to-r from-red-600 to-orange-600 hover:from-red-500 hover:to-orange-500"
            >
                {#if resolving}
                    <RefreshCw class="w-4 h-4 mr-2 animate-spin" />
                    Resolving...
                {:else}
                    <CheckCircle class="w-4 h-4 mr-2" />
                    Resolve Conflict
                {/if}
            </Button>
        </Dialog.Footer>
    </Dialog.Content>
</Dialog.Root>
