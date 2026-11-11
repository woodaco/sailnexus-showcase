<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { onMount } from 'svelte';
	import { apiService } from '$lib/services/apiService';
	import { Download } from '@lucide/svelte';
	import AuditExportDialog from '$lib/components/admin/audit/AuditExportDialog.svelte';
	import AuditStatistics from '$lib/components/admin/audit/AuditStatistics.svelte';
	import AuditFilters from '$lib/components/admin/audit/AuditFilters.svelte';
	import AuditLogTable from '$lib/components/admin/audit/AuditLogTable.svelte';
	import { AdminSection, AdminLoading, AdminEmpty } from '$lib/components/admin/shell';

	interface AuditLog {
		id: string;
		action: string;
		userEmail: string;
		userId: string;
		entityType: string;
		entityId: string;
		details: string;
		ipAddress: string;
		timestamp: string;
	}

	interface AuditStatisticsDto {
		totalActions: number;
		uniqueUsers: number;
		topActions: { action: string; count: number }[];
		dailyActivity: { date: string; count: number }[];
	}

	interface AuditLogPagedResponse {
		items: AuditLog[];
		page: number;
		pageSize: number;
		totalCount: number;
		totalPages: number;
	}

	let loading = $state(true);
	let auditLogs = $state<AuditLog[]>([]);
	let statistics = $state<AuditStatisticsDto | null>(null);
	let filters = $state({
		search: '',
		action: '',
		userId: '',
		entityType: '',
		startDate: '',
		endDate: ''
	});
	let pagination = $state({
		page: 1,
		pageSize: 50,
		totalCount: 0,
		totalPages: 0
	});
	let exportDialogOpen = $state(false);

	onMount(async () => {
		await Promise.all([loadAuditLogs(), loadStatistics()]);
		loading = false;
	});

	async function loadAuditLogs() {
		try {
			const params = new URLSearchParams({
				page: pagination.page.toString(),
				pageSize: pagination.pageSize.toString(),
				...Object.fromEntries(Object.entries(filters).filter(([_, value]) => value))
			});
			const response = await apiService.get<AuditLogPagedResponse>(`/api/admin/audit?${params}`);
			if (response.success && response.data) {
				const data = response.data;
				auditLogs = data.items || [];
				pagination = {
					page: data.page || 1,
					pageSize: data.pageSize || 50,
					totalCount: data.totalCount || 0,
					totalPages: data.totalPages || 0
				};
			} else {
				logger.error('Failed to load audit logs:', response.error || 'Unknown error');
				auditLogs = [];
			}
		} catch (error) {
			logger.error('Error loading audit logs:', error);
			auditLogs = [];
		}
	}

	async function loadStatistics() {
		try {
			const response = await apiService.get('/api/admin/audit/statistics?days=30');
			if (response.success && response.data) {
				statistics = response.data as AuditStatisticsDto;
			} else {
				logger.error('Failed to load audit statistics:', response.error || 'Unknown error');
				statistics = null;
			}
		} catch (error) {
			logger.error('Error loading audit statistics:', error);
			statistics = null;
		}
	}

	async function handleFilterChange() {
		pagination.page = 1;
		await loadAuditLogs();
	}

	async function handlePageChange(newPage: number) {
		pagination.page = newPage;
		await loadAuditLogs();
	}

	const exportBaseFilters = $derived({
		search: filters.search,
		action: filters.action,
		userId: filters.userId,
		entityType: filters.entityType
	});
</script>

<div class="space-y-4">
	<div class="flex flex-wrap items-center justify-end gap-2">
		<button
			type="button"
			onclick={() => (exportDialogOpen = true)}
			class="inline-flex items-center gap-1.5 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20"
		>
			<Download class="h-4 w-4" />
			Export
		</button>
	</div>

	{#if loading}
		<AdminLoading label="Loading audit data…" />
	{:else}
		<AuditStatistics {statistics} />
		<AdminSection title="Filters">
			<AuditFilters bind:filters onChange={handleFilterChange} />
		</AdminSection>
		<AdminSection
			flush
			title="Audit log"
			description={`${pagination.totalCount} entries · page ${pagination.page} of ${pagination.totalPages || 1}`}
		>
			{#if auditLogs.length === 0}
				<div class="px-4 py-8 sm:px-5">
					<AdminEmpty
						title="No audit entries match the current filters"
						description="Widen the date range or clear filters to see results."
					/>
				</div>
			{:else}
				<AuditLogTable {auditLogs} {pagination} onPageChange={handlePageChange} />
			{/if}
		</AdminSection>
	{/if}
</div>

<AuditExportDialog bind:open={exportDialogOpen} baseFilters={exportBaseFilters} />
