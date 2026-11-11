<script lang="ts">
    import Button from '$lib/components/ui/Button.svelte';
    import { Bell } from '@lucide/svelte';
</script>

<div data-testid="empty-state" class="max-w-2xl mx-auto py-12 text-center">
    <div class="relative mx-auto w-28 h-28 mb-6">
        <div class="absolute inset-0 bg-gradient-to-br from-ocean-400 to-aqua-500 rounded-full opacity-20 animate-pulse"></div>
        <div class="absolute inset-3 bg-white dark:bg-neutral-800 rounded-full flex items-center justify-center shadow-lg">
            <Bell class="w-11 h-11 text-ocean-500" />
        </div>
    </div>
    <h3 class="text-2xl font-bold text-neutral-900 dark:text-white mb-2">
        Set up your market monitor
    </h3>
    <p class="text-neutral-500 dark:text-neutral-400 max-w-md mx-auto mb-6">
        Watch boats for price drops, save searches for new matches, or let AI find deals for
        you. Start by browsing listings or searching for boats.
    </p>
    <Button href="/app/boat-listings" variant="primary" data-testid="empty-state-cta">
        Start browsing boats
    </Button>
</div>
