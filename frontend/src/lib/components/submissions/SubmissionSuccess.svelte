<script lang="ts">
  import { goto } from '$app/navigation';
  import { Check, Eye, Plus, LayoutDashboard, Clock, ChevronRight } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import * as Button from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { cn } from '$lib/utils';
  import { fade, scale } from 'svelte/transition';

  interface Props {
    entityType: 'listing' | 'model';
    entityId: number;
    status: 'Approved' | 'Pending';
    title?: string;
    onClose?: () => void;
  }

  let {
    entityType,
    entityId,
    status,
    title = '',
    onClose
  }: Props = $props();

  const isApproved = $derived(status === 'Approved');
  const entityLabel = $derived(entityType === 'listing' ? 'Boat Listing' : 'Boat Model');

  function viewSubmission() {
    if (entityType === 'listing') {
      goto(`/app/boat-listings/${entityId}`);
    } else {
      goto(`/app/boats/${entityId}`);
    }
  }

  function submitAnother() {
    if (entityType === 'listing') {
      goto('/app/submit-listing');
    } else {
      goto('/app/submit-model');
    }
    onClose?.();
  }

  function goToDashboard() {
    goto('/app/dashboard');
    onClose?.();
  }

  function goToSubmissions() {
    goto('/app/my-submissions');
    onClose?.();
  }
</script>

<div
  class="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/50 backdrop-blur-sm"
  transition:fade={{ duration: 200 }}
>
  <div
    class="w-full max-w-md"
    transition:scale={{ start: 0.95, duration: 200 }}
  >
    <Card.Root class="overflow-hidden">
      <!-- Success Header with Animation -->
      <div class={cn(
        "relative overflow-hidden px-6 py-8 text-center",
        isApproved
          ? "bg-gradient-to-br from-green-500 to-emerald-600"
          : "bg-gradient-to-br from-blue-500 to-indigo-600"
      )}>
        <!-- Confetti-like decorations -->
        <div class="absolute inset-0 overflow-hidden">
          <div class="absolute top-4 left-8 w-2 h-2 bg-white/30 rounded-full animate-bounce" style="animation-delay: 0.1s"></div>
          <div class="absolute top-12 right-12 w-3 h-3 bg-white/20 rounded-full animate-bounce" style="animation-delay: 0.3s"></div>
          <div class="absolute bottom-8 left-16 w-2 h-2 bg-white/25 rounded-full animate-bounce" style="animation-delay: 0.5s"></div>
          <div class="absolute bottom-4 right-8 w-2 h-2 bg-white/30 rounded-full animate-bounce" style="animation-delay: 0.2s"></div>
          <div class="absolute top-6 left-1/3 w-1.5 h-1.5 bg-white/20 rounded-full animate-bounce" style="animation-delay: 0.4s"></div>
        </div>

        <!-- Icon -->
        <div class="relative mx-auto mb-4">
          <div class="w-20 h-20 mx-auto bg-white/20 rounded-full flex items-center justify-center animate-pulse">
            {#if isApproved}
              <Check class="w-10 h-10 text-white" strokeWidth={3} />
            {:else}
              <Clock class="w-10 h-10 text-white" />
            {/if}
          </div>
        </div>

        <!-- Title -->
        <h2 class="text-2xl font-bold text-white mb-2">
          {#if isApproved}
            Congratulations!
          {:else}
            Submission Received!
          {/if}
        </h2>

        <p class="text-white/90">
          Your {entityLabel.toLowerCase()} has been
          {#if isApproved}
            <span class="font-semibold">approved and is now live!</span>
          {:else}
            <span class="font-semibold">submitted for review.</span>
          {/if}
        </p>
      </div>

      <!-- Content -->
      <Card.Content class="p-6 space-y-4">
        <!-- Title if provided -->
        {#if title}
          <div class="text-center pb-4 border-b">
            <p class="text-sm text-muted-foreground mb-1">{entityLabel}</p>
            <p class="font-semibold text-lg">{title}</p>
          </div>
        {/if}

        <!-- Status Badge -->
        <div class="flex justify-center">
          <Badge
            variant={isApproved ? 'default' : 'secondary'}
            class={cn(
              "px-4 py-1.5 text-sm",
              isApproved
                ? "bg-green-100 text-green-800 dark:bg-green-900/30 dark:text-green-400"
                : "bg-blue-100 text-blue-800 dark:bg-blue-900/30 dark:text-blue-400"
            )}
          >
            {#if isApproved}
              <Check class="w-4 h-4 mr-1.5" />
              Approved & Live
            {:else}
              <Clock class="w-4 h-4 mr-1.5" />
              Pending Review
            {/if}
          </Badge>
        </div>

        <!-- Next Steps -->
        <div class="space-y-2">
          <p class="text-sm font-medium text-center text-muted-foreground">What would you like to do next?</p>

          <div class="grid gap-2">
            {#if isApproved}
              <Button.Root
                variant="default"
                onclick={viewSubmission}
                class="w-full justify-between"
              >
                <span class="flex items-center gap-2">
                  <Eye class="w-4 h-4" />
                  View Your {entityLabel}
                </span>
                <ChevronRight class="w-4 h-4" />
              </Button.Root>
            {/if}

            <Button.Root
              variant="outline"
              onclick={submitAnother}
              class="w-full justify-between"
            >
              <span class="flex items-center gap-2">
                <Plus class="w-4 h-4" />
                Submit Another {entityLabel}
              </span>
              <ChevronRight class="w-4 h-4" />
            </Button.Root>

            <Button.Root
              variant="outline"
              onclick={goToSubmissions}
              class="w-full justify-between"
            >
              <span class="flex items-center gap-2">
                <Eye class="w-4 h-4" />
                View My Submissions
              </span>
              <ChevronRight class="w-4 h-4" />
            </Button.Root>

            <Button.Root
              variant="ghost"
              onclick={goToDashboard}
              class="w-full justify-between text-muted-foreground"
            >
              <span class="flex items-center gap-2">
                <LayoutDashboard class="w-4 h-4" />
                Back to Dashboard
              </span>
              <ChevronRight class="w-4 h-4" />
            </Button.Root>
          </div>
        </div>

        <!-- Pending Review Note -->
        {#if !isApproved}
          <div class="pt-4 border-t">
            <p class="text-xs text-center text-muted-foreground">
              Our team typically reviews submissions within 24-48 hours.
              You'll receive a notification once your submission is approved.
            </p>
          </div>
        {/if}
      </Card.Content>
    </Card.Root>
  </div>
</div>
