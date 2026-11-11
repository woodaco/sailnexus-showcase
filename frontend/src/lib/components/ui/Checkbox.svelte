<script lang="ts">
  import { Check, Minus } from '@lucide/svelte';

  interface Props {
    checked?: boolean;
    indeterminate?: boolean;
    value?: string;
    label?: string;
    description?: string;
    disabled?: boolean;
    required?: boolean;
    size?: 'sm' | 'md' | 'lg';
    className?: string;
    onchange?: (checked: boolean) => void;
    id?: string;
    name?: string;
  }

  let {
    checked = $bindable(false),
    indeterminate = false,
    value = '',
    label = '',
    description = '',
    disabled = false,
    required = false,
    size = 'md',
    className = '',
    onchange,
    id,
    name,
    ...restProps
  }: Props = $props();

  let inputElement = $state<HTMLInputElement>();
  const uniqueId = `checkbox-${Math.random().toString(36).substr(2, 9)}`;
  let checkboxId = $derived(id || uniqueId);
  let descId = $derived(`${checkboxId}-desc`);

  function getCheckboxClasses() {
    let sizeClasses = 'w-5 h-5';
    if (size === 'sm') sizeClasses = 'w-4 h-4';
    if (size === 'lg') sizeClasses = 'w-6 h-6';

    return [
      'flex-shrink-0',
      'rounded',
      'border',
      'focus:ring-2',
      'focus:ring-offset-2',
      'transition-all',
      'duration-200',
      'ease-in-out',
      checked ? 'bg-ocean-600 border-ocean-600 focus:ring-blue-500' : 'bg-card border-neutral-300 dark:bg-neutral-800 dark:border-neutral-700 focus:ring-blue-500',
      disabled ? 'opacity-50 cursor-not-allowed' : 'cursor-pointer',
      sizeClasses,
      className
    ].filter(Boolean).join(' ');
  }

  function getLabelClasses() {
    return [
      'flex',
      'items-start',
      'space-x-3',
      disabled ? 'cursor-not-allowed' : 'cursor-pointer',
    ].filter(Boolean).join(' ');
  }

  function handleChange(event: Event) {
    const target = event.target as HTMLInputElement;
    checked = target.checked;
    onchange?.(target.checked);
  }

  // Set indeterminate state on the DOM element
  $effect(() => {
    if (inputElement) {
      inputElement.indeterminate = indeterminate;
    }
  });

  let iconSize = $derived.by(() => {
    if (size === 'sm') return 'w-3 h-3';
    if (size === 'lg') return 'w-5 h-5';
    return 'w-4 h-4';
  });
</script>

<div class="form-group">
  <label for={checkboxId} class={getLabelClasses()}>
    <!-- Checkbox Container -->
    <div class="relative flex-shrink-0">
      <input
        bind:this={inputElement}
        id={checkboxId}
        {name}
        {value}
        {disabled}
        {required}
        type="checkbox"
        bind:checked
        aria-checked={indeterminate ? 'mixed' : checked}
        aria-describedby={description ? descId : undefined}
        aria-required={required ? true : undefined}
        class={getCheckboxClasses()}
        onchange={handleChange}
        {...restProps}
      />
      
      <!-- Custom Checkbox Visual -->
      <div class="absolute inset-0 pointer-events-none flex items-center justify-center">
        {#if indeterminate}
          <Minus class="{iconSize} text-white" />
        {:else if checked}
          <Check class="{iconSize} text-white" />
        {/if}
      </div>
    </div>

    <!-- Label and Description -->
    {#if label || description}
      <div class="flex-1 min-w-0">
        {#if label}
          <div class="text-sm font-medium text-neutral-900 dark:text-white">
            {label}
            {#if required}
              <span class="text-red-500 dark:text-red-400 ml-1">*</span>
            {/if}
          </div>
        {/if}
        
        {#if description}
          <p id={descId} class="text-xs text-neutral-600 dark:text-neutral-400 mt-1">
            {description}
          </p>
        {/if}
      </div>
    {/if}
  </label>
</div>
