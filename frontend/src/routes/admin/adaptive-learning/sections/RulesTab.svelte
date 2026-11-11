<script lang="ts">
	import { RefreshCw, Play, Pause } from '@lucide/svelte';
	import type { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { AdminSection, AdminEmpty, AdminBadge } from '$lib/components/admin/shell';
	import DeactivationReasonModal from '$lib/components/admin/adaptive-learning/DeactivationReasonModal.svelte';

	interface Props {
		store: typeof adaptiveLearningStore;
		onRefresh: () => void;
	}

	const { store, onRefresh }: Props = $props();

	let categoryFilter = $state<string>('all');
	let scraperFilter = $state<number | 'all'>('all');
	let searchTerm = $state('');
	let selectedIds = $state<Set<number>>(new Set());
	let bulkInFlight = $state(false);
	let deactivateModalOpen = $state(false);

	type RuleRow = (typeof store.rulePerformances)[number] & {
		ruleType?: string;
		ruleCategory?: string;
		scraperId?: number;
		isActive?: boolean;
	};

	const categories = $derived.by(() => {
		const seen = new Set<string>();
		for (const r of store.rulePerformances as RuleRow[]) {
			if (r.ruleCategory) seen.add(r.ruleCategory);
		}
		return Array.from(seen).sort();
	});

	const scraperIds = $derived.by(() => {
		const seen = new Set<number>();
		for (const r of store.rulePerformances as RuleRow[]) {
			if (typeof r.scraperId === 'number') seen.add(r.scraperId);
		}
		return Array.from(seen).sort((a, b) => a - b);
	});

	const filteredRules = $derived.by(() => {
		return (store.rulePerformances as RuleRow[]).filter((r) => {
			if (categoryFilter !== 'all' && r.ruleCategory !== categoryFilter) return false;
			if (scraperFilter !== 'all' && r.scraperId !== scraperFilter) return false;
			if (searchTerm) {
				const needle = searchTerm.toLowerCase();
				if (
					!r.ruleName?.toLowerCase().includes(needle) &&
					!r.ruleType?.toLowerCase().includes(needle)
				) {
					return false;
				}
			}
			return true;
		});
	});

	// Client-side pagination so the table stays usable when a scraper has
	// dozens of rules (maxRulesPerScraper defaults to 50). Filters/search
	// run over the full loaded set first, then we page the result.
	const RULES_PAGE_SIZE = 20;
	let rulesPage = $state(1);
	const totalRulePages = $derived(Math.max(1, Math.ceil(filteredRules.length / RULES_PAGE_SIZE)));
	const pagedRules = $derived.by(() => {
		const start = (rulesPage - 1) * RULES_PAGE_SIZE;
		return filteredRules.slice(start, start + RULES_PAGE_SIZE);
	});
	// Clamp the current page whenever the filtered set shrinks (e.g. a new
	// filter) so we never strand the user on an empty page.
	$effect(() => {
		if (rulesPage > totalRulePages) rulesPage = totalRulePages;
	});

	const allSelected = $derived(
		filteredRules.length > 0 && filteredRules.every((r) => selectedIds.has(r.ruleId))
	);

	function toggleRow(id: number) {
		const next = new Set(selectedIds);
		if (next.has(id)) next.delete(id);
		else next.add(id);
		selectedIds = next;
	}

	function toggleAll() {
		if (allSelected) {
			const next = new Set(selectedIds);
			for (const r of filteredRules) next.delete(r.ruleId);
			selectedIds = next;
		} else {
			const next = new Set(selectedIds);
			for (const r of filteredRules) next.add(r.ruleId);
			selectedIds = next;
		}
	}

	function openDeactivateModal() {
		if (selectedIds.size === 0) return;
		deactivateModalOpen = true;
	}

	async function confirmDeactivate(reason: string, category: string) {
		const ids = Array.from(selectedIds);
		try {
			bulkInFlight = true;
			const res = await apiService.post('/api/SemanticIntelligence/learning/rules/bulk-deactivate', {
				ruleIds: ids,
				reason,
				category
			});
			if (!res.success) throw new Error(res.error || 'Bulk deactivate failed');
			notifications.add({
				type: 'success',
				title: 'Rules deactivated',
				message: `${ids.length} rule(s) deactivated as ${category}.`,
				duration: 3000
			});
			selectedIds = new Set();
			deactivateModalOpen = false;
			onRefresh();
		} catch (err) {
			notifications.add({
				type: 'error',
				title: 'Bulk deactivate failed',
				message: err instanceof Error ? err.message : String(err),
				duration: 5000
			});
		} finally {
			bulkInFlight = false;
		}
	}

	async function bulkActivate() {
		if (selectedIds.size === 0) return;
		const ids = Array.from(selectedIds);
		try {
			bulkInFlight = true;
			const res = await apiService.post('/api/SemanticIntelligence/learning/rules/bulk-activate', {
				ruleIds: ids
			});
			if (!res.success) throw new Error(res.error || 'Bulk activate failed');
			notifications.add({
				type: 'success',
				title: 'Rules activated',
				message: `${ids.length} rule(s) activated.`,
				duration: 3000
			});
			selectedIds = new Set();
			onRefresh();
		} catch (err) {
			notifications.add({
				type: 'error',
				title: 'Bulk activate failed',
				message: err instanceof Error ? err.message : String(err),
				duration: 5000
			});
		} finally {
			bulkInFlight = false;
		}
	}

	const inputClass =
		'rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-1.5 text-sm text-cyan-100 placeholder:text-cyan-300/40 focus:border-cyan-400/60 focus:outline-none';

	function rateBadgeTone(rate: number): 'success' | 'warning' | 'danger' {
		const pct = rate * 100;
		if (pct >= 80) return 'success';
		if (pct >= 60) return 'warning';
		return 'danger';
	}
</script>

<AdminSection title="Learning rules performance" description="Bulk-activate / deactivate; click a rule name for the detail page.">
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20"
			onclick={onRefresh}
		>
			<RefreshCw class="h-4 w-4" />
			Refresh
		</button>
	{/snippet}

	<div class="mb-3 flex flex-wrap items-end gap-3 rounded-md border border-cyan-400/10 bg-slate-900/40 p-3">
		<input
			type="search"
			class="{inputClass} min-w-[200px] flex-1"
			placeholder="Search by rule name or type"
			bind:value={searchTerm}
		/>
		<label class="flex flex-col gap-1 text-[10px] uppercase tracking-wide text-cyan-300/70">
			Category
			<select bind:value={categoryFilter} class={inputClass}>
				<option value="all">All</option>
				{#each categories as c}
					<option value={c}>{c}</option>
				{/each}
			</select>
		</label>
		<label class="flex flex-col gap-1 text-[10px] uppercase tracking-wide text-cyan-300/70">
			Scraper
			<select bind:value={scraperFilter} class={inputClass}>
				<option value="all">All</option>
				{#each scraperIds as sid}
					<option value={sid}>#{sid}</option>
				{/each}
			</select>
		</label>
		<div class="ml-auto flex items-center gap-2">
			<span class="text-[11px] text-cyan-300/70">{selectedIds.size} selected</span>
			<button
				type="button"
				class="inline-flex items-center gap-1.5 rounded-md border border-emerald-400/30 bg-emerald-400/10 px-2 py-1 text-xs font-medium text-emerald-100 hover:bg-emerald-400/20 disabled:opacity-40"
				disabled={selectedIds.size === 0 || bulkInFlight}
				onclick={bulkActivate}
			>
				<Play class="h-3 w-3" />
				Activate
			</button>
			<button
				type="button"
				class="inline-flex items-center gap-1.5 rounded-md border border-amber-400/30 bg-amber-400/10 px-2 py-1 text-xs font-medium text-amber-100 hover:bg-amber-400/20 disabled:opacity-40"
				disabled={selectedIds.size === 0 || bulkInFlight}
				onclick={openDeactivateModal}
			>
				<Pause class="h-3 w-3" />
				Deactivate
			</button>
		</div>
	</div>

	{#if filteredRules.length === 0}
		<AdminEmpty
			title={store.rulePerformances.length === 0 ? 'No rules yet' : 'No matching rules'}
			description={store.rulePerformances.length === 0
				? 'Rules materialize from Python rule_proposed envelopes.'
				: 'Clear the filters above to see all rules.'}
		/>
	{:else}
		<div class="overflow-hidden rounded-md border border-cyan-400/10">
			<table class="w-full text-sm">
				<thead class="bg-slate-900/60 text-left text-[10px] uppercase tracking-wide text-cyan-300/70">
					<tr>
						<th class="px-3 py-2">
							<input
								type="checkbox"
								checked={allSelected}
								onchange={toggleAll}
								aria-label="Select all visible"
							/>
						</th>
						<th class="px-3 py-2">Rule</th>
						<th class="px-3 py-2">Type</th>
						<th class="px-3 py-2">Category</th>
						<th class="px-3 py-2">Scraper</th>
						<th class="px-3 py-2 text-right">Applications</th>
						<th class="px-3 py-2">Success rate</th>
						<th class="px-3 py-2 text-right">Score</th>
						<th class="px-3 py-2">Last applied</th>
					</tr>
				</thead>
				<tbody>
					{#each pagedRules as rule (rule.ruleId)}
						<tr
							data-testid="rule-row"
							data-active={rule.isActive === false ? 'false' : 'true'}
							class="border-t border-cyan-400/5"
							class:opacity-50={rule.isActive === false}
						>
							<td class="px-3 py-1.5">
								<input
									type="checkbox"
									checked={selectedIds.has(rule.ruleId)}
									onchange={() => toggleRow(rule.ruleId)}
									aria-label={`Select rule ${rule.ruleName}`}
								/>
							</td>
							<td class="px-3 py-1.5">
								<a
									data-testid="rule-detail-link"
									class="text-cyan-300 hover:underline"
									href={`/admin/adaptive-learning/rules/${rule.ruleId}`}
								>
									{rule.ruleName}
								</a>
							</td>
							<td class="px-3 py-1.5 font-mono text-[11px] text-cyan-200">
								{(rule as RuleRow).ruleType ?? 'learning_rule'}
							</td>
							<td class="px-3 py-1.5 text-cyan-200">{(rule as RuleRow).ruleCategory ?? '—'}</td>
							<td class="px-3 py-1.5 font-mono text-[11px] text-cyan-300/80">
								{(rule as RuleRow).scraperId ?? '—'}
							</td>
							<td class="px-3 py-1.5 text-right font-mono text-cyan-50">{rule.applicationCount}</td>
							<td class="px-3 py-1.5">
								<AdminBadge tone={rateBadgeTone(rule.successRate ?? 0)}>
									{((rule.successRate ?? 0) * 100).toFixed(1)}%
								</AdminBadge>
							</td>
							<td class="px-3 py-1.5 text-right font-mono text-cyan-50">{(rule.performanceScore ?? 0).toFixed(2)}</td>
							<td class="px-3 py-1.5 font-mono text-[11px] text-cyan-300/70">
								{rule.lastEvaluation ? new Date(rule.lastEvaluation).toLocaleDateString() : '—'}
							</td>
						</tr>
					{/each}
				</tbody>
			</table>
		</div>
		{#if totalRulePages > 1}
			<div class="mt-3 flex items-center justify-between text-xs text-cyan-300/70">
				<span>
					Showing {(rulesPage - 1) * RULES_PAGE_SIZE + 1}–{Math.min(rulesPage * RULES_PAGE_SIZE, filteredRules.length)}
					of {filteredRules.length}
				</span>
				<div class="flex items-center gap-2">
					<button
						class="rounded border border-cyan-400/20 px-2 py-1 disabled:opacity-40 hover:bg-cyan-400/10"
						onclick={() => (rulesPage = Math.max(1, rulesPage - 1))}
						disabled={rulesPage <= 1}
					>Prev</button>
					<span>Page {rulesPage} / {totalRulePages}</span>
					<button
						class="rounded border border-cyan-400/20 px-2 py-1 disabled:opacity-40 hover:bg-cyan-400/10"
						onclick={() => (rulesPage = Math.min(totalRulePages, rulesPage + 1))}
						disabled={rulesPage >= totalRulePages}
					>Next</button>
				</div>
			</div>
		{/if}
	{/if}
</AdminSection>

<DeactivationReasonModal
	open={deactivateModalOpen}
	target={`${selectedIds.size} selected rule${selectedIds.size === 1 ? '' : 's'}`}
	onConfirm={confirmDeactivate}
	onCancel={() => { deactivateModalOpen = false; }}
/>
