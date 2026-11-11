<script lang="ts">
  interface Props {
    checked?: boolean;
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
    'data-testid'?: string;
  }

  let {
    checked = $bindable(false),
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
    'data-testid': dataTestId,
    ...restProps
  }: Props = $props();

  const uniqueId = `toggle-${Math.random().toString(36).substr(2, 9)}`;
  let toggleId = $derived(id || uniqueId);
  let descId = $derived(`${toggleId}-desc`);

  function getToggleClasses() {
    let width = 'w-11';
    let height = 'h-6';
    if (size === 'sm') {
      width = 'w-9';
      height = 'h-5';
    } else if (size === 'lg') {
      width = 'w-14';
      height = 'h-8';
    }

    return [
      'relative',
      'inline-flex',
      width,
      height,
      'flex-shrink-0',
      'cursor-pointer',
      'rounded-full',
      'border-2',
      'border-transparent',
      'transition-colors',
      'duration-200',
      'ease-in-out',
      'focus:outline-none',
      'focus:ring-2',
      'focus:ring-blue-500',
      'focus:ring-offset-2',
      checked ? 'bg-ocean-600' : 'bg-neutral-200 dark:bg-neutral-700',
      disabled ? 'opacity-50 cursor-not-allowed' : '',
      className
    ].filter(Boolean).join(' ');
  }

  function getToggleHandleClasses() {
    let handleSize = 'h-5 w-5';
    let translateX = checked ? 'translate-x-5' : 'translate-x-0';
    if (size === 'sm') {
      handleSize = 'h-4 w-4';
      translateX = checked ? 'translate-x-4' : 'translate-x-0';
    } else if (size === 'lg') {
      handleSize = 'h-7 w-7';
      translateX = checked ? 'translate-x-6' : 'translate-x-0';
    }

    return [
      'pointer-events-none',
      'inline-block',
      handleSize,
      'transform',
      'rounded-full',
      'bg-card',
      'shadow',
      'ring-0',
      'transition',
      'duration-200',
      'ease-in-out',
      translateX
    ].filter(Boolean).join(' ');
  }

  function getLabelClasses() {
    const baseClasses = 'flex items-start justify-between cursor-pointer';
    const disabledClass = disabled ? 'cursor-not-allowed' : '';

    return [baseClasses, disabledClass].filter(Boolean).join(' ');
  }

  function handleChange(event: Event) {
    const target = event.target as HTMLInputElement;
    checked = target.checked;
    onchange?.(target.checked);
  }
</script>

<div class="form-group" data-testid={dataTestId}>
  <label for={toggleId} class={getLabelClasses()}>
    <!-- Label and Description -->
    {#if label || description}
      <div class="flex-1 min-w-0 mr-4">
        {#if label}
          <div class="text-sm sm:text-base font-medium text-neutral-900 dark:text-white">
            {label}
            {#if required}
              <span class="text-red-500 dark:text-red-400 ml-1">*</span>
            {/if}
          </div>
        {/if}
        
        {#if description}
          <p id={descId} class="text-xs sm:text-sm text-neutral-600 dark:text-neutral-400 mt-1">
            {description}
          </p>
        {/if}
      </div>
    {/if}

    <!-- Toggle Switch -->
    <div class="relative flex-shrink-0">
      <input
        id={toggleId}
        {name}
        {value}
        {disabled}
        {required}
        type="checkbox"
        role="switch"
        aria-checked={checked}
        aria-describedby={description ? descId : undefined}
        aria-required={required ? true : undefined}
        bind:checked
        class={getToggleClasses()}
        onchange={handleChange}
        {...restProps}
      />
      <span aria-hidden="true" class={getToggleHandleClasses()}></span>
    </div>
  </label>
</div>
