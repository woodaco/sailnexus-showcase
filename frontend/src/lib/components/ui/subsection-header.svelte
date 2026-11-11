<script lang="ts">
	type ColorTheme = 'ocean' | 'aqua' | 'emerald' | 'purple' | 'amber' | 'rose' | 'indigo' | 'sunset' | 'default';

	interface Props {
		title: string;
		description?: string;
		color?: ColorTheme;
	}

	let {
		title,
		description,
		color = 'default'
	}: Props = $props();

	const colorClasses: Record<ColorTheme, string> = {
		ocean: 'text-[var(--color-ocean-600)] dark:text-[var(--color-ocean-400)]',
		aqua: 'text-[var(--color-aqua-600)] dark:text-[var(--color-aqua-400)]',
		emerald: 'text-emerald-600 dark:text-emerald-400',
		purple: 'text-purple-600 dark:text-purple-400',
		amber: 'text-amber-600 dark:text-amber-400',
		rose: 'text-rose-600 dark:text-rose-400',
		indigo: 'text-indigo-600 dark:text-indigo-400',
		sunset: 'text-[var(--color-sunset-600)] dark:text-[var(--color-sunset-400)]',
		default: 'text-muted-foreground'
	};

	const borderClasses: Record<ColorTheme, string> = {
		ocean: 'border-[var(--color-ocean-500)]/30',
		aqua: 'border-[var(--color-aqua-500)]/30',
		emerald: 'border-emerald-500/30',
		purple: 'border-purple-500/30',
		amber: 'border-amber-500/30',
		rose: 'border-rose-500/30',
		indigo: 'border-indigo-500/30',
		sunset: 'border-[var(--color-sunset-500)]/30',
		default: 'border-border'
	};
</script>

<div class="flex items-center gap-3 pt-2 pb-3 border-b {borderClasses[color]}">
	<h4 class="text-sm font-medium whitespace-nowrap {colorClasses[color]}">{title}</h4>
	{#if description}
		<span class="text-xs text-muted-foreground">{description}</span>
	{/if}
	<div class="flex-1 h-px bg-gradient-to-r from-border to-transparent"></div>
</div>
