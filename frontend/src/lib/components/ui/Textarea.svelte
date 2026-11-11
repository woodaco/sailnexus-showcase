<script lang="ts">
  interface Props {
    value?: string;
    placeholder?: string;
    label?: string;
    helperText?: string;
    error?: string;
    disabled?: boolean;
    readonly?: boolean;
    required?: boolean;
    rows?: number;
    cols?: number;
    minlength?: number;
    maxlength?: number;
    resize?: 'none' | 'vertical' | 'horizontal' | 'both';
    fullWidth?: boolean;
    className?: string;
    onchange?: (value: string) => void;
    oninput?: (value: string) => void;
    onfocus?: () => void;
    onblur?: () => void;
    id?: string;
    name?: string;
    autocomplete?: HTMLTextAreaElement['autocomplete'];
    'data-testid'?: string;
  }

  let {
    value = $bindable(''),
    placeholder = '',
    label = '',
    helperText = '',
    error = '',
    disabled = false,
    readonly = false,
    required = false,
    rows = 4,
    cols,
    minlength,
    maxlength,
    resize = 'vertical',
    fullWidth = false,
    className = '',
    onchange,
    oninput,
    onfocus,
    onblur,
    id,
    name,
    autocomplete,
    ...restProps
  }: Props = $props();

  let textareaElement = $state<HTMLTextAreaElement>();
  let focused = $state(false);
  const uniqueId = `textarea-${Math.random().toString(36).substr(2, 9)}`;
  let textareaId = $derived(id || uniqueId);
  let helperId = $derived(`${textareaId}-helper`);
  let errorId = $derived(`${textareaId}-error`);
  let countId = $derived(`${textareaId}-count`);

  function getTextareaClasses() {
    const baseClasses = error ? 'input-error' : 'textarea';
    const widthClass = fullWidth ? 'w-full' : '';
    
    let resizeClass = '';
    if (resize === 'none') {
      resizeClass = 'resize-none';
    } else if (resize === 'horizontal') {
      resizeClass = 'resize-x';
    } else if (resize === 'both') {
      resizeClass = 'resize';
    }

    return [
      baseClasses,
      widthClass,
      resizeClass,
      className
    ].filter(Boolean).join(' ');
  }

  function handleInput(event: Event) {
    const target = event.target as HTMLTextAreaElement;
    value = target.value;
    oninput?.(target.value);
  }

  function handleChange(event: Event) {
    const target = event.target as HTMLTextAreaElement;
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

  let characterCount = $derived(value ? value.length : 0);
  let showCharacterCount = $derived(maxlength && maxlength > 0);
  let hasValue = $derived(value !== undefined && value !== null && value !== '');
  let characterCountClass = $derived(
    maxlength && characterCount > maxlength * 0.9
      ? 'text-sunset-600 dark:text-sunset-400'
      : 'text-neutral-500 dark:text-neutral-400'
  );
  let describedBy = $derived(
    [
      error ? errorId : null,
      helperText && !error ? helperId : null,
      showCharacterCount ? countId : null
    ]
      .filter(Boolean)
      .join(' ') || undefined
  );
</script>

<div class="form-group {fullWidth ? 'w-full' : ''}">
  <!-- Label -->
  {#if label}
    <label 
      for={textareaId} 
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

  <!-- Textarea Element -->
  <textarea
    bind:this={textareaElement}
    {id}
    {name}
    {placeholder}
    {disabled}
    {readonly}
    {required}
    {rows}
    {cols}
    {minlength}
    {maxlength}
    {autocomplete}
    bind:value
    class={getTextareaClasses()}
    oninput={handleInput}
    onchange={handleChange}
    onfocus={handleFocus}
    onblur={handleBlur}
    aria-invalid={!!error}
    aria-describedby={describedBy}
    aria-required={required ? true : undefined}
    {...restProps}
  ></textarea>

  <!-- Helper Text and Character Count -->
  <div class="flex justify-between items-center mt-1">
    <!-- Helper Text -->
    {#if helperText && !error}
      <p id={helperId} class="form-helper">{helperText}</p>
    {:else}
      <div></div>
    {/if}

    <!-- Character Count -->
    {#if showCharacterCount}
      <p id={countId} class="text-xs {characterCountClass}" aria-live="polite">
        {characterCount}{#if maxlength}/{maxlength}{/if}
      </p>
    {/if}
  </div>

  <!-- Error Message -->
  {#if error}
    <p id={errorId} class="form-error mt-1" role="alert" aria-live="polite">{error}</p>
  {/if}
</div>
