<script lang="ts" generics="T">
	import { ChevronDown, ChevronUp, ChevronsUpDown } from '@lucide/svelte';
	import type { Snippet } from 'svelte';
	import AdminEmpty from './AdminEmpty.svelte';
	import AdminError from './AdminError.svelte';
	import AdminLoading from './AdminLoading.svelte';

	/**
	 * Responsive priority. Columns whose priority is below the current
	 * breakpoint are hidden in table mode.
	 *
	 *   - 'always': always visible
	 *   - 'sm', 'md', 'lg', 'xl': visible at >= that Tailwind breakpoint
	 */
	export type ColumnPriority = 'always' | 'sm' | 'md' | 'lg' | 'xl';

	export interface DataTableColumn<Row> {
		key: string;
		header: string;
		/** Plain text accessor used as a fallback when no cell snippet given */
		accessor?: (row: Row) => string | number | null | undefined;
		sortable?: boolean;
		priority?: ColumnPriority;
		/** Optional fixed-width hint */
		width?: string;
		/** Right-align numeric columns */
		align?: 'left' | 'right' | 'center';
		/** Hide column entirely (useful for permission gates) */
		hidden?: boolean;
	}

	export interface DataTableSort {
		key: string;
		dir: 'asc' | 'desc';
	}

	interface Props<Row> {
		columns: DataTableColumn<Row>[];
		rows: Row[];
		/** Stable row id; required for selection + keying */
		rowId: (row: Row) => string;
		loading?: boolean;
		errorMessage?: string | null;
		onRetry?: () => void;
		/** Empty state */
		emptyTitle?: string;
		emptyDescription?: string;
		emptyAction?: Snippet;
		/** Selection */
		selectable?: boolean;
		selected?: Set<string>;
		onSelectionChange?: (next: Set<string>) => void;
		/** Sort state — caller decides whether sorting is client- or server-side */
		sort?: DataTableSort | null;
		onSortChange?: (next: DataTableSort | null) => void;
		/** Optional row click handler */
		onRowClick?: (row: Row) => void;
		/** Per-cell renderer. Receives (row, column, rowIndex). Falls back to
		 * `column.accessor` when omitted. */
		cell?: Snippet<[Row, DataTableColumn<Row>, number]>;
		/** Custom mobile card-stack template; receives row */
		mobileCard?: Snippet<[Row]>;
		/** Optional row-actions snippet — rendered in a final, sticky-right column */
		rowActions?: Snippet<[Row]>;
		/** Extra rendering below the table (e.g. pagination) */
		footer?: Snippet;
		/** A11y label */
		label?: string;
		/**
		 * `data-testid` stamped on each desktop `<tr>`. The mobile card list
		 * is the `sm:hidden` twin of the same rows and is deliberately left
		 * unstamped so a row resolves to exactly one element.
		 */
		rowTestId?: string;
	}

	let {
		columns,
		rows,
		rowId,
		loading = false,
		errorMessage = null,
		onRetry,
		emptyTitle,
		emptyDescription,
		emptyAction,
		selectable = false,
		selected = new Set<string>(),
		onSelectionChange,
		sort = null,
		onSortChange,
		onRowClick,
		cell,
		mobileCard,
		rowActions,
		footer,
		label = 'Data',
		rowTestId
	}: Props<T> = $props();

	const visibleColumns = $derived(columns.filter((c) => !c.hidden));

	const allSelectedOnPage = $derived.by(() => {
		if (!selectable || rows.length === 0) return false;
		return rows.every((r) => selected.has(rowId(r)));
	});

	function toggleAll() {
		if (!onSelectionChange) return;
		const next = new Set(selected);
		if (allSelectedOnPage) {
			for (const r of rows) next.delete(rowId(r));
		} else {
			for (const r of rows) next.add(rowId(r));
		}
		onSelectionChange(next);
	}

	function toggleRow(row: T) {
		if (!onSelectionChange) return;
		const id = rowId(row);
		const next = new Set(selected);
		if (next.has(id)) next.delete(id);
		else next.add(id);
		onSelectionChange(next);
	}

	function handleSort(col: DataTableColumn<T>) {
		if (!col.sortable || !onSortChange) return;
		if (sort?.key !== col.key) {
			onSortChange({ key: col.key, dir: 'asc' });
		} else if (sort.dir === 'asc') {
			onSortChange({ key: col.key, dir: 'desc' });
		} else {
			onSortChange(null);
		}
	}

	function priorityClass(p: ColumnPriority | undefined): string {
		switch (p) {
			case 'sm':
				return 'hidden sm:table-cell';
			case 'md':
				return 'hidden md:table-cell';
			case 'lg':
				return 'hidden lg:table-cell';
			case 'xl':
				return 'hidden xl:table-cell';
			default:
				return '';
		}
	}

	function alignClass(a: 'left' | 'right' | 'center' | undefined): string {
		return a === 'right' ? 'text-right' : a === 'center' ? 'text-center' : 'text-left';
	}

	function renderAccessor(col: DataTableColumn<T>, row: T): string {
		const v = col.accessor?.(row);
		if (v === null || v === undefined) return '—';
		return String(v);
	}
</script>

{#if loading && rows.length === 0}
	<AdminLoading label="Loading {label.toLowerCase()}…" />
{:else if errorMessage}
	<AdminError title="Couldn't load {label.toLowerCase()}" message={errorMessage} {onRetry} />
{:else if rows.length === 0}
	<AdminEmpty
		title={emptyTitle ?? `No ${label.toLowerCase()} yet`}
		description={emptyDescription}
		action={emptyAction}
	/>
{:else}
	<!-- Desktop / tablet: real table -->
	<div class="hidden overflow-x-auto sm:block">
		<table class="w-full text-sm" aria-label={label}>
			<thead>
				<tr class="border-b border-cyan-400/15 text-left text-xs uppercase tracking-wide text-cyan-300/70">
					{#if selectable}
						<th scope="col" class="w-10 px-3 py-2">
							<input
								type="checkbox"
								aria-label="Select all rows on this page"
								checked={allSelectedOnPage}
								onchange={toggleAll}
								class="h-4 w-4 rounded border-cyan-400/40 bg-slate-900 text-cyan-400 focus:ring-cyan-400"
							/>
						</th>
					{/if}
					{#each visibleColumns as col (col.key)}
						<th
							scope="col"
							class="px-3 py-2 {priorityClass(col.priority)} {alignClass(col.align)}"
							style:width={col.width}
							aria-sort={col.sortable
								? sort?.key === col.key
									? sort.dir === 'asc'
										? 'ascending'
										: 'descending'
									: 'none'
								: undefined}
						>
							{#if col.sortable && onSortChange}
								<button
									type="button"
									class="inline-flex items-center gap-1 font-semibold uppercase tracking-wide hover:text-cyan-100"
									onclick={() => handleSort(col)}
									aria-label="Sort by {col.header}"
									data-testid="sort-header-{col.key}"
									data-sort-state={sort?.key === col.key ? sort.dir : 'none'}
								>
									{col.header}
									{#if sort?.key === col.key}
										{#if sort.dir === 'asc'}
											<ChevronUp class="h-3 w-3" />
										{:else}
											<ChevronDown class="h-3 w-3" />
										{/if}
									{:else}
										<ChevronsUpDown class="h-3 w-3 opacity-50" />
									{/if}
								</button>
							{:else}
								{col.header}
							{/if}
						</th>
					{/each}
					{#if rowActions}
						<th scope="col" class="w-12 px-3 py-2"><span class="sr-only">Actions</span></th>
					{/if}
				</tr>
			</thead>
			<tbody>
				{#each rows as row, i (rowId(row))}
					{@const id = rowId(row)}
					{@const isSelected = selectable && selected.has(id)}
					<tr
						data-testid={rowTestId}
						class="border-b border-cyan-400/5 transition-colors
						{isSelected ? 'bg-cyan-400/10' : 'hover:bg-cyan-400/5'}
						{onRowClick ? 'cursor-pointer focus-within:bg-cyan-400/10' : ''}"
					>
						{#if selectable}
							<td class="px-3 py-2">
								<input
									type="checkbox"
									aria-label="Select row"
									checked={isSelected}
									onchange={() => toggleRow(row)}
									class="h-4 w-4 rounded border-cyan-400/40 bg-slate-900 text-cyan-400 focus:ring-cyan-400"
								/>
							</td>
						{/if}
						{#each visibleColumns as col (col.key)}
							<td
								class="px-3 py-2 align-middle text-cyan-100 {priorityClass(
									col.priority
								)} {alignClass(col.align)}"
							>
								{#if onRowClick}
									<button
										type="button"
										class="w-full text-left {alignClass(col.align)}"
										onclick={() => onRowClick!(row)}
										tabindex={i === 0 ? 0 : -1}
									>
										{#if cell}
											{@render cell(row, col, i)}
										{:else}
											{renderAccessor(col, row)}
										{/if}
									</button>
								{:else if cell}
									{@render cell(row, col, i)}
								{:else}
									{renderAccessor(col, row)}
								{/if}
							</td>
						{/each}
						{#if rowActions}
							<td class="px-3 py-2 text-right">
								{@render rowActions(row)}
							</td>
						{/if}
					</tr>
				{/each}
			</tbody>
		</table>
	</div>

	<!-- Mobile: row-as-card stack -->
	<ul class="flex flex-col gap-2 sm:hidden" aria-label={label}>
		{#each rows as row (rowId(row))}
			{@const id = rowId(row)}
			{@const isSelected = selectable && selected.has(id)}
			<li
				class="rounded-lg border border-cyan-400/15 bg-slate-900/40 p-3
				{isSelected ? 'ring-1 ring-cyan-400/40' : ''}"
			>
				<div class="flex items-start gap-3">
					{#if selectable}
						<input
							type="checkbox"
							aria-label="Select row"
							checked={isSelected}
							onchange={() => toggleRow(row)}
							class="mt-1 h-4 w-4 rounded border-cyan-400/40 bg-slate-900 text-cyan-400 focus:ring-cyan-400"
						/>
					{/if}
					{#if onRowClick}
						<button
							type="button"
							class="min-w-0 flex-1 text-left"
							onclick={() => onRowClick!(row)}
						>
							{#if mobileCard}
								{@render mobileCard(row)}
							{:else}
								<dl class="flex flex-col gap-1">
									{#each visibleColumns as col (col.key)}
										<div class="flex items-baseline justify-between gap-2 text-sm">
											<dt class="text-xs font-medium uppercase tracking-wide text-cyan-300/60">
												{col.header}
											</dt>
											<dd class="min-w-0 truncate text-right text-cyan-100">
												{#if cell}
													{@render cell(row, col, 0)}
												{:else}
													{renderAccessor(col, row)}
												{/if}
											</dd>
										</div>
									{/each}
								</dl>
							{/if}
						</button>
					{:else}
						<div class="min-w-0 flex-1">
							{#if mobileCard}
								{@render mobileCard(row)}
							{:else}
								<dl class="flex flex-col gap-1">
									{#each visibleColumns as col (col.key)}
										<div class="flex items-baseline justify-between gap-2 text-sm">
											<dt class="text-xs font-medium uppercase tracking-wide text-cyan-300/60">
												{col.header}
											</dt>
											<dd class="min-w-0 truncate text-right text-cyan-100">
												{#if cell}
													{@render cell(row, col, 0)}
												{:else}
													{renderAccessor(col, row)}
												{/if}
											</dd>
										</div>
									{/each}
								</dl>
							{/if}
						</div>
					{/if}
					{#if rowActions}
						<div role="group" aria-label="Row actions">
							{@render rowActions(row)}
						</div>
					{/if}
				</div>
			</li>
		{/each}
	</ul>
{/if}

{#if footer}
	<div class="mt-3 border-t border-cyan-400/10 pt-3">{@render footer()}</div>
{/if}
