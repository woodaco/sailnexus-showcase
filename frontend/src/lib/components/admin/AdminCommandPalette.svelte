<script lang="ts">
	/**
	 * Admin Command Palette — Cmd-K / Ctrl-K opens an overlay search across
	 * the admin section. v1 surfaces pages flattened from adminMenuConfig with
	 * fuzzy substring + word-prefix matching; matches surface description,
	 * group label, and the route they navigate to.
	 *
	 * Future v2 will fan out to scrapers / users / boats via
	 * /api/admin/search — the wire format is already documented in the
	 * approved admin rebuild plan.
	 *
	 * Mounting: the admin layout mounts a single instance at the root so the
	 * Cmd-K listener works from any admin page.
	 */
	import { onDestroy, onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { ChevronRight, Search } from '@lucide/svelte';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { buildAdminMenuGroups } from '$lib/components/admin/sidebar/adminMenuConfig';
	import {
		buildPaletteEntries,
		highlightParts,
		scoreEntry,
		type PaletteEntry
	} from '$lib/components/admin/adminCommandPaletteEntries';

	let open = $state(false);
	let query = $state('');
	let activeIndex = $state(0);
	let inputEl: HTMLInputElement | null = $state(null);
	let listEl: HTMLUListElement | null = $state(null);
	// True once the window keydown listener is attached. Rendered as a DOM
	// marker so automation can tell "hydrated and listening" apart from
	// "server HTML, shortcut would be dropped".
	let armed = $state(false);

	// Flatten the menu once on mount, one row per destination (see
	// adminCommandPaletteEntries for why duplicates must not reach the list).
	const entries: PaletteEntry[] = buildPaletteEntries(buildAdminMenuGroups());

	// Role-gate the candidate set up front so the palette never shows a tab the
	// signed-in user can't reach.
	const visibleEntries = $derived.by(() => {
		return entries.filter((e) => {
			if (e.pending) return false;
			if (!e.requiresRole || e.requiresRole.length === 0) return true;
			return authStore.hasAnyRole(e.requiresRole);
		});
	});

	const results = $derived.by(() => {
		const q = query.trim();
		if (!q) return visibleEntries.slice(0, 20);
		const scored = visibleEntries
			.map((e) => ({ entry: e, score: scoreEntry(e, q) }))
			.filter((x) => x.score > 0);
		scored.sort((a, b) => b.score - a.score);
		return scored.slice(0, 25).map((x) => x.entry);
	});

	$effect(() => {
		// Clamp the active index whenever results shrink so arrow keys never
		// land outside the rendered list.
		if (activeIndex >= results.length) {
			activeIndex = Math.max(0, results.length - 1);
		}
	});

	function openPalette() {
		open = true;
		query = '';
		activeIndex = 0;
		// Focus once the input is in the DOM.
		queueMicrotask(() => inputEl?.focus());
	}

	function closePalette() {
		open = false;
	}

	function chooseEntry(entry: PaletteEntry) {
		closePalette();
		void goto(entry.href);
	}

	function handleGlobalKeydown(e: KeyboardEvent) {
		// Cmd-K (macOS) or Ctrl-K (everyone else). Skip if focus is in a
		// contentEditable / textarea — operator may want to type Ctrl-K in a
		// text field.
		const target = e.target as HTMLElement | null;
		const inEditable =
			target?.isContentEditable === true ||
			target?.tagName === 'TEXTAREA';

		if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 'k' && !inEditable) {
			e.preventDefault();
			if (open) closePalette();
			else openPalette();
			return;
		}

		if (!open) return;

		if (e.key === 'Escape') {
			e.preventDefault();
			closePalette();
		} else if (e.key === 'ArrowDown') {
			e.preventDefault();
			if (results.length > 0) {
				activeIndex = (activeIndex + 1) % results.length;
				scrollActiveIntoView();
			}
		} else if (e.key === 'ArrowUp') {
			e.preventDefault();
			if (results.length > 0) {
				activeIndex = (activeIndex - 1 + results.length) % results.length;
				scrollActiveIntoView();
			}
		} else if (e.key === 'Enter') {
			e.preventDefault();
			const hit = results[activeIndex];
			if (hit) chooseEntry(hit);
		}
	}

	function scrollActiveIntoView() {
		queueMicrotask(() => {
			const row = listEl?.querySelector<HTMLElement>(`[data-row-index="${activeIndex}"]`);
			row?.scrollIntoView({ block: 'nearest' });
		});
	}

	onMount(() => {
		if (typeof window === 'undefined') return;
		window.addEventListener('keydown', handleGlobalKeydown);
		armed = true;
		// Listen for a custom "admin:open-command-palette" event so other
		// chrome (e.g. a header button) can trigger the palette without
		// reaching into this component.
		const openHandler = () => openPalette();
		window.addEventListener('admin:open-command-palette', openHandler);
		return () => {
			armed = false;
			window.removeEventListener('keydown', handleGlobalKeydown);
			window.removeEventListener('admin:open-command-palette', openHandler);
		};
	});

	onDestroy(() => {
		// Body scroll restoration if the user closes mid-open via component
		// unmount (rare; layout unmount on logout).
		if (typeof document !== 'undefined') document.body.style.removeProperty('overflow');
	});

	$effect(() => {
		if (typeof document === 'undefined') return;
		document.body.style.overflow = open ? 'hidden' : '';
	});

	function highlight(text: string) {
		return highlightParts(text, query);
	}
</script>

<span hidden data-testid="admin-command-palette-hotkey" data-armed={armed}></span>

{#if open}
	<div
		class="fixed inset-0 z-[60] flex items-start justify-center bg-slate-950/70 px-3 pt-[10vh] backdrop-blur-sm"
		role="presentation"
		onclick={(e) => {
			if (e.target === e.currentTarget) closePalette();
		}}
	>
		<div
			class="w-full max-w-xl overflow-hidden rounded-xl border border-cyan-400/20 bg-slate-950 shadow-2xl shadow-cyan-500/10"
			role="dialog"
			aria-modal="true"
			aria-label="Admin command palette"
			data-testid="admin-command-palette"
		>
			<div class="flex items-center gap-2 border-b border-cyan-400/15 px-3 py-2">
				<Search class="h-4 w-4 text-cyan-300/70" aria-hidden="true" />
				<input
					type="text"
					bind:value={query}
					bind:this={inputEl}
					placeholder="Jump to an admin page…"
					autocomplete="off"
					autocorrect="off"
					spellcheck="false"
					class="flex-1 bg-transparent text-sm text-cyan-50 placeholder-cyan-300/40 focus:outline-none"
					data-testid="admin-command-palette-input"
					aria-controls="admin-command-palette-results"
					aria-activedescendant={results[activeIndex]
						? `admin-cmd-result-${activeIndex}`
						: undefined}
				/>
				<kbd
					class="hidden rounded border border-cyan-400/20 bg-slate-900 px-1.5 py-0.5 text-[10px] text-cyan-300/60 sm:inline-block"
					aria-label="Press Escape to close"
				>
					ESC
				</kbd>
			</div>

			<ul
				id="admin-command-palette-results"
				bind:this={listEl}
				class="max-h-[60vh] overflow-y-auto py-1"
				role="listbox"
				aria-label="Admin command palette results"
			>
				{#each results as entry, i (entry.id)}
					{@const active = i === activeIndex}
					<li role="presentation">
						<button
							id={`admin-cmd-result-${i}`}
							type="button"
							role="option"
							aria-selected={active}
							data-row-index={i}
							class="flex w-full items-start gap-3 px-3 py-2 text-left text-sm transition-colors {active
								? 'bg-cyan-400/10 text-cyan-50'
								: 'text-cyan-100 hover:bg-cyan-400/5'}"
							onclick={() => chooseEntry(entry)}
							onmouseenter={() => (activeIndex = i)}
						>
							<div class="min-w-0 flex-1">
								<div class="flex items-center gap-2">
									{#if entry.parents.length > 0}
										<span class="truncate text-cyan-300/60">
											{#each entry.parents as parent, k (k)}
												{#each highlight(parent) as part, j (j)}
													{#if part.match}<mark class="rounded bg-cyan-400/25 px-0.5 text-cyan-50"
															>{part.value}</mark
														>{:else}{part.value}{/if}
												{/each}
												<span aria-hidden="true"> › </span>
											{/each}
										</span>
									{/if}
									<span class="font-medium">
										{#each highlight(entry.name) as part, j (j)}
											{#if part.match}<mark class="rounded bg-cyan-400/25 px-0.5 text-cyan-50"
													>{part.value}</mark
												>{:else}{part.value}{/if}
										{/each}
									</span>
									<span class="text-[10px] uppercase tracking-wide text-cyan-300/50">
										{entry.group}
									</span>
								</div>
								{#if entry.description}
									<div class="truncate text-xs text-cyan-300/70">
										{#each highlight(entry.description) as part, j (j)}
											{#if part.match}<mark
													class="rounded bg-cyan-400/15 px-0.5 text-cyan-100">{part.value}</mark
												>{:else}{part.value}{/if}
										{/each}
									</div>
								{/if}
								<div class="mt-0.5 font-mono text-[10px] text-cyan-300/40">{entry.href}</div>
							</div>
							<ChevronRight
								class="mt-0.5 h-3 w-3 shrink-0 text-cyan-300/40"
								aria-hidden="true"
							/>
						</button>
					</li>
				{:else}
					<li class="px-3 py-6 text-center text-xs text-cyan-300/50">
						No admin pages match
						<code class="rounded bg-slate-900/60 px-1 text-[11px]">{query}</code>.
					</li>
				{/each}
			</ul>

			<footer
				class="flex items-center justify-between gap-2 border-t border-cyan-400/10 bg-slate-900/40 px-3 py-1.5 text-[10px] text-cyan-300/60"
			>
				<div class="flex items-center gap-3">
					<span><kbd class="rounded bg-slate-950 px-1">↑↓</kbd> navigate</span>
					<span><kbd class="rounded bg-slate-950 px-1">↵</kbd> open</span>
				</div>
				<span>{results.length} {results.length === 1 ? 'result' : 'results'}</span>
			</footer>
		</div>
	</div>
{/if}
