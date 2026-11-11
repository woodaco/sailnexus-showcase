<script lang="ts">
  import { Inbox } from '@lucide/svelte';
  import { Button } from '$lib/components/ui/button';
  import type { Component } from 'svelte';

  interface Props {
    title: string;
    message: string;
    icon?: Component;
    actionLabel?: string;
    onAction?: () => void;
  }

  let {
    title,
    message,
    icon: Icon = Inbox,
    actionLabel,
    onAction
  }: Props = $props();
</script>

<div class="flex flex-col items-center justify-center text-center p-8">
  <div class="mb-3 flex items-center justify-center w-12 h-12 rounded-full bg-muted text-muted-foreground">
    <Icon class="w-6 h-6" />
  </div>
  <h3 class="text-base font-semibold text-foreground mb-1">{title}</h3>
  <p class="text-sm text-muted-foreground max-w-xs">{message}</p>
  {#if actionLabel && onAction}
    <Button variant="outline" size="sm" class="mt-4" onclick={onAction}>
      {actionLabel}
    </Button>
  {/if}
</div>
