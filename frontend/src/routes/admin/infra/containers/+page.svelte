<script lang="ts">
	import { onMount } from 'svelte';
	import { Boxes, Play, RotateCcw, Square, RefreshCw } from '@lucide/svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError,
		AdminStatusBadge,
		AdminConfirm,
		type AdminStatus
	} from '$lib/components/admin/shell';
	import {
		listSystemContainers,
		restartContainer,
		startContainer,
		stopContainer,
		type SystemContainerSummary
	} from '$lib/services/systemContainersService';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('SystemContainersPage');

	let rows = $state<SystemContainerSummary[]>([]);
	let loading = $state(true);
	let loadError = $state<string | null>(null);
	let mutating = $state<string | null>(null);
	let pendingConfirm = $state<{ name: string; action: 'stop' | 'restart' } | null>(null);

	async function load() {
		loading = true;
		loadError = null;
		try {
			rows = await listSystemContainers();
		} catch (err) {
			loadError = err instanceof Error ? err.message : 'Failed to load containers';
			log.error('list containers failed', { err });
		} finally {
			loading = false;
		}
	}

	onMount(() => {
		void load();
		// Re-poll every 8s; the backend snapshot is light, the panel is sticky,
		// and the data has high churn during ops (start/stop cycles, restarts).
		const id = setInterval(() => void load(), 8000);
		return () => clearInterval(id);
	});

	function stateBadge(state: string): AdminStatus {
		const s = state.toLowerCase();
		if (s === 'running') return 'ok';
		if (s === 'paused' || s === 'restarting' || s === 'created') return 'degraded';
		if (s === 'exited' || s === 'dead' || s === 'removing') return 'down';
		return 'unknown';
	}

	const grouped = $derived.by(() => {
		const m = new Map<string, SystemContainerSummary[]>();
		for (const r of rows) {
			const k = r.project ?? '_';
			if (!m.has(k)) m.set(k, []);
			m.get(k)!.push(r);
		}
		return [...m.entries()].sort(([a], [b]) => a.localeCompare(b));
	});

	async function doAction(name: string, action: 'start' | 'stop' | 'restart') {
		mutating = name;
		try {
			if (action === 'start') await startContainer(name);
			else if (action === 'stop') await stopContainer(name);
			else await restartContainer(name);
			toastStore.success('Action enqueued', `${name}: ${action} completed.`);
			await load();
		} catch (err) {
			toastStore.error(`${action} failed`, err instanceof Error ? err.message : String(err));
			log.error(`${action} failed`, { err, name });
		} finally {
			mutating = null;
			pendingConfirm = null;
		}
	}

	function confirmAction(name: string, action: 'stop' | 'restart') {
		pendingConfirm = { name, action };
	}

	function projectLabel(project: string): string {
		if (project === '_') return 'Unlabelled';
		if (project === 'managed-llm') return 'Managed LLM (dynamic)';
		return project;
	}
</script>

<svelte:head>
	<title>Containers — Admin</title>
</svelte:head>

<AdminPage
	title="Containers"
	description="Every Docker container in this stack — dev, e2e, test, plus dynamically spawned managed LLM siblings. Start / stop / restart per row. Backend container is protected: it'll refuse stop/restart on itself so you don't kill the admin session you're using to look at this page."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Infrastructure' },
		{ label: 'Containers' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={load}
			disabled={loading}
			data-testid="containers-reload"
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Refresh
		</button>
	{/snippet}

	{#if loading && rows.length === 0}
		<AdminLoading label="Inspecting Docker engine…" />
	{:else if loadError}
		<AdminError title="Couldn't list containers" message={loadError} onRetry={load} />
	{:else}
		<div class="flex flex-col gap-6" data-testid="containers-page">
			{#each grouped as [project, items] (project)}
				<AdminSection
					title={projectLabel(project)}
					description={`${items.length} container${items.length === 1 ? '' : 's'}`}
				>
					<div class="overflow-x-auto rounded-md border border-cyan-400/15">
						<table class="min-w-full divide-y divide-cyan-400/10 text-left text-sm">
							<thead class="bg-slate-900/60 text-xs uppercase tracking-wide text-cyan-300/70">
								<tr>
									<th class="px-3 py-2">Service</th>
									<th class="px-3 py-2">State</th>
									<th class="px-3 py-2">Status</th>
									<th class="px-3 py-2">Image</th>
									<th class="px-3 py-2 text-right">Actions</th>
								</tr>
							</thead>
							<tbody class="divide-y divide-cyan-400/10 text-cyan-100">
								{#each items as c (c.id)}
									<tr class="hover:bg-cyan-400/5" data-testid={`container-row-${c.name}`}>
										<td class="px-3 py-2">
											<div class="flex items-center gap-2">
												<Boxes class="h-3.5 w-3.5 text-cyan-300/60" />
												<span class="font-mono text-xs">{c.service ?? c.name}</span>
												{#if c.isSelf}
													<span
														class="rounded border border-amber-400/40 bg-amber-400/10 px-1.5 py-0.5 text-[10px] font-medium uppercase tracking-wider text-amber-200"
														title="This is the backend container hosting the admin UI"
													>
														self
													</span>
												{/if}
												{#if c.isManaged}
													<span
														class="rounded border border-purple-400/40 bg-purple-400/10 px-1.5 py-0.5 text-[10px] font-medium uppercase tracking-wider text-purple-200"
														title="Dynamically spawned by ManagedLlmOrchestrator"
													>
														managed
													</span>
												{/if}
											</div>
											<div class="font-mono text-[10px] text-cyan-300/40">{c.name}</div>
										</td>
										<td class="px-3 py-2">
											<AdminStatusBadge state={stateBadge(c.state)} label={c.state} />
										</td>
										<td class="px-3 py-2 text-xs text-cyan-300/70">{c.status}</td>
										<td class="px-3 py-2 font-mono text-xs text-cyan-300/70">{c.image ?? '—'}</td>
										<td class="px-3 py-2 text-right">
											<div class="inline-flex items-center gap-1">
												<button
													type="button"
													class="inline-flex items-center gap-1 rounded-md border border-emerald-400/40 bg-emerald-400/10 px-2 py-1 text-xs text-emerald-100 hover:bg-emerald-400/20 disabled:opacity-30"
													onclick={() => doAction(c.name, 'start')}
													disabled={mutating === c.name || c.state.toLowerCase() === 'running'}
													data-testid={`container-action-start-${c.name}`}
													title="Start container"
												>
													<Play class="h-3 w-3" /> Start
												</button>
												<button
													type="button"
													class="inline-flex items-center gap-1 rounded-md border border-amber-400/40 bg-amber-400/10 px-2 py-1 text-xs text-amber-100 hover:bg-amber-400/20 disabled:opacity-30"
													onclick={() => confirmAction(c.name, 'restart')}
													disabled={mutating === c.name || c.isSelf}
													data-testid={`container-action-restart-${c.name}`}
													title={c.isSelf ? 'Refusing to restart the backend container' : 'Restart container'}
												>
													<RotateCcw class="h-3 w-3" /> Restart
												</button>
												<button
													type="button"
													class="inline-flex items-center gap-1 rounded-md border border-rose-400/40 bg-rose-400/10 px-2 py-1 text-xs text-rose-100 hover:bg-rose-400/20 disabled:opacity-30"
													onclick={() => confirmAction(c.name, 'stop')}
													disabled={mutating === c.name || c.isSelf || c.state.toLowerCase() !== 'running'}
													data-testid={`container-action-stop-${c.name}`}
													title={c.isSelf ? 'Refusing to stop the backend container' : 'Stop container'}
												>
													<Square class="h-3 w-3" /> Stop
												</button>
											</div>
										</td>
									</tr>
								{/each}
							</tbody>
						</table>
					</div>
				</AdminSection>
			{/each}

			{#if rows.length === 0}
				<AdminSection title="No containers found">
					<p class="text-sm text-cyan-300/70">
						The Docker daemon returned zero SailNexus-labelled containers. Either the stack isn't up,
						or container action policy refused the listing.
					</p>
				</AdminSection>
			{/if}
		</div>
	{/if}
</AdminPage>

<AdminConfirm
	open={pendingConfirm !== null}
	title={pendingConfirm
		? `${pendingConfirm.action === 'stop' ? 'Stop' : 'Restart'} ${pendingConfirm.name}?`
		: ''}
	description={pendingConfirm?.action === 'stop'
		? 'Stops the container. Dependent services may break until you start it back up.'
		: 'Restarts the container in place — config + volumes preserved.'}
	confirmLabel={pendingConfirm?.action === 'stop' ? 'Stop' : 'Restart'}
	destructive={pendingConfirm?.action === 'stop'}
	onConfirm={async () => {
		if (pendingConfirm) await doAction(pendingConfirm.name, pendingConfirm.action);
	}}
	onCancel={() => (pendingConfirm = null)}
/>

