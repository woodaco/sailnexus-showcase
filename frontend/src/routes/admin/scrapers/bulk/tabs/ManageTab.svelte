<script lang="ts">
  import { goto } from '$app/navigation';
  import type { ScraperConfiguration } from '$lib/stores/scraperStore.svelte';
  import { Activity, Clock, XCircle, Edit, Play, Square, RefreshCw, CheckCircle, Copy, Download, Trash2, Zap } from '@lucide/svelte';
  import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
  import { Checkbox } from '$lib/components/ui/checkbox';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import * as Select from '$lib/components/ui/select';
  import { Input } from '$lib/components/ui/input';
  import { Progress } from '$lib/components/ui/progress';
  import { Button } from '$lib/components/ui/button';
  import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';
  import type { BulkActionType } from './types';

  interface Props {
    filteredScrapers: ScraperConfiguration[];
    selectedScrapers: Set<number>;
    allSelected: boolean;
    bulkAction: BulkActionType;
    isProcessing: boolean;
    processProgress: number;
    isSuperAdmin: boolean;
    searchTerm: string;
    filterStatus: string;
    onSearchChange: (value: string) => void;
    onStatusChange: (value: string) => void;
    onToggleSelectAll: () => void;
    onToggleSelectScraper: (id: number) => void;
    onBulkActionChange: (action: BulkActionType) => void;
    onExecute: () => void;
    onDuplicate: () => void;
    onExport: () => void;
  }

  let {
    filteredScrapers,
    selectedScrapers,
    allSelected,
    bulkAction,
    isProcessing,
    processProgress,
    isSuperAdmin,
    searchTerm,
    filterStatus,
    onSearchChange,
    onStatusChange,
    onToggleSelectAll,
    onToggleSelectScraper,
    onBulkActionChange,
    onExecute,
    onDuplicate,
    onExport
  }: Props = $props();

  function getStatusIcon(status: string) {
    switch (status?.toLowerCase()) {
      case 'running': return Activity;
      case 'idle': return Clock;
      case 'error': return XCircle;
      default: return Clock;
    }
  }

  function getStatusVariant(status: string): 'default' | 'secondary' | 'destructive' | 'outline' {
    switch (status?.toLowerCase()) {
      case 'running': return 'default';
      case 'idle': return 'secondary';
      case 'error': return 'destructive';
      default: return 'outline';
    }
  }
</script>

<div class="space-y-6">
  <Card>
    <CardHeader>
      <CardTitle>Filters & Selection</CardTitle>
      <CardDescription>Filter and select scrapers for bulk operations</CardDescription>
    </CardHeader>
    <CardContent class="space-y-4">
      <div class="grid grid-cols-1 md:grid-cols-3 gap-4">
        <div>
          <label for="search" class="text-sm font-medium">Search</label>
          <Input
            id="search"
            value={searchTerm}
            oninput={(e) => onSearchChange((e.currentTarget as HTMLInputElement).value)}
            placeholder="Search scrapers..."
            class="mt-1"
          />
        </div>
        <div>
          <label for="status-filter" class="text-sm font-medium">Status</label>
          <Select.Root value={filterStatus} onValueChange={(value: string) => onStatusChange(value)} type="single">
            <Select.Trigger class="mt-1">
              <span>Select...</span>
            </Select.Trigger>
            <Select.Content>
              <Select.Item value="all">All Status</Select.Item>
              <Select.Item value="running">Running</Select.Item>
              <Select.Item value="idle">Idle</Select.Item>
              <Select.Item value="error">Error</Select.Item>
            </Select.Content>
          </Select.Root>
        </div>
        <div class="flex items-end">
          <Button onclick={onToggleSelectAll} variant="outline" class="w-full">
            {allSelected ? 'Deselect All' : 'Select All'}
          </Button>
        </div>
      </div>
    </CardContent>
  </Card>

  <Card>
    <CardHeader>
      <CardTitle>Scrapers ({filteredScrapers.length})</CardTitle>
      <CardDescription>Select scrapers for bulk operations</CardDescription>
    </CardHeader>
    <CardContent>
      {#if filteredScrapers.length === 0}
        <div class="text-center py-8 text-muted-foreground">
          <Activity class="h-12 w-12 mx-auto mb-4 opacity-50" />
          <p>No scrapers match your filters</p>
        </div>
      {:else}
        <div class="space-y-3" data-testid="bulk-scraper-list">
          {#each filteredScrapers as scraper (scraper.id)}
            <div class="flex items-center space-x-4 p-3 border rounded-lg hover:bg-gray-50" data-testid="bulk-scraper-item">
              <Checkbox
                checked={selectedScrapers.has(scraper.id)}
                onCheckedChange={() => onToggleSelectScraper(scraper.id)}
              />

              <div class="flex-1 min-w-0">
                <div class="flex items-center space-x-3">
                  <h4 class="font-medium truncate">{scraper.name}</h4>
                  <Badge variant={getStatusVariant(scraper.status)}>
                    {@const StatusIcon = getStatusIcon(scraper.status)}
                    <StatusIcon class="h-3 w-3 mr-1" />
                    {scraper.status}
                  </Badge>
                </div>
                <p class="text-sm text-muted-foreground truncate">{scraper.description}</p>
              </div>

              <div class="flex items-center space-x-2">
                <span class="text-sm text-muted-foreground">
                  {scraper.lastRun ? new Date(scraper.lastRun).toLocaleDateString() : 'Never run'}
                </span>
                <Button variant="ghost" size="sm" onclick={() => goto(`/admin/scrapers/${scraper.id}`)}>
                  <Edit class="h-4 w-4" />
                </Button>
              </div>
            </div>
          {/each}
        </div>
      {/if}
    </CardContent>
  </Card>

  {#if selectedScrapers.size > 0}
    <Card>
      <CardHeader>
        <CardTitle>Bulk Actions</CardTitle>
        <CardDescription>Perform actions on {selectedScrapers.size} selected scrapers</CardDescription>
      </CardHeader>
      <CardContent class="space-y-4">
        <div class="grid grid-cols-2 md:grid-cols-4 gap-4">
          <Button
            onclick={() => onBulkActionChange('start')}
            disabled={isProcessing}
            variant={bulkAction === 'start' ? 'default' : 'outline'}
            class="w-full"
          >
            <Play class="h-4 w-4 mr-2" />
            Start All
          </Button>
          <Button
            onclick={() => onBulkActionChange('stop')}
            disabled={isProcessing}
            variant={bulkAction === 'stop' ? 'default' : 'outline'}
            class="w-full"
          >
            <Square class="h-4 w-4 mr-2" />
            Stop All
          </Button>
          <Button
            onclick={() => onBulkActionChange('restart')}
            disabled={isProcessing}
            variant={bulkAction === 'restart' ? 'default' : 'outline'}
            class="w-full"
          >
            <RefreshCw class="h-4 w-4 mr-2" />
            Restart All
          </Button>
          <Button
            onclick={() => onBulkActionChange('enable')}
            disabled={isProcessing}
            variant={bulkAction === 'enable' ? 'default' : 'outline'}
            class="w-full"
          >
            <CheckCircle class="h-4 w-4 mr-2" />
            Enable All
          </Button>
          <Button
            onclick={() => onBulkActionChange('disable')}
            disabled={isProcessing}
            variant={bulkAction === 'disable' ? 'default' : 'outline'}
            class="w-full"
          >
            <XCircle class="h-4 w-4 mr-2" />
            Disable All
          </Button>
          <Button onclick={onDuplicate} disabled={isProcessing} variant="outline" class="w-full">
            <Copy class="h-4 w-4 mr-2" />
            Duplicate
          </Button>
          <Button onclick={onExport} disabled={isProcessing} variant="outline" class="w-full">
            <Download class="h-4 w-4 mr-2" />
            Export
          </Button>
          {#if isSuperAdmin}
            <Button
              onclick={() => onBulkActionChange('delete')}
              disabled={isProcessing}
              variant={bulkAction === 'delete' ? 'destructive' : 'outline'}
              class="w-full"
            >
              <Trash2 class="h-4 w-4 mr-2" />
              Delete All
            </Button>
          {/if}
        </div>

        {#if bulkAction}
          <div class="border-t pt-4" data-testid="bulk-action-confirm">
            <div class="flex items-center justify-between mb-4">
              <div>
                <h4 class="font-medium">Confirm Bulk Action</h4>
                <p class="text-sm text-muted-foreground">
                  {bulkAction} {selectedScrapers.size} selected scrapers
                </p>
              </div>
              <div class="flex items-center space-x-2">
                <Button variant="outline" onclick={() => onBulkActionChange('')}>
                  Cancel
                </Button>
                <Button onclick={onExecute} disabled={isProcessing}>
                  {#if isProcessing}
                    <LoadingSpinner size="sm" />
                  {:else}
                    <Zap class="h-4 w-4 mr-2" />
                  {/if}
                  Execute
                </Button>
              </div>
            </div>

            {#if isProcessing}
              <div class="space-y-2">
                <div class="flex items-center justify-between text-sm">
                  <span>Progress</span>
                  <span>{processProgress}%</span>
                </div>
                <Progress value={processProgress} class="h-2" />
              </div>
            {/if}
          </div>
        {/if}
      </CardContent>
    </Card>
  {/if}
</div>
