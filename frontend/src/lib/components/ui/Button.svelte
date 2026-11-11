<script lang="ts">
  import type { Component } from 'svelte';
  import { fade, scale } from 'svelte/transition';

  interface Props {
    variant?: 'primary' | 'secondary' | 'accent' | 'ghost' | 'outline' | 'link' | 'glass' | 'destructive';
    size?: 'sm' | 'md' | 'lg' | 'icon';
    disabled?: boolean;
    loading?: boolean;
    fullWidth?: boolean;
    href?: string;
    type?: 'button' | 'submit' | 'reset';
    form?: string;
    icon?: Component<Record<string, unknown>>;
    iconPosition?: 'left' | 'right';
    children?: import('svelte').Snippet;
    onclick?: (event: MouseEvent) => void;
    onkeypress?: (event: KeyboardEvent) => void;
    className?: string;
    class?: string;
    'aria-label'?: string;
    title?: string;
    loadingText?: string;
    'data-testid'?: string;
  }

  let {
    variant = 'primary',
    size = 'sm',
    disabled = false,
    loading = false,
    fullWidth = false,
    href,
    type = 'button',
    form: formId,
    icon,
    iconPosition = 'left',
    children,
    onclick,
    onkeypress,
    className = '',
    class: classProp = '',
    'aria-label': ariaLabel,
    title,
    loadingText = 'Loading...',
    'data-testid': dataTestId,
    ...restProps
  }: Props = $props();

  let buttonElement = $state<HTMLElement>();

  function getBaseClasses() {
    return 'btn';
  }

  function getVariantClasses(variant: string) {
    switch (variant) {
      case 'secondary':
        return 'btn-secondary';
      case 'accent':
        return 'btn-accent';
      case 'ghost':
        return 'btn-ghost';
      case 'outline':
        return 'btn-outline';
      case 'link':
        return 'btn-link';
      case 'glass':
        return 'btn-glass';
      case 'destructive':
        return 'btn-destructive';
      default:
        return 'btn-primary';
    }
  }

  function getSizeClasses(size: string) {
    switch (size) {
      case 'sm':
        return 'btn-sm';
      case 'lg':
        return 'btn-lg';
      case 'icon':
        return 'btn-icon';
      default:
        return '';
    }
  }

  function getWidthClasses(fullWidth: boolean) {
    return fullWidth ? 'w-full' : '';
  }

  let computedClasses = $derived([
    getBaseClasses(),
    getVariantClasses(variant),
    getSizeClasses(size),
    getWidthClasses(fullWidth),
    className,
    classProp
  ].filter(Boolean).join(' '));

  let iconSize = $derived.by(() => {
    switch (size) {
      case 'sm': return 'w-4 h-4';
      case 'lg': return 'w-6 h-6';
      case 'icon': return 'w-5 h-5';
      default: return 'w-5 h-5';
    }
  });

  let spinnerSize = $derived.by(() => {
    switch (size) {
      case 'sm': return 'spinner-sm';
      case 'lg': return 'spinner-lg';
      default: return '';
    }
  });

  function handleClick(event: MouseEvent) {
    if (disabled || loading) {
      event.preventDefault();
      return;
    }

    onclick?.(event);
  }

  function handleKeyPress(event: KeyboardEvent) {
    onkeypress?.(event);
  }
</script>

<style>
  .btn-glass {
    background-color: rgba(255, 255, 255, 0.3);
    backdrop-filter: blur(12px);
    border: 1px solid rgba(255, 255, 255, 0.2);
    color: white;
    box-shadow: 0 10px 15px -3px rgba(0, 0, 0, 0.1), 0 4px 6px -2px rgba(0, 0, 0, 0.05);
  }

  .btn-glass:hover {
    background-color: rgba(255, 255, 255, 0.4);
  }

  .btn-glass:focus-visible {
    outline: 2px solid rgba(255, 255, 255, 0.5);
    outline-offset: 2px;
  }

  .dark .btn-glass {
    background-color: rgba(64, 64, 64, 0.3);
    border-color: rgba(115, 115, 115, 0.2);
  }

  .dark .btn-glass:hover {
    background-color: rgba(64, 64, 64, 0.4);
  }

  .btn-destructive {
    background-color: rgb(220 38 38);
    color: white;
  }

  .btn-destructive:hover {
    background-color: rgb(185 28 28);
  }

  .btn-destructive:focus-visible {
    outline: 2px solid rgba(220, 38, 38, 0.5);
    outline-offset: 2px;
  }
</style>

{#if href && !disabled}
  <a
    {href}
    {title}
    class={computedClasses}
    aria-label={ariaLabel}
    data-testid={dataTestId}
    {...restProps}
  >
    <div class="flex items-center justify-center space-x-2">
      {#if icon && iconPosition === 'left'}
        {@const IconComponent = icon}
        <IconComponent class={iconSize} />
      {/if}
      
      {#if children}
        {@render children()}
      {/if}
      
      {#if icon && iconPosition === 'right'}
        {@const IconComponent = icon}
        <IconComponent class={iconSize} />
      {/if}
    </div>
  </a>
{:else}
  <button
    bind:this={buttonElement}
    {type}
    form={formId}
    {title}
    {disabled}
    class="{computedClasses} relative overflow-hidden"
    onclick={handleClick}
    onkeypress={handleKeyPress}
    aria-label={ariaLabel}
    data-testid={dataTestId}
    {...restProps}
  >
    <div class="flex items-center justify-center space-x-2">
      {#if loading}
        <div class="spinner {spinnerSize}"></div>
        {#if loadingText}
          <span>{loadingText}</span>
        {/if}
      {:else if icon && iconPosition === 'left'}
        {@const IconComponent = icon}
        <IconComponent class={iconSize} />
      {/if}
      
      {#if children}
        {@render children()}
      {/if}
      
      {#if icon && iconPosition === 'right'}
        {@const IconComponent = icon}
        <IconComponent class={iconSize} />
      {/if}
    </div>
  </button>
{/if}