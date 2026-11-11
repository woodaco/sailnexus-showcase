<script lang="ts">
    import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
    import {
        ChevronRight,
        Calendar as CalendarIcon,
        Clock,
        Plus,
        Play,
        Pause,
        Square,
        CheckCircle,
        XCircle
    } from '@lucide/svelte';
    import { Button } from '$lib/components/ui/button';
    import { Badge } from '$lib/components/ui/badge';
    import {
        format,
        startOfMonth,
        endOfMonth,
        startOfWeek,
        endOfWeek,
        eachDayOfInterval,
        isSameMonth,
        isSameDay,
        isToday
    } from 'date-fns';
    import type { ScheduledJob, JobStatus } from '$lib/types/scheduling';
    import { JobStatus as JobStatusEnum } from '$lib/types/scheduling';

    let {
        currentDate,
        onJobClick,
        onJobReschedule,
        onCreateJob = () => {}
    }: {
        currentDate: Date;
        onJobClick: (job: ScheduledJob) => void;
        onJobReschedule: (job: ScheduledJob, newDate: Date) => void;
        onCreateJob?: () => void;
    } = $props();

    let selectedDate = $state<Date | null>(null);
    let draggedJob = $state<ScheduledJob | null>(null);
    let dragOverDay = $state<Date | null>(null);

    const monthStart = $derived(startOfMonth(currentDate));
    const monthEnd = $derived(endOfMonth(currentDate));
    const calendarStart = $derived(startOfWeek(monthStart, { weekStartsOn: 0 }));
    const calendarEnd = $derived(endOfWeek(monthEnd, { weekStartsOn: 0 }));
    const calendarDays = $derived(eachDayOfInterval({ start: calendarStart, end: calendarEnd }));

    const weekDays = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];

    function getJobsForDay(day: Date): ScheduledJob[] {
        return schedulingStore.getJobsForDay(day);
    }

    function selectDay(day: Date) {
        selectedDate = day;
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

    function getStatusText(status: JobStatus): string {
        switch (status) {
            case JobStatusEnum.Running: return 'Running';
            case JobStatusEnum.Completed: return 'Completed';
            case JobStatusEnum.Failed: return 'Failed';
            case JobStatusEnum.Cancelled: return 'Cancelled';
            case JobStatusEnum.Paused: return 'Paused';
            case JobStatusEnum.Pending: return 'Pending';
            case JobStatusEnum.Scheduled: return 'Scheduled';
            default: return 'Unknown';
        }
    }

    function getPriorityColor(priority: number): string {
        switch (priority) {
            case 1: return 'text-gray-400';
            case 2: return 'text-blue-400';
            case 3: return 'text-yellow-400';
            case 4: return 'text-orange-400';
            case 5: return 'text-red-400';
            default: return 'text-cyan-400';
        }
    }

    function getPriorityText(priority: number): string {
        const map: Record<number, string> = { 1: 'Low', 2: 'Normal', 3: 'High', 4: 'Critical', 5: 'Emergency' };
        return map[priority] || 'Normal';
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

<div class="flex-1 flex flex-col">
    <!-- Calendar Grid -->
    <div class="flex-1 bg-gray-50 dark:bg-slate-800/30 rounded-lg border border-gray-200 dark:border-slate-700 overflow-hidden">
        <!-- Weekday Headers -->
        <div class="grid grid-cols-7 bg-gray-100 dark:bg-slate-800">
            {#each weekDays as day}
                <div class="py-3 text-center text-sm font-medium text-gray-600 dark:text-slate-300 border-b border-gray-200 dark:border-slate-700">
                    {day}
                </div>
            {/each}
        </div>

        <!-- Calendar Days -->
        <div class="grid grid-cols-7 h-[calc(100%-44px)]">
            {#each calendarDays as day}
                {@const dayJobs = getJobsForDay(day)}
                {@const isCurrentMonth = isSameMonth(day, currentDate)}
                {@const isSelected = selectedDate && isSameDay(day, selectedDate)}
                {@const isTodayDate = isToday(day)}
                {@const isDragOver = dragOverDay && isSameDay(day, dragOverDay)}

                <div
                    class="min-h-[100px] p-2 border-b border-r border-gray-200 dark:border-slate-700 transition-colors text-left flex flex-col cursor-pointer
                        {isCurrentMonth ? 'bg-white dark:bg-slate-800/50' : 'bg-gray-50 dark:bg-slate-900/50'}
                        {isSelected ? 'ring-2 ring-indigo-500 ring-inset' : ''}
                        {isTodayDate ? 'bg-indigo-900/30' : ''}
                        {isDragOver ? 'bg-green-900/40 ring-2 ring-green-500 ring-inset' : ''}
                        hover:bg-gray-100 dark:hover:bg-slate-700/50"
                    onclick={() => selectDay(day)}
                    ondragover={(e) => handleDragOver(e, day)}
                    ondragleave={handleDragLeave}
                    ondrop={(e) => handleDrop(e, day)}
                    role="button"
                    tabindex="0"
                    onkeydown={(e) => { if (e.key === 'Enter') selectDay(day); }}
                >
                    <div class="flex items-center justify-between mb-1">
                        <span class="text-sm font-medium {isCurrentMonth ? 'text-gray-900 dark:text-white' : 'text-gray-400 dark:text-slate-500'} {isTodayDate ? 'bg-indigo-600 !text-white rounded-full w-6 h-6 flex items-center justify-center' : ''}">
                            {format(day, 'd')}
                        </span>
                        {#if dayJobs.length > 0}
                            <Badge variant="outline" class="text-xs bg-indigo-600/20 text-indigo-300 border-indigo-400/30">
                                {dayJobs.length}
                            </Badge>
                        {/if}
                    </div>

                    <div class="space-y-1 overflow-hidden flex-1">
                        {#each dayJobs.slice(0, 3) as job}
                            {@const StatusIcon = getStatusIcon(job.jobStatus)}
                            <button type="button"
                                draggable="true"
                                ondragstart={(e) => handleDragStart(e, job)}
                                ondragend={handleDragEnd}
                                class="w-full text-left px-1.5 py-0.5 rounded text-xs truncate flex items-center space-x-1 hover:brightness-110 transition-all cursor-grab active:cursor-grabbing {getStatusColor(job.jobStatus)} {draggedJob?.id === job.id ? 'opacity-50' : ''}"
                                onclick={(e) => { e.stopPropagation(); onJobClick(job); }}
                            >
                                <StatusIcon class="w-3 h-3 flex-shrink-0" />
                                <span class="truncate text-white">{job.jobName || job.scraperName}</span>
                            </button>
                        {/each}
                        {#if dayJobs.length > 3}
                            <p class="text-xs text-gray-500 dark:text-slate-400 pl-1">+{dayJobs.length - 3} more</p>
                        {/if}
                    </div>

                    {#if isDragOver}
                        <div class="mt-1 text-xs text-green-400 text-center">Drop to reschedule</div>
                    {/if}
                </div>
            {/each}
        </div>
    </div>

    <!-- Selected Day Panel -->
    {#if selectedDate}
        {@const selectedDayJobs = getJobsForDay(selectedDate)}
        <div class="mt-4 p-4 bg-gray-50 dark:bg-slate-800/50 rounded-lg border border-gray-200 dark:border-slate-700">
            <div class="flex items-center justify-between mb-3">
                <h3 class="text-lg font-bold text-gray-900 dark:text-white">
                    {format(selectedDate, 'EEEE, MMMM d, yyyy')}
                </h3>
                <Badge variant="outline" class="bg-indigo-600/20 text-indigo-300 border-indigo-400/30">
                    {selectedDayJobs.length} job{selectedDayJobs.length !== 1 ? 's' : ''}
                </Badge>
            </div>

            {#if selectedDayJobs.length === 0}
                <div class="text-center py-8">
                    <CalendarIcon class="w-12 h-12 text-slate-500 mx-auto mb-3" />
                    <p class="text-gray-500 dark:text-slate-400">No jobs scheduled for this day</p>
                    <Button variant="outline" class="mt-4 border-indigo-400/30" onclick={onCreateJob}>
                        <Plus class="w-4 h-4 mr-2" />
                        Schedule a Job
                    </Button>
                </div>
            {:else}
                <div class="space-y-2 max-h-64 overflow-y-auto">
                    {#each selectedDayJobs as job}
                        {@const StatusIcon = getStatusIcon(job.jobStatus)}
                        <button type="button"
                            class="w-full p-3 bg-gray-100 dark:bg-slate-700/50 rounded-lg hover:bg-gray-200 dark:hover:bg-slate-700 transition-colors text-left flex items-center space-x-3"
                            onclick={() => onJobClick(job)}
                        >
                            <div class="p-2 rounded-lg {getStatusColor(job.jobStatus)}">
                                <StatusIcon class="w-4 h-4 text-white" />
                            </div>
                            <div class="flex-1 min-w-0">
                                <p class="font-medium text-gray-900 dark:text-white truncate">{job.jobName || 'Unnamed Job'}</p>
                                <p class="text-xs text-gray-500 dark:text-slate-400">
                                    {job.scraperName} &bull; {format(new Date(job.scheduledTime || job.startTime), 'HH:mm')}
                                </p>
                            </div>
                            <div class="text-right">
                                <Badge class="{getPriorityColor(job.priority)} bg-transparent text-xs">
                                    {getPriorityText(job.priority)}
                                </Badge>
                                <p class="text-xs text-slate-400 mt-1">
                                    {getStatusText(job.jobStatus)}
                                </p>
                            </div>
                            <ChevronRight class="w-4 h-4 text-slate-400" />
                        </button>
                    {/each}
                </div>
            {/if}
        </div>
    {/if}
</div>
