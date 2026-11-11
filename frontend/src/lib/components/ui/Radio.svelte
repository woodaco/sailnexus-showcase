<script lang="ts">
  interface RadioOption {
    value: string;
    label: string;
    description?: string;
    disabled?: boolean;
  }

  interface Props {
    value?: string;
    options: RadioOption[];
    name: string;
    label?: string;
    helperText?: string;
    error?: string;
    disabled?: boolean;
    required?: boolean;
    size?: 'sm' | 'md' | 'lg';
    direction?: 'horizontal' | 'vertical';
    className?: string;
    onchange?: (value: string) => void;
    id?: string;
  }

  let {
    value = $bindable(''),
    options = [],
    name,
    label = '',
    helperText = '',
    error = '',
    disabled = false,
    required = false,
    size = 'md',
    direction = 'vertical',
    className = '',
    onchange,
    id,
    ...restProps
  }: Props = $props();

  const uniqueId = `radio-group-${Math.random().toString(36).substr(2, 9)}`;
  let groupId = $derived(id || uniqueId);
  let helperId = $derived(`${groupId}-helper`);
  let errorId = $derived(`${groupId}-error`);

  function getRadioClasses() {
    let sizeClasses = 'w-5 h-5';
    if (size === 'sm') sizeClasses = 'w-4 h-4';
    if (size === 'lg') sizeClasses = 'w-6 h-6';

    return [
      'flex-shrink-0',
      'rounded-full',
      'border-2',
      'appearance-none',
      'focus:outline-none',
      'focus:ring-2',
      'focus:ring-offset-2',
      'transition-all',
      'duration-200',
      'ease-in-out',
      'checked:bg-ocean-600',
      'checked:border-ocean-600',
      'checked:focus:ring-blue-500',
      'bg-card',
      'border-neutral-300',
      'dark:bg-neutral-800',
      'dark:border-neutral-700',
      'dark:checked:bg-ocean-400',
      'dark:checked:border-ocean-400',
      'dark:checked:focus:ring-ocean-300',
      sizeClasses,
    ].filter(Boolean).join(' ');
  }

  function getGroupClasses() {
    const baseClasses = 'space-y-3';
    const directionClass = direction === 'horizontal' ? 'flex flex-wrap gap-x-6 gap-y-3 space-y-0' : '';

    return [baseClasses, directionClass, className].filter(Boolean).join(' ');
  }

  function getOptionClasses(option: RadioOption) {
    const baseClasses = 'flex items-start space-x-3';
    const disabledClass = (disabled || option.disabled) ? 'cursor-not-allowed opacity-50' : 'cursor-pointer';

    return [baseClasses, disabledClass].filter(Boolean).join(' ');
  }

  function handleChange(event: Event) {
    const target = event.target as HTMLInputElement;
    value = target.value;
    onchange?.(target.value);
  }
</script>

<div class="form-group">
  <!-- Group Label -->
  {#if label}
    <fieldset>
      <legend class="form-label mb-2">
        {label}
        {#if required}
          <span class="text-red-500 dark:text-red-400 ml-1">*</span>
        {/if}
      </legend>
      
      <!-- Radio Options -->
      <div class={getGroupClasses()}>
        {#each options as option, index}
          {@const optionId = `${groupId}-${index}`}
          {@const optionDescId = `${optionId}-desc`}
          <label for={optionId} class={getOptionClasses(option)}>
            <!-- Radio Input -->
            <input
              id={optionId}
              {name}
              type="radio"
              value={option.value}
              bind:group={value}
              disabled={disabled || option.disabled}
              required={required}
              aria-describedby={option.description ? optionDescId : (error ? errorId : (helperText ? helperId : undefined))}
              class={getRadioClasses()}
              onchange={handleChange}
              {...restProps}
            />
            
            <!-- Custom Radio Visual (inner dot) -->
            <div class="absolute inset-0 flex items-center justify-center pointer-events-none">
                <div class="w-2 h-2 rounded-full bg-card dark:bg-neutral-900 transition-all duration-200 ease-in-out"
                     class:scale-0={value !== option.value}
                     class:scale-100={value === option.value}
                ></div>
            </div>

            <!-- Label and Description -->
            <div class="flex-1 min-w-0">
              <div class="text-sm font-medium text-neutral-900 dark:text-white">
                {option.label}
              </div>
              
              {#if option.description}
                <p id={optionDescId} class="text-xs text-neutral-600 dark:text-neutral-400 mt-1">
                  {option.description}
                </p>
              {/if}
            </div>
          </label>
        {/each}
      </div>
    </fieldset>
  {:else}
    <!-- No Group Label -->
    <div class={getGroupClasses()} role="radiogroup" aria-label={name}>
      {#each options as option, index}
        {@const optionId = `${groupId}-${index}`}
        <label for={optionId} class={getOptionClasses(option)}>
          <!-- Radio Input -->
          <input
            id={optionId}
            {name}
            type="radio"
            value={option.value}
            bind:group={value}
            disabled={disabled || option.disabled}
            required={required}
            class={getRadioClasses()}
            onchange={handleChange}
            {...restProps}
          />
          
          <!-- Custom Radio Visual (inner dot) -->
          <div class="absolute inset-0 flex items-center justify-center pointer-events-none">
              <div class="w-2 h-2 rounded-full bg-card dark:bg-neutral-900 transition-all duration-200 ease-in-out"
                   class:scale-0={value !== option.value}
                   class:scale-100={value === option.value}
              ></div>
          </div>

          <!-- Label and Description -->
          <div class="flex-1 min-w-0">
            <div class="text-sm font-medium text-neutral-900 dark:text-white">
              {option.label}
            </div>
            
            {#if option.description}
              <p class="text-xs text-neutral-600 dark:text-neutral-400 mt-1">
                {option.description}
              </p>
            {/if}
          </div>
        </label>
      {/each}
    </div>
  {/if}

  <!-- Helper Text -->
  {#if helperText && !error}
    <p id={helperId} class="form-helper mt-1">{helperText}</p>
  {/if}

  <!-- Error Message -->
  {#if error}
    <p id={errorId} class="form-error mt-1" role="alert" aria-live="polite">{error}</p>
  {/if}
</div>
