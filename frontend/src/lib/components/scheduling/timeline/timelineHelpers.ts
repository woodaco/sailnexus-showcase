import { addDays, addHours, differenceInHours, endOfDay, format, startOfDay, subDays } from 'date-fns';
import type { JobStatus, ScheduledJob } from '$lib/types/scheduling';

export type ViewMode = 'hour' | 'day' | 'week' | 'month';

export interface ResourceLane {
    id: number | undefined;
    name: string;
    jobs: ScheduledJob[];
}

export interface ConflictHighlight {
    id: number;
    startTime: Date;
    endTime: Date;
    severity: unknown;
    message: string;
    jobs: number[];
}

export interface JobPosition {
    left: number;
    width: number;
    top: number;
    height: number;
}

export function getViewStart(date: Date, mode: ViewMode): Date {
    switch (mode) {
        case 'hour':
            return startOfDay(date);
        case 'day':
            return startOfDay(subDays(date, 3));
        case 'week':
            return startOfDay(subDays(date, 14));
        case 'month': {
            const monthStart = new Date(date);
            monthStart.setMonth(monthStart.getMonth() - 6);
            return startOfDay(monthStart);
        }
        default:
            return startOfDay(date);
    }
}

export function getViewEnd(date: Date, mode: ViewMode): Date {
    switch (mode) {
        case 'hour':
            return endOfDay(date);
        case 'day':
            return endOfDay(addDays(date, 3));
        case 'week':
            return endOfDay(addDays(date, 14));
        case 'month': {
            const monthEnd = new Date(date);
            monthEnd.setMonth(monthEnd.getMonth() + 6);
            return endOfDay(monthEnd);
        }
        default:
            return endOfDay(date);
    }
}

export function navigateTime(currentDate: Date, mode: ViewMode, direction: 'prev' | 'next'): Date {
    switch (mode) {
        case 'hour':
            return direction === 'next' ? addDays(currentDate, 1) : subDays(currentDate, 1);
        case 'day':
            return direction === 'next' ? addDays(currentDate, 7) : subDays(currentDate, 7);
        case 'week':
            return direction === 'next' ? addDays(currentDate, 28) : subDays(currentDate, 28);
        case 'month': {
            const newDate = new Date(currentDate);
            newDate.setMonth(newDate.getMonth() + (direction === 'next' ? 12 : -12));
            return newDate;
        }
        default:
            return currentDate;
    }
}

export function getStatusColor(status: JobStatus): string {
    switch (status) {
        case 0:
            return 'bg-slate-600';
        case 1:
            return 'bg-yellow-600';
        case 2:
            return 'bg-blue-600';
        case 3:
            return 'bg-green-600';
        case 4:
            return 'bg-emerald-600';
        case 5:
            return 'bg-red-600';
        case 6:
            return 'bg-gray-600';
        case 7:
            return 'bg-orange-600';
        case 8:
            return 'bg-purple-600';
        default:
            return 'bg-cyan-600';
    }
}

export function getStatusText(status: JobStatus): string {
    const statusMap: Record<number, string> = {
        0: 'Draft',
        1: 'Pending',
        2: 'Scheduled',
        3: 'Running',
        4: 'Completed',
        5: 'Failed',
        6: 'Cancelled',
        7: 'Paused',
        8: 'Retrying'
    };
    return statusMap[status as number] ?? 'Unknown';
}

export function getTimeLabel(time: Date, mode: ViewMode): string {
    switch (mode) {
        case 'hour':
            return format(time, 'HH:mm');
        case 'day':
        case 'week':
            return format(time, 'MMM dd');
        case 'month':
            return format(time, 'MMM yyyy');
        default:
            return format(time, 'MMM dd');
    }
}

export function getJobPosition(
    job: ScheduledJob,
    currentDate: Date,
    viewMode: ViewMode,
    resourceLanes: ResourceLane[]
): JobPosition {
    const jobStart = new Date(job.scheduledTime);
    const jobEnd = job.endTime
        ? new Date(job.endTime)
        : addHours(jobStart, job.estimatedDurationMinutes ? job.estimatedDurationMinutes / 60 : 1);

    const viewStart = getViewStart(currentDate, viewMode);
    const viewEnd = getViewEnd(currentDate, viewMode);

    const totalViewTime = differenceInHours(viewEnd, viewStart);
    const jobStartOffset = differenceInHours(jobStart, viewStart);
    const jobDuration = differenceInHours(jobEnd, jobStart);

    const left = Math.max(0, (jobStartOffset / totalViewTime) * 100);
    const width = Math.min(100 - left, (jobDuration / totalViewTime) * 100);

    const laneIndex = resourceLanes.findIndex((lane) => lane.name === job.scraperName);
    const laneHeight = 80;
    const top = laneIndex * laneHeight + 10;
    const height = 60;

    return { left, width, top, height };
}

export function buildResourceLanes(jobs: ScheduledJob[]): ResourceLane[] {
    const scraperMap = new Map<string, ResourceLane>();

    jobs.forEach((job) => {
        if (!scraperMap.has(job.scraperName)) {
            scraperMap.set(job.scraperName, {
                id: job.scraperConfigurationId,
                name: job.scraperName,
                jobs: []
            });
        }
        const lane = scraperMap.get(job.scraperName);
        if (lane) lane.jobs.push(job);
    });

    return Array.from(scraperMap.values());
}
