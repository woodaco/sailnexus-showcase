<script lang="ts">
  import {
    CheckCircle,
    AlertCircle,
    AlertTriangle,
    Info,
    X,
    Anchor
  } from '@lucide/svelte';
  import { notifications, type Notification } from '../../stores/toastStore.svelte';
  import { cn } from "$lib/utils";
  import * as Button from "$lib/components/ui/button";

  interface Props {
    notification: Notification;
  }

  let { notification }: Props = $props();

  let element: HTMLDivElement;
  let progressElement = $state<HTMLDivElement | undefined>();

  // Auto-dismiss is handled by the toastStore's setTimeout in add().
  // Do NOT add a duplicate setTimeout here - it causes a race condition where
  // the component is unmounted mid-transition when both timers fire.

  function handleDismiss() {
    notifications.remove(notification.id);
  }

  function handleAction() {
    if (notification.action) {
      notification.action.handler();
      handleDismiss();
    }
  }

  function getIcon(type: string) {
    switch (type) {
      case 'success':
        return CheckCircle;
      case 'error':
        return AlertCircle;
      case 'warning':
        return AlertTriangle;
      case 'boat':
        return Anchor;
      default:
        return Info;
    }
  }

  let IconComponent = $derived(getIcon(notification.type));

  // Determine classes based on notification type, using shadcn-svelte's color variables.
  // `title` and `body` are intentionally the same token as `icon` so all foreground
  // text shares the contrast-pair of the saturated background. Using
  // `text-muted-foreground` on a saturated red/amber/green background produced
  // dusty low-contrast body copy that failed WCAG AA (T-0434).
  const typeClasses = $derived.by(() => {
    switch (notification.type) {
      case 'success':
        return {
          bg: 'bg-success/80',
          border: 'border-success',
          icon: 'text-success-foreground',
          title: 'text-success-foreground',
          body: 'text-success-foreground',
          progress: 'bg-success'
        };
      case 'error':
        return {
          bg: 'bg-destructive/80',
          border: 'border-destructive',
          icon: 'text-destructive-foreground',
          title: 'text-destructive-foreground',
          body: 'text-destructive-foreground',
          progress: 'bg-destructive'
        };
      case 'warning':
        return {
          bg: 'bg-warning/80',
          border: 'border-warning',
          icon: 'text-warning-foreground',
          title: 'text-warning-foreground',
          body: 'text-warning-foreground',
          progress: 'bg-warning'
        };
      case 'boat':
        return {
          bg: 'bg-primary/80',
          border: 'border-primary',
          icon: 'text-primary-foreground',
          title: 'text-primary-foreground',
          body: 'text-primary-foreground',
          progress: 'bg-primary'
        };
      default:
        return {
          bg: 'bg-muted/80',
          border: 'border-border',
          icon: 'text-muted-foreground',
          title: 'text-foreground',
          body: 'text-foreground',
          progress: 'bg-muted-foreground'
        };
    }
  });

</script>

<!--
  No in:/out: transitions on this element. The parent +layout.svelte applies
  crossfade transitions on the wrapper div. Having both causes a double-opacity
  multiplication that makes the toast invisible to Playwright during the first
  few hundred milliseconds.
-->
<div
  bind:this={element}
  data-testid="notification-toast"
  data-type={notification.type}
  role="alert"
  aria-live="assertive"
  class="w-full max-w-xs sm:max-w-sm md:max-w-md pointer-events-auto z-[var(--z-toast)] px-2 sm:px-0"
>
  <div
    data-testid={`toast-${notification.type}`}
    class={cn(
    "overflow-hidden shadow-lg rounded-xl backdrop-blur-md border",
    typeClasses.bg,
    typeClasses.border
  )}>
    <div class="p-4">
      <div class="flex items-start space-x-3">
        <!-- Icon -->
        <div class="flex-shrink-0 mt-0.5">
          {#if IconComponent}
            <IconComponent class={cn("w-6 h-6", typeClasses.icon)} />
          {/if}
        </div>

        <!-- Content -->
        <div class="flex-1 min-w-0">
          <h4 class={cn("text-sm sm:text-base font-semibold mb-1", typeClasses.title)}>
            {notification.title}
          </h4>
          <p class={cn("text-xs sm:text-sm opacity-95", typeClasses.body)}>
            {notification.message}
          </p>

          <!-- Action Button -->
          {#if notification.action}
            <div class="mt-3">
              <Button.Root
                variant="link"
                onclick={handleAction}
                class="h-auto p-0 text-sm"
              >
                {notification.action.label}
              </Button.Root>
            </div>
          {/if}
        </div>

        <!-- Dismiss Button -->
        <div class="flex-shrink-0">
          <Button.Root
            variant="ghost"
            size="icon"
            onclick={handleDismiss}
            class="rounded-full hover:scale-110 active:scale-90 transition-transform duration-200"
            aria-label="Dismiss notification"
          >
            <X class="w-5 h-5" />
          </Button.Root>
        </div>
      </div>
    </div>

    <!-- Progress Bar (for timed notifications) -->
    {#if notification.duration && notification.duration > 0}
      <div class="h-1 bg-border">
        <div
          bind:this={progressElement}
          class={cn("h-full transition-all ease-linear origin-left", typeClasses.progress)}
          style="width: 100%; animation: progress {notification.duration}ms linear forwards;"
        ></div>
      </div>
    {/if}
  </div>
</div>

<style>
  @keyframes progress {
    from {
      transform: scaleX(1);
    }
    to {
      transform: scaleX(0);
    }
  }
</style>
