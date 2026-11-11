<script lang="ts">
    import { Brain } from '@lucide/svelte';

    interface Props {
        message?: string;
        estimatedTime?: string;
    }

    let { message = 'Analyzing...', estimatedTime = '10-20 seconds' }: Props = $props();
</script>

<div class="flex flex-col items-center justify-center py-12 text-muted-foreground">
    <Brain class="h-10 w-10 animate-pulse mb-3" />
    <p class="text-sm font-medium">{message}</p>
    <p class="text-xs mt-1">Estimated time: {estimatedTime}</p>
</div>
