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
    import { format, isSameDay } from 'date-fns';
    import type { ScheduledJob, JobStatus } from '$lib/types/scheduling';
    import { JobStatus as JobStatusEnum } from '$lib/types/scheduling';

    let {
        currentDay,
        onJobClick,
        onJobReschedule
    }: {
        currentDay: Date;
        onJobClick: (job: ScheduledJob) => void;
        onJobReschedule: (job: ScheduledJob, newDateTime: Date) => void;
    } = $props();

    const HOURS = Array.from({ length: 24 }, (_, i) => i);
    const HOUR_HEIGHT_PX = 56;

    let draggedJob = $state<ScheduledJob | null>(null);
    let dragOverHour = $state<number | null>(null);
    let nowTick = $state(new Date());

    $effect(() => {
        const id = setInterval(() => { nowTick = new Date(); }, 60_000);
        return () => clearInterval(id);
    });

    const dayJobs = $derived(
        schedulingStore.getJobsForDay(currentDay)
            .slice()
            .sort((a, b) => {
                const ad = new Date(a.scheduledTime || a.startTime).getTime();
                const bd = new Date(b.scheduledTime || b.startTime).getTime();
                return ad - bd;
            })
    );

    const viewingToday = $derived(isSameDay(currentDay, nowTick));
    const currentHour = $derived(viewingToday ? nowTick.getHours() : -1);

    type PositionedJob = {
        job: ScheduledJob;
        time: Date;
        topPx: number;
        heightPx: number;
    };

    const positionedJobs = $derived.by<PositionedJob[]>(() => {
        return dayJobs.map(job => {
            const time = new Date(job.scheduledTime || job.startTime);
            const minutesFromStart = time.getHours() * 60 + time.getMinutes();
            const durationMin = Math.max(15, job.estimatedDurationMinutes ?? 60);
            return {
                job,
                time,
                topPx: (minutesFromStart / 60) * HOUR_HEIGHT_PX,
                heightPx: Math.max(24, (durationMin / 60) * HOUR_HEIGHT_PX - 2)
            };
        });
    });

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

    function formatHour(h: number): string {
        if (h === 0) return '12 AM';
        if (h < 12) return `${h} AM`;
        if (h === 12) return '12 PM';
        return `${h - 12} PM`;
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
        dragOverHour = null;
    }

    function handleDragOver(event: DragEvent, hour: number) {
        event.preventDefault();
        if (event.dataTransfer) event.dataTransfer.dropEffect = 'move';
        dragOverHour = hour;
    }

    function handleDragLeave() {
        dragOverHour = null;
    }

    function handleDrop(event: DragEvent, hour: number) {
        event.preventDefault();
        if (!draggedJob) return;
        const original = new Date(draggedJob.scheduledTime || draggedJob.startTime);
        const newDateTime = new Date(currentDay);
        newDateTime.setHours(hour, original.getMinutes(), 0, 0);
        if (newDateTime.getTime() !== original.getTime()) {
            onJobReschedule(draggedJob, newDateTime);
        }
        draggedJob = null;
        dragOverHour = null;
    }

    const nowOffsetPx = $derived(
        viewingToday
            ? (nowTick.getHours() * 60 + nowTick.getMinutes()) / 60 * HOUR_HEIGHT_PX
            : -1
    );
</script>

<div class="flex-1 flex flex-col bg-gray-50 dark:bg-slate-800/30 rounded-lg border border-gray-200 dark:border-slate-700 overflow-hidden">
    <!-- Day header -->
    <div class="px-4 py-3 bg-gray-100 dark:bg-slate-800 border-b border-gray-200 dark:border-slate-700 flex items-center justify-between">
        <div>
            <h3 class="text-lg font-bold text-gray-900 dark:text-white">
                {format(currentDay, 'EEEE')}
            </h3>
            <p class="text-sm text-gray-500 dark:text-slate-400">
                {format(currentDay, 'MMMM d, yyyy')}
            </p>
        </div>
        <div class="flex items-center space-x-2">
            {#if viewingToday}
                <Badge variant="outline" class="bg-indigo-600/20 text-indigo-300 border-indigo-400/30">
                    Today
                </Badge>
            {/if}
            <Badge variant="outline" class="bg-cyan-600/20 text-cyan-300 border-cyan-400/30">
                {dayJobs.length} job{dayJobs.length !== 1 ? 's' : ''}
            </Badge>
        </div>
    </div>

    <!-- Hourly timeline -->
    <div class="flex-1 overflow-y-auto relative">
        <div class="grid grid-cols-[64px_1fr] relative">
            <!-- Hour labels & rows -->
            {#each HOURS as hour}
                {@const isCurrent = hour === currentHour}
                {@const isDragOver = dragOverHour === hour}
                <div
                    class="border-b border-gray-200 dark:border-slate-700 px-2 py-1 text-xs text-gray-500 dark:text-slate-400 text-right font-mono {isCurrent ? 'text-indigo-300 font-bold' : ''}"
                    style="height: {HOUR_HEIGHT_PX}px;"
                >
                    {formatHour(hour)}
                </div>
                <div
                    class="border-b border-gray-200 dark:border-slate-700 relative transition-colors
                        {isCurrent ? 'bg-indigo-950/30' : ''}
                        {isDragOver ? 'bg-green-900/40 ring-2 ring-green-500 ring-inset' : ''}"
                    style="height: {HOUR_HEIGHT_PX}px;"
                    ondragover={(e) => handleDragOver(e, hour)}
                    ondragleave={handleDragLeave}
                    ondrop={(e) => handleDrop(e, hour)}
                    role="region"
                    aria-label="{formatHour(hour)} drop zone"
                >
                    {#if isDragOver}
                        <div class="absolute inset-0 flex items-center justify-center text-xs text-green-300 pointer-events-none">
                            Drop at {formatHour(hour)}
                        </div>
                    {/if}
                </div>
            {/each}

            <!-- Now indicator -->
            {#if viewingToday && nowOffsetPx >= 0}
                <div
                    class="absolute left-16 right-0 z-20 pointer-events-none"
                    style="top: {nowOffsetPx}px;"
                >
                    <div class="relative h-0.5 bg-red-500 shadow-[0_0_8px_rgba(239,68,68,0.6)]">
                        <div class="absolute -left-1.5 -top-1.5 w-3 h-3 bg-red-500 rounded-full"></div>
                    </div>
                </div>
            {/if}

            <!-- Jobs overlay -->
            <div class="absolute left-16 right-0 top-0 bottom-0 pointer-events-none">
                {#each positionedJobs as { job, time, topPx, heightPx }}
                    {@const StatusIcon = getStatusIcon(job.jobStatus)}
                    <button type="button"
                        draggable="true"
                        ondragstart={(e) => handleDragStart(e, job)}
                        ondragend={handleDragEnd}
                        onclick={(e) => { e.stopPropagation(); onJobClick(job); }}
                        class="absolute left-2 right-2 rounded-md px-2 py-1.5 text-left shadow-lg hover:brightness-110 transition-all cursor-grab active:cursor-grabbing pointer-events-auto z-10 {getStatusColor(job.jobStatus)} {draggedJob?.id === job.id ? 'opacity-50' : ''}"
                        style="top: {topPx}px; height: {heightPx}px;"
                    >
                        <div class="flex items-center space-x-1.5 text-white">
                            <StatusIcon class="w-3.5 h-3.5 flex-shrink-0" />
                            <span class="text-xs font-semibold truncate flex-1">{job.jobName || job.scraperName}</span>
                            <span class="text-[10px] text-white/80 font-mono">{format(time, 'HH:mm')}</span>
                        </div>
                        {#if heightPx >= 40 && job.scraperName}
                            <div class="text-[10px] text-white/80 mt-0.5 ml-5 truncate">{job.scraperName}</div>
                        {/if}
                        {#if heightPx >= 56 && job.estimatedDurationMinutes}
                            <div class="text-[10px] text-white/70 mt-0.5 ml-5">{job.estimatedDurationMinutes} min</div>
                        {/if}
                    </button>
                {/each}
            </div>
        </div>
    </div>
</div>
