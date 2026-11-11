import { logger } from '$lib/utils/logger';
import { apiService } from '../services/apiService';
import { resetStuckScheduledJobs } from '../services/miscApiService';
import {
  cronPresets as cronPresetsList,
  timeZones as timeZonesList,
  validateCronExpression as cronValidate,
  describeCronExpression as cronDescribe,
  getNextRunTime as cronNextRun
} from '../services/cronExpressionService';
import type {
  ScheduledJob,
  ScheduledJobExecution,
  ScheduleTemplate,
  ScheduleConflict,
  ScheduleAnalytics,
  CreateScheduledJobRequest,
  UpdateScheduledJobRequest,
  ScheduleFilterRequest,
  ConflictResolutionRequest,
  ScheduleDashboardData,
  TemplateCreateRequest,
  TimelineEvent,
  SchedulingPreferences,
  SchedulingUpdate,
  JobStatusUpdate,
  ConflictNotification
} from '../types/scheduling';

// Import enums as values (not types)
import {
  JobStatus,
  JobPriority,
  ConflictSeverity
} from '../types/scheduling';

class SchedulingStore {
  // Core state
  jobs = $state<ScheduledJob[]>([]);
  executions = $state<ScheduledJobExecution[]>([]);
  templates = $state<ScheduleTemplate[]>([]);
  conflicts = $state<ScheduleConflict[]>([]);
  analytics = $state<ScheduleAnalytics | null>(null);
  dashboardData = $state<ScheduleDashboardData | null>(null);

  selectedJob = $state<ScheduledJob | null>(null);
  selectedTemplate = $state<ScheduleTemplate | null>(null);
  activeFilters = $state<ScheduleFilterRequest>({});

  viewMode = $state<'list' | 'timeline' | 'calendar'>('list');
  showConflictsOnly = $state(false);
  timelineRange = $state({ start: new Date(), end: new Date() });

  loading = $state({
    jobs: false,
    executions: false,
    templates: false,
    conflicts: false,
    analytics: false,
    dashboard: false,
    creating: false,
    updating: false,
    deleting: false,
    optimizing: false,
    resolving: false
  });

  errors = $state({
    jobs: null as string | null,
    executions: null as string | null,
    templates: null as string | null,
    conflicts: null as string | null,
    analytics: null as string | null,
    dashboard: null as string | null,
    operation: null as string | null
  });

  // User preferences
  preferences = $state<SchedulingPreferences>({
    defaultDuration: 60,
    defaultPriority: JobPriority.Normal,
    autoResolveConflicts: false,
    showConflictWarnings: true,
    enableDragDrop: true,
    timeZone: 'UTC',
    workingHours: {
      start: '09:00',
      end: '17:00',
      days: [1, 2, 3, 4, 5] // Monday to Friday
    },
    notifications: {
      onJobStart: true,
      onJobComplete: true,
      onJobFailure: true,
      onConflict: true
    }
  });

  recentUpdates = $state<SchedulingUpdate[]>([]);
  maxRecentUpdates = 50;

  // Cron expression presets + time zones — sourced from cronExpressionService
  cronPresets = cronPresetsList;
  timeZones = timeZonesList;


  async loadJobs(filters?: ScheduleFilterRequest) {
    this.loading.jobs = true;
    this.errors.jobs = null;

    try {
      const response = await apiService.getScheduledJobs(filters);
      if (response.success && response.data) {
        this.jobs = response.data.items ?? [];
        this.activeFilters = filters || {};
      } else {
        this.errors.jobs = response.error || 'Failed to load scheduled jobs';
      }
    } catch (error) {
      this.errors.jobs = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.jobs = false;
    }
  }

  async getJob(jobId: number) {
    try {
      const response = await apiService.getScheduledJob(jobId);
      if (response.success && response.data) {
        this.selectedJob = response.data;
        return { success: true, data: response.data };
      } else {
        return { success: false, error: response.error || 'Failed to get job' };
      }
    } catch (error) {
      return { success: false, error: error instanceof Error ? error.message : 'Unknown error' };
    }
  }

  async createJob(jobData: CreateScheduledJobRequest) {
    this.loading.creating = true;
    this.errors.operation = null;

    try {
      const response = await apiService.createScheduledJob(jobData);
      if (response.success) {
        await this.loadJobs(this.activeFilters);
        await this.loadDashboard();
        return { success: true, data: response.data };
      } else {
        this.errors.operation = response.error || 'Failed to create job';
        return { success: false, error: this.errors.operation };
      }
    } catch (error) {
      const errorMessage = error instanceof Error ? error.message : 'Unknown error';
      this.errors.operation = errorMessage;
      return { success: false, error: errorMessage };
    } finally {
      this.loading.creating = false;
    }
  }

  async updateJob(jobId: number, jobData: UpdateScheduledJobRequest) {
    this.loading.updating = true;
    this.errors.operation = null;

    try {
      const response = await apiService.updateScheduledJob(jobId, jobData);
      if (response.success) {
        await this.loadJobs(this.activeFilters);

        // Update selected job if it's the one being updated
        if (this.selectedJob && this.selectedJob.id === jobId) {
          await this.getJob(jobId);
        }

        return { success: true, data: response.data };
      } else {
        this.errors.operation = response.error || 'Failed to update job';
        return { success: false, error: this.errors.operation };
      }
    } catch (error) {
      const errorMessage = error instanceof Error ? error.message : 'Unknown error';
      this.errors.operation = errorMessage;
      return { success: false, error: errorMessage };
    } finally {
      this.loading.updating = false;
    }
  }

  async deleteJob(jobId: number) {
    this.loading.deleting = true;
    this.errors.operation = null;

    try {
      const response = await apiService.deleteScheduledJob(jobId);
      if (response.success) {
        this.jobs = this.jobs.filter(job => job.id !== jobId);

        // Clear selected job if it's the one being deleted
        if (this.selectedJob && this.selectedJob.id === jobId) {
          this.selectedJob = null;
        }

        await this.loadDashboard();
        return { success: true };
      } else {
        this.errors.operation = response.error || 'Failed to delete job';
        return { success: false, error: this.errors.operation };
      }
    } catch (error) {
      const errorMessage = error instanceof Error ? error.message : 'Unknown error';
      this.errors.operation = errorMessage;
      return { success: false, error: errorMessage };
    } finally {
      this.loading.deleting = false;
    }
  }



  async startJob(jobId: number) {
    return await apiService.startJob(jobId);
  }

  async pauseJob(jobId: number) {
    return await apiService.pauseJob(jobId);
  }

  async resumeJob(jobId: number) {
    return await apiService.resumeJob(jobId);
  }

  async cancelJob(jobId: number) {
    return await apiService.cancelJob(jobId);
  }

  async retryJob(jobId: number) {
    return await apiService.retryJob(jobId);
  }

  async executeJobNow(jobId: number) {
    return await apiService.executeJobNow(jobId);
  }

  async stopExecution(executionId: number, reason?: string) {
    const result = await apiService.stopJobExecution(executionId, reason);
    if (result.success) {
      await this.refreshJobs();
    }
    return result;
  }

  async clearStaleExecutions(jobId: number) {
    const result = await apiService.clearStaleExecutions(jobId);
    if (result.success) {
      await this.refreshJobs();
    }
    return result;
  }

  async resetAllStuckJobs(): Promise<{ success: boolean; resetCount?: number; message?: string; error?: string }> {
    try {
      const result = await resetStuckScheduledJobs();
      if (result.success) {
        await this.refreshJobs();
      }
      return result;
    } catch (error) {
      logger.error('Failed to reset stuck jobs:', error);
      return { success: false, error: 'Failed to reset stuck jobs' };
    }
  }


  async loadJobExecutions(jobId: number) {
    this.loading.executions = true;
    this.errors.executions = null;

    try {
      const response = await apiService.getJobExecutions(jobId);
      if (response.success && response.data) {
        this.executions = response.data.items ?? [];
      } else {
        this.errors.executions = response.error || 'Failed to load job executions';
      }
    } catch (error) {
      this.errors.executions = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.executions = false;
    }
  }

  async loadAllExecutions(limit?: number) {
    this.loading.executions = true;
    this.errors.executions = null;

    try {
      const response = await apiService.getJobExecutions();
      if (response.success && response.data) {
        this.executions = (response.data.items ?? [])
          .sort((a, b) => {
            const dateA = a.startedAt ? new Date(a.startedAt).getTime() : 0;
            const dateB = b.startedAt ? new Date(b.startedAt).getTime() : 0;
            return dateB - dateA;
          })
          .slice(0, limit || 100);
      } else {
        this.errors.executions = response.error || 'Failed to load executions';
      }
    } catch (error) {
      this.errors.executions = error instanceof Error ? error.message : 'Unknown error';
      logger.error('Failed to load all executions', error);
    } finally {
      this.loading.executions = false;
    }
  }


  async loadTemplates() {
    this.loading.templates = true;
    this.errors.templates = null;

    try {
      const response = await apiService.getScheduleTemplates();
      if (response.success && response.data) {
        this.templates = response.data;
      } else {
        this.errors.templates = response.error || 'Failed to load templates';
      }
    } catch (error) {
      this.errors.templates = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.templates = false;
    }
  }

  async createTemplate(templateData: TemplateCreateRequest) {
    // The server will fill in createdBy and timesUsed
    return await apiService.createScheduleTemplate(templateData as Omit<ScheduleTemplate, 'id' | 'createdAt' | 'createdDate' | 'modifiedDate'>);
  }

  async updateTemplate(templateId: number, templateData: Partial<ScheduleTemplate>) {
    return await apiService.updateScheduleTemplate(templateId, templateData);
  }

  async deleteTemplate(templateId: number) {
    return await apiService.deleteScheduleTemplate(templateId);
  }


  async loadConflicts() {
    this.loading.conflicts = true;
    this.errors.conflicts = null;

    try {
      const response = await apiService.getScheduleConflicts();
      if (response.success && response.data) {
        this.conflicts = response.data.items ?? [];
      } else {
        this.errors.conflicts = response.error || 'Failed to load conflicts';
      }
    } catch (error) {
      this.errors.conflicts = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.conflicts = false;
    }
  }

  async resolveConflict(request: ConflictResolutionRequest) {
    this.loading.resolving = true;
    this.errors.operation = null;

    try {
      const response = await apiService.resolveScheduleConflict(request.conflictId, request);
      if (response.success) {
        await this.loadConflicts();
        await this.loadJobs(this.activeFilters);
        return { success: true, data: response.data };
      } else {
        this.errors.operation = response.error || 'Failed to resolve conflict';
        return { success: false, error: this.errors.operation };
      }
    } catch (error) {
      const errorMessage = error instanceof Error ? error.message : 'Unknown error';
      this.errors.operation = errorMessage;
      return { success: false, error: errorMessage };
    } finally {
      this.loading.resolving = false;
    }
  }


  async loadAnalytics(startDate?: string, endDate?: string) {
    this.loading.analytics = true;
    this.errors.analytics = null;

    try {
      const response = await apiService.getScheduleAnalytics(startDate, endDate);
      if (response.success && response.data) {
        this.analytics = response.data;
      } else {
        this.errors.analytics = response.error || 'Failed to load analytics';
      }
    } catch (error) {
      this.errors.analytics = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.analytics = false;
    }
  }

  async loadDashboard() {
    this.loading.dashboard = true;
    this.errors.dashboard = null;

    try {
      const response = await apiService.getScheduleDashboard();
      if (response.success && response.data) {
        this.dashboardData = response.data;
      } else {
        this.errors.dashboard = response.error || 'Failed to load dashboard data';
      }
    } catch (error) {
      this.errors.dashboard = error instanceof Error ? error.message : 'Unknown error';
    } finally {
      this.loading.dashboard = false;
    }
  }


  async optimizeSchedule() {
    this.loading.optimizing = true;
    this.errors.operation = null;

    try {
      const response = await apiService.optimizeSchedule();
      if (response.success) {
        await this.loadJobs(this.activeFilters);
        await this.loadConflicts();
        return { success: true, data: response.data };
      } else {
        this.errors.operation = response.error || 'Failed to optimize schedule';
        return { success: false, error: this.errors.operation };
      }
    } catch (error) {
      const errorMessage = error instanceof Error ? error.message : 'Unknown error';
      this.errors.operation = errorMessage;
      return { success: false, error: errorMessage };
    } finally {
      this.loading.optimizing = false;
    }
  }


  handleRealtimeUpdate(update: SchedulingUpdate) {
    this.recentUpdates.unshift(update);
    if (this.recentUpdates.length > this.maxRecentUpdates) {
      this.recentUpdates = this.recentUpdates.slice(0, this.maxRecentUpdates);
    }

    switch (update.type) {
      case 'job_status_changed':
        this.handleJobStatusUpdate(update.data as JobStatusUpdate);
        break;
      case 'conflict_detected':
        this.handleConflictDetected(update.data as ConflictNotification);
        break;
      case 'conflict_resolved':
        this.refreshConflicts();
        break;
      case 'job_created':
      case 'job_updated':
      case 'job_deleted':
        this.refreshJobs();
        break;
    }
  }

  private handleJobStatusUpdate(statusUpdate: JobStatusUpdate) {
    const jobIndex = this.jobs.findIndex(job => job.id === statusUpdate.jobId);
    if (jobIndex !== -1) {
      // Create a new array to trigger Svelte 5 reactivity
      this.jobs = this.jobs.map((job, index) =>
        index === jobIndex
          ? {
              ...job,
              jobStatus: statusUpdate.newStatus,
              startedTime: statusUpdate.startTime ?? job.startedTime,
              completedTime: statusUpdate.endTime ?? job.completedTime,
              status: String(statusUpdate.newStatus)
            }
          : job
      );
    } else {
      // Job not found in store, refresh jobs list
      this.refreshJobs();
    }

    // Also refresh executions to keep execution history up to date
    this.refreshExecutions();
  }

  private async refreshExecutions() {
    if (!this.loading.executions) {
      await this.loadAllExecutions(50);
    }
  }

  private handleConflictDetected(_conflict: ConflictNotification) {
    this.refreshConflicts();
  }

  private async refreshJobs() {
    if (!this.loading.jobs) {
      await this.loadJobs(this.activeFilters);
    }
  }

  private async refreshConflicts() {
    if (!this.loading.conflicts) {
      await this.loadConflicts();
    }
  }


  async loadAll() {
    await Promise.all([
      this.loadJobs(),
      this.loadAllExecutions(50),
      this.loadTemplates(),
      this.loadConflicts(),
      this.loadAnalytics(),
      this.loadDashboard()
    ]);
  }


  // API returns enum values as strings due to JsonStringEnumConverter
  // This normalizes status to numeric value for comparisons
  private normalizeStatus(status: JobStatus | string | number): number {
    if (typeof status === 'number') return status;
    if (typeof status === 'string') {
      const statusMap: { [key: string]: number } = {
        'Draft': JobStatus.Draft, 'draft': JobStatus.Draft,
        'Pending': JobStatus.Pending, 'pending': JobStatus.Pending,
        'Scheduled': JobStatus.Scheduled, 'scheduled': JobStatus.Scheduled,
        'Running': JobStatus.Running, 'running': JobStatus.Running,
        'Completed': JobStatus.Completed, 'completed': JobStatus.Completed,
        'Failed': JobStatus.Failed, 'failed': JobStatus.Failed,
        'Cancelled': JobStatus.Cancelled, 'cancelled': JobStatus.Cancelled,
        'Paused': JobStatus.Paused, 'paused': JobStatus.Paused,
        'Retrying': JobStatus.Retrying, 'retrying': JobStatus.Retrying
      };
      return statusMap[status] ?? -1;
    }
    return -1;
  }

  private isStatus(jobStatus: JobStatus | string | number, ...statuses: JobStatus[]): boolean {
    const normalized = this.normalizeStatus(jobStatus);
    return statuses.includes(normalized);
  }


  // Active = actually running jobs ONLY (not scheduled)
  get activeJobs() {
    return this.jobs.filter(job => this.isStatus(job.jobStatus, JobStatus.Running));
  }

  // Scheduled = jobs that are scheduled but not yet running
  get scheduledJobs() {
    return this.jobs.filter(job => this.isStatus(job.jobStatus, JobStatus.Scheduled));
  }

  get completedJobs() {
    return this.jobs.filter(job => this.isStatus(job.jobStatus, JobStatus.Completed));
  }

  get failedJobs() {
    return this.jobs.filter(job => this.isStatus(job.jobStatus, JobStatus.Failed));
  }

  get pendingJobs() {
    return this.jobs.filter(job => this.isStatus(job.jobStatus, JobStatus.Pending));
  }

  get unresolvedConflicts() {
    return this.conflicts.filter(conflict => !conflict.isResolved);
  }

  get criticalConflicts() {
    return this.conflicts.filter(conflict => conflict.severity === ConflictSeverity.Critical && !conflict.isResolved);
  }

  get upcomingJobs() {
    const now = new Date();
    return this.jobs
      .filter(job => job.scheduledTime && new Date(job.scheduledTime) > now)
      .sort((a, b) => new Date(a.scheduledTime).getTime() - new Date(b.scheduledTime).getTime())
      .slice(0, 10);
  }

  get overdueJobs() {
    return this.jobs.filter(job => job.isOverdue);
  }

  get runningJobs() {
    return this.jobs.filter(job => this.isStatus(job.jobStatus, JobStatus.Running));
  }

  getJobNameById(jobId: number): string {
    const job = this.jobs.find(j => j.id === jobId);
    return job?.jobName || `Job #${jobId}`;
  }


  // Returns the effective scheduled date for a job (next run if recurring,
  // otherwise the explicit scheduledTime/startTime).
  getJobScheduledDate(job: ScheduledJob): Date | null {
    // Prefer the explicit nextScheduledTime when present (server-computed)
    if (job.nextScheduledTime) {
      const d = new Date(job.nextScheduledTime);
      if (!isNaN(d.getTime())) return d;
    }
    if (job.isRecurring && job.cronExpression) {
      const next = this.getNextRunTime(job.cronExpression);
      if (next) return next;
    }
    const raw = job.scheduledTime || job.startTime;
    if (!raw) return null;
    const d = new Date(raw);
    return isNaN(d.getTime()) ? null : d;
  }

  getJobsForDay(date: Date): ScheduledJob[] {
    const targetY = date.getFullYear();
    const targetM = date.getMonth();
    const targetD = date.getDate();
    return this.jobs.filter(job => {
      const d = this.getJobScheduledDate(job);
      if (!d) return false;
      return d.getFullYear() === targetY && d.getMonth() === targetM && d.getDate() === targetD;
    });
  }

  getJobsForWeek(weekStart: Date): ScheduledJob[] {
    const start = new Date(weekStart);
    start.setHours(0, 0, 0, 0);
    const end = new Date(start);
    end.setDate(end.getDate() + 7);
    return this.jobs.filter(job => {
      const d = this.getJobScheduledDate(job);
      if (!d) return false;
      return d >= start && d < end;
    });
  }

  get executionsWithJobNames() {
    return this.executions.map(exec => ({
      ...exec,
      jobName: this.getJobNameById(exec.scheduledJobId)
    }));
  }

  get runningExecutions() {
    return this.executions.filter(exec => this.isStatus(exec.status, JobStatus.Running));
  }

  get jobsGroupedByStatus() {
    const grouped: { [key in JobStatus]?: ScheduledJob[] } = {};
    this.jobs.forEach(job => {
      const normalizedStatus = this.normalizeStatus(job.jobStatus) as JobStatus;
      if (!grouped[normalizedStatus]) {
        grouped[normalizedStatus] = [];
      }
      grouped[normalizedStatus]!.push(job);
    });
    return grouped;
  }

  get jobsGroupedByPriority() {
    const grouped: { [key in JobPriority]?: ScheduledJob[] } = {};
    this.jobs.forEach(job => {
      if (!grouped[job.priority]) {
        grouped[job.priority] = [];
      }
      grouped[job.priority]!.push(job);
    });
    return grouped;
  }

  get timelineEvents(): TimelineEvent[] {
    return this.jobs.map(job => ({
      id: job.id,
      title: job.jobName,
      start: new Date(job.scheduledTime),
      end: job.endTime ? new Date(job.endTime) : new Date(job.scheduledTime),
      jobId: job.id,
      status: job.jobStatus,
      priority: job.priority,
      scraperName: job.scraperName,
      conflicts: this.conflicts.filter(c => c.primaryJobId === job.id || c.conflictingJobId === job.id).map(c => c.id),
      canMove: this.isStatus(job.jobStatus, JobStatus.Pending, JobStatus.Scheduled),
      canResize: this.isStatus(job.jobStatus, JobStatus.Pending, JobStatus.Scheduled),
      backgroundColor: this.getJobStatusColor(job.jobStatus),
      textColor: '#ffffff'
    }));
  }


  private getJobStatusColor(status: JobStatus | string | number): string {
    const normalized = this.normalizeStatus(status);
    switch (normalized) {
      case JobStatus.Running: return '#3b82f6';
      case JobStatus.Completed: return '#10b981';
      case JobStatus.Failed: return '#ef4444';
      case JobStatus.Cancelled: return '#6b7280';
      case JobStatus.Paused: return '#f59e0b';
      case JobStatus.Pending: return '#8b5cf6';
      case JobStatus.Scheduled: return '#06b6d4';
      default: return '#6b7280';
    }
  }

  // Cron utilities — delegated to cronExpressionService (pure, no state)
  validateCronExpression(expression: string): boolean {
    return cronValidate(expression);
  }

  describeCronExpression(expression: string): string {
    return cronDescribe(expression);
  }

  getNextRunTime(cronExpression: string, timeZone: string = 'UTC'): Date | null {
    return cronNextRun(cronExpression, timeZone);
  }


  applyFilters(filters: ScheduleFilterRequest) {
    this.activeFilters = { ...filters };
    this.loadJobs(filters);
  }

  clearFilters() {
    this.activeFilters = {};
    this.loadJobs();
  }

  setViewMode(mode: 'list' | 'timeline' | 'calendar') {
    this.viewMode = mode;
  }

  setTimelineRange(start: Date, end: Date) {
    this.timelineRange = { start, end };
  }

  updatePreferences(preferences: Partial<SchedulingPreferences>) {
    this.preferences = { ...this.preferences, ...preferences };
  }

  clearErrors() {
    Object.keys(this.errors).forEach(key => {
      this.errors[key as keyof typeof this.errors] = null;
    });
  }

  reset() {
    this.jobs = [];
    this.executions = [];
    this.templates = [];
    this.conflicts = [];
    this.analytics = null;
    this.dashboardData = null;
    this.selectedJob = null;
    this.selectedTemplate = null;
    this.activeFilters = {};
    this.recentUpdates = [];
    this.clearErrors();
  }
}

export const schedulingStore = new SchedulingStore();
