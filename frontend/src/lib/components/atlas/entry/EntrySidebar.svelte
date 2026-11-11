<script lang="ts">
	/**
	 * Right-column sticky sidebar for the codex entry reader: bookmark/share,
	 * TOC scroll-spy, lab launcher, citations, prereq + related chips,
	 * difficulty badge.
	 */
	import {
		Compass,
		Link as LinkIcon,
		BookMarked,
		ChevronRight,
		Bookmark,
		Share2,
		List,
		BookOpen
	} from '@lucide/svelte';
	import type { CodexEntryDto } from '$lib/types/atlas';
	import { CodexDifficultyTierNames } from '$lib/types/atlas';

	interface Props {
		entry: CodexEntryDto;
		isAuthed: boolean;
		bookmarking: boolean;
		tocItems: { id: string; text: string; level: number }[];
		activeHeadingId: string | null;
		difficultyColor: (tier: number) => string;
		onToggleBookmark: () => void;
		onShareEntry: () => void;
	}

	let {
		entry,
		isAuthed,
		bookmarking,
		tocItems,
		activeHeadingId,
		difficultyColor,
		onToggleBookmark,
		onShareEntry
	}: Props = $props();
</script>

<aside class="hidden lg:block">
	<div class="sticky top-8 space-y-6">
		{#if isAuthed}
			<div class="flex gap-2">
				<button
					type="button"
					onclick={onToggleBookmark}
					disabled={bookmarking}
					class="flex-1 flex items-center justify-center gap-1.5 px-3 py-2 rounded-lg border border-neutral-200 dark:border-neutral-800 text-sm hover:bg-neutral-50 dark:hover:bg-neutral-800 transition-colors disabled:opacity-50"
				>
					<Bookmark class="w-3.5 h-3.5 {entry.userState?.isBookmarked ? 'fill-ocean-500 text-ocean-500' : ''}" />
					{entry.userState?.isBookmarked ? 'Saved' : 'Save'}
				</button>
				<button
					type="button"
					onclick={onShareEntry}
					class="flex-1 flex items-center justify-center gap-1.5 px-3 py-2 rounded-lg border border-neutral-200 dark:border-neutral-800 text-sm hover:bg-neutral-50 dark:hover:bg-neutral-800 transition-colors"
				>
					<Share2 class="w-3.5 h-3.5" />
					Share
				</button>
			</div>
		{/if}

		{#if tocItems.length > 0}
			<div>
				<h4 class="flex items-center gap-1.5 text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-3">
					<List class="w-3.5 h-3.5" />
					On this page
				</h4>
				<nav class="space-y-1">
					{#each tocItems as item}
						<a
							href={`#${item.id}`}
							class="block text-sm py-1 transition-colors {item.level === 3 ? 'pl-4' : 'pl-0'} {activeHeadingId === item.id ? 'text-ocean-600 dark:text-ocean-400 font-medium' : 'text-neutral-600 dark:text-neutral-400 hover:text-neutral-900 dark:hover:text-white'}"
						>
							{item.text}
						</a>
					{/each}
				</nav>
			</div>
		{/if}

		{#if entry.interactiveLabSlug}
			<a
				href={`/app/atlas/lab/${entry.interactiveLabSlug}`}
				class="flex items-center gap-3 rounded-xl border border-ocean-200 dark:border-ocean-800 bg-ocean-50 dark:bg-ocean-950/30 p-4 hover:border-ocean-400 dark:hover:border-ocean-600 transition-colors group"
			>
				<div class="w-10 h-10 rounded-lg bg-gradient-to-br from-ocean-500 to-aqua-400 flex items-center justify-center text-white shadow-sm">
					<Compass class="w-5 h-5" />
				</div>
				<div class="flex-1 min-w-0">
					<div class="text-sm font-semibold text-ocean-700 dark:text-ocean-300 group-hover:text-ocean-600 dark:group-hover:text-ocean-200">
						Try the Interactive Lab
					</div>
					<div class="text-xs text-neutral-500 dark:text-neutral-400 truncate">
						Hands-on practice for this topic
					</div>
				</div>
				<ChevronRight class="w-4 h-4 text-ocean-400 group-hover:translate-x-0.5 transition-transform" />
			</a>
		{/if}

		{#if entry.citations.length > 0}
			<div>
				<h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-2">
					Sources
				</h4>
				<ul class="space-y-2 text-sm">
					{#each entry.citations as citation}
						<li class="text-neutral-700 dark:text-neutral-300">
							<BookMarked class="w-3.5 h-3.5 inline-block text-neutral-400 mr-1 align-baseline" />
							<span class="font-medium">{citation.source}</span>
							{#if citation.author}
								<span class="text-neutral-500 dark:text-neutral-400"> — {citation.author}</span>
							{/if}
							{#if citation.year}
								<span class="text-neutral-500 dark:text-neutral-400"> ({citation.year})</span>
							{/if}
						</li>
					{/each}
				</ul>
			</div>
		{/if}

		{#if entry.prerequisiteSlugs.length > 0}
			<div>
				<h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-2">
					Read first
				</h4>
				<div class="flex flex-wrap gap-2">
					{#each entry.prerequisiteSlugs as prereq}
						<a
							href={`/app/atlas/entry/${prereq}`}
							class="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs rounded-full bg-neutral-100 dark:bg-neutral-900 text-neutral-700 dark:text-neutral-300 hover:bg-ocean-100 dark:hover:bg-ocean-900 hover:text-ocean-700 dark:hover:text-ocean-300 transition-colors"
						>
							<BookOpen class="w-3 h-3" />
							{prereq.replace(/-/g, ' ')}
						</a>
					{/each}
				</div>
			</div>
		{/if}

		{#if entry.relatedEntrySlugs.length > 0}
			<div>
				<h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-2">
					See also
				</h4>
				<div class="flex flex-wrap gap-2">
					{#each entry.relatedEntrySlugs as rel}
						<a
							href={`/app/atlas/entry/${rel}`}
							class="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs rounded-full bg-neutral-100 dark:bg-neutral-900 text-neutral-700 dark:text-neutral-300 hover:bg-aqua-100 dark:hover:bg-aqua-900 hover:text-aqua-700 dark:hover:text-aqua-300 transition-colors"
						>
							<LinkIcon class="w-3 h-3" />
							{rel.replace(/-/g, ' ')}
						</a>
					{/each}
				</div>
			</div>
		{/if}

		<div class="rounded-xl border border-neutral-200 dark:border-neutral-800 p-4">
			<div class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-2">
				Difficulty
			</div>
			<div class="flex items-center gap-2">
				<span class="px-3 py-1 rounded-full {difficultyColor(entry.difficulty)} text-xs font-medium">
					{CodexDifficultyTierNames[entry.difficulty]}
				</span>
				<span class="text-sm text-neutral-500 dark:text-neutral-400">
					{entry.estimatedMinutes} min
				</span>
			</div>
		</div>
	</div>
</aside>
