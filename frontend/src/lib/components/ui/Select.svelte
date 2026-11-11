<script lang="ts">
  import { ChevronDown, Check, XCircle } from '@lucide/svelte';
  import { fade, fly } from 'svelte/transition';
  import { cubicOut } from 'svelte/easing';

  interface Option {
    value: string | number;
    label: string;
    disabled?: boolean;
    description?: string;
  }

  interface Props {
    value?: string | number;
    options: Option[];
    placeholder?: string;
    label?: string;
    helperText?: string;
    error?: string;
    disabled?: boolean;
    required?: boolean;
    size?: 'sm' | 'md' | 'lg';
    fullWidth?: boolean;
    searchable?: boolean;
    clearable?: boolean;
    className?: string;
    onchange?: (value: string | number | undefined) => void;
    id?: string;
    name?: string;
    'data-testid'?: string;
    [key: string]: unknown;
  }

  let {
    value = $bindable(),
    options = [],
    placeholder = 'Select an option',
    label = '',
    helperText = '',
    error = '',
    disabled = false,
    required = false,
    size = 'md',
    fullWidth = false,
    searchable = false,
    clearable = false,
    className = '',
    onchange,
    id,
    name,
    ...restProps
  }: Props = $props();

  let isOpen = $state(false);
  let searchQuery = $state('');
  let selectElement = $state<HTMLDivElement>();
  let searchInput = $state<HTMLInputElement>();
  const uniqueId = `select-${Math.random().toString(36).substr(2, 9)}`;
  let selectId = $derived(id || uniqueId);
  let focusedIndex = $state(-1);

  function getSelectClasses() {
    const baseClasses = error ? 'input-error' : 'input';
    let sizeClass = '';
    let paddingRight = 'pr-10'; // Default for chevron

    switch (size) {
      case 'sm':
        sizeClass = 'input-sm';
        paddingRight = 'pr-8';
        break;
      case 'lg':
        sizeClass = 'input-lg';
        paddingRight = 'pr-12';
        break;
      default:
        // md size
        break;
    }
    
    // Adjust clearable padding
    if (clearable && selectedOption) {
      paddingRight = size === 'sm' ? 'pr-16' : size === 'lg' ? 'pr-20' : 'pr-16';
    }

    return [
      baseClasses,
      sizeClass,
      fullWidth ? 'w-full' : '',
      'cursor-pointer',
      paddingRight,
      className
    ].filter(Boolean).join(' ');
  }

  function getDropdownClasses() {
    return 'absolute z-50 mt-1 w-full rounded-lg shadow-depth-3 bg-card dark:bg-neutral-900 ring-1 ring-black ring-opacity-5 overflow-hidden max-h-60 overflow-y-auto';
  }

  let filteredOptions = $derived.by(() => {
    if (!searchable || !searchQuery.trim()) {
      return options;
    }
    return options.filter(option => 
      option.label.toLowerCase().includes(searchQuery.toLowerCase())
    );
  });

  let selectedOption = $derived.by(() => {
    return options.find(option => option.value === value);
  });

  function toggleDropdown() {
    if (disabled) return;
    isOpen = !isOpen;
    
    if (isOpen && searchable) {
      setTimeout(() => searchInput?.focus(), 0);
    }
  }

  function selectOption(option: Option) {
    if (option.disabled) return;
    
    value = option.value;
    isOpen = false;
    searchQuery = '';
    onchange?.(option.value);
  }

  function clearSelection() {
    value = undefined;
    isOpen = false;
    searchQuery = '';
    onchange?.(undefined);
  }

  function handleKeydown(event: KeyboardEvent) {
    if (disabled) return;

    const enabledOptions = filteredOptions.filter(opt => !opt.disabled);

    switch (event.key) {
      case 'Enter':
        event.preventDefault();
        if (isOpen && focusedIndex >= 0 && focusedIndex < enabledOptions.length) {
          selectOption(enabledOptions[focusedIndex]);
        } else {
          toggleDropdown();
        }
        break;
      case ' ':
        if (!isOpen) {
          event.preventDefault();
          toggleDropdown();
        }
        break;
      case 'Escape':
        isOpen = false;
        focusedIndex = -1;
        break;
      case 'ArrowDown':
        event.preventDefault();
        if (!isOpen) {
          isOpen = true;
          focusedIndex = 0;
        } else {
          focusedIndex = Math.min(focusedIndex + 1, enabledOptions.length - 1);
        }
        break;
      case 'ArrowUp':
        event.preventDefault();
        if (isOpen) {
          focusedIndex = Math.max(focusedIndex - 1, 0);
        }
        break;
      case 'Home':
        if (isOpen) {
          event.preventDefault();
          focusedIndex = 0;
        }
        break;
      case 'End':
        if (isOpen) {
          event.preventDefault();
          focusedIndex = enabledOptions.length - 1;
        }
        break;
    }
  }

  // Close dropdown when clicking outside.
  // Uses requestAnimationFrame to defer handler registration so that the click event
  // that triggered toggleDropdown() has fully propagated before we listen for outside
  // clicks. Without this, Svelte 5's synchronous effect scheduling can register the
  // handler while the opening click is still bubbling, causing the dropdown to
  // immediately close (the bubbled click reaches document and is treated as "outside").
  $effect(() => {
    if (isOpen) {
      let frameId: number;
      let handler: ((event: MouseEvent) => void) | null = null;

      frameId = requestAnimationFrame(() => {
        handler = (event: MouseEvent) => {
          if (selectElement && !selectElement.contains(event.target as Node)) {
            isOpen = false;
            searchQuery = '';
            focusedIndex = -1;
          }
        };
        document.addEventListener('click', handler);
      });

      return () => {
        cancelAnimationFrame(frameId);
        if (handler) {
          document.removeEventListener('click', handler);
        }
      };
    }
  });

  // Reset focused index when dropdown opens
  $effect(() => {
    if (isOpen) {
      // Find the currently selected option index
      const selectedIdx = filteredOptions.findIndex(opt => opt.value === value);
      focusedIndex = selectedIdx >= 0 ? selectedIdx : 0;
    }
  });
</script>

<div class="form-group {fullWidth ? 'w-full' : ''}">
  <!-- Label -->
  {#if label}
    <label 
      for={selectId} 
      class="form-label transition-all duration-200 ease-out"
      class:text-ocean-600={isOpen || selectedOption}
      class:dark:text-ocean-400={isOpen || selectedOption}
    >
      {label}
      {#if required}
        <span class="text-red-500 dark:text-red-400 ml-1">*</span>
      {/if}
    </label>
  {/if}

  <!-- Select Container -->
  <div class="relative" bind:this={selectElement}>
    <!-- Select Button -->
    <div
      {id}
      role="combobox"
      aria-expanded={isOpen}
      aria-haspopup="listbox"
      aria-controls="{selectId}-listbox"
      tabindex={disabled ? -1 : 0}
      class={getSelectClasses()}
      onclick={toggleDropdown}
      onkeydown={handleKeydown}
      aria-invalid={!!error}
      {...restProps}
    >
      <div class="flex items-center justify-between">
        <span class={selectedOption ? 'text-neutral-900 dark:text-white' : 'text-neutral-500 dark:text-neutral-400'}>
          {selectedOption?.label || placeholder}
        </span>
        
        <div class="flex items-center space-x-1">
          {#if clearable && selectedOption && !disabled}
            <button
              type="button"
              onclick={(e) => { e.stopPropagation(); clearSelection(); }}
              class="p-0.5 text-neutral-400 hover:text-neutral-600 dark:text-neutral-500 dark:hover:text-neutral-300 rounded transition-colors"
              aria-label="Clear selection"
            >
              <XCircle class="w-4 h-4" />
            </button>
          {/if}
          <ChevronDown class="w-4 h-4 text-neutral-500 dark:text-neutral-400 transition-transform {isOpen ? 'rotate-180' : ''}" />
        </div>
      </div>
    </div>

    <!-- Dropdown -->
    {#if isOpen}
      <div 
        class={getDropdownClasses()}
        transition:fly={{ y: 5, duration: 200, easing: cubicOut }}
      >
        <!-- Search Input -->
        {#if searchable}
          <div class="p-2 border-b border-border dark:border-neutral-800">
            <input
              bind:this={searchInput}
              bind:value={searchQuery}
              type="text"
              placeholder="Search options..."
              class="input input-sm w-full"
              onclick={(e) => e.stopPropagation()}
            />
          </div>
        {/if}

        <!-- Options -->
        <div class="py-1" role="listbox" id="{selectId}-listbox" data-testid={restProps['data-testid'] ? `${restProps['data-testid']}-listbox` : undefined}>
          {#if filteredOptions.length === 0}
            <div class="px-4 py-3 text-sm text-neutral-500 dark:text-neutral-400 text-center">
              No options found
            </div>
          {:else}
            {#each filteredOptions as option, index (option.value)}
              <button
                type="button"
                role="option"
                aria-selected={value === option.value}
                class="dropdown-item w-full flex items-center justify-between px-4 py-3 transition-colors duration-150 ease-in-out"
                class:opacity-50={option.disabled}
                class:cursor-not-allowed={option.disabled}
                class:bg-ocean-50={value === option.value}
                class:dark:bg-ocean-900={value === option.value}
                class:text-ocean-700={value === option.value}
                class:dark:text-ocean-200={value === option.value}
                class:hover:bg-neutral-100={value !== option.value && !option.disabled}
                class:dark:hover:bg-neutral-800={value !== option.value && !option.disabled}
                class:text-neutral-700={value !== option.value}
                class:dark:text-neutral-300={value !== option.value}
                class:ring-2={focusedIndex === index}
                class:ring-inset={focusedIndex === index}
                class:ring-ocean-500={focusedIndex === index}
                onclick={() => selectOption(option)}
                disabled={option.disabled}
              >
                <div class="flex flex-col items-start">
                  <span class="text-sm font-medium">{option.label}</span>
                  {#if option.description}
                    <span class="text-xs text-neutral-500 dark:text-neutral-400">{option.description}</span>
                  {/if}
                </div>

                {#if value === option.value}
                  <Check class="w-4 h-4 text-ocean-600 dark:text-ocean-400" />
                {/if}
              </button>
            {/each}
          {/if}
        </div>
      </div>
    {/if}
  </div>

  <!-- Helper Text -->
  {#if helperText && !error}
    <p class="form-helper mt-1">{helperText}</p>
  {/if}

  <!-- Error Message -->
  {#if error}
    <p class="form-error mt-1">{error}</p>
  {/if}
</div>
