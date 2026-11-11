<script lang="ts">
	import { onMount } from 'svelte';
	import { RefreshCw, MessageSquare } from '@lucide/svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError,
		AdminEmpty
	} from '$lib/components/admin/shell';
	import { apiService } from '$lib/services/apiService';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('AdminContact');

	type ContactStatus = 'New' | 'Read' | 'Responded' | 'Closed';

	interface ContactSubmission {
		id: number;
		name: string;
		email: string;
		subject: string;
		message: string;
		category: string;
		status: ContactStatus;
		userId: number | null;
		ipAddress: string | null;
		createdAt: string;
		readAt: string | null;
		adminNotes: string | null;
	}

	const STATUSES: ContactStatus[] = ['New', 'Read', 'Responded', 'Closed'];

	let items = $state<ContactSubmission[]>([]);
	let totalCount = $state(0);
	let loading = $state(true);
	let loadError = $state<string | null>(null);
	let statusFilter = $state<ContactStatus | ''>('');
	let savingId = $state<number | null>(null);

	async function load() {
		loading = true;
		loadError = null;
		try {
			const qs = statusFilter ? `?status=${statusFilter}&pageSize=100` : '?pageSize=100';
			const res = await apiService.getPaged<ContactSubmission>(`/api/contact${qs}`);
			items = res.items ?? [];
			totalCount = res.totalCount ?? 0;
		} catch (err) {
			loadError = err instanceof Error ? err.message : 'Failed to load contact submissions';
			log.error('list contact submissions failed', { err });
		} finally {
			loading = false;
		}
	}

	async function changeStatus(sub: ContactSubmission, status: ContactStatus) {
		if (status === sub.status) return;
		savingId = sub.id;
		const previous = sub.status;
		sub.status = status; // optimistic
		try {
			const res = await apiService.patch<ContactSubmission>(`/api/contact/${sub.id}/status`, {
				status,
				adminNotes: sub.adminNotes
			});
			if (res.success && res.data) {
				const idx = items.findIndex((i) => i.id === sub.id);
				if (idx >= 0) items[idx] = res.data;
			} else {
				sub.status = previous;
			}
		} catch (err) {
			sub.status = previous;
			log.error('update contact status failed', { err });
		} finally {
			savingId = null;
		}
	}

	function statusClass(status: ContactStatus): string {
		switch (status) {
			case 'New':
				return 'bg-cyan-400/15 text-cyan-200 border-cyan-400/30';
			case 'Read':
				return 'bg-amber-400/15 text-amber-200 border-amber-400/30';
			case 'Responded':
				return 'bg-emerald-400/15 text-emerald-200 border-emerald-400/30';
			case 'Closed':
				return 'bg-neutral-400/15 text-neutral-300 border-neutral-400/30';
		}
	}

	function fmt(iso: string): string {
		try {
			return new Date(iso).toLocaleString();
		} catch {
			return iso;
		}
	}

	onMount(() => void load());
</script>

<AdminPage
	title="Contact"
	description="Messages submitted through the public /contact form. Submissions are accepted anonymously (per-IP rate-limited, 5/hour) and stored here for triage — set a status as you work each one."
	breadcrumbs={[{ label: 'Admin', href: '/admin' }, { label: 'Operations' }, { label: 'Contact' }]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={load}
			disabled={loading}
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	{#if loading && items.length === 0}
		<AdminLoading label="Loading contact submissions…" />
	{:else if loadError}
		<AdminError title="Couldn't load submissions" message={loadError} onRetry={load} />
	{:else}
		<AdminSection title={`Submissions (${totalCount})`}>
			<div class="mb-4 flex items-center gap-2">
				<span class="text-sm text-neutral-400">Filter:</span>
				<button
					type="button"
					class="rounded-md border px-2.5 py-1 text-xs {statusFilter === ''
						? 'border-cyan-400/40 bg-cyan-400/15 text-cyan-100'
						: 'border-neutral-700 text-neutral-300 hover:bg-neutral-800'}"
					onclick={() => {
						statusFilter = '';
						void load();
					}}
				>
					All
				</button>
				{#each STATUSES as s}
					<button
						type="button"
						class="rounded-md border px-2.5 py-1 text-xs {statusFilter === s
							? 'border-cyan-400/40 bg-cyan-400/15 text-cyan-100'
							: 'border-neutral-700 text-neutral-300 hover:bg-neutral-800'}"
						onclick={() => {
							statusFilter = s;
							void load();
						}}
					>
						{s}
					</button>
				{/each}
			</div>

			{#if items.length === 0}
				<AdminEmpty
					icon={MessageSquare}
					title="No submissions"
					description={statusFilter
						? `No submissions with status “${statusFilter}”.`
						: 'No contact-form messages yet.'}
				/>
			{:else}
				<div class="flex flex-col gap-3">
					{#each items as sub (sub.id)}
						<div class="rounded-lg border border-neutral-800 bg-neutral-900/50 p-4">
							<div class="flex flex-wrap items-start justify-between gap-3">
								<div class="min-w-0">
									<div class="flex flex-wrap items-center gap-2">
										<span class="font-medium text-neutral-100">{sub.subject}</span>
										<span
											class="rounded border px-1.5 py-0.5 text-[11px] uppercase tracking-wide text-neutral-300 border-neutral-700"
										>
											{sub.category}
										</span>
										<span
											class="rounded border px-1.5 py-0.5 text-[11px] {statusClass(sub.status)}"
										>
											{sub.status}
										</span>
										{#if sub.userId}
											<span class="text-[11px] text-emerald-300">signed-in user #{sub.userId}</span>
										{/if}
									</div>
									<div class="mt-1 text-sm text-neutral-400">
										{sub.name} · <a class="hover:underline" href={`mailto:${sub.email}`}>{sub.email}</a>
										· {fmt(sub.createdAt)}
										{#if sub.ipAddress}
											· <span class="text-neutral-600">{sub.ipAddress}</span>
										{/if}
									</div>
								</div>
								<select
									class="rounded-md border border-neutral-700 bg-neutral-800 px-2 py-1 text-sm text-neutral-100 disabled:opacity-50"
									value={sub.status}
									disabled={savingId === sub.id}
									onchange={(e) => changeStatus(sub, e.currentTarget.value as ContactStatus)}
								>
									{#each STATUSES as s}
										<option value={s}>{s}</option>
									{/each}
								</select>
							</div>
							<p class="mt-3 whitespace-pre-wrap text-sm text-neutral-200">{sub.message}</p>
						</div>
					{/each}
				</div>
			{/if}
		</AdminSection>
	{/if}
</AdminPage>
