<script lang="ts">
    import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
    import {
        Calendar as CalendarIcon,
        Clock,
        Play,
        Pause,
        Square,
        CheckCircle,
        XCircle
    } from '@lucide/svelte';
    import { Badge } from '$lib/components/ui/badge';
    import {
        format,
        startOfWeek,
        eachDayOfInterval,
        isSameDay,
        isToday,
        addDays
    } from 'date-fns';
    import type { ScheduledJob, JobStatus } from '$lib/types/scheduling';
    import { JobStatus as JobStatusEnum } from '$lib/types/scheduling';

    let {
        weekStart,
        onJobClick,
        onJobReschedule
    }: {
        weekStart: Date;
        onJobClick: (job: ScheduledJob) => void;
        onJobReschedule: (job: ScheduledJob, newDate: Date) => void;
    } = $props();

    const normalizedWeekStart = $derived(startOfWeek(weekStart, { weekStartsOn: 1 }));
    const weekDays = $derived(
        eachDayOfInterval({ start: normalizedWeekStart, end: addDays(normalizedWeekStart, 6) })
    );

    let draggedJob = $state<ScheduledJob | null>(null);
    let dragOverDay = $state<Date | null>(null);

    function jobsForDay(day: Date): ScheduledJob[] {
        return schedulingStore
            .getJobsForDay(day)
            .slice()
            .sort((a, b) => {
                const ad = new Date(a.scheduledTime || a.startTime).getTime();
                const bd = new Date(b.scheduledTime || b.startTime).getTime();
                return ad - bd;
            });
    }

    function getStatusColor(status: JobStatus): string {
        switch (status) {
            case JobStatusEnum.Running: return 'bg-blue-500 dark:bg-blue-400';
            case JobStatusEnum.Completed: return 'bg-green-500 dark:bg-green-400';
            case JobStatusEnum.Failed: return 'bg-red-500 dark:bg-red-400';
            case JobStatusEnum.Cancelled: return 'bg-gray-500 dark:bg-gray-400';
            case JobStatusEnum.Paused: return 'bg-yellow-500 dark:bg-yellow-400';
            case JobStatusEnum.Pending: return 'bg-purple-500 dark:bg-purple-400';
            case JobStatusEnum.Scheduled: return 'bg-cyan-500 dark:bg-cyan-400';
            default: return 'bg-slate-500 dark:bg-slate-400';
        }
    }

    function getStatusIcon(status: JobStatus) {
        switch (status) {
            case JobStatusEnum.Running: return Play;
            case JobStatusEnum.Completed: return CheckCircle;
            case JobStatusEnum.Failed: return XCircle;
            case JobStatusEnum.Cancelled: return Square;
            case JobStatusEnum.Paused: return Pause;
            case JobStatusEnum.Pending: return Clock;
            case JobStatusEnum.Scheduled: return CalendarIcon;
            default: return Clock;
        }
    }

    function handleDragStart(event: DragEvent, job: ScheduledJob) {
        event.stopPropagation();
        draggedJob = job;
        if (event.dataTransfer) {
            event.dataTransfer.effectAllowed = 'move';
            event.dataTransfer.setData('text/plain', job.id.toString());
        }
    }

    function handleDragEnd() {
        draggedJob = null;
        dragOverDay = null;
    }

    function handleDragOver(event: DragEvent, day: Date) {
        event.preventDefault();
        if (event.dataTransfer) event.dataTransfer.dropEffect = 'move';
        dragOverDay = day;
    }

    function handleDragLeave() {
        dragOverDay = null;
    }

    function handleDrop(event: DragEvent, day: Date) {
        event.preventDefault();
        if (!draggedJob) return;
        const jobDate = draggedJob.scheduledTime ? new Date(draggedJob.scheduledTime) : new Date(draggedJob.startTime);
        if (!isSameDay(jobDate, day)) {
            onJobReschedule(draggedJob, day);
        }
        draggedJob = null;
        dragOverDay = null;
    }
</script>

<div class="flex-1 flex flex-col bg-gray-50 dark:bg-slate-800/30 rounded-lg border border-gray-200 dark:border-slate-700 overflow-hidden">
    <!-- Day Column Headers -->
    <div class="grid grid-cols-7 bg-gray-100 dark:bg-slate-800 border-b border-gray-200 dark:border-slate-700">
        {#each weekDays as day}
            {@const isTodayCol = isToday(day)}
            <div class="py-3 px-2 text-center border-r border-gray-200 dark:border-slate-700 last:border-r-0 {isTodayCol ? 'bg-indigo-900/40' : ''}">
                <div class="text-xs font-medium text-gray-500 dark:text-slate-400 uppercase tracking-wide">
                    {format(day, 'EEE')}
                </div>
                <div class="mt-1 flex items-center justify-center">
                    <span class="text-lg font-bold {isTodayCol ? 'bg-indigo-600 text-white rounded-full w-9 h-9 flex items-center justify-center' : 'text-gray-900 dark:text-white'}">
                        {format(day, 'd')}
                    </span>
                </div>
                <div class="text-xs text-gray-400 dark:text-slate-500 mt-0.5">{format(day, 'MMM')}</div>
            </div>
        {/each}
    </div>

    <!-- Day Columns -->
    <div class="grid grid-cols-7 flex-1 overflow-hidden">
        {#each weekDays as day}
            {@const dayJobs = jobsForDay(day)}
            {@const isDragOver = dragOverDay && isSameDay(day, dragOverDay)}
            {@const isTodayCol = isToday(day)}
            <div
                class="border-r border-gray-200 dark:border-slate-700 last:border-r-0 p-2 overflow-y-auto transition-colors
                    {isTodayCol ? 'bg-indigo-950/20' : 'bg-white dark:bg-slate-800/30'}
                    {isDragOver ? 'bg-green-900/30 ring-2 ring-green-500 ring-inset' : ''}"
                ondragover={(e) => handleDragOver(e, day)}
                ondragleave={handleDragLeave}
                ondrop={(e) => handleDrop(e, day)}
                role="region"
                aria-label="Jobs for {format(day, 'EEEE, MMMM d')}"
            >
                {#if dayJobs.length === 0}
                    <p class="text-xs text-gray-400 dark:text-slate-500 text-center mt-4 italic">No jobs</p>
                {:else}
                    <div class="space-y-1.5">
                        {#each dayJobs as job}
                            {@const StatusIcon = getStatusIcon(job.jobStatus)}
                            {@const jobTime = new Date(job.scheduledTime || job.startTime)}
                            <button type="button"
                                draggable="true"
                                ondragstart={(e) => handleDragStart(e, job)}
                                ondragend={handleDragEnd}
                                onclick={(e) => { e.stopPropagation(); onJobClick(job); }}
                                class="w-full text-left rounded-md p-2 hover:brightness-110 transition-all cursor-grab active:cursor-grabbing {getStatusColor(job.jobStatus)} {draggedJob?.id === job.id ? 'opacity-50' : ''}"
                            >
                                <div class="flex items-center space-x-1.5 text-white">
                                    <StatusIcon class="w-3.5 h-3.5 flex-shrink-0" />
                                    <span class="text-xs font-medium truncate flex-1">{job.jobName || job.scraperName}</span>
                                </div>
                                <div class="text-[10px] text-white/80 mt-0.5 ml-5">
                                    {format(jobTime, 'HH:mm')}{job.estimatedDurationMinutes ? ` · ${job.estimatedDurationMinutes}m` : ''}
                                </div>
                            </button>
                        {/each}
                    </div>
                {/if}

                {#if isDragOver}
                    <div class="mt-2 text-xs text-green-400 text-center">Drop to reschedule</div>
                {/if}
            </div>
        {/each}
    </div>

    <!-- Footer summary -->
    <div class="px-4 py-2 border-t border-gray-200 dark:border-slate-700 bg-gray-100 dark:bg-slate-800 flex items-center justify-between">
        <span class="text-xs text-gray-500 dark:text-slate-400">
            Week of {format(normalizedWeekStart, 'MMM d')} - {format(addDays(normalizedWeekStart, 6), 'MMM d, yyyy')}
        </span>
        <Badge variant="outline" class="text-xs bg-indigo-600/20 text-indigo-300 border-indigo-400/30">
            {schedulingStore.getJobsForWeek(normalizedWeekStart).length} jobs this week
        </Badge>
    </div>
</div>
