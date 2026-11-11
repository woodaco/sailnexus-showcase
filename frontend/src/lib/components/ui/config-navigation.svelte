<script lang="ts">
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

	const nav = createSectionObserver({ sections: () => sections });
	let activeSection = $derived(nav.activeSection);

	const colorClasses: Record<ColorTheme, {
		active: string;
		dot: string;
		hover: string;
	}> = {
		ocean: {
			active: 'bg-[var(--color-ocean-500)]/10 border-[var(--color-ocean-500)] text-[var(--color-ocean-600)] dark:text-[var(--color-ocean-400)]',
			dot: 'bg-[var(--color-ocean-500)]',
			hover: 'hover:bg-[var(--color-ocean-500)]/5'
		},
		aqua: {
			active: 'bg-[var(--color-aqua-500)]/10 border-[var(--color-aqua-500)] text-[var(--color-aqua-600)] dark:text-[var(--color-aqua-400)]',
			dot: 'bg-[var(--color-aqua-500)]',
			hover: 'hover:bg-[var(--color-aqua-500)]/5'
		},
		emerald: {
			active: 'bg-emerald-500/10 border-emerald-500 text-emerald-600 dark:text-emerald-400',
			dot: 'bg-emerald-500',
			hover: 'hover:bg-emerald-500/5'
		},
		purple: {
			active: 'bg-purple-500/10 border-purple-500 text-purple-600 dark:text-purple-400',
			dot: 'bg-purple-500',
			hover: 'hover:bg-purple-500/5'
		},
		amber: {
			active: 'bg-amber-500/10 border-amber-500 text-amber-600 dark:text-amber-400',
			dot: 'bg-amber-500',
			hover: 'hover:bg-amber-500/5'
		},
		rose: {
			active: 'bg-rose-500/10 border-rose-500 text-rose-600 dark:text-rose-400',
			dot: 'bg-rose-500',
			hover: 'hover:bg-rose-500/5'
		},
		indigo: {
			active: 'bg-indigo-500/10 border-indigo-500 text-indigo-600 dark:text-indigo-400',
			dot: 'bg-indigo-500',
			hover: 'hover:bg-indigo-500/5'
		},
		sunset: {
			active: 'bg-[var(--color-sunset-500)]/10 border-[var(--color-sunset-500)] text-[var(--color-sunset-600)] dark:text-[var(--color-sunset-400)]',
			dot: 'bg-[var(--color-sunset-500)]',
			hover: 'hover:bg-[var(--color-sunset-500)]/5'
		},
		sky: {
			active: 'bg-sky-500/10 border-sky-500 text-sky-600 dark:text-sky-400',
			dot: 'bg-sky-500',
			hover: 'hover:bg-sky-500/5'
		}
	};

	function scrollToSection(sectionId: string, event: MouseEvent) {
		event.preventDefault();
		nav.scrollTo(sectionId);
	}
</script>

<nav class="sticky top-24" aria-label="Configuration sections">
	<div class="bg-card border rounded-xl shadow-lg p-3">
		<h4 id="config-nav-heading" class="text-xs font-semibold text-muted-foreground uppercase tracking-wider px-3 mb-2">
			Jump to Section
		</h4>
		<ul class="space-y-1" aria-labelledby="config-nav-heading">
			{#each sections as section}
				{@const colors = colorClasses[section.color]}
				{@const Icon = section.icon}
				{@const isActive = activeSection === section.id}
				<li>
					<a
						href="#{section.id}"
						onclick={(e) => scrollToSection(section.id, e)}
						aria-current={isActive ? 'location' : undefined}
						class="w-full flex items-center gap-2 px-3 py-2 rounded-lg text-sm transition-all duration-200 border border-transparent
						{isActive ? colors.active : 'text-muted-foreground ' + colors.hover}"
					>
						<span aria-hidden="true" class="w-2 h-2 rounded-full flex-shrink-0 transition-transform duration-200 {colors.dot} {isActive ? 'scale-125' : 'scale-75 opacity-50'}"></span>
						<Icon class="w-4 h-4 flex-shrink-0" />
						<span class="truncate text-left">{section.title}</span>
						<span class="ml-auto text-xs opacity-60" aria-hidden="true">{section.number}</span>
					</a>
				</li>
			{/each}
		</ul>

		<div class="mt-3 px-3">
			<div class="h-1 bg-muted rounded-full overflow-hidden">
				<div
					class="h-full bg-gradient-to-r from-[var(--color-ocean-500)] to-[var(--color-aqua-500)] transition-all duration-300 rounded-full"
					style="width: {((sections.findIndex(s => s.id === activeSection) + 1) / sections.length) * 100}%"
				></div>
			</div>
			<p class="text-xs text-muted-foreground text-center mt-1">
				{sections.findIndex(s => s.id === activeSection) + 1} of {sections.length}
			</p>
		</div>
	</div>
</nav>
