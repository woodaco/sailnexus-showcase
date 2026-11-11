<script lang="ts">
  import { AlertTriangle, RefreshCw } from '@lucide/svelte';
  import { Button } from '$lib/components/ui/button';

  interface Props {
    message: string;
    section?: string;
    onRetry?: () => void;
  }

  let { message, section, onRetry }: Props = $props();
  let loading = $state(false);

  async function handleRetry() {
    if (!onRetry) return;
    loading = true;
    try {
      await onRetry();
    } finally {
      loading = false;
    }
  }
</script>

<div class="flex items-center justify-between gap-3 p-3 rounded-lg border bg-destructive/10 border-destructive/20 text-destructive">
  <div class="flex items-center gap-2 min-w-0">
    <AlertTriangle class="w-5 h-5 flex-shrink-0" />
    <p class="text-sm min-w-0">
      {#if section}<span class="font-semibold">{section}:</span>{/if}
      <span>{message}</span>
    </p>
  </div>
  {#if onRetry}
    <Button variant="outline" size="sm" class="flex-shrink-0 border-destructive/30 text-destructive hover:bg-destructive/10" onclick={handleRetry} disabled={loading}>
      <RefreshCw class="w-3.5 h-3.5 mr-1.5 {loading ? 'animate-spin' : ''}" />
      {loading ? 'Retrying...' : 'Retry'}
    </Button>
  {/if}
</div>
