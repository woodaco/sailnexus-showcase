<script lang="ts">
  interface Props {
    variant?: 'default' | 'elevated' | 'outlined' | 'glass' | 'gradient';
    padding?: 'none' | 'sm' | 'md' | 'lg' | 'xl';
    hoverEffect?: boolean;
    clickable?: boolean;
    class?: string;
    children?: import('svelte').Snippet;
    header?: import('svelte').Snippet;
    footer?: import('svelte').Snippet;
    onclick?: (event: MouseEvent | KeyboardEvent) => void;
    'aria-label'?: string;
    'data-testid'?: string;
  }

  let {
    variant = 'default',
    padding = 'md',
    hoverEffect = false,
    clickable = false,
    class: customClass = '',
    children,
    header,
    footer,
    onclick,
    'aria-label': ariaLabel,
    ...restProps
  }: Props = $props();

  function getCardClasses() {
    const classes = [
      'rounded-xl',
      'overflow-hidden',
      'transition-all',
      'duration-300',
      'ease-in-out'
    ];

    if (variant === 'default') {
      classes.push('bg-card', 'dark:bg-neutral-900', 'shadow-depth-1');
    } else if (variant === 'elevated') {
      classes.push('bg-card', 'dark:bg-neutral-900', 'shadow-depth-2');
    } else if (variant === 'outlined') {
      classes.push('bg-card', 'dark:bg-neutral-900', 'border', 'border-neutral-200', 'dark:border-neutral-800', 'shadow-none');
    } else if (variant === 'glass') {
      classes.push('bg-card/70', 'dark:bg-neutral-900/70', 'backdrop-blur-xl', 'border', 'border-white/20', 'dark:border-white/10', 'shadow-glass');
    } else if (variant === 'gradient') {
      classes.push('bg-gradient-to-br', 'from-ocean-500/10', 'via-aqua-500/5', 'to-transparent', 'backdrop-blur-sm', 'border', 'border-ocean-200/50', 'shadow-ocean');
    }

    if (hoverEffect || clickable) {
      classes.push('hover:shadow-depth-3', 'hover:-translate-y-0.5');
    }
    if (clickable) {
      classes.push('cursor-pointer');
    }

    classes.push(customClass);

    return classes.filter(Boolean).join(' ');
  }

  function getPaddingClass() {
    if (padding === 'none') return 'p-0';
    if (padding === 'sm') return 'p-4';
    if (padding === 'md') return 'p-6';
    if (padding === 'lg') return 'p-8';
    if (padding === 'xl') return 'p-10';
    return '';
  }

  function handleClick(event: MouseEvent) {
    if (clickable && onclick) {
      onclick(event);
    }
  }

  function handleKeyDown(event: KeyboardEvent) {
    if (clickable && onclick && (event.key === 'Enter' || event.key === ' ')) {
      event.preventDefault();
      onclick(event);
    }
  }
</script>

<svelte:element
  this={clickable ? 'button' : 'div'}
  class={getCardClasses()}
  onclick={clickable ? handleClick : undefined}
  onkeydown={clickable ? handleKeyDown : undefined}
  type={clickable ? 'button' : undefined}
  aria-label={clickable ? ariaLabel : undefined}
  {...restProps}
>
  <!-- Header -->
  {#if header}
    <div class="px-6 py-4 border-b border-neutral-200 dark:border-neutral-800">
      {@render header()}
    </div>
  {/if}

  <!-- Body -->
  {#if children}
    <div class="{getPaddingClass()} h-full">
      {@render children()}
    </div>
  {/if}

  <!-- Footer -->
  {#if footer}
    <div class="px-6 py-4 border-t border-neutral-200 dark:border-neutral-800 bg-neutral-50 dark:bg-neutral-800/50">
      {@render footer()}
    </div>
  {/if}
</svelte:element>

<style>
  /* No specific styles needed here, Tailwind handles everything */
</style>
