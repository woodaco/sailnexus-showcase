import { JobStatus, JobPriority, ConflictSeverity } from '$lib/types/scheduling';
import type {
  ScheduledJob,
  ScheduledJobExecution,
  ScheduleTemplate,
  ScheduleConflict,
  ScheduleAnalytics,
  ScheduleDashboardData,
  CreateScheduledJobRequest,
  UpdateScheduledJobRequest,
  ConflictResolutionRequest,
  ConflictResolutionMethod,
  SchedulingUpdate
} from '$lib/types/scheduling';

// Mock dependencies before importing the store
vi.mock('$lib/services/apiService', () => ({
  apiService: {
    getScheduledJobs: vi.fn(),
    getScheduledJob: vi.fn(),
    createScheduledJob: vi.fn(),
    updateScheduledJob: vi.fn(),
    deleteScheduledJob: vi.fn(),
    getJobExecutions: vi.fn(),
    getScheduleTemplates: vi.fn(),
    createScheduleTemplate: vi.fn(),
    updateScheduleTemplate: vi.fn(),
    deleteScheduleTemplate: vi.fn(),
    getScheduleConflicts: vi.fn(),
    resolveScheduleConflict: vi.fn(),
    getScheduleAnalytics: vi.fn(),
    getScheduleDashboard: vi.fn(),
    optimizeSchedule: vi.fn(),
    startJob: vi.fn(),
    pauseJob: vi.fn(),
    resumeJob: vi.fn(),
    cancelJob: vi.fn(),
    retryJob: vi.fn(),
    executeJobNow: vi.fn(),
    stopJobExecution: vi.fn(),
    clearStaleExecutions: vi.fn(),
    registerTokenRefreshHandler: vi.fn()
  }
}));

vi.mock('$lib/utils/logger', () => ({
  logger: {
    scoped: () => ({ info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn() }),
    info: vi.fn(),
    warn: vi.fn(),
    error: vi.fn(),
    debug: vi.fn(),
    log: vi.fn()
  }
}));

import { schedulingStore } from '../schedulingStore.svelte';
import { apiService } from '$lib/services/apiService';

// Test helpers

function makeJob(overrides: Partial<ScheduledJob> = {}): ScheduledJob {
  return {
    id: 1,
    jobName: 'Test Job',
    scraperName: 'TestScraper',
    startTime: '2025-01-01T00:00:00Z',
    endTime: '2025-01-01T01:00:00Z',
    status: 'Scheduled',
    jobType: 0,
    isSystemJob: false,
    jobStatus: JobStatus.Scheduled,
    priority: JobPriority.Normal,
    scheduledTime: '2025-01-01T00:00:00Z',
    isRecurring: false,
    recurrenceType: 0,
    maxRetries: 3,
    retryCount: 0,
    retryDelayMinutes: 5,
    totalExecutions: 0,
    totalSuccessfulExecutions: 0,
    totalFailedExecutions: 0,
    successRate: 0,
    successCount: 0,
    failureCount: 0,
    createdAt: '2025-01-01T00:00:00Z',
    createdDate: '2025-01-01',
    lastModifiedDate: '2025-01-01',
    isOverdue: false,
    canBeRetried: true,
    ...overrides
  } as ScheduledJob;
}

function makeExecution(overrides: Partial<ScheduledJobExecution> = {}): ScheduledJobExecution {
  return {
    id: 1,
    scheduledJobId: 1,
    startedAt: '2025-01-01T00:00:00Z',
    status: JobStatus.Completed,
    startTime: '2025-01-01T00:00:00Z',
    createdAt: '2025-01-01T00:00:00Z',
    createdDate: '2025-01-01',
    ...overrides
  } as ScheduledJobExecution;
}

// Tests

describe('schedulingStore', () => {
  beforeEach(() => {
    schedulingStore.reset();

    // Re-setup mocks since mockReset clears them
    vi.mocked(apiService.getScheduledJobs).mockResolvedValue({ success: true, data: { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 } });
    vi.mocked(apiService.getScheduleDashboard).mockResolvedValue({ success: true, data: null as unknown as ScheduleDashboardData });
    vi.mocked(apiService.getScheduleConflicts).mockResolvedValue({ success: true, data: { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 } });
    vi.mocked(apiService.getScheduleTemplates).mockResolvedValue({ success: true, data: [] });
    vi.mocked(apiService.getScheduleAnalytics).mockResolvedValue({ success: true, data: null as unknown as ScheduleAnalytics });
    vi.mocked(apiService.getJobExecutions).mockResolvedValue({ success: true, data: { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 } });
  });

  // INITIAL STATE
  describe('initial state', () => {
    it('has empty jobs array', () => {
      expect(schedulingStore.jobs).toEqual([]);
    });

    it('has empty executions array', () => {
      expect(schedulingStore.executions).toEqual([]);
    });

    it('has empty templates array', () => {
      expect(schedulingStore.templates).toEqual([]);
    });

    it('has empty conflicts array', () => {
      expect(schedulingStore.conflicts).toEqual([]);
    });

    it('has null analytics', () => {
      expect(schedulingStore.analytics).toBeNull();
    });

    it('has null dashboardData', () => {
      expect(schedulingStore.dashboardData).toBeNull();
    });

    it('has viewMode set to list', () => {
      expect(schedulingStore.viewMode).toBe('list');
    });

    it('has loading states all false', () => {
      expect(schedulingStore.loading.jobs).toBe(false);
      expect(schedulingStore.loading.creating).toBe(false);
      expect(schedulingStore.loading.updating).toBe(false);
      expect(schedulingStore.loading.deleting).toBe(false);
    });

    it('has error states all null', () => {
      expect(schedulingStore.errors.jobs).toBeNull();
      expect(schedulingStore.errors.operation).toBeNull();
    });
  });

  // loadJobs
  describe('loadJobs', () => {
    it('sets jobs when API returns success', async () => {
      const jobs = [makeJob({ id: 1 }), makeJob({ id: 2, jobName: 'Job 2' })];
      vi.mocked(apiService.getScheduledJobs).mockResolvedValue({ success: true, data: { items: jobs, totalCount: jobs.length, page: 1, pageSize: 20, totalPages: 1 } });

      await schedulingStore.loadJobs();

      expect(schedulingStore.jobs).toEqual(jobs);
      expect(schedulingStore.errors.jobs).toBeNull();
    });

    it('sets loading.jobs to true during load and false after', async () => {
      let resolvePromise: (v: unknown) => void;
      const promise = new Promise(r => { resolvePromise = r; });
      vi.mocked(apiService.getScheduledJobs).mockReturnValue(promise as never);

      const loadPromise = schedulingStore.loadJobs();
      expect(schedulingStore.loading.jobs).toBe(true);

      resolvePromise!({ success: true, data: [] });
      await loadPromise;
      expect(schedulingStore.loading.jobs).toBe(false);
    });

    it('sets error when API returns failure', async () => {
      vi.mocked(apiService.getScheduledJobs).mockResolvedValue({ success: false, error: 'Server error' });

      await schedulingStore.loadJobs();

      expect(schedulingStore.errors.jobs).toBe('Server error');
      expect(schedulingStore.jobs).toEqual([]);
    });

    it('sets error when API throws an exception', async () => {
      vi.mocked(apiService.getScheduledJobs).mockRejectedValue(new Error('Network failure'));

      await schedulingStore.loadJobs();

      expect(schedulingStore.errors.jobs).toBe('Network failure');
    });

    it('passes filters to the API call', async () => {
      const filters = { searchTerm: 'boat' };
      vi.mocked(apiService.getScheduledJobs).mockResolvedValue({ success: true, data: { items: [], totalCount: 0, page: 1, pageSize: 20, totalPages: 0 } });

      await schedulingStore.loadJobs(filters);

      expect(apiService.getScheduledJobs).toHaveBeenCalledWith(filters);
      expect(schedulingStore.activeFilters).toEqual(filters);
    });

    it('uses default error message when API returns no error string', async () => {
      vi.mocked(apiService.getScheduledJobs).mockResolvedValue({ success: false });

      await schedulingStore.loadJobs();

      expect(schedulingStore.errors.jobs).toBe('Failed to load scheduled jobs');
    });
  });

  // createJob
  describe('createJob', () => {
    it('returns success and reloads jobs and dashboard on success', async () => {
      const newJob = makeJob({ id: 10, jobName: 'New Job' });
      vi.mocked(apiService.createScheduledJob).mockResolvedValue({ success: true, data: newJob });

      const result = await schedulingStore.createJob({ jobName: 'New Job', scheduledTime: '2025-01-01T00:00:00Z' } as CreateScheduledJobRequest);

      expect(result.success).toBe(true);
      expect(result.data).toEqual(newJob);
      expect(apiService.getScheduledJobs).toHaveBeenCalled();
      expect(apiService.getScheduleDashboard).toHaveBeenCalled();
    });

    it('sets loading.creating during operation', async () => {
      let resolvePromise: (v: unknown) => void;
      const promise = new Promise(r => { resolvePromise = r; });
      vi.mocked(apiService.createScheduledJob).mockReturnValue(promise as never);

      const createPromise = schedulingStore.createJob({ jobName: 'Job', scheduledTime: '2025-01-01T00:00:00Z' } as CreateScheduledJobRequest);
      expect(schedulingStore.loading.creating).toBe(true);

      resolvePromise!({ success: true, data: makeJob() });
      await createPromise;
      expect(schedulingStore.loading.creating).toBe(false);
    });

    it('returns error on API failure', async () => {
      vi.mocked(apiService.createScheduledJob).mockResolvedValue({ success: false, error: 'Validation failed' });

      const result = await schedulingStore.createJob({ jobName: 'Job', scheduledTime: '2025-01-01T00:00:00Z' } as CreateScheduledJobRequest);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Validation failed');
      expect(schedulingStore.errors.operation).toBe('Validation failed');
    });

    it('handles thrown exceptions', async () => {
      vi.mocked(apiService.createScheduledJob).mockRejectedValue(new Error('Timeout'));

      const result = await schedulingStore.createJob({ jobName: 'Job', scheduledTime: '2025-01-01T00:00:00Z' } as CreateScheduledJobRequest);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Timeout');
      expect(schedulingStore.errors.operation).toBe('Timeout');
    });
  });

  // updateJob
  describe('updateJob', () => {
    it('returns success and reloads jobs', async () => {
      const updatedJob = makeJob({ id: 1, jobName: 'Updated' });
      vi.mocked(apiService.updateScheduledJob).mockResolvedValue({ success: true, data: updatedJob });

      const result = await schedulingStore.updateJob(1, { jobName: 'Updated', scheduledTime: '2025-01-01T00:00:00Z' } as UpdateScheduledJobRequest);

      expect(result.success).toBe(true);
      expect(apiService.getScheduledJobs).toHaveBeenCalled();
    });

    it('refreshes the selected job when it is the one being updated', async () => {
      schedulingStore.selectedJob = makeJob({ id: 5 });
      vi.mocked(apiService.updateScheduledJob).mockResolvedValue({ success: true, data: makeJob({ id: 5 }) });
      vi.mocked(apiService.getScheduledJob).mockResolvedValue({ success: true, data: makeJob({ id: 5, jobName: 'Refreshed' }) });

      await schedulingStore.updateJob(5, { jobName: 'Updated', scheduledTime: '2025-01-01T00:00:00Z' } as UpdateScheduledJobRequest);

      expect(apiService.getScheduledJob).toHaveBeenCalledWith(5);
    });

    it('sets loading.updating during operation', async () => {
      let resolvePromise: (v: unknown) => void;
      const promise = new Promise(r => { resolvePromise = r; });
      vi.mocked(apiService.updateScheduledJob).mockReturnValue(promise as never);

      const updatePromise = schedulingStore.updateJob(1, { jobName: 'U', scheduledTime: '2025-01-01T00:00:00Z' } as UpdateScheduledJobRequest);
      expect(schedulingStore.loading.updating).toBe(true);

      resolvePromise!({ success: true, data: makeJob() });
      await updatePromise;
      expect(schedulingStore.loading.updating).toBe(false);
    });

    it('returns error on failure', async () => {
      vi.mocked(apiService.updateScheduledJob).mockResolvedValue({ success: false, error: 'Not found' });

      const result = await schedulingStore.updateJob(1, { jobName: 'U', scheduledTime: '2025-01-01T00:00:00Z' } as UpdateScheduledJobRequest);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Not found');
    });

    it('handles thrown exceptions', async () => {
      vi.mocked(apiService.updateScheduledJob).mockRejectedValue(new Error('Server down'));

      const result = await schedulingStore.updateJob(1, { jobName: 'U', scheduledTime: '2025-01-01T00:00:00Z' } as UpdateScheduledJobRequest);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Server down');
    });
  });

  // deleteJob
  describe('deleteJob', () => {
    it('removes the job from local state on success', async () => {
      schedulingStore.jobs = [makeJob({ id: 1 }), makeJob({ id: 2 })];
      vi.mocked(apiService.deleteScheduledJob).mockResolvedValue({ success: true, data: 'ok' });

      const result = await schedulingStore.deleteJob(1);

      expect(result.success).toBe(true);
      expect(schedulingStore.jobs).toHaveLength(1);
      expect(schedulingStore.jobs[0].id).toBe(2);
    });

    it('clears selectedJob when the deleted job is selected', async () => {
      schedulingStore.selectedJob = makeJob({ id: 3 });
      schedulingStore.jobs = [makeJob({ id: 3 })];
      vi.mocked(apiService.deleteScheduledJob).mockResolvedValue({ success: true, data: 'ok' });

      await schedulingStore.deleteJob(3);

      expect(schedulingStore.selectedJob).toBeNull();
    });

    it('reloads dashboard on success', async () => {
      schedulingStore.jobs = [makeJob({ id: 1 })];
      vi.mocked(apiService.deleteScheduledJob).mockResolvedValue({ success: true, data: 'ok' });

      await schedulingStore.deleteJob(1);

      expect(apiService.getScheduleDashboard).toHaveBeenCalled();
    });

    it('sets loading.deleting during operation', async () => {
      let resolvePromise: (v: unknown) => void;
      const promise = new Promise(r => { resolvePromise = r; });
      vi.mocked(apiService.deleteScheduledJob).mockReturnValue(promise as never);

      schedulingStore.jobs = [makeJob({ id: 1 })];
      const deletePromise = schedulingStore.deleteJob(1);
      expect(schedulingStore.loading.deleting).toBe(true);

      resolvePromise!({ success: true, data: 'ok' });
      await deletePromise;
      expect(schedulingStore.loading.deleting).toBe(false);
    });

    it('returns error on failure', async () => {
      vi.mocked(apiService.deleteScheduledJob).mockResolvedValue({ success: false, error: 'Forbidden' });

      const result = await schedulingStore.deleteJob(1);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Forbidden');
    });
  });

  // loadJobExecutions / loadAllExecutions
  describe('loadJobExecutions', () => {
    it('sets executions when API succeeds', async () => {
      const execs = [makeExecution({ id: 1 }), makeExecution({ id: 2 })];
      vi.mocked(apiService.getJobExecutions).mockResolvedValue({ success: true, data: { items: execs, totalCount: execs.length, page: 1, pageSize: 20, totalPages: 1 } });

      await schedulingStore.loadJobExecutions(1);

      expect(schedulingStore.executions).toEqual(execs);
      expect(schedulingStore.errors.executions).toBeNull();
    });

    it('sets error when API fails', async () => {
      vi.mocked(apiService.getJobExecutions).mockResolvedValue({ success: false, error: 'Bad request' });

      await schedulingStore.loadJobExecutions(1);

      expect(schedulingStore.errors.executions).toBe('Bad request');
    });

    it('handles exceptions', async () => {
      vi.mocked(apiService.getJobExecutions).mockRejectedValue(new Error('Oops'));

      await schedulingStore.loadJobExecutions(1);

      expect(schedulingStore.errors.executions).toBe('Oops');
    });

    it('sets loading.executions during load', async () => {
      let resolvePromise: (v: unknown) => void;
      const promise = new Promise(r => { resolvePromise = r; });
      vi.mocked(apiService.getJobExecutions).mockReturnValue(promise as never);

      const loadPromise = schedulingStore.loadJobExecutions(1);
      expect(schedulingStore.loading.executions).toBe(true);

      resolvePromise!({ success: true, data: [] });
      await loadPromise;
      expect(schedulingStore.loading.executions).toBe(false);
    });
  });

  // loadTemplates
  describe('loadTemplates', () => {
    it('sets templates when API succeeds', async () => {
      const templates = [{ id: 1, name: 'T1' }] as ScheduleTemplate[];
      vi.mocked(apiService.getScheduleTemplates).mockResolvedValue({ success: true, data: templates });

      await schedulingStore.loadTemplates();

      expect(schedulingStore.templates).toEqual(templates);
    });

    it('sets error when API fails', async () => {
      vi.mocked(apiService.getScheduleTemplates).mockResolvedValue({ success: false, error: 'Template error' });

      await schedulingStore.loadTemplates();

      expect(schedulingStore.errors.templates).toBe('Template error');
    });

    it('handles exceptions', async () => {
      vi.mocked(apiService.getScheduleTemplates).mockRejectedValue(new Error('Net fail'));

      await schedulingStore.loadTemplates();

      expect(schedulingStore.errors.templates).toBe('Net fail');
    });
  });

  // loadConflicts
  describe('loadConflicts', () => {
    it('sets conflicts when API succeeds', async () => {
      const conflicts = [{ id: 1, isResolved: false }] as ScheduleConflict[];
      vi.mocked(apiService.getScheduleConflicts).mockResolvedValue({ success: true, data: { items: conflicts, totalCount: conflicts.length, page: 1, pageSize: 20, totalPages: 1 } });

      await schedulingStore.loadConflicts();

      expect(schedulingStore.conflicts).toEqual(conflicts);
    });

    it('sets error when API fails', async () => {
      vi.mocked(apiService.getScheduleConflicts).mockResolvedValue({ success: false, error: 'Conflict error' });

      await schedulingStore.loadConflicts();

      expect(schedulingStore.errors.conflicts).toBe('Conflict error');
    });

    it('handles exceptions', async () => {
      vi.mocked(apiService.getScheduleConflicts).mockRejectedValue(new Error('Exception'));

      await schedulingStore.loadConflicts();

      expect(schedulingStore.errors.conflicts).toBe('Exception');
    });
  });

  // loadAnalytics
  describe('loadAnalytics', () => {
    it('sets analytics when API succeeds', async () => {
      const analytics = { id: 1, totalJobs: 10 } as ScheduleAnalytics;
      vi.mocked(apiService.getScheduleAnalytics).mockResolvedValue({ success: true, data: analytics });

      await schedulingStore.loadAnalytics();

      expect(schedulingStore.analytics).toEqual(analytics);
    });

    it('passes date range to API', async () => {
      vi.mocked(apiService.getScheduleAnalytics).mockResolvedValue({ success: true, data: {} as ScheduleAnalytics });

      await schedulingStore.loadAnalytics('2025-01-01', '2025-01-31');

      expect(apiService.getScheduleAnalytics).toHaveBeenCalledWith('2025-01-01', '2025-01-31');
    });

    it('sets error when API fails', async () => {
      vi.mocked(apiService.getScheduleAnalytics).mockResolvedValue({ success: false, error: 'Analytics fail' });

      await schedulingStore.loadAnalytics();

      expect(schedulingStore.errors.analytics).toBe('Analytics fail');
    });
  });

  // loadDashboard
  describe('loadDashboard', () => {
    it('sets dashboardData when API succeeds', async () => {
      const dashboard = { summary: { totalJobs: 5 } } as unknown as ScheduleDashboardData;
      vi.mocked(apiService.getScheduleDashboard).mockResolvedValue({ success: true, data: dashboard });

      await schedulingStore.loadDashboard();

      expect(schedulingStore.dashboardData).toEqual(dashboard);
    });

    it('sets error when API fails', async () => {
      vi.mocked(apiService.getScheduleDashboard).mockResolvedValue({ success: false, error: 'Dashboard fail' });

      await schedulingStore.loadDashboard();

      expect(schedulingStore.errors.dashboard).toBe('Dashboard fail');
    });

    it('handles exceptions', async () => {
      vi.mocked(apiService.getScheduleDashboard).mockRejectedValue(new Error('Oops'));

      await schedulingStore.loadDashboard();

      expect(schedulingStore.errors.dashboard).toBe('Oops');
    });
  });

  // resolveConflict
  describe('resolveConflict', () => {
    it('returns success and reloads conflicts and jobs', async () => {
      vi.mocked(apiService.resolveScheduleConflict).mockResolvedValue({ success: true, data: {} as never });

      const request = { conflictId: 1, resolutionMethod: 1 as ConflictResolutionMethod } as ConflictResolutionRequest;
      const result = await schedulingStore.resolveConflict(request);

      expect(result.success).toBe(true);
      expect(apiService.getScheduleConflicts).toHaveBeenCalled();
      expect(apiService.getScheduledJobs).toHaveBeenCalled();
    });

    it('sets loading.resolving during resolution', async () => {
      let resolvePromise: (v: unknown) => void;
      const promise = new Promise(r => { resolvePromise = r; });
      vi.mocked(apiService.resolveScheduleConflict).mockReturnValue(promise as never);

      const request = { conflictId: 1, resolutionMethod: 1 as ConflictResolutionMethod } as ConflictResolutionRequest;
      const resolveP = schedulingStore.resolveConflict(request);
      expect(schedulingStore.loading.resolving).toBe(true);

      resolvePromise!({ success: true, data: {} });
      await resolveP;
      expect(schedulingStore.loading.resolving).toBe(false);
    });

    it('returns error on failure', async () => {
      vi.mocked(apiService.resolveScheduleConflict).mockResolvedValue({ success: false, error: 'Cannot resolve' });

      const result = await schedulingStore.resolveConflict({ conflictId: 1, resolutionMethod: 1 as ConflictResolutionMethod } as ConflictResolutionRequest);

      expect(result.success).toBe(false);
      expect(result.error).toBe('Cannot resolve');
    });
  });

  // optimizeSchedule
  describe('optimizeSchedule', () => {
    it('returns success and reloads jobs and conflicts', async () => {
      vi.mocked(apiService.optimizeSchedule).mockResolvedValue({ success: true, data: {} as never });

      const result = await schedulingStore.optimizeSchedule();

      expect(result.success).toBe(true);
      expect(apiService.getScheduledJobs).toHaveBeenCalled();
      expect(apiService.getScheduleConflicts).toHaveBeenCalled();
    });

    it('sets loading.optimizing during optimization', async () => {
      let resolvePromise: (v: unknown) => void;
      const promise = new Promise(r => { resolvePromise = r; });
      vi.mocked(apiService.optimizeSchedule).mockReturnValue(promise as never);

      const optimizeP = schedulingStore.optimizeSchedule();
      expect(schedulingStore.loading.optimizing).toBe(true);

      resolvePromise!({ success: true, data: {} });
      await optimizeP;
      expect(schedulingStore.loading.optimizing).toBe(false);
    });

    it('returns error on failure', async () => {
      vi.mocked(apiService.optimizeSchedule).mockResolvedValue({ success: false, error: 'Optimize failed' });

      const result = await schedulingStore.optimizeSchedule();

      expect(result.success).toBe(false);
      expect(result.error).toBe('Optimize failed');
    });

    it('handles exceptions', async () => {
      vi.mocked(apiService.optimizeSchedule).mockRejectedValue(new Error('Kaboom'));

      const result = await schedulingStore.optimizeSchedule();

      expect(result.success).toBe(false);
      expect(result.error).toBe('Kaboom');
    });
  });

  // View mode switching
  describe('view mode', () => {
    it('defaults to list', () => {
      expect(schedulingStore.viewMode).toBe('list');
    });

    it('setViewMode changes to timeline', () => {
      schedulingStore.setViewMode('timeline');
      expect(schedulingStore.viewMode).toBe('timeline');
    });

    it('setViewMode changes to calendar', () => {
      schedulingStore.setViewMode('calendar');
      expect(schedulingStore.viewMode).toBe('calendar');
    });

    it('setViewMode changes back to list', () => {
      schedulingStore.setViewMode('timeline');
      schedulingStore.setViewMode('list');
      expect(schedulingStore.viewMode).toBe('list');
    });
  });

  // Utility methods
  describe('validateCronExpression', () => {
    it('returns true for a valid 6-part expression', () => {
      expect(schedulingStore.validateCronExpression('0 0 * * * *')).toBe(true);
    });

    it('returns false for a 5-part expression', () => {
      expect(schedulingStore.validateCronExpression('0 * * * *')).toBe(false);
    });

    it('returns false for empty string', () => {
      expect(schedulingStore.validateCronExpression('')).toBe(false);
    });
  });

  describe('describeCronExpression', () => {
    it('returns preset description for known expression', () => {
      expect(schedulingStore.describeCronExpression('0 0 * * * *')).toBe('Runs at the start of every hour');
    });

    it('returns custom schedule for unknown valid expression', () => {
      expect(schedulingStore.describeCronExpression('0 30 8 * * 1')).toBe('Custom schedule: 0 30 8 * * 1');
    });

    it('returns invalid message for bad expression', () => {
      expect(schedulingStore.describeCronExpression('bad')).toBe('Invalid cron expression');
    });
  });

  // clearErrors and reset
  describe('clearErrors', () => {
    it('clears all error fields to null', () => {
      schedulingStore.errors.jobs = 'some error';
      schedulingStore.errors.operation = 'another error';

      schedulingStore.clearErrors();

      expect(schedulingStore.errors.jobs).toBeNull();
      expect(schedulingStore.errors.operation).toBeNull();
    });
  });

  describe('reset', () => {
    it('resets all state to defaults', async () => {
      schedulingStore.jobs = [makeJob()];
      schedulingStore.viewMode = 'timeline';
      schedulingStore.errors.jobs = 'error';

      schedulingStore.reset();

      expect(schedulingStore.jobs).toEqual([]);
      expect(schedulingStore.executions).toEqual([]);
      expect(schedulingStore.templates).toEqual([]);
      expect(schedulingStore.conflicts).toEqual([]);
      expect(schedulingStore.analytics).toBeNull();
      expect(schedulingStore.dashboardData).toBeNull();
      expect(schedulingStore.selectedJob).toBeNull();
      expect(schedulingStore.errors.jobs).toBeNull();
    });
  });

  // Computed properties
  describe('computed properties', () => {
    it('activeJobs returns only Running jobs', () => {
      schedulingStore.jobs = [
        makeJob({ id: 1, jobStatus: JobStatus.Running }),
        makeJob({ id: 2, jobStatus: JobStatus.Scheduled }),
        makeJob({ id: 3, jobStatus: JobStatus.Running })
      ];

      expect(schedulingStore.activeJobs).toHaveLength(2);
      expect(schedulingStore.activeJobs.map(j => j.id)).toEqual([1, 3]);
    });

    it('failedJobs returns only Failed jobs', () => {
      schedulingStore.jobs = [
        makeJob({ id: 1, jobStatus: JobStatus.Failed }),
        makeJob({ id: 2, jobStatus: JobStatus.Completed })
      ];

      expect(schedulingStore.failedJobs).toHaveLength(1);
      expect(schedulingStore.failedJobs[0].id).toBe(1);
    });

    it('unresolvedConflicts filters by isResolved false', () => {
      schedulingStore.conflicts = [
        { id: 1, isResolved: false },
        { id: 2, isResolved: true },
        { id: 3, isResolved: false }
      ] as ScheduleConflict[];

      expect(schedulingStore.unresolvedConflicts).toHaveLength(2);
    });

    it('criticalConflicts returns unresolved critical conflicts only', () => {
      schedulingStore.conflicts = [
        { id: 1, severity: ConflictSeverity.Critical, isResolved: false },
        { id: 2, severity: ConflictSeverity.Critical, isResolved: true },
        { id: 3, severity: ConflictSeverity.Minor, isResolved: false }
      ] as ScheduleConflict[];

      expect(schedulingStore.criticalConflicts).toHaveLength(1);
      expect(schedulingStore.criticalConflicts[0].id).toBe(1);
    });
  });

  // Preferences
  describe('updatePreferences', () => {
    it('merges partial preferences', () => {
      schedulingStore.updatePreferences({ defaultDuration: 120 });

      expect(schedulingStore.preferences.defaultDuration).toBe(120);
      expect(schedulingStore.preferences.timeZone).toBe('UTC');
    });
  });

  // cronPresets
  describe('cronPresets', () => {
    it('has a non-empty list of presets', () => {
      expect(schedulingStore.cronPresets.length).toBeGreaterThan(0);
    });

    it('each preset has label, value, and description', () => {
      schedulingStore.cronPresets.forEach(preset => {
        expect(preset.label).toBeTruthy();
        expect(preset.value).toBeTruthy();
        expect(preset.description).toBeTruthy();
      });
    });
  });

  // timeZones
  describe('timeZones', () => {
    it('includes UTC', () => {
      expect(schedulingStore.timeZones).toContain('UTC');
    });

    it('has a non-empty list', () => {
      expect(schedulingStore.timeZones.length).toBeGreaterThan(0);
    });
  });
});
