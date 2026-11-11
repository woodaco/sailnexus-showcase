<script lang="ts">
	import { onMount } from 'svelte';
	import { CreditCard, ExternalLink, FileText, RefreshCw, ShieldOff } from '@lucide/svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError,
		AdminEmpty,
		AdminStatusBadge,
		type AdminStatus
	} from '$lib/components/admin/shell';
	import {
		formatMoney,
		getPaymentsStatus,
		listFailedCharges,
		listInvoices,
		type AdminFailedCharge,
		type AdminInvoice,
		type PaymentsStatus
	} from '$lib/services/adminPaymentsService';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('AdminPaymentsPage');

	let status = $state<PaymentsStatus | null>(null);
	let invoices = $state<AdminInvoice[]>([]);
	let failed = $state<AdminFailedCharge[]>([]);
	let loading = $state(true);
	let loadError = $state<string | null>(null);

	let statusFilter = $state<'all' | 'paid' | 'open' | 'void' | 'uncollectible' | 'draft'>('all');

	async function load() {
		loading = true;
		loadError = null;
		try {
			status = await getPaymentsStatus();
			const opts = statusFilter === 'all' ? undefined : { status: statusFilter };
			const [inv, fail] = await Promise.all([
				listInvoices({ ...opts, limit: 50 }),
				listFailedCharges(50)
			]);
			invoices = inv;
			failed = fail;
		} catch (err) {
			loadError = err instanceof Error ? err.message : 'Failed to load payments';
			log.error('load failed', { err });
		} finally {
			loading = false;
		}
	}

	onMount(load);

	function applyStatusFilter(s: typeof statusFilter) {
		statusFilter = s;
		void load();
	}

	function invoiceStatusTone(s: string): AdminStatus {
		const x = s.toLowerCase();
		if (x === 'paid') return 'ok';
		if (x === 'open' || x === 'draft') return 'degraded';
		if (x === 'void' || x === 'uncollectible') return 'down';
		return 'unknown';
	}
</script>

<svelte:head>
	<title>Payments — Admin</title>
</svelte:head>

<AdminPage
	title="Payments"
	description="Live view of Stripe invoices and failed charges. Reads directly from the Stripe API on every request — no local cache. Resend and refund actions deep-link into the Stripe dashboard."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Billing' },
		{ label: 'Payments' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={load}
			disabled={loading}
			data-testid="payments-reload"
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	{#if loading && !status}
		<AdminLoading label="Querying Stripe…" />
	{:else if loadError}
		<AdminError title="Couldn't load payments" message={loadError} onRetry={load} />
	{:else if status}
		<div class="flex flex-col gap-6" data-testid="payments-page">
			<AdminSection title="Stripe status">
				<div class="flex items-center gap-3">
					{#if status.configured}
						<AdminStatusBadge
							state={status.mode === 'live' ? 'ok' : 'degraded'}
							label={`Connected (${status.mode})`}
						/>
						<span class="text-xs text-cyan-300/70">
							{status.mode === 'live'
								? 'Stripe live mode — real charges.'
								: 'Stripe test mode — no real money moves.'}
						</span>
					{:else}
						<div class="flex items-center gap-2 text-amber-200">
							<ShieldOff class="h-4 w-4" />
							<span class="text-sm font-medium">Stripe not configured</span>
						</div>
						<span class="text-xs text-cyan-300/70">
							Set <code class="rounded bg-slate-900/60 px-1 text-[11px]">Stripe:SecretKey</code> in
							configuration to enable invoices + charges.
						</span>
					{/if}
				</div>
			</AdminSection>

			<AdminSection title={`Invoices (${invoices.length})`}>
				<div class="mb-3 flex flex-wrap items-center gap-1">
					{#each [
						{ key: 'all', label: 'All' },
						{ key: 'paid', label: 'Paid' },
						{ key: 'open', label: 'Open' },
						{ key: 'draft', label: 'Draft' },
						{ key: 'void', label: 'Void' },
						{ key: 'uncollectible', label: 'Uncollectible' }
					] as filter (filter.key)}
						<button
							type="button"
							class="rounded-md border px-2 py-1 text-xs transition-colors {statusFilter === filter.key
								? 'border-cyan-400/60 bg-cyan-500/15 text-cyan-100'
								: 'border-cyan-400/20 bg-slate-900/40 text-cyan-300/80 hover:bg-cyan-400/10'}"
							onclick={() => applyStatusFilter(filter.key as typeof statusFilter)}
							data-testid={`invoice-filter-${filter.key}`}
						>
							{filter.label}
						</button>
					{/each}
				</div>

				{#if invoices.length === 0}
					<AdminEmpty
						title={status.configured ? 'No invoices yet' : 'Stripe disabled'}
						description={status.configured
							? 'No invoices match the current filter.'
							: 'Configure Stripe to start seeing invoices here.'}
					/>
				{:else}
					<div class="overflow-x-auto rounded-md border border-cyan-400/15">
						<table class="min-w-full divide-y divide-cyan-400/10 text-left text-xs">
							<thead class="bg-slate-900/60 text-cyan-300/70">
								<tr>
									<th class="px-3 py-2 font-medium">Invoice</th>
									<th class="px-3 py-2 font-medium">Customer</th>
									<th class="px-3 py-2 font-medium">Status</th>
									<th class="px-3 py-2 text-right font-medium">Amount</th>
									<th class="px-3 py-2 font-medium">Created</th>
									<th class="px-3 py-2 font-medium">Attempts</th>
									<th class="px-3 py-2 text-right font-medium">Links</th>
								</tr>
							</thead>
							<tbody class="divide-y divide-cyan-400/10 text-cyan-100">
								{#each invoices as inv (inv.id)}
									<tr class="hover:bg-cyan-400/5" data-testid={`invoice-row-${inv.id}`}>
										<td class="px-3 py-1.5 font-mono">{inv.number ?? inv.id}</td>
										<td class="px-3 py-1.5">{inv.customerEmail ?? '—'}</td>
										<td class="px-3 py-1.5">
											<AdminStatusBadge state={invoiceStatusTone(inv.status)} label={inv.status} />
										</td>
										<td class="px-3 py-1.5 text-right font-mono">
											{formatMoney(inv.amountPaidCents > 0 ? inv.amountPaidCents : inv.amountDueCents, inv.currency)}
										</td>
										<td class="px-3 py-1.5 font-mono text-cyan-300/70">
											{new Date(inv.created).toLocaleString()}
										</td>
										<td class="px-3 py-1.5 text-center">{inv.attemptCount}</td>
										<td class="px-3 py-1.5 text-right">
											{#if inv.hostedInvoiceUrl}
												<a
													href={inv.hostedInvoiceUrl}
													target="_blank"
													rel="noopener"
													class="inline-flex items-center gap-1 text-cyan-300 hover:text-cyan-100"
												>
													Stripe <ExternalLink class="h-3 w-3" />
												</a>
											{/if}
											{#if inv.invoicePdf}
												<a
													href={inv.invoicePdf}
													target="_blank"
													rel="noopener"
													class="ml-2 inline-flex items-center gap-1 text-cyan-300 hover:text-cyan-100"
												>
													<FileText class="h-3 w-3" /> PDF
												</a>
											{/if}
										</td>
									</tr>
								{/each}
							</tbody>
						</table>
					</div>
				{/if}
			</AdminSection>

			<AdminSection title={`Failed charges (${failed.length})`}>
				{#if failed.length === 0}
					<AdminEmpty
						title="No failed charges"
						description={status.configured
							? 'No failed charges in the most recent batch.'
							: 'Configure Stripe to start seeing failed charges here.'}
					/>
				{:else}
					<div class="overflow-x-auto rounded-md border border-rose-400/20">
						<table class="min-w-full divide-y divide-rose-400/10 text-left text-xs">
							<thead class="bg-rose-500/10 text-rose-200">
								<tr>
									<th class="px-3 py-2 font-medium">Charge</th>
									<th class="px-3 py-2 font-medium">Customer</th>
									<th class="px-3 py-2 text-right font-medium">Amount</th>
									<th class="px-3 py-2 font-medium">Reason</th>
									<th class="px-3 py-2 font-medium">When</th>
									<th class="px-3 py-2 text-right font-medium">Receipt</th>
								</tr>
							</thead>
							<tbody class="divide-y divide-rose-400/10 text-cyan-100">
								{#each failed as c (c.id)}
									<tr class="hover:bg-rose-400/5">
										<td class="px-3 py-1.5 font-mono">{c.id}</td>
										<td class="px-3 py-1.5">{c.customerEmail ?? '—'}</td>
										<td class="px-3 py-1.5 text-right font-mono">
											{formatMoney(c.amountCents, c.currency)}
										</td>
										<td class="px-3 py-1.5">
											<div class="text-rose-200">{c.failureCode ?? 'unknown'}</div>
											{#if c.failureMessage}
												<div class="text-[10px] text-rose-300/70">{c.failureMessage}</div>
											{/if}
										</td>
										<td class="px-3 py-1.5 font-mono text-cyan-300/70">
											{new Date(c.created).toLocaleString()}
										</td>
										<td class="px-3 py-1.5 text-right">
											{#if c.receiptUrl}
												<a
													href={c.receiptUrl}
													target="_blank"
													rel="noopener"
													class="inline-flex items-center gap-1 text-cyan-300 hover:text-cyan-100"
												>
													<CreditCard class="h-3 w-3" /> Receipt
												</a>
											{/if}
										</td>
									</tr>
								{/each}
							</tbody>
						</table>
					</div>
				{/if}
			</AdminSection>
		</div>
	{/if}
</AdminPage>
