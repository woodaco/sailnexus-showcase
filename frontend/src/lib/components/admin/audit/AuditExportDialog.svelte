<script lang="ts">
	import * as Dialog from '$lib/components/ui/dialog';
	import { Button } from '$lib/components/ui/button';
	import { apiService } from '$lib/services/apiService';
	import { logger } from '$lib/utils/logger';
	import { toastStore } from '$lib/stores/toastStore.svelte';

	interface Props {
		open: boolean;
		baseFilters?: Record<string, string>;
	}

	let { open = $bindable(false), baseFilters = {} }: Props = $props();

	const BYTES_PER_ROW = 150;
	const WARN_THRESHOLD = 100_000;

	function formatDate(d: Date): string {
		return d.toISOString().slice(0, 10);
	}

	function defaultStart(): string {
		const d = new Date();
		d.setDate(d.getDate() - 30);
		return formatDate(d);
	}

	function defaultEnd(): string {
		return formatDate(new Date());
	}

	let startDate = $state(defaultStart());
	let endDate = $state(defaultEnd());
	let estimatedRows = $state<number | null>(null);
	let estimating = $state(false);
	let estimateError = $state<string | null>(null);

	let datesValid = $derived(
		startDate.length > 0 &&
			endDate.length > 0 &&
			new Date(startDate).getTime() <= new Date(endDate).getTime()
	);

	let estimatedBytes = $derived(
		estimatedRows !== null ? estimatedRows * BYTES_PER_ROW : null
	);

	let overThreshold = $derived(
		estimatedRows !== null && estimatedRows > WARN_THRESHOLD
	);

	function formatBytes(bytes: number): string {
		if (bytes < 1024) return `${bytes} B`;
		if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
		if (bytes < 1024 * 1024 * 1024) return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
		return `${(bytes / (1024 * 1024 * 1024)).toFixed(2)} GB`;
	}

	function buildParams(extra: Record<string, string> = {}): URLSearchParams {
		const merged: Record<string, string> = {
			...Object.fromEntries(
				Object.entries(baseFilters).filter(([_, v]) => v && v.length > 0)
			),
			startDate,
			endDate,
			...extra
		};
		return new URLSearchParams(merged);
	}

	interface PagedResponse {
		totalCount: number;
	}

	async function fetchEstimate() {
		if (!datesValid) {
			estimatedRows = null;
			estimateError = null;
			return;
		}
		estimating = true;
		estimateError = null;
		try {
			const params = buildParams({ page: '1', pageSize: '1' });
			const response = await apiService.get<PagedResponse>(
				`/api/admin/audit?${params.toString()}`
			);
			if (response.success && response.data) {
				estimatedRows = response.data.totalCount ?? 0;
			} else {
				estimateError = response.error || 'Failed to estimate';
				estimatedRows = null;
			}
		} catch (err) {
			logger.error('Audit export estimate failed', err);
			estimateError = 'Failed to estimate';
			estimatedRows = null;
		} finally {
			estimating = false;
		}
	}

	$effect(() => {
		// Re-estimate whenever the dialog opens or dates change
		if (open && datesValid) {
			void fetchEstimate();
		} else if (!open) {
			estimatedRows = null;
			estimateError = null;
		}
	});

	let exporting = $state(false);

	async function handleExport() {
		if (!datesValid || exporting) return;
		exporting = true;
		try {
			const params = buildParams();
			const resp = await apiService.downloadFile(
				`/api/admin/audit/export/csv?${params.toString()}`
			);
			if (!resp.success || !resp.data) {
				toastStore.error('Export failed', resp.error || 'Could not export audit logs.');
				return;
			}
			const url = URL.createObjectURL(resp.data);
			const a = document.createElement('a');
			a.href = url;
			a.download = `audit-log-${formatDate(new Date())}.csv`;
			document.body.appendChild(a);
			a.click();
			a.remove();
			URL.revokeObjectURL(url);
			open = false;
		} catch (err) {
			logger.error('Audit export failed', err);
			toastStore.error('Export failed', 'Could not export audit logs.');
		} finally {
			exporting = false;
		}
	}

	function handleCancel() {
		open = false;
	}
</script>

<Dialog.Root bind:open>
	<Dialog.Content class="sm:max-w-lg">
		<Dialog.Header>
			<Dialog.Title>Export Audit Logs (CSV)</Dialog.Title>
			<Dialog.Description>
				Choose a date range to bound the export. Large exports can produce very
				big files — review the estimate before downloading.
			</Dialog.Description>
		</Dialog.Header>

		<div class="space-y-4 py-2">
			<div class="grid grid-cols-2 gap-3">
				<div>
					<label
						for="export-start-date"
						class="block text-sm font-medium text-slate-700 dark:text-cyan-300/90 mb-1"
					>
						Start Date
					</label>
					<input
						id="export-start-date"
						type="date"
						bind:value={startDate}
						max={endDate}
						class="w-full rounded-md border border-slate-300 dark:border-slate-600 bg-white dark:bg-slate-800 px-3 py-2 text-sm text-slate-900 dark:text-cyan-100 focus:outline-none focus:ring-2 focus:ring-cyan-500"
					/>
				</div>
				<div>
					<label
						for="export-end-date"
						class="block text-sm font-medium text-slate-700 dark:text-cyan-300/90 mb-1"
					>
						End Date
					</label>
					<input
						id="export-end-date"
						type="date"
						bind:value={endDate}
						min={startDate}
						max={formatDate(new Date())}
						class="w-full rounded-md border border-slate-300 dark:border-slate-600 bg-white dark:bg-slate-800 px-3 py-2 text-sm text-slate-900 dark:text-cyan-100 focus:outline-none focus:ring-2 focus:ring-cyan-500"
					/>
				</div>
			</div>

			{#if !datesValid}
				<div
					class="rounded-md border border-amber-400/40 bg-amber-500/10 p-3 text-sm text-amber-800 dark:text-amber-200"
				>
					Select a valid start and end date (start must be on or before end).
				</div>
			{:else}
				<div
					class="rounded-md border border-slate-300 dark:border-slate-600 bg-slate-50 dark:bg-slate-800/60 p-3 text-sm"
				>
					<div class="flex items-center justify-between">
						<span class="font-medium text-slate-700 dark:text-cyan-200">
							Estimated rows
						</span>
						<span class="font-mono text-slate-900 dark:text-cyan-100">
							{#if estimating}
								Calculating…
							{:else if estimateError}
								<span class="text-red-600 dark:text-red-300">{estimateError}</span>
							{:else if estimatedRows !== null}
								{estimatedRows.toLocaleString()}
							{:else}
								—
							{/if}
						</span>
					</div>
					<div class="mt-2 flex items-center justify-between">
						<span class="font-medium text-slate-700 dark:text-cyan-200">
							Estimated file size
						</span>
						<span class="font-mono text-slate-900 dark:text-cyan-100">
							{#if estimatedBytes !== null}
								~{formatBytes(estimatedBytes)}
							{:else}
								—
							{/if}
						</span>
					</div>
					<p class="mt-2 text-xs text-slate-500 dark:text-cyan-300/60">
						Estimate assumes ~{BYTES_PER_ROW} bytes per row.
					</p>
				</div>
			{/if}

			{#if overThreshold}
				<div
					class="rounded-md border border-red-400/50 bg-red-500/10 p-3 text-sm text-red-800 dark:text-red-200"
				>
					<strong>Warning:</strong> this export contains more than
					{WARN_THRESHOLD.toLocaleString()} rows and may take a while to download.
					Consider narrowing the date range.
				</div>
			{/if}
		</div>

		<Dialog.Footer class="gap-2 sm:gap-2">
			<Button variant="outline" onclick={handleCancel}>Cancel</Button>
			<Button
				onclick={handleExport}
				disabled={!datesValid || estimating || exporting}
				variant={overThreshold ? 'destructive' : 'default'}
			>
				{#if exporting}
					Exporting…
				{:else}
					{overThreshold ? 'Export Anyway' : 'Export CSV'}
				{/if}
			</Button>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>
