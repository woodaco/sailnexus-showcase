<script lang="ts">
  import { Anchor, Compass, Search, BarChart3, Heart, Sailboat } from '@lucide/svelte';
  import { fade } from 'svelte/transition';

  interface Props {
    size?: 'sm' | 'md' | 'lg' | 'xl';
    message?: string;
    type?: 'spinner' | 'anchor' | 'waves' | 'dots' | 'compass' | 'pulse' | 'skeleton' | 'maritime' | 'search' | 'analytics' | 'favorites';
    color?: 'ocean' | 'aqua' | 'sunset' | 'neutral';
    fullScreen?: boolean;
    overlay?: boolean;
    progress?: number; // 0-100 for progress bar
    className?: string;
    class?: string;
    animated?: boolean;
    testId?: string;
  }

  let {
    size = 'md',
    message = '',
    type = 'spinner',
    color = 'ocean',
    fullScreen = false,
    overlay = false,
    progress,
    className = '',
    class: additionalClass = '',
    animated = true,
    testId = 'loading-spinner'
  }: Props = $props();

  function getSizeClasses(size: string, type: string) {
    const sizes = {
      'sm': type === 'dots' ? 'w-3 h-3' : 'w-6 h-6',
      'md': type === 'dots' ? 'w-4 h-4' : 'w-8 h-8',
      'lg': type === 'dots' ? 'w-5 h-5' : 'w-12 h-12',
      'xl': type === 'dots' ? 'w-6 h-6' : 'w-16 h-16'
    };
    return sizes[size as keyof typeof sizes] || sizes.md;
  }

  function getTextSize(size: string) {
    const sizes = {
      'sm': 'text-xs',
      'md': 'text-sm',
      'lg': 'text-base',
      'xl': 'text-lg'
    };
    return sizes[size as keyof typeof sizes] || sizes.md;
  }

  function getColorClasses(color: string) {
    const colors = {
      'ocean': 'text-ocean-600 dark:text-ocean-400',
      'aqua': 'text-aqua-600 dark:text-aqua-400',
      'sunset': 'text-sunset-600 dark:text-sunset-400',
      'neutral': 'text-neutral-600 dark:text-neutral-400'
    };
    return colors[color as keyof typeof colors] || colors.ocean;
  }

  function getSpinnerColor(color: string) {
    const colors = {
      'ocean': 'border-ocean-600 dark:border-ocean-400',
      'aqua': 'border-aqua-600 dark:border-aqua-400', 
      'sunset': 'border-sunset-600 dark:border-sunset-400',
      'neutral': 'border-neutral-600 dark:border-neutral-400'
    };
    return colors[color as keyof typeof colors] || colors.ocean;
  }

  function getDotColor(color: string) {
    const colors = {
      'ocean': 'bg-ocean-600 dark:bg-ocean-400',
      'aqua': 'bg-aqua-600 dark:bg-aqua-400',
      'sunset': 'bg-sunset-600 dark:bg-sunset-400', 
      'neutral': 'bg-neutral-600 dark:bg-neutral-400'
    };
    return colors[color as keyof typeof colors] || colors.ocean;
  }

  const containerClasses = $derived(
    fullScreen 
      ? 'fixed inset-0 glass-effect z-[var(--z-modal)] flex items-center justify-center'
      : overlay
      ? 'absolute inset-0 glass-effect flex items-center justify-center'
      : 'flex items-center justify-center py-12'
  );

  function getContextIcon(type: string) {
    switch (type) {
      case 'search': return Search;
      case 'analytics': return BarChart3;
      case 'favorites': return Heart;
      case 'maritime': return Anchor;
      default: return Sailboat;
    }
  }

  function getContextMessage(type: string) {
    switch (type) {
      case 'search': return 'Searching boats...';
      case 'analytics': return 'Loading analytics...';
      case 'favorites': return 'Loading favorites...';
      case 'maritime': return 'Charting course...';
      default: return message;
    }
  }

  let sizeClasses = $derived(getSizeClasses(size, type));
  let textSize = $derived(getTextSize(size));
  let colorClasses = $derived(getColorClasses(color));
  let spinnerColor = $derived(getSpinnerColor(color));
  let dotColor = $derived(getDotColor(color));
  let ContextIcon = $derived(getContextIcon(type));
  let contextMessage = $derived(getContextMessage(type));
</script>

<div
  class="{fullScreen || overlay ? containerClasses : 'flex flex-col items-center justify-center space-y-4'} {className} {additionalClass}"
  data-testid={testId}
  in:fade={{ duration: 200 }}
>
<div class="{fullScreen || overlay ? 'text-center max-w-md mx-auto px-6' : 'text-center'}">
  <!-- Loading Animations -->
  {#if type === 'spinner'}
    <!-- Modern CSS spinner -->
    <div class="spinner {sizeClasses} {spinnerColor}"></div>
  
  {:else if type === 'anchor'}
    <!-- Floating anchor with ripple -->
    <div class="relative {sizeClasses}">
      <Anchor class="{colorClasses} {sizeClasses} animate-float" />
      <div class="absolute inset-0 {dotColor} rounded-full animate-ping opacity-25"></div>
    </div>
  
  {:else if type === 'compass'}
    <!-- Spinning compass -->
    <div class="relative {sizeClasses}">
      <Compass class="{colorClasses} {sizeClasses} animate-compass" />
    </div>
  
  {:else if type === 'waves'}
    <!-- Ocean wave bars -->
    <div class="flex items-end space-x-1">
      {#each Array(5) as _, i}
        <div 
          class="w-1 {dotColor} rounded-full animate-wave"
          style="height: {size === 'sm' ? '12' : size === 'lg' ? '20' : size === 'xl' ? '24' : '16'}px; animation-delay: {i * 0.1}s"
        ></div>
      {/each}
    </div>
  
  {:else if type === 'dots'}
    <!-- Bouncing dots -->
    <div class="flex space-x-2">
      {#each Array(3) as _, i}
        <div 
          class="{getSizeClasses(size, 'dots')} {dotColor} rounded-full animate-bounce"
          style="animation-delay: {i * 0.1}s"
        ></div>
      {/each}
    </div>
  
  {:else if type === 'pulse'}
    <!-- Pulsing circle -->
    <div class="relative {sizeClasses}">
      <div class="{sizeClasses} {dotColor} rounded-full animate-pulse-soft"></div>
      <div class="absolute inset-0 {dotColor} rounded-full animate-ping opacity-25"></div>
    </div>
  
  {:else if type === 'maritime' || type === 'search' || type === 'analytics' || type === 'favorites'}
    <!-- Context-aware loading with icon -->
    <div class="space-y-6">
      <div class="relative">
        <div class="w-20 h-20 mx-auto relative">
          <!-- Background circle -->
          <div class="absolute inset-0 bg-ocean-100 dark:bg-ocean-900 rounded-full"></div>
          
          <!-- Spinning border -->
          <div class="absolute inset-0 border-4 border-transparent border-t-ocean-500 border-r-ocean-300 rounded-full animate-spin"></div>
          
          <!-- Icon -->
          <div class="absolute inset-0 flex items-center justify-center">
            <ContextIcon class="w-8 h-8 text-ocean-600 dark:text-ocean-400 {animated ? 'animate-pulse' : ''}" />
          </div>
        </div>
      </div>
      
      <div class="space-y-2">
        <h3 class="text-lg font-semibold text-neutral-900 dark:text-white">
          {contextMessage}
        </h3>
        <p class="text-sm text-neutral-600 dark:text-neutral-400">
          Please wait while we fetch your data
        </p>
      </div>
    </div>
  
  {:else if type === 'skeleton'}
    <!-- Modern skeleton loading -->
    <div class="w-full max-w-md space-y-6">
      <!-- Header skeleton -->
      <div class="space-y-3">
        <div class="animate-pulse bg-gray-200 dark:bg-neutral-700 h-6 w-3/4 mx-auto rounded-lg"></div>
        <div class="animate-pulse bg-gray-200 dark:bg-neutral-700 h-4 w-1/2 mx-auto rounded-lg"></div>
      </div>

      <!-- Card skeleton -->
      <div class="space-y-4">
        <div class="animate-pulse bg-gray-200 dark:bg-neutral-700 h-32 w-full rounded-xl"></div>

        <!-- Stats grid skeleton -->
        <div class="grid grid-cols-3 gap-3">
          <div class="animate-pulse bg-gray-200 dark:bg-neutral-700 h-16 rounded-lg"></div>
          <div class="animate-pulse bg-gray-200 dark:bg-neutral-700 h-16 rounded-lg"></div>
          <div class="animate-pulse bg-gray-200 dark:bg-neutral-700 h-16 rounded-lg"></div>
        </div>

        <!-- Text lines skeleton -->
        <div class="space-y-2">
          <div class="animate-pulse bg-gray-200 dark:bg-neutral-700 h-3 w-full rounded"></div>
          <div class="animate-pulse bg-gray-200 dark:bg-neutral-700 h-3 w-5/6 rounded"></div>
          <div class="animate-pulse bg-gray-200 dark:bg-neutral-700 h-3 w-4/6 rounded"></div>
        </div>

        <!-- Button skeleton -->
        <div class="animate-pulse bg-gray-200 dark:bg-neutral-700 h-10 w-32 mx-auto rounded-lg"></div>
      </div>
    </div>
  {/if}

  <!-- Loading Message -->
  {#if message && !['maritime', 'search', 'analytics', 'favorites', 'skeleton'].includes(type)}
    <div class="text-center {textSize} {colorClasses} font-medium animate-pulse">
      {message}
    </div>
  {/if}

  <!-- Progress Bar -->
  {#if progress !== undefined}
    <div class="mt-6 w-full max-w-xs mx-auto">
      <div class="flex justify-between text-xs text-neutral-600 dark:text-neutral-400 mb-2">
        <span>Progress</span>
        <span>{Math.round(progress)}%</span>
      </div>
      <div class="progress">
        <div 
          class="progress-bar"
          style="width: {progress}%"
        ></div>
      </div>
    </div>
  {/if}

  <!-- Loading tips for full screen -->
  {#if fullScreen && animated}
    <div class="mt-8 text-center">
      <p class="text-xs text-neutral-500 dark:text-neutral-400 animate-pulse">
        Navigating the seas of data...
      </p>
    </div>
  {/if}

</div>
</div>
