<script lang="ts">
    import { logger } from '$lib/utils/logger';
    import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
    import { notifications } from '$lib/stores/toastStore.svelte';
    import {
        Compass,
        ChevronLeft,
        ChevronRight,
        Check,
        X,
        Clock,
        Settings,
        Zap,
        Calendar,
        Target,
        Play,
        CheckCircle,
        FileText,
        Wand2,
        Save,
        RefreshCw
    } from '@lucide/svelte';
    import { Button } from '$lib/components/ui/button';
    import * as Dialog from '$lib/components/ui/dialog';
    import { Progress } from '$lib/components/ui/progress';
    import { addHours, format } from 'date-fns';
    import type { JobPriority, RecurrenceType, CreateScheduledJobRequest, ScheduleTemplate } from '$lib/types/scheduling';
    import { apiService } from '$lib/services/apiService';
    import { onMount } from 'svelte';

    import JobWizardStep1Type from './job-wizard/JobWizardStep1Type.svelte';
    import JobWizardStep2Basics from './job-wizard/JobWizardStep2Basics.svelte';
    import JobWizardStep3Scraper from './job-wizard/JobWizardStep3Scraper.svelte';
    import JobWizardStep4Schedule from './job-wizard/JobWizardStep4Schedule.svelte';
    import JobWizardStep5Execution from './job-wizard/JobWizardStep5Execution.svelte';
    import JobWizardStep6Review from './job-wizard/JobWizardStep6Review.svelte';
    import type { AvailableScraper, JobForm, QuickPreset } from './job-wizard/types';

    let { isOpen = $bindable(), selectedTemplate = $bindable(null) }: {
        isOpen: boolean;
        selectedTemplate?: ScheduleTemplate | null;
    } = $props();

    let currentStep = $state(1);
    const totalSteps = 6;
    let isSubmitting = $state(false);

    let jobForm = $state<JobForm>(makeEmptyForm());
    let formErrors = $state<Record<string, string>>({});

    function makeEmptyForm(): JobForm {
        return {
            creationType: 'manual',
            selectedTemplateId: 0,
            jobName: '',
            description: '',
            tags: '',
            scraperConfigurationId: 0,
            scraperName: '',
            targetUrl: '',
            customSettings: '{}',
            scheduleType: 'immediate',
            scheduledTime: '',
            cronExpression: '',
            recurrenceType: 1 as RecurrenceType,
            recurrenceInterval: 1,
            endDate: '',
            priority: 2 as JobPriority,
            estimatedDurationMinutes: 60,
            timeoutMinutes: 120,
            maxRetryAttempts: 3,
            retryDelayMinutes: 5,
            requiresApproval: false,
            notifyOnSuccess: true,
            notifyOnFailure: true,
            notifyOnStart: false,
            webhookUrl: '',
            metadata: '{}'
        };
    }

    const quickPresets: QuickPreset[] = [
        {
            id: 'daily-scrape',
            name: 'Daily Scraping',
            description: 'Run scraper once daily at scheduled time',
            icon: Calendar,
            config: {
                scheduleType: 'recurring',
                recurrenceType: 1 as RecurrenceType,
                recurrenceInterval: 1,
                priority: 2 as JobPriority,
                estimatedDurationMinutes: 60
            }
        },
        {
            id: 'hourly-monitor',
            name: 'Hourly Monitoring',
            description: 'Monitor target every hour for changes',
            icon: Clock,
            config: {
                scheduleType: 'recurring',
                cronExpression: '0 */1 * * *',
                priority: 3 as JobPriority,
                estimatedDurationMinutes: 15
            }
        },
        {
            id: 'immediate-run',
            name: 'Run Now',
            description: 'Execute immediately with default settings',
            icon: Play,
            config: {
                scheduleType: 'immediate',
                priority: 2 as JobPriority,
                estimatedDurationMinutes: 30
            }
        },
        {
            id: 'weekly-deep',
            name: 'Weekly Deep Scan',
            description: 'Comprehensive weekly data collection',
            icon: Target,
            config: {
                scheduleType: 'recurring',
                recurrenceType: 2 as RecurrenceType,
                recurrenceInterval: 1,
                priority: 1 as JobPriority,
                estimatedDurationMinutes: 180
            }
        }
    ];

    let availableScrapers = $state<AvailableScraper[]>([]);
    let loadingScrapers = $state(true);

    onMount(async () => {
        try {
            const response = await apiService.getScrapers();
            if (response.success && response.data) {
                availableScrapers = (response.data.items ?? []).map(s => ({
                    id: s.id,
                    name: s.name,
                    description: s.description || `Scraper for ${s.name}`,
                    isActive: s.isActive
                })).filter(s => s.isActive !== false);
            } else {
                availableScrapers = [
                    { id: 1, name: 'YachtWorld Scraper', description: 'Scrapes yacht listings from YachtWorld' },
                    { id: 2, name: 'BoatTrader Scraper', description: 'Collects boat data from BoatTrader' }
                ];
            }
        } catch (error) {
            logger.error('Failed to load scrapers:', error);
            availableScrapers = [];
        } finally {
            loadingScrapers = false;
        }
    });

    $effect(() => {
        if (selectedTemplate && isOpen) {
            jobForm.creationType = 'template';
            jobForm.selectedTemplateId = selectedTemplate.id;
            jobForm.jobName = `${selectedTemplate.name} - ${format(new Date(), 'MMM dd HH:mm')}`;
            jobForm.description = selectedTemplate.description || '';
            jobForm.scraperConfigurationId = selectedTemplate.defaultScraperConfigurationId || 1;
            jobForm.priority = selectedTemplate.defaultPriority;
            jobForm.estimatedDurationMinutes = selectedTemplate.defaultDurationMinutes;
            jobForm.timeoutMinutes = selectedTemplate.defaultDurationMinutes + 10;
            jobForm.maxRetryAttempts = selectedTemplate.defaultMaxRetries;
            jobForm.retryDelayMinutes = selectedTemplate.defaultRetryDelayMinutes;
            jobForm.requiresApproval = false;
            jobForm.cronExpression = selectedTemplate.defaultCronExpression || '';
            jobForm.scheduleType = selectedTemplate.defaultCronExpression ? 'recurring' : 'scheduled';
            jobForm.metadata = selectedTemplate.configurationDefaults || '{}';
        }
    });

    $effect(() => {
        if (!isOpen) {
            resetForm();
        }
    });

    function resetForm() {
        currentStep = 1;
        jobForm = makeEmptyForm();
        formErrors = {};
    }

    function nextStep() {
        if (validateCurrentStep()) {
            currentStep = Math.min(currentStep + 1, totalSteps);
        }
    }

    function prevStep() {
        currentStep = Math.max(currentStep - 1, 1);
        formErrors = {};
    }

    function goToStep(step: number) {
        if (step <= currentStep || validateStepsUpTo(step - 1)) {
            currentStep = step;
        }
    }

    function validateStepsUpTo(targetStep: number): boolean {
        for (let step = 1; step <= targetStep; step++) {
            if (!validateStep(step)) {
                return false;
            }
        }
        return true;
    }

    function validateCurrentStep(): boolean {
        return validateStep(currentStep);
    }

    function validateStep(step: number): boolean {
        formErrors = {};
        switch (step) {
            case 1:
                return true;
            case 2:
                if (!jobForm.jobName.trim()) formErrors.jobName = 'Job name is required';
                if (!jobForm.description.trim()) formErrors.description = 'Description is required';
                break;
            case 3:
                if (jobForm.scraperConfigurationId === 0) formErrors.scraperConfigurationId = 'Please select a scraper';
                if (jobForm.scraperConfigurationId === 4 && !jobForm.targetUrl.trim()) formErrors.targetUrl = 'Target URL is required for custom scraper';
                try { JSON.parse(jobForm.customSettings); } catch { formErrors.customSettings = 'Invalid JSON format'; }
                break;
            case 4:
                if (jobForm.scheduleType === 'scheduled' && !jobForm.scheduledTime) formErrors.scheduledTime = 'Scheduled time is required';
                if (jobForm.scheduleType === 'recurring' && !jobForm.cronExpression.trim()) formErrors.cronExpression = 'Cron expression is required for recurring jobs';
                break;
            case 5:
                if (jobForm.estimatedDurationMinutes <= 0) formErrors.estimatedDurationMinutes = 'Duration must be greater than 0';
                if (jobForm.timeoutMinutes <= 0) formErrors.timeoutMinutes = 'Timeout must be greater than 0';
                break;
            case 6:
                try { JSON.parse(jobForm.metadata); } catch { formErrors.metadata = 'Invalid JSON format'; }
                break;
        }
        return Object.keys(formErrors).length === 0;
    }

    function applyQuickPreset(preset: QuickPreset) {
        Object.assign(jobForm, preset.config);
        if (preset.config.scheduleType === 'immediate') {
            jobForm.scheduledTime = new Date().toISOString().slice(0, 16);
        } else if (preset.config.scheduleType === 'scheduled') {
            jobForm.scheduledTime = addHours(new Date(), 1).toISOString().slice(0, 16);
        }
        nextStep();
    }

    function generateJobName() {
        if (jobForm.scraperConfigurationId > 0) {
            const scraper = availableScrapers.find(s => s.id === jobForm.scraperConfigurationId);
            const timestamp = format(new Date(), 'MMM dd HH:mm');
            jobForm.jobName = `${scraper?.name || 'Job'} - ${timestamp}`;
        }
    }

    function generateCronFromRecurrence() {
        switch (jobForm.recurrenceType) {
            case 1:
                jobForm.cronExpression = `0 9 */${jobForm.recurrenceInterval} * *`;
                break;
            case 2:
                jobForm.cronExpression = `0 9 * * ${jobForm.recurrenceInterval}`;
                break;
            case 3:
                jobForm.cronExpression = `0 9 ${jobForm.recurrenceInterval} * *`;
                break;
        }
    }

    async function createJob() {
        if (!validateStepsUpTo(totalSteps)) {
            notifications.add({
                type: 'error',
                title: 'Validation Failed',
                message: 'Please fix the validation errors before proceeding'
            });
            return;
        }
        isSubmitting = true;
        try {
            const request: CreateScheduledJobRequest = {
                jobName: jobForm.jobName,
                description: jobForm.description,
                scraperConfigurationId: jobForm.scraperConfigurationId,
                scheduledTime: jobForm.scheduleType === 'immediate' ? new Date().toISOString() : jobForm.scheduledTime,
                priority: jobForm.priority,
                estimatedDurationMinutes: jobForm.estimatedDurationMinutes,
                maxRetries: jobForm.maxRetryAttempts,
                retryDelayMinutes: jobForm.retryDelayMinutes,
                tags: jobForm.tags.split(',').map(t => t.trim()).filter(t => t).join(','),
                isRecurring: jobForm.scheduleType === 'recurring',
                cronExpression: jobForm.scheduleType === 'recurring' ? jobForm.cronExpression : undefined,
                requiresApproval: jobForm.requiresApproval,
                metadata: jobForm.metadata,
                notificationSettings: JSON.stringify({
                    onSuccess: jobForm.notifyOnSuccess,
                    onFailure: jobForm.notifyOnFailure,
                    onStart: jobForm.notifyOnStart,
                    webhookUrl: jobForm.webhookUrl || undefined
                })
            };

            const result = await schedulingStore.createJob(request);

            if (result.success) {
                notifications.add({
                    type: 'success',
                    title: 'Job Created Successfully',
                    message: `"${jobForm.jobName}" has been ${jobForm.scheduleType === 'immediate' ? 'started' : 'scheduled'}`
                });
                isOpen = false;
                resetForm();
            } else {
                notifications.add({
                    type: 'error',
                    title: 'Job Creation Failed',
                    message: result.error || 'Failed to create job'
                });
            }
        } finally {
            isSubmitting = false;
        }
    }

    function getStepIcon(step: number) {
        const icons = [null, Wand2, FileText, Settings, Calendar, Zap, CheckCircle];
        return icons[step] || CheckCircle;
    }

    function getStepTitle(step: number) {
        const titles = ['', 'Job Type & Template', 'Basic Information', 'Scraper Configuration', 'Schedule Setup', 'Execution Options', 'Review & Create'];
        return titles[step] || '';
    }

    function getProgressPercentage(): number {
        return (currentStep / totalSteps) * 100;
    }
</script>

<Dialog.Root bind:open={isOpen} onOpenChange={(open) => { if (!open) isOpen = false; }}>
    <Dialog.Content class="bg-gradient-to-br from-slate-800 via-slate-700 to-indigo-900 border-2 border-indigo-500/30 text-white max-w-5xl max-h-[95vh] overflow-y-auto">
        <Dialog.Header class="relative pb-6">
            <div class="flex items-center space-x-4 mb-6">
                <div class="p-3 bg-gradient-to-br from-indigo-600 to-purple-600 rounded-xl shadow-lg">
                    <Compass class="w-6 h-6 text-white" />
                </div>
                <div>
                    <Dialog.Title class="text-2xl font-bold text-transparent bg-gradient-to-r from-indigo-300 to-purple-300 bg-clip-text">
                        Job Creation Wizard
                    </Dialog.Title>
                    <p class="text-indigo-200 font-mono text-sm">
                        Guided setup for creating scheduled jobs with intelligent configuration
                    </p>
                </div>
            </div>

            <div class="space-y-2">
                <div class="flex justify-between text-xs">
                    <span class="text-indigo-300">Step {currentStep} of {totalSteps}</span>
                    <span class="text-purple-300">{getStepTitle(currentStep)}</span>
                </div>
                <Progress value={getProgressPercentage()} class="h-2 bg-slate-700" />
            </div>

            <div class="flex items-center justify-between mt-4">
                <div class="flex items-center space-x-2">
                    {#each Array(totalSteps) as _, i}
                        {@const stepNum = i + 1}
                        {@const isCompleted = stepNum < currentStep}
                        {@const isCurrent = stepNum === currentStep}
                        <button type="button"
                            class="flex items-center justify-center w-8 h-8 rounded-full border-2 transition-all duration-200 {
                                isCompleted
                                    ? 'bg-green-600 border-green-500 text-white'
                                    : isCurrent
                                        ? 'bg-indigo-600 border-indigo-400 text-white animate-pulse'
                                        : 'bg-gray-100 dark:bg-slate-700 border-gray-200 dark:border-slate-600 text-gray-500 dark:text-slate-400'
                            }"
                            onclick={() => goToStep(stepNum)}
                            disabled={stepNum > currentStep + 1}
                            title={getStepTitle(stepNum)}
                        >
                            {#if isCompleted}
                                <Check class="w-4 h-4" />
                            {:else}
                                {@const StepIconComponent = getStepIcon(stepNum)}
                                <StepIconComponent class="w-4 h-4" />
                            {/if}
                        </button>
                    {/each}
                </div>

                <div class="flex items-center space-x-2">
                    <Button
                        variant="ghost"
                        size="sm"
                        onclick={() => isOpen = false}
                        class="hover:bg-red-600/20"
                        disabled={isSubmitting}
                    >
                        <X class="w-4 h-4 mr-2" />
                        Cancel
                    </Button>
                </div>
            </div>
        </Dialog.Header>

        <div class="py-6">
            {#if currentStep === 1}
                <JobWizardStep1Type bind:jobForm bind:selectedTemplate {quickPresets} {applyQuickPreset} />
            {:else if currentStep === 2}
                <JobWizardStep2Basics bind:jobForm {formErrors} {generateJobName} />
            {:else if currentStep === 3}
                <JobWizardStep3Scraper bind:jobForm {formErrors} {availableScrapers} />
            {:else if currentStep === 4}
                <JobWizardStep4Schedule bind:jobForm {formErrors} {generateCronFromRecurrence} />
            {:else if currentStep === 5}
                <JobWizardStep5Execution bind:jobForm {formErrors} />
            {:else if currentStep === 6}
                <JobWizardStep6Review bind:jobForm {formErrors} {isSubmitting} {createJob} />
            {/if}
        </div>

        <Dialog.Footer class="flex justify-between pt-6 border-t border-gray-200 dark:border-slate-600">
            <Button
                variant="outline"
                onclick={prevStep}
                disabled={currentStep === 1 || isSubmitting}
                class="border-slate-500"
            >
                <ChevronLeft class="w-4 h-4 mr-2" />
                Previous
            </Button>

            <div class="text-sm text-gray-500 dark:text-slate-400 font-mono">
                Step {currentStep} of {totalSteps}
            </div>

            {#if currentStep < totalSteps}
                <Button
                    onclick={nextStep}
                    disabled={isSubmitting}
                    class="bg-gradient-to-r from-indigo-600 to-purple-600 hover:from-indigo-500 hover:to-purple-500"
                >
                    Next
                    <ChevronRight class="w-4 h-4 ml-2" />
                </Button>
            {:else}
                <Button
                    onclick={createJob}
                    disabled={isSubmitting}
                    class="bg-gradient-to-r from-green-600 to-blue-600 hover:from-green-500 hover:to-blue-500"
                >
                    {#if isSubmitting}
                        <RefreshCw class="w-4 h-4 mr-2 animate-spin" />
                        Creating...
                    {:else}
                        <Save class="w-4 h-4 mr-2" />
                        Create Job
                    {/if}
                </Button>
            {/if}
        </Dialog.Footer>
    </Dialog.Content>
</Dialog.Root>
