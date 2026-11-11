<script lang="ts">
	import { logger } from '$lib/utils/logger';
    import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
    import { notifications } from '$lib/stores/toastStore.svelte';
    import { Calendar, AlertTriangle, Move } from '@lucide/svelte';
    import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
    import { Badge } from '$lib/components/ui/badge';
    import { addDays, addHours, eachHourOfInterval, format, differenceInHours } from 'date-fns';
    import type { ScheduledJob } from '$lib/types/scheduling';
    import {
        buildResourceLanes,
        getJobPosition as getJobPositionHelper,
        getStatusColor,
        getStatusText,
        getTimeLabel as getTimeLabelHelper,
        getViewEnd,
        getViewStart,
        navigateTime as navigateTimeHelper,
        type ViewMode
    } from './timeline/timelineHelpers';
    import TimelineControls from './timeline/TimelineControls.svelte';
    import TimelineLegend from './timeline/TimelineLegend.svelte';
    import JobDetailsDialog from './timeline/JobDetailsDialog.svelte';
    import RescheduleConfirmDialog from './timeline/RescheduleConfirmDialog.svelte';

    // Timeline view state
    let currentDate = $state(new Date());
    let viewMode = $state<ViewMode>('day');
    let selectedJob = $state<ScheduledJob | null>(null);
    let showJobDialog = $state(false);
    let isDragging = $state(false);
    let draggedJob = $state<ScheduledJob | null>(null);
    let dragOffset = $state({ x: 0, y: 0 });

    // Reschedule confirmation dialog
    let showRescheduleConfirm = $state(false);
    let pendingReschedule = $state<{ jobId: number; newTime: Date; newScraperId: number; jobName: string; oldTime: Date } | null>(null);

    // Lane collapse state
    let collapsedLanes = $state<Set<string>>(new Set());

    // Zoom level (pixels per hour)
    let zoomLevel = $state(1);

    // Timeline configuration
    let timelineElement = $state<HTMLElement | null>(null);

    // Computed timeline data using $derived to prevent infinite loops
    const timeSlots = $derived.by(() => {
        const start = getViewStart(currentDate, viewMode);
        const end = getViewEnd(currentDate, viewMode);

        switch (viewMode) {
            case 'hour':
                // Show 24 hours starting from current date
                return eachHourOfInterval({ start, end });
            case 'day':
                const days: Date[] = [];
                for (let i = 0; i < 7; i++) {
                    days.push(addDays(start, i));
                }
                return days;
            case 'week':
                const weeks: Date[] = [];
                for (let i = 0; i < 4; i++) {
                    weeks.push(addDays(start, i * 7));
                }
                return weeks;
            case 'month':
                const months: Date[] = [];
                for (let i = 0; i < 12; i++) {
                    const month = new Date(start);
                    month.setMonth(month.getMonth() + i);
                    months.push(month);
                }
                return months;
            default:
                return [];
        }
    });

    // Computed resource lanes using $derived
    const resourceLanes = $derived(buildResourceLanes(schedulingStore.jobs));

    // Computed conflict highlights using $derived
    const conflictHighlights = $derived.by(() => {
        return schedulingStore.conflicts.map(conflict => ({
            id: conflict.id,
            startTime: new Date(conflict.conflictStartTime),
            endTime: new Date(conflict.conflictEndTime),
            severity: conflict.severity,
            message: conflict.description,
            jobs: [conflict.primaryJobId, conflict.conflictingJobId]
        }));
    });

    function navigateTime(direction: 'prev' | 'next') {
        currentDate = navigateTimeHelper(currentDate, viewMode, direction);
    }

    function goToToday() {
        currentDate = new Date();
    }

    function getJobPosition(job: ScheduledJob) {
        return getJobPositionHelper(job, currentDate, viewMode, resourceLanes);
    }

    function handleJobClick(job: ScheduledJob) {
        selectedJob = job;
        showJobDialog = true;
    }

    function handleJobDragStart(event: DragEvent, job: ScheduledJob) {
        if (!event.dataTransfer) return;
        
        isDragging = true;
        draggedJob = job;
        
        event.dataTransfer.setData('application/json', JSON.stringify(job));
        event.dataTransfer.effectAllowed = 'move';
        
        // Calculate offset
        const rect = (event.target as HTMLElement).getBoundingClientRect();
        dragOffset = {
            x: event.clientX - rect.left,
            y: event.clientY - rect.top
        };
    }

    function handleJobDragEnd(event: DragEvent) {
        isDragging = false;
        draggedJob = null;
        dragOffset = { x: 0, y: 0 };
    }

    function handleTimelineDrop(event: DragEvent) {
        event.preventDefault();

        if (!draggedJob || !timelineElement) return;

        try {
            const timelineRect = timelineElement.getBoundingClientRect();
            const relativeX = event.clientX - timelineRect.left - dragOffset.x;
            const relativeY = event.clientY - timelineRect.top - dragOffset.y;

            // Calculate new time based on position
            const viewStart = getViewStart(currentDate, viewMode);
            const viewEnd = getViewEnd(currentDate, viewMode);
            const totalViewTime = differenceInHours(viewEnd, viewStart);
            const timePercent = relativeX / timelineRect.width;
            const newStartTime = addHours(viewStart, totalViewTime * timePercent);

            // Calculate new resource lane
            const laneHeight = 80;
            const laneIndex = Math.floor(relativeY / laneHeight);
            const newLane = resourceLanes[laneIndex];

            if (newLane && newLane.id !== undefined) {
                // Show confirmation dialog instead of immediately updating
                pendingReschedule = {
                    jobId: draggedJob.id,
                    newTime: newStartTime,
                    newScraperId: newLane.id,
                    jobName: draggedJob.jobName,
                    oldTime: new Date(draggedJob.scheduledTime)
                };
                showRescheduleConfirm = true;
            }
        } catch (error) {
            logger.error('Error handling drop:', error);
            notifications.add({
                type: 'error',
                title: 'Drop Failed',
                message: 'Failed to update job schedule'
            });
        }

        isDragging = false;
        draggedJob = null;
    }

    async function confirmReschedule() {
        if (!pendingReschedule) return;

        await updateJobSchedule(
            pendingReschedule.jobId,
            pendingReschedule.newTime,
            pendingReschedule.newScraperId
        );

        showRescheduleConfirm = false;
        pendingReschedule = null;
    }

    function cancelReschedule() {
        showRescheduleConfirm = false;
        pendingReschedule = null;
    }

    function toggleLaneCollapse(laneName: string) {
        const newCollapsed = new Set(collapsedLanes);
        if (newCollapsed.has(laneName)) {
            newCollapsed.delete(laneName);
        } else {
            newCollapsed.add(laneName);
        }
        collapsedLanes = newCollapsed;
    }

    function zoomIn() {
        zoomLevel = Math.min(3, zoomLevel + 0.5);
    }

    function zoomOut() {
        zoomLevel = Math.max(0.5, zoomLevel - 0.5);
    }

    function resetZoom() {
        zoomLevel = 1;
    }

    async function updateJobSchedule(jobId: number, newTime: Date, newScraperId: number) {
        try {
            // Find the job being updated
            const job = schedulingStore.jobs.find(j => j.id === jobId);
            if (!job) {
                throw new Error('Job not found');
            }

            const updateData = {
                jobName: job.jobName,
                description: job.description,
                scraperConfigurationId: newScraperId,
                scheduledTime: newTime.toISOString(),
                isRecurring: job.isRecurring,
                priority: job.priority,
                recurrenceType: job.recurrenceType,
                maxRetries: job.maxRetries,
                retryDelayMinutes: job.retryDelayMinutes,
                estimatedDurationMinutes: job.estimatedDurationMinutes,
                tags: job.tags,
                configurationOverrides: job.configurationOverrides
            };
            
            const result = await schedulingStore.updateJob(jobId, updateData);
            
            if (result.success) {
                notifications.add({
                    type: 'success',
                    title: 'Schedule Updated',
                    message: 'Job schedule has been updated successfully'
                });
                
                await schedulingStore.loadConflicts();
            } else {
                notifications.add({
                    type: 'error',
                    title: 'Update Failed',
                    message: result.error || 'Failed to update job schedule'
                });
            }
        } catch (error) {
            notifications.add({
                type: 'error',
                title: 'Update Error',
                message: 'An error occurred while updating the schedule'
            });
        }
    }

    const getTimeLabel = getTimeLabelHelper;

    function isJobInConflict(job: ScheduledJob): boolean {
        return conflictHighlights.some(conflict => 
            conflict.jobs.includes(job.id)
        );
    }

    function getConflictAtPosition(x: number): { id: number; startTime: Date; endTime: Date; severity: unknown; message: string; jobs: number[] } | undefined {
        const viewStart = getViewStart(currentDate, viewMode);
        const viewEnd = getViewEnd(currentDate, viewMode);
        const totalViewTime = differenceInHours(viewEnd, viewStart);
        const timeAtPosition = addHours(viewStart, (x / 100) * totalViewTime);
        
        return conflictHighlights.find(conflict => 
            timeAtPosition >= conflict.startTime && timeAtPosition <= conflict.endTime
        );
    }
</script>

<!-- Timeline View -->
<div class="space-y-6">
    <TimelineControls
        {currentDate}
        {viewMode}
        {zoomLevel}
        jobCount={schedulingStore.jobs.length}
        conflictCount={conflictHighlights.length}
        onNavigate={navigateTime}
        onGoToToday={goToToday}
        onViewModeChange={(m) => viewMode = m}
        onZoomIn={zoomIn}
        onZoomOut={zoomOut}
        onResetZoom={resetZoom}
    />

    <!-- Timeline Container -->
    <Card class="bg-gradient-to-br from-slate-800/90 to-slate-700/90 border-2 border-cyan-500/30">
        <CardHeader>
            <div class="flex items-center space-x-4">
                <div class="p-3 bg-gradient-to-br from-cyan-600 to-purple-600 rounded-xl shadow-lg">
                    <Calendar class="w-6 h-6 text-white" />
                </div>
                <div>
                    <CardTitle class="text-xl font-bold text-transparent bg-gradient-to-r from-cyan-300 to-purple-300 bg-clip-text">
                        Interactive Timeline
                    </CardTitle>
                    <p class="text-cyan-200 font-mono text-sm">
                        Drag and drop jobs to reschedule • Visual conflict detection
                    </p>
                </div>
            </div>
        </CardHeader>
        <CardContent>
            <!-- Timeline Header -->
            <div class="relative mb-6">
                <div class="flex border-b border-gray-200 dark:border-slate-600 pb-2">
                    <div class="w-32 text-sm font-bold text-purple-300 flex items-center">
                        Resource Lanes
                    </div>
                    <div class="flex-1 grid gap-0" style="grid-template-columns: repeat({timeSlots.length}, minmax(0, 1fr));">
                        {#each timeSlots as timeSlot}
                            <div class="text-center text-xs text-cyan-300 font-mono p-2 border-l border-gray-200 dark:border-slate-600 first:border-l-0">
                                {getTimeLabel(timeSlot, viewMode)}
                            </div>
                        {/each}
                    </div>
                </div>
            </div>

            <!-- Timeline Body -->
            <div class="relative overflow-hidden">
                <!-- Resource Lanes -->
                <div class="space-y-2">
                    {#each resourceLanes as lane, laneIndex}
                        <div class="flex items-center h-20 border-b border-slate-700/50 last:border-b-0">
                            <!-- Lane Label -->
                            <div class="w-32 pr-4">
                                <div class="text-sm font-medium text-white truncate">{lane.name}</div>
                                <div class="text-xs text-cyan-300 font-mono">{lane.jobs.length} jobs</div>
                            </div>
                            
                            <!-- Lane Content -->
                            <div class="flex-1 relative h-full"
                                 bind:this={timelineElement}
                                 ondrop={handleTimelineDrop}
                                 ondragover={(e) => e.preventDefault()}
                                 role="application"
                                 aria-label="Job scheduling timeline">
                                
                                <!-- Time Grid -->
                                <div class="absolute inset-0 grid gap-0 opacity-30" style="grid-template-columns: repeat({timeSlots.length}, minmax(0, 1fr));">
                                    {#each timeSlots as _}
                                        <div class="border-l border-gray-200 dark:border-slate-600 first:border-l-0 h-full"></div>
                                    {/each}
                                </div>

                                <!-- Current Time Indicator -->
                                {#if viewMode === 'hour' || viewMode === 'day'}
                                    {@const now = new Date()}
                                    {@const viewStart = getViewStart(currentDate, viewMode)}
                                    {@const viewEnd = getViewEnd(currentDate, viewMode)}
                                    {@const totalHours = differenceInHours(viewEnd, viewStart)}
                                    {@const nowOffset = differenceInHours(now, viewStart)}
                                    {@const nowPercent = Math.max(0, Math.min(100, (nowOffset / totalHours) * 100))}
                                    {#if nowPercent > 0 && nowPercent < 100}
                                        <div class="absolute top-0 bottom-0 w-0.5 bg-red-500 z-30 shadow-lg shadow-red-500/50"
                                             style="left: {nowPercent}%;">
                                            <div class="absolute -top-1 -left-1.5 w-3 h-3 bg-red-500 rounded-full"></div>
                                            <div class="absolute -top-6 -left-8 text-xs text-red-400 font-mono whitespace-nowrap">
                                                Now: {format(now, 'HH:mm')}
                                            </div>
                                        </div>
                                    {/if}
                                {/if}
                                
                                <!-- Conflict Overlays -->
                                {#each conflictHighlights as conflict}
                                    {@const conflictPos = getJobPosition({ scheduledTime: conflict.startTime.toISOString(), endTime: conflict.endTime.toISOString() } as ScheduledJob)}
                                    <div class="absolute bg-red-500/20 border border-red-400/50 rounded-lg pointer-events-none z-10"
                                         style="left: {conflictPos.left}%; width: {conflictPos.width}%; top: 2px; height: calc(100% - 4px);">
                                        <div class="absolute top-1 left-1 text-xs text-red-300 font-bold">
                                            ⚠️ CONFLICT
                                        </div>
                                    </div>
                                {/each}
                                
                                <!-- Jobs -->
                                {#each lane.jobs as job}
                                    {@const jobPos = getJobPosition(job)}
                                    {@const isConflicted = isJobInConflict(job)}
                                    <div class="absolute rounded-lg cursor-move hover:scale-105 transition-all duration-200 z-20 {isDragging && draggedJob?.id === job.id ? 'opacity-50' : ''}"
                                         style="left: {jobPos.left}%; width: {jobPos.width}%; top: {jobPos.top - laneIndex * 80}px; height: {jobPos.height}px;"
                                         draggable="true"
                                         role="button"
                                         tabindex="0"
                                         aria-label="Job: {job.jobName} - {job.scraperName}"
                                         ondragstart={(e) => handleJobDragStart(e, job)}
                                         ondragend={handleJobDragEnd}
                                         onclick={() => handleJobClick(job)}
                                         onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); handleJobClick(job); } }}>
                                        
                                        <div class="h-full {getStatusColor(job.jobStatus)} rounded-lg p-2 shadow-lg border-2 {isConflicted ? 'border-red-400 animate-pulse' : 'border-transparent'} relative overflow-hidden">
                                            <!-- Conflict Warning -->
                                            {#if isConflicted}
                                                <div class="absolute top-0 right-0 text-red-300 text-xs">
                                                    <AlertTriangle class="w-3 h-3" />
                                                </div>
                                            {/if}
                                            
                                            <!-- Job Content -->
                                            <div class="text-xs text-white font-medium truncate">{job.jobName}</div>
                                            <div class="text-xs text-white/80 font-mono truncate">{job.scraperName}</div>
                                            <div class="flex items-center justify-between mt-1">
                                                <Badge variant="secondary" class="text-xs px-1 py-0">
                                                    {getStatusText(job.jobStatus)}
                                                </Badge>
                                                {#if job.priority > 2}
                                                    <div class="text-yellow-300 text-xs">⚡</div>
                                                {/if}
                                            </div>
                                            
                                            <!-- Drag Handle -->
                                            <div class="absolute top-1 left-1 text-white/50 opacity-0 group-hover:opacity-100 transition-opacity">
                                                <Move class="w-3 h-3" />
                                            </div>
                                        </div>
                                    </div>
                                {/each}
                            </div>
                        </div>
                    {/each}
                </div>
                
                <!-- Empty State -->
                {#if resourceLanes.length === 0}
                    <div class="text-center py-16">
                        <div class="p-8 bg-gradient-to-br from-slate-700/50 to-slate-600/50 rounded-xl border border-cyan-500/30 inline-block">
                            <Calendar class="w-16 h-16 text-cyan-400 mx-auto mb-4" />
                            <h3 class="text-xl font-bold text-cyan-300 mb-2">No Jobs Scheduled</h3>
                            <p class="text-purple-200 font-mono">
                                Create scheduled jobs to see them in the timeline
                            </p>
                        </div>
                    </div>
                {/if}
            </div>
        </CardContent>
    </Card>

    <TimelineLegend />
</div>

{#if showJobDialog && selectedJob}
    <JobDetailsDialog
        open={showJobDialog}
        job={selectedJob}
        statusColor={getStatusColor(selectedJob.jobStatus)}
        statusText={getStatusText(selectedJob.jobStatus)}
        isInConflict={isJobInConflict(selectedJob)}
        onClose={() => showJobDialog = false}
    />
{/if}

<RescheduleConfirmDialog
    open={showRescheduleConfirm}
    pending={pendingReschedule}
    onConfirm={confirmReschedule}
    onCancel={cancelReschedule}
/>