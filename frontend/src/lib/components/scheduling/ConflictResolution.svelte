<script lang="ts">
    import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
    import { notifications } from '$lib/stores/toastStore.svelte';
    import { logger } from '$lib/utils/logger';

    const log = logger.scoped('ConflictResolution');
    import { CheckCircle, RefreshCw, Shield, CheckCircle2 } from '@lucide/svelte';
    import { Button } from '$lib/components/ui/button';
    import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
    import * as Select from '$lib/components/ui/select';
    import { ConflictResolutionMethod } from '$lib/types/scheduling';
    import type { ScheduleConflict, ConflictResolutionRequest } from '$lib/types/scheduling';
    import ResolutionDialog from './ConflictResolution/ResolutionDialog.svelte';
    import ConflictStatsGrid from './ConflictResolution/ConflictStatsGrid.svelte';
    import ConflictCard from './ConflictResolution/ConflictCard.svelte';
    import {
        getConflictTypeText,
        getResolutionMethodText,
        getSeverityText
    } from './ConflictResolution/conflictMaps';

    // State management
    let selectedConflict = $state<ScheduleConflict | null>(null);
    let showResolutionDialog = $state(false);
    let resolving = $state(false);
    let selectedFilter = $state<'all' | 'unresolved' | 'critical' | 'auto'>('unresolved');

    // Computed data
    function getFilteredConflicts() {
        const conflicts = schedulingStore.conflicts;
        switch (selectedFilter) {
            case 'unresolved':
                return conflicts.filter((c) => !c.isResolved);
            case 'critical':
                return conflicts.filter((c) => c.severity === 4);
            case 'auto':
                return conflicts.filter((c) => c.canAutoResolve);
            default:
                return conflicts;
        }
    }
    let filteredConflicts = $derived(getFilteredConflicts());

    function getConflictStats() {
        const all = schedulingStore.conflicts;
        return {
            total: all.length,
            unresolved: all.filter((c) => !c.isResolved).length,
            critical: all.filter((c) => c.severity === 4).length,
            autoResolvable: all.filter((c) => c.canAutoResolve).length
        };
    }
    let conflictStats = $derived(getConflictStats());

    // Actions
    function openResolutionDialog(conflict: ScheduleConflict) {
        selectedConflict = conflict;
        showResolutionDialog = true;
    }

    async function resolveConflict(args: {
        resolutionMethod: ConflictResolutionMethod;
        resolutionNotes: string;
        newScheduleTime: string;
        newPriority: number;
    }) {
        if (!selectedConflict) return;

        resolving = true;
        try {
            const { resolutionMethod, resolutionNotes, newScheduleTime, newPriority } = args;
            const request: ConflictResolutionRequest = {
                conflictId: selectedConflict.id,
                resolutionMethod,
                notes: resolutionNotes || undefined,
                newScheduleTime: newScheduleTime || undefined,
                adjustPriority:
                    resolutionMethod === ConflictResolutionMethod.AutoPriorityAdjust ? newPriority : undefined
            };

            const result = await schedulingStore.resolveConflict(request);

            if (result.success) {
                notifications.add({
                    type: 'success',
                    title: 'Conflict Resolved',
                    message: `Conflict has been resolved using ${getResolutionMethodText(resolutionMethod)}`
                });
                showResolutionDialog = false;
                selectedConflict = null;
            } else {
                notifications.add({
                    type: 'error',
                    title: 'Resolution Failed',
                    message: result.error || 'Failed to resolve conflict'
                });
            }
        } finally {
            resolving = false;
        }
    }

    async function autoResolveConflict(conflict: ScheduleConflict) {
        if (!conflict.canAutoResolve) return;

        try {
            const request: ConflictResolutionRequest = {
                conflictId: conflict.id,
                resolutionMethod: 2, // AutoReschedule
                notes: 'Automatically resolved'
            };

            const result = await schedulingStore.resolveConflict(request);

            if (result.success) {
                notifications.add({
                    type: 'success',
                    title: 'Auto-Resolved',
                    message: 'Conflict has been automatically resolved'
                });
            }
        } catch (err) {
            log.error('Auto-resolution failed', err);
            notifications.add({
                type: 'error',
                title: 'Auto-Resolution Failed',
                message: 'Failed to automatically resolve conflict'
            });
        }
    }

    async function bulkAutoResolve() {
        const autoResolvableConflicts = filteredConflicts.filter(
            (c) => c.canAutoResolve && !c.isResolved
        );

        if (autoResolvableConflicts.length === 0) {
            notifications.add({
                type: 'info',
                title: 'No Auto-Resolvable Conflicts',
                message: 'There are no conflicts that can be automatically resolved'
            });
            return;
        }

        try {
            for (const conflict of autoResolvableConflicts) {
                await autoResolveConflict(conflict);
            }

            notifications.add({
                type: 'success',
                title: 'Bulk Resolution Complete',
                message: `Resolved ${autoResolvableConflicts.length} conflicts automatically`
            });
        } catch (err) {
            log.error('Bulk resolution failed', err);
            notifications.add({
                type: 'error',
                title: 'Bulk Resolution Failed',
                message: 'Some conflicts could not be resolved automatically'
            });
        }
    }
</script>

<div class="space-y-6">
    <ConflictStatsGrid
        total={conflictStats.total}
        unresolved={conflictStats.unresolved}
        critical={conflictStats.critical}
        autoResolvable={conflictStats.autoResolvable}
    />

    <Card class="bg-gradient-to-br from-slate-800/90 to-slate-700/90 border-2 border-red-500/30">
        <CardHeader>
            <div class="flex items-center justify-between">
                <div class="flex items-center space-x-4">
                    <div class="p-3 bg-gradient-to-br from-red-600 to-orange-600 rounded-xl shadow-lg">
                        <Shield class="w-6 h-6 text-white" />
                    </div>
                    <div>
                        <CardTitle class="text-xl font-bold text-transparent bg-gradient-to-r from-red-300 to-orange-300 bg-clip-text">
                            Conflict Resolution Center
                        </CardTitle>
                        <p class="text-red-200 font-mono text-sm">
                            Detect, analyze, and resolve scheduling conflicts
                        </p>
                    </div>
                </div>

                <div class="flex items-center space-x-2">
                    <Select.Root
                        type="single"
                        value={selectedFilter}
                        onValueChange={(v: string | undefined) =>
                            (selectedFilter = (v as typeof selectedFilter) || 'all')}
                    >
                        <Select.Trigger class="w-36 bg-gray-100 dark:bg-slate-700 border-red-600/30">
                            <Select.Value />
                        </Select.Trigger>
                        <Select.Content class="bg-white dark:bg-slate-800 border-red-500/30">
                            <Select.Item value="all">All Conflicts</Select.Item>
                            <Select.Item value="unresolved">Unresolved</Select.Item>
                            <Select.Item value="critical">Critical Only</Select.Item>
                            <Select.Item value="auto">Auto-Resolvable</Select.Item>
                        </Select.Content>
                    </Select.Root>

                    {#if conflictStats.autoResolvable > 0}
                        <Button
                            size="sm"
                            onclick={bulkAutoResolve}
                            class="bg-gradient-to-r from-green-600 to-green-700 hover:from-green-500 hover:to-green-600"
                        >
                            <CheckCircle2 class="w-4 h-4 mr-2" />
                            Auto-Resolve All
                        </Button>
                    {/if}

                    <Button
                        size="sm"
                        variant="outline"
                        onclick={() => schedulingStore.loadConflicts()}
                        class="border-red-400/30"
                    >
                        <RefreshCw class="w-4 h-4 mr-2" />
                        Refresh
                    </Button>
                </div>
            </div>
        </CardHeader>
        <CardContent>
            {#if filteredConflicts.length === 0}
                <div class="text-center py-16">
                    <div class="p-8 bg-gradient-to-br from-green-700/20 to-emerald-700/20 rounded-xl border border-green-500/30 inline-block">
                        <CheckCircle class="w-16 h-16 text-green-400 mx-auto mb-4" />
                        <h3 class="text-xl font-bold text-green-300 mb-2">
                            {selectedFilter === 'all' ? 'No Conflicts Found' : 'All Conflicts Resolved'}
                        </h3>
                        <p class="text-green-200 font-mono">
                            {selectedFilter === 'all'
                                ? 'The scheduling system is running smoothly'
                                : `No ${selectedFilter} conflicts require attention`}
                        </p>
                    </div>
                </div>
            {:else}
                <div class="space-y-4">
                    {#each filteredConflicts as conflict}
                        <ConflictCard
                            {conflict}
                            onAutoResolve={autoResolveConflict}
                            onOpenDialog={openResolutionDialog}
                        />
                    {/each}
                </div>
            {/if}
        </CardContent>
    </Card>
</div>

{#if showResolutionDialog && selectedConflict}
    <ResolutionDialog
        open={showResolutionDialog}
        conflict={selectedConflict}
        {resolving}
        {getConflictTypeText}
        {getSeverityText}
        onClose={() => {
            showResolutionDialog = false;
            selectedConflict = null;
        }}
        onResolve={resolveConflict}
    />
{/if}
