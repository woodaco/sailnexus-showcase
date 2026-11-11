<script lang="ts">
    import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
    import {
        ChevronLeft,
        ChevronRight,
        Calendar as CalendarIcon,
        Clock,
        Plus,
        Eye,
        Play,
        Pause,
        Square,
        AlertTriangle,
        CheckCircle,
        XCircle,
        RefreshCw
    } from '@lucide/svelte';
    import { Button } from '$lib/components/ui/button';
    import * as Dialog from '$lib/components/ui/dialog';
    import {
        format,
        startOfMonth,
        endOfMonth,
        startOfWeek,
        endOfWeek,
        addMonths,
        subMonths,
        addWeeks,
        subWeeks,
        addDays,
        subDays
    } from 'date-fns';
    import type { ScheduledJob, JobStatus } from '$lib/types/scheduling';
    import { JobStatus as JobStatusEnum } from '$lib/types/scheduling';
    import MonthView from './MonthView.svelte';
    import WeekView from './WeekView.svelte';
    import DayView from './DayView.svelte';

    // Props
    let { onJobSelect = (_job: ScheduledJob) => {}, onCreateJob = () => {} }: {
        onJobSelect?: (job: ScheduledJob) => void;
        onCreateJob?: () => void;
    } = $props();

    // State
    let currentDate = $state(new Date());
    let viewMode = $state<'month' | 'week' | 'day'>('month');
    let showJobDetails = $state(false);
    let selectedJob = $state<ScheduledJob | null>(null);

    // Reschedule confirmation state
    let showRescheduleConfirm = $state(false);
    let pendingReschedule = $state<{ job: ScheduledJob; newDate: Date; preservesTime: boolean } | null>(null);
    let isRescheduling = $state(false);

    // Range derived from view mode
    const rangeStart = $derived.by(() => {
        if (viewMode === 'month') return startOfMonth(currentDate);
        if (viewMode === 'week') return startOfWeek(currentDate, { weekStartsOn: 1 });
        return new Date(currentDate.getFullYear(), currentDate.getMonth(), currentDate.getDate());
    });
    const rangeEnd = $derived.by(() => {
        if (viewMode === 'month') return endOfMonth(currentDate);
        if (viewMode === 'week') return endOfWeek(currentDate, { weekStartsOn: 1 });
        return new Date(currentDate.getFullYear(), currentDate.getMonth(), currentDate.getDate(), 23, 59, 59);
    });

    const headerLabel = $derived.by(() => {
        if (viewMode === 'month') return format(currentDate, 'MMMM yyyy');
        if (viewMode === 'week') {
            const ws = startOfWeek(currentDate, { weekStartsOn: 1 });
            const we = endOfWeek(currentDate, { weekStartsOn: 1 });
            if (ws.getMonth() === we.getMonth()) {
                return `${format(ws, 'MMM d')} - ${format(we, 'd, yyyy')}`;
            }
            return `${format(ws, 'MMM d')} - ${format(we, 'MMM d, yyyy')}`;
        }
        return format(currentDate, 'EEEE, MMMM d, yyyy');
    });

    // Stats based on the visible range
    const rangeJobStats = $derived.by(() => {
        const jobs = schedulingStore.jobs.filter(job => {
            const d = schedulingStore.getJobScheduledDate(job);
            if (!d) return false;
            return d >= rangeStart && d <= rangeEnd;
        });
        return {
            total: jobs.length,
            completed: jobs.filter(j => j.jobStatus === JobStatusEnum.Completed).length,
            failed: jobs.filter(j => j.jobStatus === JobStatusEnum.Failed).length,
            pending: jobs.filter(j => j.jobStatus === JobStatusEnum.Pending || j.jobStatus === JobStatusEnum.Scheduled).length,
            running: jobs.filter(j => j.jobStatus === JobStatusEnum.Running).length
        };
    });

    function rangeStatsLabel(): string {
        if (viewMode === 'month') return 'this month';
        if (viewMode === 'week') return 'this week';
        return 'today';
    }

    // Navigation
    function goPrev() {
        if (viewMode === 'month') currentDate = subMonths(currentDate, 1);
        else if (viewMode === 'week') currentDate = subWeeks(currentDate, 1);
        else currentDate = subDays(currentDate, 1);
    }

    function goNext() {
        if (viewMode === 'month') currentDate = addMonths(currentDate, 1);
        else if (viewMode === 'week') currentDate = addWeeks(currentDate, 1);
        else currentDate = addDays(currentDate, 1);
    }

    function goToToday() {
        currentDate = new Date();
    }

    // Job interactions
    function viewJobDetails(job: ScheduledJob) {
        selectedJob = job;
        showJobDetails = true;
        onJobSelect(job);
    }

    // Reschedule (date-only — used by Month and Week views)
    function rescheduleJob(job: ScheduledJob, newDate: Date) {
        pendingReschedule = { job, newDate, preservesTime: true };
        showRescheduleConfirm = true;
    }

    // Reschedule (date+time — used by Day view)
    function rescheduleJobWithTime(job: ScheduledJob, newDateTime: Date) {
        pendingReschedule = { job, newDate: newDateTime, preservesTime: false };
        showRescheduleConfirm = true;
    }

    async function confirmReschedule() {
        if (!pendingReschedule) return;
        isRescheduling = true;
        try {
            const { job, newDate, preservesTime } = pendingReschedule;
            const oldDate = job.scheduledTime ? new Date(job.scheduledTime) : new Date(job.startTime);
            const newScheduledTime = new Date(newDate);
            if (preservesTime) {
                newScheduledTime.setHours(oldDate.getHours());
                newScheduledTime.setMinutes(oldDate.getMinutes());
                newScheduledTime.setSeconds(0);
            }

            await schedulingStore.updateJob(job.id, {
                jobName: job.jobName || job.scraperName || 'Untitled Job',
                scraperConfigurationId: job.scraperConfigurationId ?? 0,
                scheduledTime: newScheduledTime.toISOString(),
                startTime: newScheduledTime.toISOString(),
                isRecurring: job.isRecurring || false,
                recurrenceType: job.recurrenceType,
                cronExpression: job.cronExpression,
                priority: job.priority,
                description: job.description
            });
        } finally {
            isRescheduling = false;
            showRescheduleConfirm = false;
            pendingReschedule = null;
        }
    }

    function cancelReschedule() {
        showRescheduleConfirm = false;
        pendingReschedule = null;
    }

    // Status helpers (for the details dialog)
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
</script>

<div class="h-full flex flex-col">
    <!-- Calendar Header -->
    <div class="flex items-center justify-between mb-4 p-4 bg-gradient-to-r from-indigo-100 to-blue-100 dark:from-slate-800 dark:to-indigo-900 rounded-lg">
        <div class="flex items-center space-x-4">
            <div class="p-2 bg-gradient-to-br from-indigo-600 to-purple-600 rounded-lg">
                <CalendarIcon class="w-6 h-6 text-white" />
            </div>
            <div>
                <h2 class="text-xl font-bold text-gray-900 dark:text-white">
                    {headerLabel}
                </h2>
                <p class="text-indigo-600 dark:text-indigo-200 text-sm">
                    {rangeJobStats.total} job{rangeJobStats.total !== 1 ? 's' : ''} {rangeStatsLabel()}
                </p>
            </div>
        </div>

        <div class="flex items-center space-x-2">
            <!-- View Mode Toggle -->
            <div class="flex bg-gray-100 dark:bg-slate-700 rounded-lg p-1">
                <button type="button"
                    class="px-3 py-1 text-sm rounded transition-colors {viewMode === 'month' ? 'bg-indigo-600 text-white' : 'text-gray-600 dark:text-slate-300 hover:text-gray-900 dark:hover:text-white'}"
                    onclick={() => viewMode = 'month'}
                >
                    Month
                </button>
                <button type="button"
                    class="px-3 py-1 text-sm rounded transition-colors {viewMode === 'week' ? 'bg-indigo-600 text-white' : 'text-gray-600 dark:text-slate-300 hover:text-gray-900 dark:hover:text-white'}"
                    onclick={() => viewMode = 'week'}
                >
                    Week
                </button>
                <button type="button"
                    class="px-3 py-1 text-sm rounded transition-colors {viewMode === 'day' ? 'bg-indigo-600 text-white' : 'text-gray-600 dark:text-slate-300 hover:text-gray-900 dark:hover:text-white'}"
                    onclick={() => viewMode = 'day'}
                >
                    Day
                </button>
            </div>

            <Button variant="outline" size="sm" onclick={goToToday} class="border-indigo-400/30">
                Today
            </Button>

            <div class="flex items-center">
                <Button variant="ghost" size="icon" onclick={goPrev} aria-label="Previous {viewMode}">
                    <ChevronLeft class="w-5 h-5" />
                </Button>
                <Button variant="ghost" size="icon" onclick={goNext} aria-label="Next {viewMode}">
                    <ChevronRight class="w-5 h-5" />
                </Button>
            </div>

            <Button onclick={onCreateJob} class="bg-gradient-to-r from-green-600 to-blue-600 hover:from-green-500 hover:to-blue-500">
                <Plus class="w-4 h-4 mr-2" />
                New Job
            </Button>
        </div>
    </div>

    <!-- Range Stats Bar -->
    <div class="grid grid-cols-5 gap-2 mb-4">
        <div class="bg-gray-50 dark:bg-slate-800/50 rounded-lg p-3 text-center">
            <p class="text-2xl font-bold text-gray-900 dark:text-white">{rangeJobStats.total}</p>
            <p class="text-xs text-gray-500 dark:text-slate-400">Total</p>
        </div>
        <div class="bg-green-900/30 rounded-lg p-3 text-center">
            <p class="text-2xl font-bold text-green-400">{rangeJobStats.completed}</p>
            <p class="text-xs text-green-300">Completed</p>
        </div>
        <div class="bg-blue-900/30 rounded-lg p-3 text-center">
            <p class="text-2xl font-bold text-blue-400">{rangeJobStats.running}</p>
            <p class="text-xs text-blue-300">Running</p>
        </div>
        <div class="bg-purple-900/30 rounded-lg p-3 text-center">
            <p class="text-2xl font-bold text-purple-400">{rangeJobStats.pending}</p>
            <p class="text-xs text-purple-300">Pending</p>
        </div>
        <div class="bg-red-900/30 rounded-lg p-3 text-center">
            <p class="text-2xl font-bold text-red-400">{rangeJobStats.failed}</p>
            <p class="text-xs text-red-300">Failed</p>
        </div>
    </div>

    <!-- Active View -->
    {#if viewMode === 'month'}
        <MonthView
            {currentDate}
            onJobClick={viewJobDetails}
            onJobReschedule={rescheduleJob}
            {onCreateJob}
        />
    {:else if viewMode === 'week'}
        <WeekView
            weekStart={startOfWeek(currentDate, { weekStartsOn: 1 })}
            onJobClick={viewJobDetails}
            onJobReschedule={rescheduleJob}
        />
    {:else}
        <DayView
            currentDay={currentDate}
            onJobClick={viewJobDetails}
            onJobReschedule={rescheduleJobWithTime}
        />
    {/if}
</div>

<!-- Job Details Dialog -->
<Dialog.Root open={showJobDetails} onOpenChange={() => showJobDetails = false}>
    <Dialog.Content class="bg-gradient-to-br from-slate-800 via-slate-700 to-indigo-900 border-2 border-indigo-500/30 text-white max-w-lg">
        <Dialog.Header>
            <Dialog.Title class="text-xl font-bold text-transparent bg-gradient-to-r from-indigo-300 to-purple-300 bg-clip-text">
                Job Details
            </Dialog.Title>
        </Dialog.Header>

        {#if selectedJob}
            {@const StatusIcon = getStatusIcon(selectedJob.jobStatus)}
            <div class="space-y-4 py-4">
                <div class="flex items-center space-x-3">
                    <div class="p-3 rounded-xl {getStatusColor(selectedJob.jobStatus)}">
                        <StatusIcon class="w-6 h-6 text-white" />
                    </div>
                    <div>
                        <h3 class="text-lg font-bold text-white">{selectedJob.jobName || 'Unnamed Job'}</h3>
                        <p class="text-slate-300">{selectedJob.scraperName}</p>
                    </div>
                </div>

                <div class="grid grid-cols-2 gap-4">
                    <div class="bg-slate-700/50 rounded-lg p-3">
                        <p class="text-xs text-slate-400 mb-1">Status</p>
                        <p class="font-medium text-white">{getStatusText(selectedJob.jobStatus)}</p>
                    </div>
                    <div class="bg-slate-700/50 rounded-lg p-3">
                        <p class="text-xs text-slate-400 mb-1">Priority</p>
                        <p class="font-medium {getPriorityColor(selectedJob.priority)}">{getPriorityText(selectedJob.priority)}</p>
                    </div>
                    <div class="bg-slate-700/50 rounded-lg p-3">
                        <p class="text-xs text-slate-400 mb-1">Scheduled</p>
                        <p class="font-medium text-white">{format(new Date(selectedJob.scheduledTime || selectedJob.startTime), 'MMM d, HH:mm')}</p>
                    </div>
                    <div class="bg-slate-700/50 rounded-lg p-3">
                        <p class="text-xs text-slate-400 mb-1">Duration</p>
                        <p class="font-medium text-white">{selectedJob.estimatedDurationMinutes || 60} min</p>
                    </div>
                </div>

                {#if selectedJob.description}
                    <div class="bg-slate-700/50 rounded-lg p-3">
                        <p class="text-xs text-slate-400 mb-1">Description</p>
                        <p class="text-sm text-white">{selectedJob.description}</p>
                    </div>
                {/if}

                {#if selectedJob.isRecurring}
                    <div class="bg-purple-900/30 rounded-lg p-3 flex items-center space-x-2">
                        <RefreshCw class="w-4 h-4 text-purple-400" />
                        <span class="text-purple-200 text-sm">Recurring job: {selectedJob.cronExpression}</span>
                    </div>
                {/if}
            </div>

            <Dialog.Footer>
                <Button variant="outline" onclick={() => showJobDetails = false}>
                    Close
                </Button>
                <Button class="bg-gradient-to-r from-indigo-600 to-purple-600" onclick={() => { showJobDetails = false; onJobSelect(selectedJob!); }}>
                    <Eye class="w-4 h-4 mr-2" />
                    View Full Details
                </Button>
            </Dialog.Footer>
        {/if}
    </Dialog.Content>
</Dialog.Root>

<!-- Reschedule Confirmation Dialog -->
<Dialog.Root open={showRescheduleConfirm} onOpenChange={(open) => { if (!open) cancelReschedule(); }}>
    <Dialog.Content class="bg-gradient-to-br from-slate-800 via-slate-700 to-green-900 border-2 border-green-500/30 text-white max-w-md">
        <Dialog.Header>
            <div class="flex items-center space-x-3 mb-2">
                <div class="p-2 bg-gradient-to-br from-green-500 to-emerald-600 rounded-lg">
                    <CalendarIcon class="w-5 h-5 text-white" />
                </div>
                <Dialog.Title class="text-xl font-bold text-transparent bg-gradient-to-r from-green-300 to-emerald-300 bg-clip-text">
                    Reschedule Job
                </Dialog.Title>
            </div>
            <Dialog.Description class="text-slate-300">
                {pendingReschedule?.preservesTime ? 'Move this job to a different date?' : 'Move this job to a different time?'}
            </Dialog.Description>
        </Dialog.Header>

        {#if pendingReschedule}
            {@const oldRaw = pendingReschedule.job.scheduledTime || pendingReschedule.job.startTime}
            <div class="py-4 space-y-4">
                <div class="bg-slate-700/50 rounded-lg p-4 space-y-3">
                    <div class="flex justify-between items-center">
                        <span class="text-slate-400">Job:</span>
                        <span class="text-white font-medium">{pendingReschedule.job.jobName || pendingReschedule.job.scraperName}</span>
                    </div>
                    <div class="border-t border-slate-600 pt-3">
                        <div class="flex items-center justify-between text-sm">
                            <div class="text-center">
                                <p class="text-slate-400 mb-1">From</p>
                                <p class="text-red-300 font-mono">
                                    {format(new Date(oldRaw), pendingReschedule.preservesTime ? 'MMM dd, yyyy' : 'MMM dd, HH:mm')}
                                </p>
                            </div>
                            <div class="text-2xl text-green-400">&rarr;</div>
                            <div class="text-center">
                                <p class="text-slate-400 mb-1">To</p>
                                <p class="text-green-300 font-mono">
                                    {format(pendingReschedule.newDate, pendingReschedule.preservesTime ? 'MMM dd, yyyy' : 'MMM dd, HH:mm')}
                                </p>
                            </div>
                        </div>
                    </div>
                    {#if pendingReschedule.preservesTime}
                        <div class="text-xs text-slate-400 text-center">
                            Time will remain: {format(new Date(oldRaw), 'HH:mm')}
                        </div>
                    {/if}
                </div>

                <div class="bg-green-900/30 border border-green-500/30 rounded-lg p-3">
                    <div class="flex items-start space-x-2">
                        <AlertTriangle class="w-5 h-5 text-green-400 flex-shrink-0 mt-0.5" />
                        <p class="text-sm text-green-200">
                            This will update the job's schedule. Any conflicts will be detected automatically.
                        </p>
                    </div>
                </div>
            </div>

            <Dialog.Footer class="flex justify-end space-x-3 pt-2">
                <Button variant="outline" onclick={cancelReschedule} disabled={isRescheduling} class="border-slate-500">
                    Cancel
                </Button>
                <Button onclick={confirmReschedule} disabled={isRescheduling} class="bg-gradient-to-r from-green-600 to-emerald-600">
                    {#if isRescheduling}
                        <RefreshCw class="w-4 h-4 mr-2 animate-spin" />
                        Rescheduling...
                    {:else}
                        <CheckCircle class="w-4 h-4 mr-2" />
                        Confirm Reschedule
                    {/if}
                </Button>
            </Dialog.Footer>
        {/if}
    </Dialog.Content>
</Dialog.Root>
