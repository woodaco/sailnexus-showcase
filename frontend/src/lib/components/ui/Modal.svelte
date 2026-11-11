<script lang="ts">
  import { X } from '@lucide/svelte';
  import { fade, fly } from 'svelte/transition';
  import { cubicOut } from 'svelte/easing';

  interface Props {
    open?: boolean;
    title?: string;
    size?: 'sm' | 'md' | 'lg' | 'xl' | 'full';
    persistent?: boolean;
    closeOnEscape?: boolean;
    closeOnBackdrop?: boolean;
    showCloseButton?: boolean;
    className?: string;
    children?: import('svelte').Snippet;
    header?: import('svelte').Snippet;
    footer?: import('svelte').Snippet;
    onclose?: () => void;
    onopen?: () => void;
    'data-testid'?: string;
  }

  let {
    open = $bindable(false),
    title = '',
    size = 'md',
    persistent = false,
    closeOnEscape = true,
    closeOnBackdrop = true,
    showCloseButton = true,
    className = '',
    children,
    header,
    footer,
    onclose,
    onopen,
    'data-testid': dataTestId,
    ...restProps
  }: Props = $props();

  let modalElement = $state<HTMLDivElement>();
  let backdropElement = $state<HTMLDivElement>();
  let previouslyFocused: HTMLElement | null = null;
  const titleId = `modal-title-${Math.random().toString(36).slice(2, 9)}`;

  function getSizeClasses() {
    switch (size) {
      case 'sm':
        return 'max-w-md';
      case 'lg':
        return 'max-w-4xl';
      case 'xl':
        return 'max-w-6xl';
      case 'full':
        return 'w-full h-full max-h-screen md:max-w-7xl'; // Adjusted for better responsiveness
      default:
        return 'max-w-2xl';
    }
  }

  let modalContentClasses = $derived.by(() => {
    return [
      'modal-content',
      getSizeClasses(),
      'w-full',
      size === 'full' ? 'h-full' : 'max-h-[90vh]',
      className
    ].filter(Boolean).join(' ');
  });

  function closeModal() {
    if (persistent) return;
    open = false;
    onclose?.();
  }

  function getFocusableElements(root: HTMLElement | undefined): HTMLElement[] {
    if (!root) return [];
    return Array.from(
      root.querySelectorAll<HTMLElement>(
        'a[href], button:not([disabled]), textarea:not([disabled]), input:not([disabled]), select:not([disabled]), [tabindex]:not([tabindex="-1"])'
      )
    ).filter((el) => !el.hasAttribute('aria-hidden'));
  }

  function handleKeydown(event: KeyboardEvent) {
    if (event.key === 'Escape' && closeOnEscape) {
      event.stopPropagation();
      closeModal();
      return;
    }
    // Focus trap on Tab
    if (event.key === 'Tab') {
      const focusables = getFocusableElements(modalElement);
      if (focusables.length === 0) {
        event.preventDefault();
        modalElement?.focus();
        return;
      }
      const first = focusables[0];
      const last = focusables[focusables.length - 1];
      const active = document.activeElement as HTMLElement | null;
      if (event.shiftKey && (active === first || active === modalElement)) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && active === last) {
        event.preventDefault();
        first.focus();
      }
    }
  }

  function handleBackdropClick(event: MouseEvent) {
    if (event.target === backdropElement && closeOnBackdrop) {
      closeModal();
    }
  }

  // Focus management + restoration
  $effect(() => {
    if (open) {
      previouslyFocused = (document.activeElement as HTMLElement | null) ?? null;
      onopen?.();
      // Focus the first focusable element, falling back to the container
      queueMicrotask(() => {
        const focusables = getFocusableElements(modalElement);
        if (focusables.length > 0) {
          focusables[0].focus();
        } else {
          modalElement?.focus();
        }
      });
      // Prevent body scroll
      document.body.style.overflow = 'hidden';
    } else {
      // Restore body scroll
      document.body.style.overflow = '';
      // Restore focus to the element that opened the modal
      if (previouslyFocused && document.body.contains(previouslyFocused)) {
        previouslyFocused.focus();
      }
      previouslyFocused = null;
    }

    // Cleanup on unmount
    return () => {
      document.body.style.overflow = '';
    };
  });
</script>

<!-- Modal Portal -->
{#if open}
  <div
    class="fixed inset-0 z-[var(--z-modal)] flex items-center justify-center p-4 sm:p-6 lg:p-8"
    onkeydown={handleKeydown}
    role="dialog"
    aria-modal="true"
    aria-labelledby={title ? titleId : undefined}
    tabindex="-1"
  >
    <!-- Backdrop (presentational: click handled, keyboard handled by dialog ESC) -->
    <div
      bind:this={backdropElement}
      class="fixed inset-0 bg-black/50 backdrop-blur-sm"
      onclick={handleBackdropClick}
      aria-hidden="true"
      transition:fade={{ duration: 200 }}
    ></div>

    <!-- Modal Container -->
    <div
      bind:this={modalElement}
      class="relative flex flex-col rounded-2xl shadow-depth-5 bg-card dark:bg-neutral-900 {modalContentClasses}"
      transition:fly={{ y: 20, duration: 300, easing: cubicOut }}
      tabindex="-1"
      data-testid={dataTestId}
      {...restProps}
    >
      <!-- Header -->
      {#if header}
        <div class="px-6 py-4 border-b border-border dark:border-neutral-800">
          {@render header()}
        </div>
      {:else if title || showCloseButton}
        <div class="px-6 py-4 border-b border-border dark:border-neutral-800">
          <div class="flex items-center justify-between">
            {#if title}
              <h2 id={titleId} class="text-xl font-semibold text-neutral-900 dark:text-white">
                {title}
              </h2>
            {:else}
              <div></div>
            {/if}

            {#if showCloseButton}
              <button
                type="button"
                onclick={closeModal}
                class="p-1.5 rounded-full text-neutral-500 hover:bg-neutral-100 dark:hover:bg-neutral-700 transition-colors"
                aria-label="Close modal"
              >
                <X class="w-5 h-5" />
              </button>
            {/if}
          </div>
        </div>
      {/if}

      <!-- Body -->
      {#if children}
        <div class="p-6 overflow-y-auto flex-1">
          {@render children()}
        </div>
      {/if}

      <!-- Footer -->
      {#if footer}
        <div class="px-6 py-4 border-t border-border dark:border-neutral-800 bg-neutral-50 dark:bg-neutral-800/50 flex justify-end space-x-2">
          {@render footer()}
        </div>
      {/if}
    </div>
  </div>
{/if}
