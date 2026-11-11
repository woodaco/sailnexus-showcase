<script lang="ts">
	import { onMount } from 'svelte';
	import { ExternalLink, RefreshCw, RotateCcw, Slash, X } from '@lucide/svelte';
	import {
		AdminPage,
		AdminSection,
		DataTable,
		type DataTableColumn
	} from '$lib/components/admin/shell';
	import {
		getPromotedFixtures,
		invalidatePromotedFixture,
		retryPromotedFixture
	} from '$lib/services/promotedFixtureService';
	import {
		PromotedFixtureStatus,
		statusLabel,
		type PromotedFixture
	} from '$lib/types/promotedFixture';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('PromotedFixturesPage');

	type StatusFilter = PromotedFixtureStatus | 'all';

	let rows = $state<PromotedFixture[]>([]);
	let total = $state(0);
	let page = $state(1);
	const pageSize = 25;
	let loading = $state(true);
	let errorMessage = $state<string | null>(null);

	let statusFilter = $state<StatusFilter>('all');
	let siteFilter = $state('');
	let siteFilterInput = $state('');

	let confirmInvalidate = $state<PromotedFixture | null>(null);
	let invalidateReason = $state('');
	let mutating = $state<number | null>(null);

	const totalPages = $derived(Math.max(1, Math.ceil(total / pageSize)));

	async function load() {
		loading = true;
		errorMessage = null;
		try {
			const res = await getPromotedFixtures({
				status: statusFilter === 'all' ? undefined : statusFilter,
				site: siteFilter || undefined,
				page,
				pageSize
			});
			rows = res.items;
			total = res.totalCount;
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Failed to load promoted fixtures';
			errorMessage = msg;
			log.error('load promoted fixtures failed', { err });
		} finally {
			loading = false;
		}
	}

	onMount(load);

	function applyFilter(s: StatusFilter) {
		statusFilter = s;
		page = 1;
		void load();
	}

	function applySiteFilter(e: Event) {
		e.preventDefault();
		siteFilter = siteFilterInput.trim();
		page = 1;
		void load();
	}

	function clearSiteFilter() {
		siteFilter = '';
		siteFilterInput = '';
		page = 1;
		void load();
	}

	function gotoPage(n: number) {
		page = Math.min(Math.max(1, n), totalPages);
		void load();
	}

	let invalidateReasonInput: HTMLTextAreaElement | null = $state(null);

	function openInvalidate(row: PromotedFixture) {
		confirmInvalidate = row;
		invalidateReason = '';
		// Focus the reason textarea after the dialog mounts.
		queueMicrotask(() => invalidateReasonInput?.focus());
	}

	function closeInvalidate() {
		confirmInvalidate = null;
		invalidateReason = '';
	}

	function handleDialogKeydown(e: KeyboardEvent) {
		if (!confirmInvalidate) return;
		if (e.key === 'Escape' && !mutating) {
			closeInvalidate();
		}
	}

	async function submitInvalidate() {
		if (!confirmInvalidate) return;
		const id = confirmInvalidate.id;
		mutating = id;
		try {
			await invalidatePromotedFixture(id, invalidateReason || undefined);
			toastStore.success('Invalidation enqueued', 'The fixture will be archived shortly.');
			closeInvalidate();
			await load();
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Invalidate failed';
			toastStore.error('Could not invalidate fixture', msg);
		} finally {
			mutating = null;
		}
	}

	async function retry(row: PromotedFixture) {
		mutating = row.id;
		try {
			await retryPromotedFixture(row.id);
			toastStore.success('Retry enqueued', `Re-attempting capture for ${row.site}/${row.fixtureName}.`);
			await load();
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Retry failed';
			toastStore.error('Could not retry fixture', msg);
		} finally {
			mutating = null;
		}
	}

	function statusTone(status: PromotedFixtureStatus): string {
		switch (status) {
			case PromotedFixtureStatus.Pending:
				return 'border-amber-400/40 bg-amber-400/10 text-amber-200';
			case PromotedFixtureStatus.Captured:
				return 'border-emerald-400/40 bg-emerald-400/10 text-emerald-200';
			case PromotedFixtureStatus.Failed:
				return 'border-rose-400/40 bg-rose-400/10 text-rose-200';
			case PromotedFixtureStatus.Invalidated:
				return 'border-slate-400/30 bg-slate-400/10 text-slate-300';
			default:
				return 'border-slate-400/30 bg-slate-400/10 text-slate-300';
		}
	}

	function formatBytes(n: number): string {
		if (n < 1024) return `${n} B`;
		if (n < 1024 * 1024) return `${(n / 1024).toFixed(1)} KB`;
		return `${(n / 1024 / 1024).toFixed(2)} MB`;
	}

	function formatDate(iso: string): string {
		try {
			const d = new Date(iso);
			return d.toLocaleString();
		} catch {
			return iso;
		}
	}

	const columns: DataTableColumn<PromotedFixture>[] = [
		{
			key: 'fixtureName',
			header: 'Fixture',
			accessor: (r) => `${r.site}/${r.fixtureName}`,
			sortable: false,
			priority: 'always'
		},
		{ key: 'sourceUrl', header: 'Source', sortable: false, priority: 'md' },
		{ key: 'status', header: 'Status', sortable: false, priority: 'always', align: 'center' },
		{ key: 'size', header: 'Size', sortable: false, priority: 'lg', align: 'right' },
		{ key: 'promotedAt', header: 'Promoted', sortable: false, priority: 'sm' }
	];

	const statusFilters: { value: StatusFilter; label: string }[] = [
		{ value: 'all', label: 'All' },
		{ value: PromotedFixtureStatus.Pending, label: 'Pending' },
		{ value: PromotedFixtureStatus.Captured, label: 'Captured' },
		{ value: PromotedFixtureStatus.Failed, label: 'Failed' },
		{ value: PromotedFixtureStatus.Invalidated, label: 'Invalidated' }
	];
</script>

<svelte:head>
	<title>Promoted fixtures — Admin</title>
</svelte:head>

<AdminPage
	title="Promoted fixtures"
	description="Training fixtures promoted from moderator-approved scrapes. Invalidate stale fixtures or retry failed captures."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Scrapers', href: '/admin/scrapers' },
		{ label: 'Promoted fixtures' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20"
			onclick={() => void load()}
			disabled={loading}
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	<div class="flex flex-col gap-6" data-testid="promoted-fixtures-page">
		<AdminSection title="Filters">
			<div class="flex flex-col gap-3">
				<div class="flex flex-wrap items-center gap-2" role="tablist" aria-label="Status filter">
					{#each statusFilters as f (f.value)}
						<button
							type="button"
							role="tab"
							aria-selected={statusFilter === f.value}
							class="rounded-full border px-3 py-1 text-xs font-medium transition-colors {statusFilter ===
							f.value
								? 'border-cyan-400/60 bg-cyan-400/15 text-cyan-100'
								: 'border-cyan-400/15 bg-slate-900/40 text-cyan-300/70 hover:border-cyan-400/30 hover:text-cyan-200'}"
							onclick={() => applyFilter(f.value)}
							data-testid="status-filter-{f.value}"
						>
							{f.label}
						</button>
					{/each}
				</div>

				<form class="flex flex-wrap items-center gap-2" onsubmit={applySiteFilter}>
					<label for="site-filter" class="sr-only">Filter by site</label>
					<input
						id="site-filter"
						type="text"
						placeholder="Filter by site (e.g. boats.com)"
						bind:value={siteFilterInput}
						class="flex-1 min-w-[12rem] rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-1.5 text-sm text-cyan-100 placeholder-cyan-300/30 focus:border-cyan-400/60 focus:outline-none"
					/>
					<button
						type="submit"
						class="rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20"
					>
						Apply
					</button>
					{#if siteFilter}
						<button
							type="button"
							onclick={clearSiteFilter}
							class="inline-flex items-center gap-1 rounded-md border border-cyan-400/15 bg-slate-900/40 px-3 py-1.5 text-sm text-cyan-300/80 hover:text-cyan-100"
						>
							<X class="h-3.5 w-3.5" />
							Clear
						</button>
					{/if}
				</form>
			</div>
		</AdminSection>

		<AdminSection title="Fixtures" description={total ? `${total} total` : undefined}>
			<DataTable
				{columns}
				{rows}
				rowId={(r) => String(r.id)}
				{loading}
				{errorMessage}
				onRetry={() => void load()}
				emptyTitle="No promoted fixtures"
				emptyDescription="Approve a scraped listing in Moderation to promote it here."
				label="promoted fixtures"
			>
				{#snippet cell(row, col)}
					{#if col.key === 'fixtureName'}
						<div class="flex min-w-0 flex-col">
							<span class="truncate font-medium text-cyan-50">{row.site}</span>
							<span class="truncate text-xs text-cyan-300/60">{row.fixtureName}</span>
						</div>
					{:else if col.key === 'sourceUrl'}
						<a
							href={row.sourceUrl}
							target="_blank"
							rel="noopener noreferrer"
							class="inline-flex max-w-xs items-center gap-1 truncate text-xs text-cyan-300/80 hover:text-cyan-100"
							title={row.sourceUrl}
						>
							<span class="truncate">{row.sourceUrl}</span>
							<ExternalLink class="h-3 w-3 shrink-0" aria-hidden="true" />
						</a>
					{:else if col.key === 'status'}
						<span
							class="inline-flex items-center rounded-full border px-2 py-0.5 text-[11px] font-medium {statusTone(
								row.status
							)}"
							data-testid="status-badge-{row.id}"
						>
							{statusLabel(row.status)}
						</span>
					{:else if col.key === 'size'}
						<span class="font-mono text-xs text-cyan-200">{formatBytes(row.htmlSizeBytes)}</span>
					{:else if col.key === 'promotedAt'}
						<span class="text-xs text-cyan-300/70">{formatDate(row.promotedAt)}</span>
					{/if}
				{/snippet}

				{#snippet rowActions(row)}
					<div class="flex justify-end gap-1">
						{#if row.status === PromotedFixtureStatus.Failed || row.status === PromotedFixtureStatus.Pending}
							<button
								type="button"
								class="inline-flex items-center gap-1 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-2 py-1 text-xs font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
								onclick={() => retry(row)}
								disabled={mutating === row.id}
								data-testid="retry-{row.id}"
								title="Retry capture"
							>
								<RotateCcw class="h-3 w-3" />
								Retry
							</button>
						{/if}
						{#if row.status !== PromotedFixtureStatus.Invalidated}
							<button
								type="button"
								class="inline-flex items-center gap-1 rounded-md border border-rose-400/30 bg-rose-400/10 px-2 py-1 text-xs font-medium text-rose-200 hover:bg-rose-400/20 disabled:opacity-50"
								onclick={() => openInvalidate(row)}
								disabled={mutating === row.id}
								data-testid="invalidate-{row.id}"
								title="Invalidate fixture"
							>
								<Slash class="h-3 w-3" />
								Invalidate
							</button>
						{/if}
					</div>
				{/snippet}

				{#snippet footer()}
					{#if totalPages > 1}
						<nav
							class="flex items-center justify-between text-xs text-cyan-300/70"
							aria-label="Pagination"
						>
							<span>Page {page} of {totalPages}</span>
							<div class="flex gap-1">
								<button
									type="button"
									class="rounded-md border border-cyan-400/20 bg-slate-900/40 px-2 py-1 hover:border-cyan-400/40 hover:text-cyan-100 disabled:opacity-40"
									onclick={() => gotoPage(page - 1)}
									disabled={page <= 1 || loading}
								>
									Previous
								</button>
								<button
									type="button"
									class="rounded-md border border-cyan-400/20 bg-slate-900/40 px-2 py-1 hover:border-cyan-400/40 hover:text-cyan-100 disabled:opacity-40"
									onclick={() => gotoPage(page + 1)}
									disabled={page >= totalPages || loading}
								>
									Next
								</button>
							</div>
						</nav>
					{/if}
				{/snippet}
			</DataTable>
		</AdminSection>
	</div>
</AdminPage>

<!-- svelte:window must live at template top level — handler self-gates on dialog state. -->
<svelte:window onkeydown={handleDialogKeydown} />

{#if confirmInvalidate}
	<!-- Dialog backdrop. Click outside the inner panel closes; ESC also closes
	     unless a mutation is in flight (avoid dropping a partially-applied request). -->
	<div
		class="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/70 backdrop-blur-sm"
		role="presentation"
		onclick={(e) => {
			if (e.target === e.currentTarget && !mutating) closeInvalidate();
		}}
	>
		<div
			class="w-full max-w-md rounded-lg border border-rose-400/30 bg-slate-950 p-5 shadow-xl"
			role="dialog"
			aria-modal="true"
			aria-labelledby="invalidate-title"
			data-testid="invalidate-dialog"
		>
			<h2 id="invalidate-title" class="mb-1 text-base font-semibold text-rose-200">
				Invalidate fixture?
			</h2>
			<p class="mb-3 text-sm text-cyan-300/70">
				{confirmInvalidate.site}/{confirmInvalidate.fixtureName} will be moved to
				<code class="rounded bg-slate-900/60 px-1 py-0.5 text-xs">fixtures/archived/</code>
				and excluded from training. This cannot be undone via the UI.
			</p>
			<label for="invalidate-reason" class="mb-1 block text-xs font-medium text-cyan-200"
				>Reason (optional)</label
			>
			<textarea
				id="invalidate-reason"
				bind:value={invalidateReason}
				bind:this={invalidateReasonInput}
				rows="3"
				placeholder="e.g. source listing was a test post"
				class="mb-4 w-full resize-none rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-2 text-sm text-cyan-100 placeholder-cyan-300/30 focus:border-cyan-400/60 focus:outline-none"
				data-testid="invalidate-reason"
			></textarea>
			<div class="flex justify-end gap-2">
				<button
					type="button"
					class="rounded-md border border-cyan-400/20 bg-slate-900/40 px-3 py-1.5 text-sm text-cyan-200 hover:text-cyan-100"
					onclick={closeInvalidate}
					disabled={mutating === confirmInvalidate.id}
				>
					Cancel
				</button>
				<button
					type="button"
					class="rounded-md border border-rose-400/40 bg-rose-500/20 px-3 py-1.5 text-sm font-medium text-rose-100 hover:bg-rose-500/30 disabled:opacity-50"
					onclick={submitInvalidate}
					disabled={mutating === confirmInvalidate.id}
					data-testid="invalidate-confirm"
				>
					{mutating === confirmInvalidate.id ? 'Invalidating…' : 'Invalidate'}
				</button>
			</div>
		</div>
	</div>
{/if}
