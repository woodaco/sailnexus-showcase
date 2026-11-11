<script lang="ts">
  import { Download, AlertTriangle } from '@lucide/svelte';
  import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '$lib/components/ui/card';
  import { Button } from '$lib/components/ui/button';
  import { Alert, AlertDescription } from '$lib/components/ui/alert';

  interface Props {
    selectedCount: number;
    onExport: () => void;
  }

  let { selectedCount, onExport }: Props = $props();
</script>

<Card>
  <CardHeader>
    <CardTitle>Export Scrapers</CardTitle>
    <CardDescription>Export selected scrapers to JSON format</CardDescription>
  </CardHeader>
  <CardContent class="space-y-4">
    <div class="text-sm text-muted-foreground">
      Select scrapers from the Bulk Actions tab, then click Export to download their configurations.
    </div>

    {#if selectedCount === 0}
      <Alert>
        <AlertTriangle class="h-4 w-4" />
        <AlertDescription>
          No scrapers selected. Go to the Bulk Actions tab to select scrapers for export.
        </AlertDescription>
      </Alert>
    {:else}
      <div class="flex items-center justify-between p-4 border rounded-lg">
        <div>
          <p class="font-medium">{selectedCount} scrapers selected</p>
          <p class="text-sm text-muted-foreground">Ready for export</p>
        </div>
        <Button onclick={onExport}>
          <Download class="h-4 w-4 mr-2" />
          Export JSON
        </Button>
      </div>
    {/if}
  </CardContent>
</Card>
