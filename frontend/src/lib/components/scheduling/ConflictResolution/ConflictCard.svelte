<script lang="ts">
    import { ArrowRight, CheckCircle, CheckCircle2, Edit3, Eye } from '@lucide/svelte';
    import { Button } from '$lib/components/ui/button';
    import { Card, CardContent } from '$lib/components/ui/card';
    import { Badge } from '$lib/components/ui/badge';
    import { format, formatDistanceToNow } from 'date-fns';
    import type { ScheduleConflict } from '$lib/types/scheduling';
    import {
        getConflictIcon,
        getConflictTypeText,
        getSeverityBadgeVariant,
        getSeverityText,
        parseImpactAnalysis
    } from './conflictMaps';

    interface Props {
        conflict: ScheduleConflict;
        onAutoResolve: (conflict: ScheduleConflict) => void;
        onOpenDialog: (conflict: ScheduleConflict) => void;
    }

    let { conflict, onAutoResolve, onOpenDialog }: Props = $props();

    const IconComponent = $derived(getConflictIcon(conflict.conflictType));
    const impactData = $derived(parseImpactAnalysis(conflict.impactAnalysis));
</script>

<Card class="bg-gradient-to-r from-slate-700 to-slate-600 border border-red-500/30 hover:border-orange-400/50 transition-all duration-300 group">
    <CardContent class="p-4">
        <div class="flex items-start justify-between">
            <div class="flex items-start space-x-4 flex-1">
                <div class="p-2 bg-gradient-to-br from-red-600 to-orange-600 rounded-lg group-hover:from-orange-600 group-hover:to-red-600 transition-all duration-300 mt-1">
                    <IconComponent class="w-5 h-5 text-white" />
                </div>

                <div class="flex-1 space-y-2">
                    <div class="flex items-center space-x-3">
                        <h4 class="font-bold text-white group-hover:text-orange-200 transition-colors">
                            {getConflictTypeText(conflict.conflictType)}
                        </h4>
                        <Badge variant={getSeverityBadgeVariant(conflict.severity)} class="text-xs">
                            {getSeverityText(conflict.severity)}
                        </Badge>
                        {#if conflict.canAutoResolve}
                            <Badge variant="outline" class="bg-green-600/20 text-green-300 border-green-400/30 text-xs">
                                Auto-Resolvable
                            </Badge>
                        {/if}
                        {#if conflict.isResolved}
                            <Badge variant="outline" class="bg-emerald-600/20 text-emerald-300 border-emerald-400/30 text-xs">
                                Resolved
                            </Badge>
                        {/if}
                    </div>

                    <p class="text-sm text-gray-700 dark:text-slate-300 leading-relaxed">{conflict.description}</p>

                    <div class="grid grid-cols-2 md:grid-cols-3 gap-4 text-xs">
                        <div>
                            <span class="text-gray-500 dark:text-slate-400">Detected:</span>
                            <div class="text-red-300 font-mono">
                                {formatDistanceToNow(new Date(conflict.detectedAt), { addSuffix: true })}
                            </div>
                        </div>
                        <div>
                            <span class="text-gray-500 dark:text-slate-400">Time Range:</span>
                            <div class="text-orange-300 font-mono">
                                {format(new Date(conflict.conflictStartTime), 'MMM dd HH:mm')} -
                                {format(new Date(conflict.conflictEndTime), 'HH:mm')}
                            </div>
                        </div>
                        <div>
                            <span class="text-gray-500 dark:text-slate-400">Impact:</span>
                            <div class="text-yellow-300 font-mono">
                                Score: {conflict.impactScore}/10
                            </div>
                        </div>
                    </div>

                    <div class="flex items-center space-x-4 text-xs">
                        <div class="flex items-center space-x-1">
                            <span class="text-gray-500 dark:text-slate-400">Primary Job:</span>
                            <span class="text-blue-300 font-mono">{conflict.primaryJobName || `#${conflict.primaryJobId}`}</span>
                        </div>
                        <ArrowRight class="w-3 h-3 text-slate-500" />
                        <div class="flex items-center space-x-1">
                            <span class="text-gray-500 dark:text-slate-400">Conflicting Job:</span>
                            <span class="text-purple-300 font-mono">{conflict.conflictingJobName || `#${conflict.conflictingJobId}`}</span>
                        </div>
                    </div>

                    {#if conflict.conflictStartTime && conflict.conflictEndTime}
                        {@const startTime = new Date(conflict.conflictStartTime)}
                        {@const endTime = new Date(conflict.conflictEndTime)}
                        {@const duration = endTime.getTime() - startTime.getTime()}
                        {@const hourSpan = Math.ceil(duration / (1000 * 60 * 60)) || 1}
                        <div class="pt-2 border-t border-gray-200 dark:border-slate-600">
                            <span class="text-xs text-gray-500 dark:text-slate-400 mb-2 block">Conflict Timeline:</span>
                            <div class="relative h-8 bg-slate-600/50 rounded-lg overflow-hidden">
                                <div class="absolute inset-0 flex justify-between items-center px-2 text-xs text-gray-500 dark:text-slate-400">
                                    <span>{format(startTime, 'HH:mm')}</span>
                                    <span>{format(endTime, 'HH:mm')}</span>
                                </div>
                                <div class="absolute inset-y-1 left-1/4 right-1/4 bg-red-500/40 border border-red-400/50 rounded flex items-center justify-center">
                                    <span class="text-xs text-red-200 font-mono">Overlap: {hourSpan}h</span>
                                </div>
                            </div>
                        </div>
                    {/if}

                    {#if impactData}
                        <div class="pt-2 border-t border-gray-200 dark:border-slate-600">
                            <span class="text-xs text-gray-500 dark:text-slate-400 mb-2 block">Impact Analysis:</span>
                            <div class="bg-amber-900/20 border border-amber-500/30 rounded-lg p-2 space-y-2">
                                {#if impactData.affectedJobs && impactData.affectedJobs.length > 0}
                                    <div class="text-xs">
                                        <span class="text-amber-400">Affected Jobs:</span>
                                        <span class="text-amber-200 ml-1">{impactData.affectedJobs.join(', ')}</span>
                                    </div>
                                {/if}
                                {#if impactData.cascadeEffects && impactData.cascadeEffects.length > 0}
                                    <div class="text-xs">
                                        <span class="text-amber-400">Cascade Effects:</span>
                                        <ul class="text-amber-200 mt-1 space-y-0.5">
                                            {#each impactData.cascadeEffects as effect}
                                                <li class="flex items-start space-x-1">
                                                    <span class="text-amber-400">→</span>
                                                    <span>{effect}</span>
                                                </li>
                                            {/each}
                                        </ul>
                                    </div>
                                {/if}
                                {#if impactData.estimatedResolutionTime}
                                    <div class="text-xs">
                                        <span class="text-amber-400">Est. Resolution Time:</span>
                                        <span class="text-amber-200 ml-1">{impactData.estimatedResolutionTime}</span>
                                    </div>
                                {/if}
                            </div>
                        </div>
                    {/if}

                    {#if conflict.suggestions.length > 0}
                        <div class="pt-2 border-t border-gray-200 dark:border-slate-600">
                            <span class="text-xs text-gray-500 dark:text-slate-400 mb-2 block">Suggested Resolutions:</span>
                            <div class="space-y-1">
                                {#each conflict.suggestions as suggestion}
                                    <div class="text-xs text-cyan-300 flex items-start space-x-2">
                                        <span class="text-cyan-400 mt-0.5">•</span>
                                        <span>{suggestion}</span>
                                    </div>
                                {/each}
                            </div>
                        </div>
                    {/if}

                    {#if conflict.isResolved}
                        <div class="pt-2 border-t border-gray-200 dark:border-slate-600">
                            <div class="flex items-center space-x-2 text-xs">
                                <CheckCircle class="w-3 h-3 text-green-400" />
                                <span class="text-green-300">
                                    Resolved {formatDistanceToNow(new Date(conflict.resolvedAt || ''), { addSuffix: true })}
                                </span>
                                {#if conflict.resolutionMethod}
                                    <span class="text-gray-500 dark:text-slate-400">via {conflict.resolutionMethod}</span>
                                {/if}
                            </div>
                            {#if conflict.resolutionNotes}
                                <p class="text-xs text-slate-400 mt-1">{conflict.resolutionNotes}</p>
                            {/if}
                        </div>
                    {/if}
                </div>
            </div>

            <div class="flex items-center space-x-2 ml-4">
                {#if !conflict.isResolved}
                    {#if conflict.canAutoResolve}
                        <Button
                            size="sm"
                            onclick={() => onAutoResolve(conflict)}
                            class="bg-gradient-to-r from-green-600 to-green-700 hover:from-green-500 hover:to-green-600"
                        >
                            <CheckCircle2 class="w-4 h-4 mr-2" />
                            Auto-Resolve
                        </Button>
                    {/if}
                    <Button
                        size="sm"
                        variant="outline"
                        onclick={() => onOpenDialog(conflict)}
                        class="border-orange-400/30 hover:bg-orange-600/10"
                    >
                        <Edit3 class="w-4 h-4 mr-2" />
                        Resolve
                    </Button>
                {:else}
                    <Button
                        size="sm"
                        variant="ghost"
                        class="text-green-400 hover:bg-green-600/10"
                    >
                        <Eye class="w-4 h-4 mr-2" />
                        Details
                    </Button>
                {/if}
            </div>
        </div>
    </CardContent>
</Card>

