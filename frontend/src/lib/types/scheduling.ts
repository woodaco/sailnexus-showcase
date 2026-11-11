// Enhanced Scheduling System Type Definitions
// Matches backend DTOs and models for comprehensive scheduling features

// CORE SCHEDULING INTERFACES

export interface ScheduledJob {
  [key: string]: unknown;
  id: number;
  jobName: string;
  description?: string;
  scraperConfigurationId?: number;
  scraperName: string;
  startTime: string;
  endTime: string;
  status: string;

  // Job type - determines if this is a scraper job or system maintenance job
  jobType: JobType;
  systemJobType?: SystemJobType;
  systemJobParameters?: string;
  isSystemJob: boolean;
  
  // Enhanced scheduling properties
  jobStatus: JobStatus;
  priority: JobPriority;
  scheduledTime: string;
  isRecurring: boolean;
  recurrenceType: RecurrenceType;
  cronExpression?: string;
  recurrenceStartDate?: string;
  recurrenceEndDate?: string;
  nextScheduledTime?: string;
  maxOccurrences?: number;
  
  // Execution tracking
  startedTime?: string;
  completedTime?: string;
  estimatedDurationMinutes?: number;
  actualDurationMinutes?: number;
  
  // Retry configuration
  maxRetries: number;
  retryCount: number;
  retryDelayMinutes: number;
  lastRetryTime?: string;
  
  // Performance metrics
  totalExecutions: number;
  totalSuccessfulExecutions: number;
  totalFailedExecutions: number;
  successRate: number;
  successCount: number;
  failureCount: number;
  
  // Timestamps
  lastRunTime?: string;
  lastSuccessTime?: string;
  lastFailureTime?: string;
  createdAt: string;
  createdDate: string;
  lastModifiedDate: string;
  
  // Template and metadata
  templateId?: number;
  tags?: string;
  configurationOverrides?: string;
  hangfireJobId?: string;
  
  // Computed properties
  isOverdue: boolean;
  canBeRetried: boolean;
  estimatedRuntime?: string;
  actualRuntime?: string;
  
  // Navigation properties
  templateName?: string;
  createdByUserName?: string;
  userId?: number;
}

export interface ScheduledJobExecution {
  id: number;
  scheduledJobId: number;
  startedAt: string;
  completedAt?: string;
  status: JobStatus;
  result?: string;
  errorMessage?: string;
  durationSeconds?: number;
  cpuUsagePercent?: number;
  memoryUsageMB?: number;
  networkUsageKB?: number;
  recordsProcessed?: number;
  itemsProcessed?: number;
  dataQualityScore?: number;
  completionPercentage?: number;
  logFilePath?: string;
  additionalMetrics?: string;
  startTime: string;
  endTime?: string;
  duration?: string;
  estimatedDuration?: string;
  createdAt: string;
  createdDate: string;
}

export interface ScheduleTemplate {
  id: number;
  name: string;
  description?: string;
  category?: string;
  defaultPriority: JobPriority;
  defaultDurationMinutes: number;
  defaultRecurrenceType: RecurrenceType;
  defaultCronExpression?: string;
  defaultTags?: string;
  configurationDefaults?: string;
  defaultScraperConfigurationId?: number;
  createdAt: string;
  defaultMaxRetries: number;
  defaultRetryDelayMinutes: number;
  validationRules?: string;
  keywords?: string;
  isActive: boolean;
  isSystemTemplate: boolean;
  createdBy: number;
  createdByUserName?: string;
  modifiedBy?: number;
  modifiedByUserName?: string;
  createdDate: string;
  modifiedDate?: string;
  lastUsedDate?: string;
  timesUsed: number;
  // Additional properties used in components
  usageCount?: number;
  lastUsedAt?: string;
  requiresApproval?: boolean;
  scheduleCronExpression?: string;
  estimatedDurationMinutes?: number;
  timeoutMinutes?: number;
  maxRetryAttempts?: number;
  tags?: string;
  scraperConfigurationId?: number;
  priority?: JobPriority;
  retryDelayMinutes?: number;
  metadata?: string;
  notificationSettings?: string;
}

export interface ScheduleConflict {
  id: number;
  primaryJobId: number;
  conflictingJobId: number;
  primaryJobName?: string;
  conflictingJobName?: string;
  conflictType: ConflictType;
  description: string;
  detailedDescription?: string;
  conflictTime: string;
  conflictStartTime: string;
  conflictEndTime: string;
  isResolved: boolean;
  resolvedAt?: string;
  resolutionMethod?: string;
  resolutionNotes?: string;
  detectedAt: string;
  impactScore: number;
  impactAnalysis?: string;
  canAutoResolve: boolean;
  autoResolutionMethod?: string;
  autoResolutionSucceeded: boolean;
  severity: ConflictSeverity;
  suggestions: string[];
}

export interface ScheduleAnalytics {
  id: number;
  reportDate: string;
  analysisDate: string;
  periodStart: string;
  periodStartDate: string;
  periodEnd: string;
  periodEndDate: string;
  totalJobs: number;
  completedJobs: number;
  failedJobs: number;
  runningJobs: number;
  pendingJobs: number;
  successRate: number;
  overallSuccessRate: number;
  averageExecutionTime: string;
  totalExecutionTime: string;
  averageExecutionTimeMinutes: number;
  medianExecutionTimeMinutes: number;
  conflictCount: number;
  resolvedConflictCount: number;
  resourceUtilization: number;
  
  // Resource utilization metrics
  averageCpuUtilization: number;
  peakCpuUtilization: number;
  averageMemoryUtilizationMB: number;
  peakMemoryUtilizationMB: number;
  averageNetworkUtilizationKB: number;
  peakNetworkUtilizationKB: number;
  
  // Scheduling efficiency metrics
  conflictResolutionRate: number;
  scheduleUtilizationRate: number;
  loadBalancingScore: number;
  performanceTrendScore: number;
  reliabilityScore: number;
  efficiencyScore: number;
  averageDataQualityScore: number;
  
  // Cost and business metrics
  estimatedResourceCostUSD: number;
  costPerCompletedJob: number;
  costEfficiencyScore: number;
  
  // Health and status
  overallHealthStatus: ScheduleHealthStatus;
  healthStatusReason?: string;
  optimizationOpportunities?: string;
  performanceBottlenecks?: string;
  recommendedActions?: string;
  
  // Distribution and forecasting (JSON strings)
  hourlyDistribution?: string;
  dailyDistribution?: string;
  scraperPerformance?: string;
  priorityDistribution?: string;
  capacityForecast?: string;
  failurePredictions?: string;
  optimalSchedulingSuggestions?: string;
  
  createdAt: string;
}

// ENUMS

export enum JobType {
  Scraper = 0,
  System = 1
}

export enum SystemJobType {
  None = 0,
  Geocoding = 1,

  DailyAnalytics = 3,
  WeeklyAnalytics = 4,
  ScheduleCleanup = 5,
  StatisticsRecalc = 6,
  StaleRunCleanup = 7,
  OldJobCleanup = 8,
  BatchEnrichment = 9,
  ImageMaintenance = 10,
  ImageProcessing = 11,
  FeedbackLearning = 12
}

export enum JobStatus {
  Draft = 0,
  Pending = 1,
  Scheduled = 2,
  Running = 3,
  Completed = 4,
  Failed = 5,
  Cancelled = 6,
  Paused = 7,
  Retrying = 8
}

export enum JobPriority {
  Low = 1,
  Normal = 2,
  High = 3,
  Critical = 4,
  Emergency = 5
}

export enum RecurrenceType {
  None = 0,
  Minutely = 1,  // Changed from Minutes to match backend
  Hourly = 2,
  Daily = 3,
  Weekly = 4,
  Monthly = 5,
  Yearly = 6,
  Custom = 7
}

export enum ConflictType {
  TimeOverlap = 1,
  ResourceConflict = 2,
  DependencyConflict = 3,
  CapacityExceeded = 4,
  ResourceOverlap = 5,
  SameTargetSite = 6,
  MaintenanceWindow = 7,
  PeakHours = 8,
  ConcurrencyLimit = 9
}

export enum ConflictSeverity {
  Minor = 1,
  Medium = 2,
  Major = 3,
  Critical = 4
}

export enum ScheduleHealthStatus {
  Excellent = 1,
  Good = 2,
  Fair = 3,
  Poor = 4,
  Warning = 5,
  Critical = 6,
  Failed = 7
}

// REQUEST/RESPONSE INTERFACES

export interface CreateScheduledJobRequest {
  jobName: string;
  description?: string;
  scraperConfigurationId?: number;
  startTime?: string;
  endTime?: string;
  priority?: JobPriority;
  scheduledTime: string;
  isRecurring?: boolean;
  recurrenceType?: RecurrenceType;
  cronExpression?: string;
  recurrenceStartDate?: string;
  recurrenceEndDate?: string;
  maxOccurrences?: number;
  estimatedDurationMinutes?: number;
  maxRetries?: number;
  retryDelayMinutes?: number;
  createdBy?: number;
  templateId?: number;
  tags?: string;
  configurationOverrides?: string;
  optimizeScheduling?: boolean;
  requiresApproval?: boolean;
  metadata?: string;
  notificationSettings?: string;
}

export interface TemplateCreateRequest {
  name: string;
  description?: string;
  category?: string;
  defaultPriority: JobPriority;
  defaultDurationMinutes: number;
  defaultRecurrenceType: RecurrenceType;
  defaultCronExpression?: string;
  defaultTags?: string;
  configurationDefaults?: string;
  defaultScraperConfigurationId?: number;
  defaultMaxRetries: number;
  defaultRetryDelayMinutes: number;
  validationRules?: string;
  keywords?: string;
  isActive: boolean;
  isSystemTemplate: boolean;
  // Additional properties from form
  tags?: string;
  scraperConfigurationId?: number;
  scheduleCronExpression?: string;
  priority?: JobPriority;
  estimatedDurationMinutes?: number;
  maxRetryAttempts?: number;
  retryDelayMinutes?: number;
  timeoutMinutes?: number;
  requiresApproval?: boolean;
  metadata?: string;
  notificationSettings?: string;
}

export interface TemplateUpdateRequest extends TemplateCreateRequest {
  id: number;
}

export interface UpdateScheduledJobRequest {
  jobName: string;
  description?: string;
  scraperConfigurationId: number;
  startTime?: string;
  endTime?: string;
  priority?: JobPriority;
  status?: JobStatus;
  scheduledTime: string;
  isRecurring: boolean;
  recurrenceType?: RecurrenceType;
  cronExpression?: string;
  recurrenceStartDate?: string;
  recurrenceEndDate?: string;
  maxOccurrences?: number;
  estimatedDurationMinutes?: number;
  maxRetries?: number;
  retryDelayMinutes?: number;
  templateId?: number;
  tags?: string;
  configurationOverrides?: string;
}

export interface ScheduleFilterRequest {
  status?: JobStatus[];
  priority?: JobPriority[];
  scraperIds?: number[];
  templateIds?: number[];
  startDate?: string;
  endDate?: string;
  tags?: string[];
  includeRecurring?: boolean;
  includeCompleted?: boolean;
  searchTerm?: string;
  sortBy?: string;
  sortDirection?: 'asc' | 'desc';
  pageSize?: number;
  pageNumber?: number;
}

export interface ConflictResolutionRequest {
  conflictId: number;
  resolutionMethod: ConflictResolutionMethod;
  notes?: string;
  rescheduleJob?: boolean;
  newScheduleTime?: string;
  adjustPriority?: JobPriority;
}

export enum ConflictResolutionMethod {
  Manual = 0,
  AutoReschedule = 1,
  AutoPriorityAdjust = 2,
  AutoCancel = 3,
  AutoSplit = 4,
  AutoMerge = 5
}

// DASHBOARD AND UI INTERFACES

export interface ScheduleDashboardData {
  summary: {
    totalJobs: number;
    activeJobs: number;
    completedToday: number;
    failedToday: number;
    successRate: number;
    avgExecutionTime: number;
    nextJobTime?: string;
  };
  recentJobs: ScheduledJob[];
  upcomingJobs: ScheduledJob[];
  conflicts: ScheduleConflict[];
  analytics: ScheduleAnalytics;
  systemHealth: {
    status: ScheduleHealthStatus;
    cpuUsage: number;
    memoryUsage: number;
    queueDepth: number;
    alerts: string[];
  };
}

export interface TimelineEvent {
  id: number;
  title: string;
  start: Date;
  end: Date;
  jobId: number;
  status: JobStatus;
  priority: JobPriority;
  scraperName: string;
  conflicts?: number[];
  canMove: boolean;
  canResize: boolean;
  backgroundColor?: string;
  textColor?: string;
}

export interface SchedulingPreferences {
  defaultDuration: number;
  defaultPriority: JobPriority;
  autoResolveConflicts: boolean;
  showConflictWarnings: boolean;
  enableDragDrop: boolean;
  timeZone: string;
  workingHours: {
    start: string;
    end: string;
    days: number[];
  };
  notifications: {
    onJobStart: boolean;
    onJobComplete: boolean;
    onJobFailure: boolean;
    onConflict: boolean;
  };
}

// REAL-TIME UPDATE INTERFACES

export interface SchedulingUpdate {
  type: 'job_status_changed' | 'conflict_detected' | 'conflict_resolved' | 'job_created' | 'job_updated' | 'job_deleted';
  jobId?: number;
  conflictId?: number;
  data: Record<string, unknown>;
  timestamp: string;
}

export interface JobStatusUpdate {
  [key: string]: unknown;
  jobId: number;
  oldStatus: JobStatus;
  newStatus: JobStatus;
  startTime?: string;
  endTime?: string;
  progress?: number;
  message?: string;
}

export interface ConflictNotification {
  [key: string]: unknown;
  conflictId: number;
  type: ConflictType;
  severity: ConflictSeverity;
  primaryJobId: number;
  conflictingJobId: number;
  message: string;
  suggestedResolutions: string[];
  autoResolutionAvailable: boolean;
}

// ALERT AND NOTIFICATION SYSTEM

export interface NotificationAlert {
  id: number;
  title: string;
  message: string;
  type: AlertType;
  severity: AlertSeverity;
  status: AlertStatus;
  channels: AlertChannel[];
  jobId?: number;
  conflictId?: number;
  templateId?: number;
  createdAt: string;
  triggeredAt?: string;
  acknowledgedAt?: string;
  resolvedAt?: string;
  isStarred: boolean;
  isRead: boolean;
  data?: Record<string, unknown>;
  ruleId?: number;
}

export interface NotificationRule {
  id: number;
  name: string;
  description?: string;
  triggerType: AlertType;
  conditions: string;
  channels: AlertChannel[];
  isActive: boolean;
  priority: AlertSeverity;
  cooldownMinutes?: number;
  lastTriggered?: string;
  triggerCount: number;
  createdBy: number;
  createdAt: string;
  modifiedAt?: string;
}

export enum AlertType {
  JobStarted = 'job_started',
  JobCompleted = 'job_completed',
  JobFailed = 'job_failed',
  JobCancelled = 'job_cancelled',
  ConflictDetected = 'conflict_detected',
  ConflictResolved = 'conflict_resolved',
  SystemHealth = 'system_health',
  ResourceLimit = 'resource_limit',
  Performance = 'performance',
  Custom = 'custom'
}

export enum AlertSeverity {
  Info = 'info',
  Low = 'low',
  Medium = 'medium',
  High = 'high',
  Critical = 'critical'
}

export enum AlertStatus {
  Pending = 'pending',
  Acknowledged = 'acknowledged',
  Resolved = 'resolved',
  Dismissed = 'dismissed'
}

export enum AlertChannel {
  InApp = 'in_app',
  Email = 'email',
  SMS = 'sms',
  Webhook = 'webhook',
  Slack = 'slack'
}

// TEMPLATE AND OPTIMIZATION

export interface ScheduleOptimizationResult {
  originalSchedule: ScheduledJob[];
  optimizedSchedule: ScheduledJob[];
  improvements: {
    conflictsReduced: number;
    efficiencyGain: number;
    estimatedTimeSaved: number;
  };
  recommendations: string[];
}

export interface TemplateUsageStats {
  templateId: number;
  templateName: string;
  timesUsed: number;
  successRate: number;
  avgExecutionTime: number;
  lastUsed: string;
  popularTags: string[];
}