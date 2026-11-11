<script lang="ts">
  import { Settings, CheckCircle, XCircle } from '@lucide/svelte';
  import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
  import { Button } from '$lib/components/ui/button';
  import type { BulkOperationResult } from './types';

  interface Props {
    results: BulkOperationResult[];
    onClear: () => void;
  }

  let { results, onClear }: Props = $props();
</script>

<Card>
  <CardHeader>
    <CardTitle>Operation Results</CardTitle>
    <CardDescription>Results from the last bulk operation</CardDescription>
  </CardHeader>
  <CardContent>
    {#if results.length === 0}
      <div class="text-center py-8 text-muted-foreground">
        <Settings class="h-12 w-12 mx-auto mb-4 opacity-50" />
        <p>No operations performed yet</p>
      </div>
    {:else}
      <div class="space-y-3">
        {#each results as result}
          <div class="flex items-center justify-between p-3 border rounded-lg {result.success ? 'border-green-200 bg-green-50' : 'border-red-200 bg-red-50'}">
            <div class="flex items-center space-x-3">
              {#if result.success}
                <CheckCircle class="h-5 w-5 text-green-600" />
              {:else}
                <XCircle class="h-5 w-5 text-red-600" />
              {/if}
              <div>
                <p class="font-medium">{result.scraperName}</p>
                <p class="text-sm text-muted-foreground">Action: {result.action}</p>
              </div>
            </div>
            <div class="text-right">
              <p class="text-sm {result.success ? 'text-green-700' : 'text-red-700'}">
                {result.message}
              </p>
            </div>
          </div>
        {/each}
      </div>

      <div class="mt-4 pt-4 border-t">
        <div class="flex items-center justify-between text-sm">
          <span>
            {results.filter((r) => r.success).length} succeeded,
            {results.filter((r) => !r.success).length} failed
          </span>
          <Button variant="outline" size="sm" onclick={onClear}>
            Clear Results
          </Button>
        </div>
      </div>
    {/if}
  </CardContent>
</Card>
