<script lang="ts">
  import type { Component } from 'svelte';
  import { X } from '@lucide/svelte';

  interface Props {
    value?: string | number;
    type?: 'text' | 'email' | 'password' | 'number' | 'tel' | 'url' | 'search';
    placeholder?: string;
    label?: string;
    helperText?: string;
    error?: string;
    disabled?: boolean;
    readonly?: boolean;
    required?: boolean;
    size?: 'sm' | 'md' | 'lg';
    fullWidth?: boolean;
    icon?: Component<Record<string, unknown>>;
    iconPosition?: 'left' | 'right';
    clearable?: boolean;
    className?: string;
    onchange?: (value: string) => void;
    oninput?: (value: string) => void;
    onfocus?: () => void;
    onblur?: () => void;
    onkeypress?: (event: KeyboardEvent) => void;
    id?: string;
    name?: string;
    autocomplete?: HTMLInputElement['autocomplete'];
    min?: number;
    max?: number;
    step?: number;
    'aria-label'?: string;
    'data-testid'?: string;
  }

  let {
    value = $bindable(''),
    type = 'text',
    placeholder = '',
    label = '',
    helperText = '',
    error = '',
    disabled = false,
    readonly = false,
    required = false,
    size = 'md',
    fullWidth = false,
    icon,
    iconPosition = 'left',
    clearable = false,
    className = '',
    onchange,
    oninput,
    onfocus,
    onblur,
    onkeypress,
    id,
    name,
    autocomplete,
    min,
    max,
    step,
    'aria-label': ariaLabel,
    'data-testid': dataTestId,
    ...restProps
  }: Props = $props();

  let inputElement = $state<HTMLInputElement>();
  let focused = $state(false);
  const uniqueId = `input-${Math.random().toString(36).substr(2, 9)}`;
  let inputId = $derived(id || uniqueId);
  let helperId = $derived(`${inputId}-helper`);
  let errorId = $derived(`${inputId}-error`);
  let describedBy = $derived(
    [error ? errorId : null, helperText && !error ? helperId : null]
      .filter(Boolean)
      .join(' ') || undefined
  );

  let iconSizeClass = $derived.by(() => {
    switch (size) {
      case 'sm': return 'w-4 h-4';
      case 'lg': return 'w-6 h-6';
      default: return 'w-5 h-5';
    }
  });

  function getInputClasses() {
    const baseClasses = error ? 'input-error' : 'input';
    let sizeClass = '';
    let paddingLeft = 'pl-4';
    let paddingRight = 'pr-4';

    switch (size) {
      case 'sm':
        sizeClass = 'input-sm';
        paddingLeft = 'pl-3';
        paddingRight = 'pr-3';
        break;
      case 'lg':
        sizeClass = 'input-lg';
        paddingLeft = 'pl-5';
        paddingRight = 'pr-5';
        break;
      default:
        // md size
        break;
    }

    if (icon && iconPosition === 'left') {
      paddingLeft = size === 'sm' ? 'pl-9' : size === 'lg' ? 'pl-12' : 'pl-10';
    }
    if (icon && iconPosition === 'right') {
      paddingRight = size === 'sm' ? 'pr-9' : size === 'lg' ? 'pr-12' : 'pr-10';
    }
    
    // Adjust clearable padding if there's already a right icon
    if (clearable && hasValue) {
      paddingRight = size === 'sm' ? 'pr-16' : size === 'lg' ? 'pr-20' : 'pr-16';
    }

    return [
      baseClasses,
      sizeClass,
      fullWidth ? 'w-full' : '',
      paddingLeft,
      paddingRight,
      className
    ].filter(Boolean).join(' ');
  }

  function handleInput(event: Event) {
    const target = event.target as HTMLInputElement;
    value = target.value;
    oninput?.(target.value);
  }

  function handleChange(event: Event) {
    const target = event.target as HTMLInputElement;
    onchange?.(target.value);
  }

  function handleFocus() {
    focused = true;
    onfocus?.();
  }

  function handleBlur() {
    focused = false;
    onblur?.();
  }

  function handleKeyPress(event: KeyboardEvent) {
    onkeypress?.(event);
  }

  function clearInput() {
    value = '';
    inputElement?.focus();
    onchange?.('');
    oninput?.('');
  }

  let hasValue = $derived(value !== undefined && value !== null && value !== '');
</script>

<div class="form-group {fullWidth ? 'w-full' : ''}">
  <!-- Label -->
  {#if label}
    <label 
      for={inputId} 
      class="form-label transition-all duration-200 ease-out"
      class:text-ocean-600={focused || hasValue}
      class:dark:text-ocean-400={focused || hasValue}
    >
      {label}
      {#if required}
        <span class="text-red-500 dark:text-red-400 ml-1">*</span>
      {/if}
    </label>
  {/if}

  <!-- Input Container -->
  <div class="relative">
    <!-- Left Icon -->
    {#if icon && iconPosition === 'left'}
      {@const IconComponent = icon}
      <div class="absolute inset-y-0 left-0 {size === 'sm' ? 'pl-2.5' : size === 'lg' ? 'pl-4' : 'pl-3'} flex items-center pointer-events-none">
        <IconComponent 
          class="{iconSizeClass} text-neutral-500 dark:text-neutral-400 {focused ? 'text-ocean-500 dark:text-ocean-400' : ''} transition-colors" 
        />
      </div>
    {/if}

    <!-- Input Element -->
    <input
      bind:this={inputElement}
      id={inputId}
      {name}
      {type}
      {placeholder}
      {disabled}
      {readonly}
      {required}
      {autocomplete}
      {min}
      {max}
      {step}
      bind:value
      class={getInputClasses()}
      oninput={handleInput}
      onchange={handleChange}
      onfocus={handleFocus}
      onblur={handleBlur}
      onkeypress={handleKeyPress}
      aria-invalid={!!error}
      aria-label={ariaLabel}
      aria-describedby={describedBy}
      aria-required={required ? true : undefined}
      data-testid={dataTestId}
      {...restProps}
    />

    <!-- Right Icon -->
    {#if icon && iconPosition === 'right' && !clearable}
      {@const IconComponent = icon}
      <div class="absolute inset-y-0 right-0 {size === 'sm' ? 'pr-2.5' : size === 'lg' ? 'pr-4' : 'pr-3'} flex items-center pointer-events-none">
        <IconComponent 
          class="{iconSizeClass} text-neutral-500 dark:text-neutral-400 {focused ? 'text-ocean-500 dark:text-ocean-400' : ''} transition-colors" 
        />
      </div>
    {/if}

    <!-- Clear Button -->
    {#if clearable && hasValue && !disabled && !readonly}
      <button
        type="button"
        onclick={clearInput}
        class="absolute inset-y-0 right-0 {size === 'sm' ? 'pr-2.5' : size === 'lg' ? 'pr-4' : 'pr-3'} flex items-center text-neutral-400 hover:text-neutral-600 dark:text-neutral-500 dark:hover:text-neutral-300 transition-colors"
        class:pr-10={icon && iconPosition === 'right'}
        tabindex="-1"
        aria-label="Clear input"
      >
        <X class="w-4 h-4" />
      </button>
    {/if}
  </div>

  <!-- Helper Text -->
  {#if helperText && !error}
    <p id={helperId} class="form-helper mt-1">{helperText}</p>
  {/if}

  <!-- Error Message -->
  {#if error}
    <p id={errorId} class="form-error mt-1" role="alert" aria-live="polite">{error}</p>
  {/if}
</div>
