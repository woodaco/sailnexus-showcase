<script lang="ts">
  import { Upload } from '@lucide/svelte';
  import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
  import { Button } from '$lib/components/ui/button';
  import { Progress } from '$lib/components/ui/progress';
  import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';

  interface Props {
    importData: string;
    isProcessing: boolean;
    processProgress: number;
    onImport: () => void;
  }

  let {
    importData = $bindable(),
    isProcessing,
    processProgress,
    onImport
  }: Props = $props();
</script>

<Card>
  <CardHeader>
    <CardTitle>Import Scrapers</CardTitle>
    <CardDescription>Import scrapers from JSON configuration</CardDescription>
  </CardHeader>
  <CardContent class="space-y-4">
    <div>
      <label for="json-config" class="text-sm font-medium">JSON Configuration</label>
      <textarea
        id="json-config"
        bind:value={importData}
        placeholder="Paste JSON configuration here..."
        class="w-full h-64 p-3 mt-1 border rounded-lg font-mono text-sm"
      ></textarea>
    </div>

    <div class="flex items-center justify-between">
      <div class="text-sm text-muted-foreground">
        Import format: Array of scraper configurations in JSON format
      </div>
      <div class="flex items-center space-x-2">
        <Button variant="outline" onclick={() => { importData = ''; }}>
          Clear
        </Button>
        <Button onclick={onImport} disabled={!importData.trim() || isProcessing}>
          {#if isProcessing}
            <LoadingSpinner size="sm" />
          {:else}
            <Upload class="h-4 w-4 mr-2" />
          {/if}
          Import
        </Button>
      </div>
    </div>

    {#if isProcessing}
      <div class="space-y-2">
        <div class="flex items-center justify-between text-sm">
          <span>Import Progress</span>
          <span>{processProgress}%</span>
        </div>
        <Progress value={processProgress} class="h-2" />
      </div>
    {/if}
  </CardContent>
</Card>
