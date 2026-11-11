<script lang="ts">
    import { Lock } from '@lucide/svelte';
    import { Button } from '$lib/components/ui/button';
    import type { Snippet } from 'svelte';
    import { goto } from '$app/navigation';

    interface Props {
        teaser?: string;
        children: Snippet;
    }

    let { teaser = 'Upgrade to unlock this analysis', children }: Props = $props();
</script>

<div class="relative">
    <div class="blur-sm pointer-events-none select-none" aria-hidden="true">
        {@render children()}
    </div>
    <div class="absolute inset-0 flex flex-col items-center justify-center bg-card/80 dark:bg-neutral-900/80 backdrop-blur-sm rounded-xl">
        <Lock class="h-8 w-8 text-ocean-500 mb-2" />
        <p class="text-sm font-medium text-neutral-900 dark:text-white">Upgrade to Pro</p>
        <p class="text-xs text-muted-foreground mt-1 text-center max-w-xs px-4">{teaser}</p>
        <Button variant="outline" size="sm" class="mt-3" onclick={() => goto('/app/settings')}>
            View Plans
        </Button>
    </div>
</div>
