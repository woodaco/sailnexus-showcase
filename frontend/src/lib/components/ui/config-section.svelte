<script lang="ts">
	import { slide } from 'svelte/transition';
	import { ChevronDown } from '@lucide/svelte';
	import type { Snippet, Component } from 'svelte';

	type ColorTheme = 'ocean' | 'aqua' | 'emerald' | 'purple' | 'amber' | 'rose' | 'indigo' | 'sunset' | 'sky';

	interface Props {
		id: string;
		title: string;
		description?: string;
		number: number;
		color: ColorTheme;
		icon: Component<{ class?: string }>;
		defaultOpen?: boolean;
		children: Snippet;
		headerActions?: Snippet;
	}

	let {
		id,
		title,
		description,
		number,
		color,
		icon: Icon,
		defaultOpen = true,
		children,
		headerActions
	}: Props = $props();

	// svelte-ignore state_referenced_locally
	let isOpen = $state(defaultOpen);

	const colorClasses: Record<ColorTheme, {
		border: string;
		badge: string;
		icon: string;
		headerBg: string;
		headerBorder: string;
	}> = {
		ocean: {
			border: 'border-l-[var(--color-ocean-500)]',
			badge: 'bg-[var(--color-ocean-500)] text-white',
			icon: 'text-[var(--color-ocean-500)]',
			headerBg: 'bg-gradient-to-r from-[var(--color-ocean-500)]/10 to-transparent',
			headerBorder: 'border-b-[var(--color-ocean-500)]/20'
		},
		aqua: {
			border: 'border-l-[var(--color-aqua-500)]',
			badge: 'bg-[var(--color-aqua-500)] text-white',
			icon: 'text-[var(--color-aqua-500)]',
			headerBg: 'bg-gradient-to-r from-[var(--color-aqua-500)]/10 to-transparent',
			headerBorder: 'border-b-[var(--color-aqua-500)]/20'
		},
		emerald: {
			border: 'border-l-emerald-500',
			badge: 'bg-emerald-500 text-white',
			icon: 'text-emerald-500',
			headerBg: 'bg-gradient-to-r from-emerald-500/10 to-transparent',
			headerBorder: 'border-b-emerald-500/20'
		},
		purple: {
			border: 'border-l-purple-500',
			badge: 'bg-purple-500 text-white',
			icon: 'text-purple-500',
			headerBg: 'bg-gradient-to-r from-purple-500/10 to-transparent',
			headerBorder: 'border-b-purple-500/20'
		},
		amber: {
			border: 'border-l-amber-500',
			badge: 'bg-amber-500 text-white',
			icon: 'text-amber-500',
			headerBg: 'bg-gradient-to-r from-amber-500/10 to-transparent',
			headerBorder: 'border-b-amber-500/20'
		},
		rose: {
			border: 'border-l-rose-500',
			badge: 'bg-rose-500 text-white',
			icon: 'text-rose-500',
			headerBg: 'bg-gradient-to-r from-rose-500/10 to-transparent',
			headerBorder: 'border-b-rose-500/20'
		},
		indigo: {
			border: 'border-l-indigo-500',
			badge: 'bg-indigo-500 text-white',
			icon: 'text-indigo-500',
			headerBg: 'bg-gradient-to-r from-indigo-500/10 to-transparent',
			headerBorder: 'border-b-indigo-500/20'
		},
		sunset: {
			border: 'border-l-[var(--color-sunset-500)]',
			badge: 'bg-[var(--color-sunset-500)] text-white',
			icon: 'text-[var(--color-sunset-500)]',
			headerBg: 'bg-gradient-to-r from-[var(--color-sunset-500)]/10 to-transparent',
			headerBorder: 'border-b-[var(--color-sunset-500)]/20'
		},
		sky: {
			border: 'border-l-sky-500',
			badge: 'bg-sky-500 text-white',
			icon: 'text-sky-500',
			headerBg: 'bg-gradient-to-r from-sky-500/10 to-transparent',
			headerBorder: 'border-b-sky-500/20'
		}
	};

	const colors = $derived(colorClasses[color]);

	function toggle() {
		isOpen = !isOpen;
	}
</script>

<section
	{id}
	class="bg-card text-card-foreground rounded-xl border border-l-4 shadow-sm transition-all duration-200 hover:shadow-md {colors.border} scroll-mt-20"
	aria-labelledby="{id}-heading"
>
	<!-- Header: outer container holds toggle button + sibling toolbar (no nested interactives) -->
	<div class="flex items-center justify-between rounded-t-xl transition-colors {colors.headerBg} {isOpen ? colors.headerBorder + ' border-b' : ''}">
		<button
			type="button"
			onclick={toggle}
			aria-expanded={isOpen}
			aria-controls="{id}-content"
			class="flex-1 flex items-center gap-4 px-6 py-4 cursor-pointer select-none text-left bg-transparent"
		>
			<!-- Numbered Badge -->
			<span class="flex items-center justify-center w-7 h-7 rounded-full text-sm font-bold {colors.badge}">
				{number}
			</span>

			<!-- Icon -->
			<span class="{colors.icon}" aria-hidden="true">
				<Icon class="w-5 h-5" />
			</span>

			<!-- Title & Description -->
			<div class="text-left">
				<h3 id="{id}-heading" class="text-lg font-semibold">{title}</h3>
				{#if description}
					<p class="text-sm text-muted-foreground">{description}</p>
				{/if}
			</div>

			<!-- Expand/Collapse Chevron (pushed to end of toggle button, decorative) -->
			<span
				class="ml-auto text-muted-foreground transition-transform duration-300 {isOpen ? 'rotate-180' : ''}"
				aria-hidden="true"
			>
				<ChevronDown class="w-5 h-5" />
			</span>

			<span class="sr-only">{isOpen ? 'Collapse section' : 'Expand section'}</span>
		</button>

		<!-- Header Actions (Save/Reset buttons) — sibling of toggle, not nested inside it -->
		{#if headerActions}
			<div class="flex gap-2 pr-6" role="toolbar" aria-label="Section actions">
				{@render headerActions()}
			</div>
		{/if}
	</div>

	<!-- Content -->
	{#if isOpen}
		<div
			id="{id}-content"
			role="region"
			aria-labelledby="{id}-heading"
			class="px-6 py-5"
			transition:slide={{ duration: 250 }}
		>
			{@render children()}
		</div>
	{/if}
</section>
