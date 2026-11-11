<script lang="ts">
    import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
    import {
        Filter,
        X,
        Search,
        Tag,
        RotateCcw,
        Save,
        Trash2,
        Star
    } from '@lucide/svelte';
    import { Button } from '$lib/components/ui/button';
    import { Input } from '$lib/components/ui/input';
    import { Label } from '$lib/components/ui/label';
    import * as Select from '$lib/components/ui/select';
    import { Checkbox } from '$lib/components/ui/checkbox';
    import { Badge } from '$lib/components/ui/badge';
    import { Separator } from '$lib/components/ui/separator';
    import type { ScheduleFilterRequest, JobStatus, JobPriority } from '$lib/types/scheduling';

    // Props
    let { isOpen = $bindable() }: { isOpen: boolean } = $props();

    let currentFilters = $state<ScheduleFilterRequest>({});
    let searchTerm = $state('');
    let selectedStatuses = $state<JobStatus[]>([]);
    let selectedPriorities = $state<JobPriority[]>([]);
    let selectedScrapers = $state<number[]>([]);
    let selectedTemplates = $state<number[]>([]);
    let startDate = $state('');
    let endDate = $state('');
    let selectedTags = $state<string[]>([]);
    let includeRecurring = $state<boolean | null>(null);
    let includeCompleted = $state<boolean | null>(null);
    let sortBy = $state<string>('scheduledTime');
    let sortDirection = $state<'asc' | 'desc'>('asc');

    // Saved filters
    let savedFilters = $state<Array<{ name: string; filters: ScheduleFilterRequest }>>([
        { name: 'Active Jobs', filters: { status: [3] } }, // Running
        { name: 'Failed Jobs', filters: { status: [5] } }, // Failed
        { name: 'High Priority', filters: { priority: [3, 4, 5] } }, // High, Critical, Emergency
        { name: 'Today\'s Jobs', filters: { startDate: new Date().toISOString().split('T')[0] } }
    ]);
    let newFilterName = $state('');
    let showSaveDialog = $state(false);

    // Available options from store
    let availableScrapers = $derived.by(() => {
        const scrapers = new Map();
        schedulingStore.jobs.forEach(job => {
            if (!scrapers.has(job.scraperConfigurationId)) {
                scrapers.set(job.scraperConfigurationId, job.scraperName);
            }
        });
        return Array.from(scrapers.entries()).map(([id, name]) => ({ id, name }));
    });

    let availableTemplates = $derived.by(() => {
        return schedulingStore.templates.map(template => ({
            id: template.id,
            name: template.name
        }));
    });

    let availableTags = $derived.by(() => {
        const tags = new Set<string>();
        schedulingStore.jobs.forEach(job => {
            if (job.tags) {
                job.tags.split(',').forEach(tag => tags.add(tag.trim()));
            }
        });
        return Array.from(tags).filter(tag => tag.length > 0);
    });

    // Status options
    const statusOptions = [
        { value: 0, label: 'Draft', color: 'text-slate-400' },
        { value: 1, label: 'Pending', color: 'text-yellow-400' },
        { value: 2, label: 'Scheduled', color: 'text-blue-400' },
        { value: 3, label: 'Running', color: 'text-green-400' },
        { value: 4, label: 'Completed', color: 'text-emerald-400' },
        { value: 5, label: 'Failed', color: 'text-red-400' },
        { value: 6, label: 'Cancelled', color: 'text-gray-400' },
        { value: 7, label: 'Paused', color: 'text-orange-400' },
        { value: 8, label: 'Retrying', color: 'text-purple-400' }
    ];

    const priorityOptions = [
        { value: 1, label: 'Low', color: 'text-gray-400' },
        { value: 2, label: 'Normal', color: 'text-blue-400' },
        { value: 3, label: 'High', color: 'text-yellow-400' },
        { value: 4, label: 'Critical', color: 'text-orange-400' },
        { value: 5, label: 'Emergency', color: 'text-red-400' }
    ];

    const sortOptions = [
        { value: 'scheduledTime', label: 'Schedule Time' },
        { value: 'jobName', label: 'Job Name' },
        { value: 'priority', label: 'Priority' },
        { value: 'status', label: 'Status' },
        { value: 'createdAt', label: 'Created Date' },
        { value: 'lastModified', label: 'Modified Date' }
    ];

    function applyFilters() {
        const filters: ScheduleFilterRequest = {};

        if (searchTerm) filters.searchTerm = searchTerm;
        if (selectedStatuses.length > 0) filters.status = selectedStatuses;
        if (selectedPriorities.length > 0) filters.priority = selectedPriorities;
        if (selectedScrapers.length > 0) filters.scraperIds = selectedScrapers;
        if (selectedTemplates.length > 0) filters.templateIds = selectedTemplates;
        if (startDate) filters.startDate = startDate;
        if (endDate) filters.endDate = endDate;
        if (selectedTags.length > 0) filters.tags = selectedTags;
        if (includeRecurring !== null) filters.includeRecurring = includeRecurring;
        if (includeCompleted !== null) filters.includeCompleted = includeCompleted;
        if (sortBy) filters.sortBy = sortBy;
        if (sortDirection) filters.sortDirection = sortDirection;

        currentFilters = filters;
        schedulingStore.applyFilters(filters);
    }

    function clearAllFilters() {
        searchTerm = '';
        selectedStatuses = [];
        selectedPriorities = [];
        selectedScrapers = [];
        selectedTemplates = [];
        startDate = '';
        endDate = '';
        selectedTags = [];
        includeRecurring = null;
        includeCompleted = null;
        sortBy = 'scheduledTime';
        sortDirection = 'asc';
        
        currentFilters = {};
        schedulingStore.clearFilters();
    }

    function loadSavedFilter(savedFilter: { name: string; filters: ScheduleFilterRequest }) {
        clearAllFilters();
        
        const filters = savedFilter.filters;
        
        if (filters.searchTerm) searchTerm = filters.searchTerm;
        if (filters.status) selectedStatuses = filters.status;
        if (filters.priority) selectedPriorities = filters.priority;
        if (filters.scraperIds) selectedScrapers = filters.scraperIds;
        if (filters.templateIds) selectedTemplates = filters.templateIds;
        if (filters.startDate) startDate = filters.startDate;
        if (filters.endDate) endDate = filters.endDate;
        if (filters.tags) selectedTags = filters.tags;
        if (filters.includeRecurring !== undefined) includeRecurring = filters.includeRecurring;
        if (filters.includeCompleted !== undefined) includeCompleted = filters.includeCompleted;
        if (filters.sortBy) sortBy = filters.sortBy;
        if (filters.sortDirection) sortDirection = filters.sortDirection;
        
        applyFilters();
    }

    function saveCurrentFilter() {
        if (!newFilterName.trim()) return;
        
        savedFilters.push({
            name: newFilterName,
            filters: { ...currentFilters }
        });
        
        newFilterName = '';
        showSaveDialog = false;
    }

    // Delete saved filter
    function deleteSavedFilter(index: number) {
        savedFilters.splice(index, 1);
    }

    function toggleStatus(status: JobStatus) {
        const index = selectedStatuses.indexOf(status);
        if (index > -1) {
            selectedStatuses.splice(index, 1);
        } else {
            selectedStatuses.push(status);
        }
    }

    function togglePriority(priority: JobPriority) {
        const index = selectedPriorities.indexOf(priority);
        if (index > -1) {
            selectedPriorities.splice(index, 1);
        } else {
            selectedPriorities.push(priority);
        }
    }

    function toggleScraper(scraperId: number) {
        const index = selectedScrapers.indexOf(scraperId);
        if (index > -1) {
            selectedScrapers.splice(index, 1);
        } else {
            selectedScrapers.push(scraperId);
        }
    }

    function toggleTag(tag: string) {
        const index = selectedTags.indexOf(tag);
        if (index > -1) {
            selectedTags.splice(index, 1);
        } else {
            selectedTags.push(tag);
        }
    }

    // Count active filters
    let activeFilterCount = $derived.by(() => {
        let count = 0;
        if (searchTerm) count++;
        if (selectedStatuses.length > 0) count++;
        if (selectedPriorities.length > 0) count++;
        if (selectedScrapers.length > 0) count++;
        if (selectedTemplates.length > 0) count++;
        if (startDate || endDate) count++;
        if (selectedTags.length > 0) count++;
        if (includeRecurring !== null) count++;
        if (includeCompleted !== null) count++;
        return count;
    });
</script>

<!-- Filter Panel -->
<div class="h-full flex flex-col">
    <!-- Header -->
    <div class="flex items-center justify-between p-4 border-b border-purple-200 dark:border-purple-500/30">
        <div class="flex items-center space-x-3">
            <div class="p-2 bg-gradient-to-br from-purple-600 to-cyan-600 rounded-lg">
                <Filter class="w-5 h-5 text-white" />
            </div>
            <div>
                <h3 class="text-lg font-bold text-transparent bg-gradient-to-r from-purple-300 to-cyan-300 bg-clip-text">
                    Filter Panel
                </h3>
                <p class="text-sm text-purple-200 font-mono">
                    {activeFilterCount} active filter{activeFilterCount !== 1 ? 's' : ''}
                </p>
            </div>
        </div>
        
        <Button
            size="sm"
            variant="ghost"
            onclick={() => isOpen = false}
            class="hover:bg-red-600/20"
        >
            <X class="w-4 h-4 text-red-400" />
        </Button>
    </div>

    <!-- Content -->
    <div class="flex-1 overflow-y-auto p-4 space-y-6">
        <!-- Saved Filters -->
        <div class="space-y-3">
            <div class="flex items-center justify-between">
                <h4 class="text-sm font-bold text-cyan-300">Quick Filters</h4>
                <Button
                    size="sm"
                    variant="ghost"
                    onclick={() => showSaveDialog = !showSaveDialog}
                    class="text-xs hover:bg-purple-600/20"
                >
                    <Star class="w-3 h-3 mr-1" />
                    Save
                </Button>
            </div>
            
            {#if showSaveDialog}
                <div class="flex items-center space-x-2">
                    <Input
                        bind:value={newFilterName}
                        placeholder="Filter name"
                        class="flex-1 bg-gray-100 dark:bg-slate-700 border-purple-600/30 text-gray-900 dark:text-white text-sm"
                    />
                    <Button
                        size="sm"
                        onclick={saveCurrentFilter}
                        disabled={!newFilterName.trim()}
                        class="bg-gradient-to-r from-purple-600 to-cyan-600 text-xs"
                    >
                        <Save class="w-3 h-3" />
                    </Button>
                </div>
            {/if}
            
            <div class="space-y-2">
                {#each savedFilters as savedFilter, index}
                    <div class="flex items-center justify-between p-2 bg-gray-100 dark:bg-slate-700/50 rounded-lg group hover:bg-slate-600/50 transition-colors">
                        <button type="button"
                            class="flex-1 text-left text-sm text-purple-200 hover:text-white transition-colors"
                            onclick={() => loadSavedFilter(savedFilter)}
                        >
                            {savedFilter.name}
                        </button>
                        <Button
                            size="sm"
                            variant="ghost"
                            onclick={() => deleteSavedFilter(index)}
                            class="opacity-0 group-hover:opacity-100 h-6 w-6 p-0 hover:bg-red-600/20"
                        >
                            <Trash2 class="w-3 h-3 text-red-400" />
                        </Button>
                    </div>
                {/each}
            </div>
        </div>

        <Separator class="bg-gray-200 dark:bg-slate-600" />

        <!-- Search -->
        <div class="space-y-2">
            <Label class="text-sm font-medium text-cyan-300">Search Jobs</Label>
            <div class="relative">
                <Search class="absolute left-3 top-1/2 transform -translate-y-1/2 w-4 h-4 text-slate-400" />
                <Input
                    bind:value={searchTerm}
                    placeholder="Search by job name, description..."
                    class="pl-10 bg-gray-100 dark:bg-slate-700 border-purple-600/30 text-gray-900 dark:text-white"
                />
            </div>
        </div>

        <!-- Status Filter -->
        <div class="space-y-3">
            <Label class="text-sm font-medium text-cyan-300">Job Status</Label>
            <div class="grid grid-cols-1 gap-2">
                {#each statusOptions as status}
                    <label class="flex items-center space-x-2 cursor-pointer">
                        <Checkbox
                            checked={selectedStatuses.includes(status.value as JobStatus)}
                            onCheckedChange={() => toggleStatus(status.value as JobStatus)}
                        />
                        <span class="text-sm {status.color}">{status.label}</span>
                    </label>
                {/each}
            </div>
        </div>

        <Separator class="bg-gray-200 dark:bg-slate-600" />

        <!-- Priority Filter -->
        <div class="space-y-3">
            <Label class="text-sm font-medium text-cyan-300">Priority</Label>
            <div class="grid grid-cols-1 gap-2">
                {#each priorityOptions as priority}
                    <label class="flex items-center space-x-2 cursor-pointer">
                        <Checkbox
                            checked={selectedPriorities.includes(priority.value as JobPriority)}
                            onCheckedChange={() => togglePriority(priority.value as JobPriority)}
                        />
                        <span class="text-sm {priority.color}">{priority.label}</span>
                    </label>
                {/each}
            </div>
        </div>

        <Separator class="bg-gray-200 dark:bg-slate-600" />

        <!-- Scraper Filter -->
        {#if availableScrapers.length > 0}
            <div class="space-y-3">
                <Label class="text-sm font-medium text-cyan-300">Scrapers</Label>
                <div class="space-y-2">
                    {#each availableScrapers as scraper}
                        <label class="flex items-center space-x-2 cursor-pointer">
                            <Checkbox
                                checked={selectedScrapers.includes(scraper.id)}
                                onCheckedChange={() => toggleScraper(scraper.id)}
                            />
                            <span class="text-sm text-purple-200">{scraper.name}</span>
                        </label>
                    {/each}
                </div>
            </div>

            <Separator class="bg-gray-200 dark:bg-slate-600" />
        {/if}

        <!-- Date Range -->
        <div class="space-y-3">
            <Label class="text-sm font-medium text-cyan-300">Date Range</Label>
            <div class="grid grid-cols-1 gap-2">
                <div>
                    <Label class="text-xs text-gray-500 dark:text-slate-400">Start Date</Label>
                    <Input
                        type="date"
                        bind:value={startDate}
                        class="bg-gray-100 dark:bg-slate-700 border-purple-600/30 text-gray-900 dark:text-white"
                    />
                </div>
                <div>
                    <Label class="text-xs text-gray-500 dark:text-slate-400">End Date</Label>
                    <Input
                        type="date"
                        bind:value={endDate}
                        class="bg-gray-100 dark:bg-slate-700 border-purple-600/30 text-gray-900 dark:text-white"
                    />
                </div>
            </div>
        </div>

        <Separator class="bg-gray-200 dark:bg-slate-600" />

        <!-- Tags Filter -->
        {#if availableTags.length > 0}
            <div class="space-y-3">
                <Label class="text-sm font-medium text-cyan-300">Tags</Label>
                <div class="flex flex-wrap gap-2">
                    {#each availableTags as tag}
                        <button type="button"
                            class="px-2 py-1 text-xs rounded-full border transition-colors {
                                selectedTags.includes(tag) 
                                    ? 'bg-purple-600/20 border-purple-400/50 text-purple-300' 
                                    : 'bg-gray-100 dark:bg-slate-700/50 border-gray-300 dark:border-slate-600 text-gray-700 dark:text-slate-300 hover:border-purple-400/30'
                            }"
                            onclick={() => toggleTag(tag)}
                        >
                            <Tag class="w-3 h-3 mr-1 inline" />
                            {tag}
                        </button>
                    {/each}
                </div>
            </div>

            <Separator class="bg-gray-200 dark:bg-slate-600" />
        {/if}

        <!-- Options -->
        <div class="space-y-3">
            <Label class="text-sm font-medium text-cyan-300">Options</Label>
            <div class="space-y-2">
                <label class="flex items-center space-x-2 cursor-pointer">
                    <Checkbox
                        checked={includeRecurring === true}
                        onCheckedChange={() => includeRecurring = includeRecurring === true ? null : true}
                    />
                    <span class="text-sm text-purple-200">Include Recurring Jobs</span>
                </label>
                <label class="flex items-center space-x-2 cursor-pointer">
                    <Checkbox
                        checked={includeCompleted === true}
                        onCheckedChange={() => includeCompleted = includeCompleted === true ? null : true}
                    />
                    <span class="text-sm text-purple-200">Include Completed Jobs</span>
                </label>
            </div>
        </div>

        <Separator class="bg-gray-200 dark:bg-slate-600" />

        <!-- Sorting -->
        <div class="space-y-3">
            <Label class="text-sm font-medium text-cyan-300">Sort By</Label>
            <div class="grid grid-cols-1 gap-2">
                <Select.Root type="single" value={sortBy} onValueChange={(v: string | undefined) => sortBy = v || 'scheduledTime'}>
                    <Select.Trigger class="bg-gray-100 dark:bg-slate-700 border-purple-600/30">
                        <Select.Value />
                    </Select.Trigger>
                    <Select.Content class="bg-white dark:bg-slate-800 border-purple-500/30">
                        {#each sortOptions as option}
                            <Select.Item value={option.value}>{option.label}</Select.Item>
                        {/each}
                    </Select.Content>
                </Select.Root>
                
                <Select.Root type="single" value={sortDirection} onValueChange={(v: string | undefined) => sortDirection = (v as 'asc' | 'desc') || 'asc'}>
                    <Select.Trigger class="bg-gray-100 dark:bg-slate-700 border-purple-600/30">
                        <Select.Value />
                    </Select.Trigger>
                    <Select.Content class="bg-white dark:bg-slate-800 border-purple-500/30">
                        <Select.Item value="asc">Ascending</Select.Item>
                        <Select.Item value="desc">Descending</Select.Item>
                    </Select.Content>
                </Select.Root>
            </div>
        </div>
    </div>

    <!-- Footer -->
    <div class="p-4 border-t border-purple-200 dark:border-purple-500/30">
        <div class="flex items-center space-x-2">
            <Button
                onclick={applyFilters}
                class="flex-1 bg-gradient-to-r from-purple-600 to-cyan-600 hover:from-purple-500 hover:to-cyan-500"
            >
                <Filter class="w-4 h-4 mr-2" />
                Apply Filters
                {#if activeFilterCount > 0}
                    <Badge variant="outline" class="ml-2 bg-white/10 text-white border-white/20">
                        {activeFilterCount}
                    </Badge>
                {/if}
            </Button>
            <Button
                variant="outline"
                onclick={clearAllFilters}
                class="border-slate-500 hover:bg-slate-600/20"
                disabled={activeFilterCount === 0}
            >
                <RotateCcw class="w-4 h-4 mr-2" />
                Clear
            </Button>
        </div>
    </div>
</div>