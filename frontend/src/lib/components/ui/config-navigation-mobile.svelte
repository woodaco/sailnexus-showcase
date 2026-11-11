<script lang="ts">
	import { slide } from 'svelte/transition';
	import { ChevronDown } from '@lucide/svelte';
	import type { Component } from 'svelte';
	import { createSectionObserver } from './section-observer.svelte';

	type ColorTheme = 'ocean' | 'aqua' | 'emerald' | 'purple' | 'amber' | 'rose' | 'indigo' | 'sunset' | 'sky';

	interface Section {
		id: string;
		title: string;
		number: number;
		color: ColorTheme;
		icon: Component<{ class?: string }>;
	}

	interface Props {
		sections: Section[];
	}

	let { sections }: Props = $props();

	let isOpen = $state(false);
	const nav = createSectionObserver({ sections: () => sections });
	let activeSection = $derived(nav.activeSection);

	const colorClasses: Record<ColorTheme, {
		bg: string;
		text: string;
		badge: string;
	}> = {
		ocean: {
			bg: 'bg-[var(--color-ocean-500)]/10',
			text: 'text-[var(--color-ocean-600)] dark:text-[var(--color-ocean-400)]',
			badge: 'bg-[var(--color-ocean-500)]'
		},
		aqua: {
			bg: 'bg-[var(--color-aqua-500)]/10',
			text: 'text-[var(--color-aqua-600)] dark:text-[var(--color-aqua-400)]',
			badge: 'bg-[var(--color-aqua-500)]'
		},
		emerald: {
			bg: 'bg-emerald-500/10',
			text: 'text-emerald-600 dark:text-emerald-400',
			badge: 'bg-emerald-500'
		},
		purple: {
			bg: 'bg-purple-500/10',
			text: 'text-purple-600 dark:text-purple-400',
			badge: 'bg-purple-500'
		},
		amber: {
			bg: 'bg-amber-500/10',
			text: 'text-amber-600 dark:text-amber-400',
			badge: 'bg-amber-500'
		},
		rose: {
			bg: 'bg-rose-500/10',
			text: 'text-rose-600 dark:text-rose-400',
			badge: 'bg-rose-500'
		},
		indigo: {
			bg: 'bg-indigo-500/10',
			text: 'text-indigo-600 dark:text-indigo-400',
			badge: 'bg-indigo-500'
		},
		sunset: {
			bg: 'bg-[var(--color-sunset-500)]/10',
			text: 'text-[var(--color-sunset-600)] dark:text-[var(--color-sunset-400)]',
			badge: 'bg-[var(--color-sunset-500)]'
		},
		sky: {
			bg: 'bg-sky-500/10',
			text: 'text-sky-600 dark:text-sky-400',
			badge: 'bg-sky-500'
		}
	};

	// Derived values for current section
	let currentSection = $derived(sections.find(s => s.id === activeSection) || sections[0]);
	let currentColors = $derived(colorClasses[currentSection.color]);
	let CurrentIcon = $derived(currentSection.icon);

	function handleNavClick(sectionId: string, event: MouseEvent) {
		event.preventDefault();
		isOpen = false;
		nav.scrollTo(sectionId);
	}
</script>

<div class="xl:hidden sticky top-0 z-30 -mx-6 px-6 py-3 bg-background/95 backdrop-blur-sm border-b">
	<button
		type="button"
		aria-expanded={isOpen}
		aria-controls="config-nav-mobile-menu"
		aria-label={isOpen ? 'Close section navigation' : 'Open section navigation'}
		onclick={() => (isOpen = !isOpen)}
		class="w-full flex items-center justify-between px-4 py-3 bg-card border rounded-lg shadow-sm"
	>
		<div class="flex items-center gap-3">
			<span aria-hidden="true" class="flex items-center justify-center w-6 h-6 rounded-full text-xs font-bold text-white {currentColors.badge}">
				{currentSection.number}
			</span>
			<CurrentIcon class="w-4 h-4 {currentColors.text}" />
			<span class="font-medium">{currentSection.title}</span>
		</div>

		<div class="flex items-center gap-2">
			<span class="text-xs text-muted-foreground" aria-hidden="true">
				{sections.findIndex(s => s.id === activeSection) + 1}/{sections.length}
			</span>
			<ChevronDown class="w-4 h-4 text-muted-foreground transition-transform duration-200 {isOpen ? 'rotate-180' : ''}" />
		</div>
	</button>

	{#if isOpen}
		<div
			id="config-nav-mobile-menu"
			class="absolute left-6 right-6 mt-2 bg-card border rounded-lg shadow-xl overflow-hidden"
			transition:slide={{ duration: 200 }}
		>
			<nav aria-label="Configuration sections">
				<ul class="py-2 max-h-80 overflow-y-auto">
					{#each sections as section}
						{@const colors = colorClasses[section.color]}
						{@const Icon = section.icon}
						{@const isActive = activeSection === section.id}
						<li>
							<a
								href="#{section.id}"
								onclick={(e) => handleNavClick(section.id, e)}
								aria-current={isActive ? 'location' : undefined}
								class="w-full flex items-center gap-3 px-4 py-3 text-left transition-colors
								{isActive ? colors.bg + ' ' + colors.text : 'hover:bg-muted'}"
							>
								<span aria-hidden="true" class="flex items-center justify-center w-6 h-6 rounded-full text-xs font-bold text-white {colors.badge}">
									{section.number}
								</span>
								<Icon class="w-4 h-4 {isActive ? '' : 'text-muted-foreground'}" />
								<span class="flex-1 {isActive ? 'font-medium' : ''}">{section.title}</span>
								{#if isActive}
									<span aria-hidden="true" class="w-2 h-2 rounded-full {colors.badge}"></span>
								{/if}
							</a>
						</li>
					{/each}
				</ul>
			</nav>
		</div>
	{/if}
</div>
