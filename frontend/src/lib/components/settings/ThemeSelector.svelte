<script lang="ts">
	import { setMode } from 'mode-watcher';
	import { Check } from '@lucide/svelte';

	type ThemeValue = 'light' | 'dark' | 'auto';

	interface Props {
		value: ThemeValue;
		onchange?: (value: ThemeValue) => void;
	}

	let { value = $bindable('light'), onchange }: Props = $props();

	// Map our settings theme value to mode-watcher's Mode type.
	function settingsThemeToMode(theme: ThemeValue): 'light' | 'dark' | 'system' {
		return theme === 'auto' ? 'system' : theme;
	}

	const options: Array<{
		value: ThemeValue;
		label: string;
		description: string;
		// Two color swatches per option — bg + accent, drawn from the
		// canonical Tailwind palette so we match the active theme tokens.
		swatches: [string, string];
	}> = [
		{
			value: 'light',
			label: 'Light',
			description: 'Bright surfaces, dark text',
			swatches: ['bg-white border-neutral-300', 'bg-ocean-500']
		},
		{
			value: 'dark',
			label: 'Dark',
			description: 'Low-light, easy on the eyes',
			swatches: ['bg-neutral-900 border-neutral-700', 'bg-ocean-400']
		},
		{
			value: 'auto',
			label: 'System',
			description: 'Match your operating system',
			swatches: ['bg-gradient-to-br from-white to-neutral-900 border-neutral-400', 'bg-seafoam-500']
		}
	];

	function selectTheme(next: ThemeValue) {
		value = next;
		// Apply live — no reload required.
		if (typeof document !== 'undefined') {
			setMode(settingsThemeToMode(next));
		}
		onchange?.(next);
	}
</script>

<fieldset
	class="form-group w-full"
	data-testid="theme-selector"
>
	<legend class="form-label text-ocean-600 dark:text-ocean-400">Theme</legend>
	<div
		class="grid grid-cols-1 sm:grid-cols-3 gap-3 mt-2"
		role="radiogroup"
		aria-label="Theme preference"
	>
		{#each options as option}
			{@const selected = value === option.value}
			<button
				type="button"
				role="radio"
				aria-checked={selected}
				onclick={() => selectTheme(option.value)}
				class="relative flex items-center gap-3 p-3 rounded-lg border-2 text-left transition-all duration-200 hover:shadow-md active:scale-[0.98] focus:outline-none focus-visible:ring-2 focus-visible:ring-ocean-500 {selected
					? 'border-ocean-500 bg-ocean-50 dark:bg-ocean-950'
					: 'border-neutral-200 dark:border-neutral-700 bg-card dark:bg-neutral-800 hover:border-ocean-300 dark:hover:border-ocean-700'}"
				data-testid="theme-option-{option.value}"
				data-selected={selected}
			>
				<!-- Color swatch preview -->
				<div class="flex flex-col gap-1 shrink-0" aria-hidden="true">
					<span class="w-6 h-6 rounded-md border {option.swatches[0]}"></span>
					<span class="w-6 h-2 rounded-full {option.swatches[1]}"></span>
				</div>
				<div class="flex-1 min-w-0">
					<div class="text-sm font-medium text-neutral-900 dark:text-white">
						{option.label}
					</div>
					<div class="text-xs text-neutral-500 dark:text-neutral-400 truncate">
						{option.description}
					</div>
				</div>
				{#if selected}
					<Check class="w-4 h-4 text-ocean-600 dark:text-ocean-400 shrink-0" aria-hidden="true" />
				{/if}
			</button>
		{/each}
	</div>
	<!-- Hidden native select retained for E2E test compatibility (theme-select test id) -->
	<select
		id="theme-select"
		class="sr-only"
		aria-hidden="true"
		tabindex="-1"
		value={value}
		onchange={(e) => selectTheme(e.currentTarget.value as ThemeValue)}
		data-testid="theme-select"
	>
		<option value="light">Light</option>
		<option value="dark">Dark</option>
		<option value="auto">Auto</option>
	</select>
</fieldset>
