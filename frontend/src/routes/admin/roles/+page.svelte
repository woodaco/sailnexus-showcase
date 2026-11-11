<script lang="ts">
	import { onMount } from 'svelte';
	import { Check, RefreshCw, Search, ShieldCheck, ShieldOff, X } from '@lucide/svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError
	} from '$lib/components/admin/shell';
	import {
		getPermissionsMatrix,
		listRoles,
		type PermissionsMatrix,
		type RoleSummary
	} from '$lib/services/rolesService';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('RolesPage');

	let roles = $state<RoleSummary[]>([]);
	let matrix = $state<PermissionsMatrix | null>(null);
	let loading = $state(true);
	let loadError = $state<string | null>(null);

	let filterText = $state('');
	let onlyAnonymous = $state(false);
	let onlyRole = $state<string | 'any'>('any');

	async function load() {
		loading = true;
		loadError = null;
		try {
			const [r, m] = await Promise.all([listRoles(), getPermissionsMatrix()]);
			roles = r;
			matrix = m;
		} catch (err) {
			loadError = err instanceof Error ? err.message : 'Failed to load roles';
			log.error('load roles failed', { err });
		} finally {
			loading = false;
		}
	}

	onMount(load);

	const filteredRows = $derived.by(() => {
		if (!matrix) return [];
		const q = filterText.trim().toLowerCase();
		return matrix.rows.filter((row) => {
			if (onlyAnonymous && !row.isAnonymous) return false;
			if (onlyRole !== 'any' && !row.allowedRoles.includes(onlyRole) && !row.isAnonymous)
				return false;
			if (q) {
				const hay = `${row.controller} ${row.action} ${row.verbs.join(' ')}`.toLowerCase();
				if (!hay.includes(q)) return false;
			}
			return true;
		});
	});

	function roleHas(row: { allowedRoles: string[]; isAnonymous: boolean }, role: string): boolean {
		if (row.isAnonymous) return true;
		if (row.allowedRoles.length === 0) return true; // [Authorize] with no roles → any authenticated
		return row.allowedRoles.includes(role);
	}
</script>

<svelte:head>
	<title>Roles &amp; permissions — Admin</title>
</svelte:head>

<AdminPage
	title="Roles &amp; permissions"
	description="Read-only catalog of every role plus a reflection-derived endpoint × role matrix. Role assignment lives on the user-detail page; this view is the audit lens."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Identity & access' },
		{ label: 'Roles & permissions' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={load}
			disabled={loading}
			data-testid="roles-reload"
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Reload
		</button>
	{/snippet}

	{#if loading}
		<AdminLoading label="Loading roles…" />
	{:else if loadError}
		<AdminError title="Couldn't load roles" message={loadError} onRetry={load} />
	{:else if matrix}
		<div class="flex flex-col gap-6" data-testid="roles-page">
			<AdminSection title="Role catalog" description="Every well-known role and whether it has any assigned members.">
				<div class="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3">
					{#each roles as role (role.name)}
						<div
							class="rounded-md border border-cyan-400/15 bg-slate-900/40 p-3"
							data-testid={`role-card-${role.name}`}
						>
							<div class="flex items-center justify-between gap-2">
								<div class="flex items-center gap-2">
									{#if role.isAdminPanelRole}
										<ShieldCheck class="h-4 w-4 text-cyan-300" />
									{:else}
										<ShieldOff class="h-4 w-4 text-cyan-300/40" />
									{/if}
									<span class="font-medium text-cyan-100">{role.name}</span>
								</div>
								<span
									class="rounded border px-1.5 py-0.5 text-[10px] font-medium uppercase tracking-wider {role.seeded
										? 'border-emerald-400/40 bg-emerald-400/10 text-emerald-200'
										: 'border-rose-400/40 bg-rose-400/10 text-rose-200'}"
								>
									{role.seeded ? 'seeded' : 'not seeded'}
								</span>
							</div>
							<p class="mt-1 text-xs text-cyan-300/70">{role.description}</p>
							<p class="mt-2 font-mono text-xs text-cyan-200">
								{role.memberCount} member{role.memberCount === 1 ? '' : 's'}
							</p>
						</div>
					{/each}
				</div>
			</AdminSection>

			<AdminSection
				title="Permissions matrix"
				description={`Reflection-derived from [Authorize(Roles=…)] attributes. ${matrix.rows.length} endpoint${
					matrix.rows.length === 1 ? '' : 's'
				} indexed.`}
			>
				<div class="mb-3 flex flex-wrap items-center gap-2">
					<label class="relative inline-flex items-center">
						<Search
							class="pointer-events-none absolute left-2 top-1/2 h-3.5 w-3.5 -translate-y-1/2 text-cyan-300/50"
						/>
						<input
							type="search"
							bind:value={filterText}
							placeholder="Filter by controller / action / verb"
							class="rounded-md border border-cyan-400/20 bg-slate-900/60 py-1.5 pl-7 pr-2 text-xs text-cyan-100 placeholder-cyan-300/40 focus:border-cyan-400/60 focus:outline-none"
							data-testid="roles-filter-input"
						/>
					</label>
					<select
						bind:value={onlyRole}
						class="rounded-md border border-cyan-400/20 bg-slate-900/60 px-2 py-1.5 text-xs text-cyan-100"
						data-testid="roles-filter-role"
					>
						<option value="any">All roles</option>
						{#each matrix.roles as r (r)}
							<option value={r}>Allowed for {r}</option>
						{/each}
					</select>
					<label class="inline-flex items-center gap-1.5 text-xs text-cyan-200">
						<input
							type="checkbox"
							bind:checked={onlyAnonymous}
							class="accent-cyan-400"
							data-testid="roles-filter-anonymous"
						/>
						Anonymous endpoints only
					</label>
					<span class="ml-auto text-xs text-cyan-300/60" data-testid="roles-filter-count">
						{filteredRows.length} / {matrix.rows.length}
					</span>
				</div>

				<div class="overflow-x-auto rounded-md border border-cyan-400/15">
					<table class="min-w-full divide-y divide-cyan-400/10 text-left text-xs">
						<thead class="sticky top-0 bg-slate-900/80 text-cyan-300/70">
							<tr>
								<th class="px-3 py-2 font-medium">Controller</th>
								<th class="px-3 py-2 font-medium">Action</th>
								<th class="px-3 py-2 font-medium">Verbs</th>
								{#each matrix.roles as r (r)}
									<th class="px-2 py-2 text-center font-medium" title={r}>{r.slice(0, 3)}</th>
								{/each}
								<th class="px-3 py-2 font-medium">Anon</th>
							</tr>
						</thead>
						<tbody class="divide-y divide-cyan-400/10 text-cyan-100">
							{#each filteredRows as row, i (i)}
								<tr
									class="hover:bg-cyan-400/5"
									data-testid={`matrix-row-${row.controller}-${row.action}`}
								>
									<td class="px-3 py-1.5 font-mono">{row.controller}</td>
									<td class="px-3 py-1.5 font-mono">{row.action}</td>
									<td class="px-3 py-1.5 font-mono text-cyan-300/70">
										{row.verbs.join(', ')}
									</td>
									{#each matrix.roles as r (r)}
										<td class="px-2 py-1.5 text-center">
											{#if roleHas(row, r)}
												<Check class="mx-auto h-3.5 w-3.5 text-emerald-300" />
											{:else}
												<X class="mx-auto h-3.5 w-3.5 text-rose-400/50" />
											{/if}
										</td>
									{/each}
									<td class="px-3 py-1.5">
										{#if row.isAnonymous}
											<span
												class="rounded border border-amber-400/40 bg-amber-400/10 px-1.5 py-0.5 text-[10px] font-medium uppercase tracking-wider text-amber-200"
											>
												anon
											</span>
										{:else if row.allowedRoles.length === 0}
											<span class="text-cyan-300/50">any auth</span>
										{:else}
											<span class="text-cyan-300/50">—</span>
										{/if}
									</td>
								</tr>
							{/each}
						</tbody>
					</table>
				</div>
			</AdminSection>
		</div>
	{/if}
</AdminPage>
