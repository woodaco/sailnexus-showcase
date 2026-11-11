<script lang="ts">
	import { onMount } from 'svelte';
	import { Card, CardContent, CardHeader, CardTitle, CardDescription } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import {
		DropdownMenu,
		DropdownMenuContent,
		DropdownMenuItem,
		DropdownMenuTrigger,
		DropdownMenuSeparator,
	} from '$lib/components/ui/dropdown-menu';
	import { managedLlmStore } from '$lib/stores/managedLlmStore.svelte';
	import type { DockerEngine } from '$lib/types/managedLlm';
	import {
		HardDrive, Plus, RefreshCw, MoreVertical, CircleCheck, CircleX,
		Server, Zap, ShieldCheck, Loader2, ChevronDown, ChevronRight, Trash2, Pencil, Crown,
	} from '@lucide/svelte';
	import EngineFormDialog from './EngineFormDialog.svelte';
	import { showConfirm } from '$lib/stores/confirmDialog.svelte';

	let dialogOpen = $state(false);
	let dialogMode = $state<'create' | 'edit'>('create');
	let dialogEngine = $state<DockerEngine | null>(null);
	let expanded = $state<Set<number>>(new Set());

	onMount(() => {
		// Register the SignalR → store bridge once so the engineCapacity /
		// probe lifecycle events actually move state. Safe to call multiple
		// times — store guards internally. The scraper hub connection
		// itself is bootstrapped by the admin layout.
		managedLlmStore.registerEventHandlers();

		void Promise.all([
			managedLlmStore.loadDockerEngines(),
			managedLlmStore.loadEngineCapacities(),
			managedLlmStore.loadInstances(),
		]).then(() => {
			// Auto-expand reachable engines so the admin sees GPU bars without
			// extra clicks on the common case (one engine, local socket).
			const next = new Set<number>();
			for (const e of managedLlmStore.dockerEngines) {
				if (e.isReachable) next.add(e.id);
			}
			expanded = next;
		});
	});

	function toggle(id: number) {
		const next = new Set(expanded);
		if (next.has(id)) next.delete(id);
		else next.add(id);
		expanded = next;
	}

	function openCreate() {
		dialogMode = 'create';
		dialogEngine = null;
		dialogOpen = true;
	}

	function openEdit(engine: DockerEngine) {
		dialogMode = 'edit';
		dialogEngine = engine;
		dialogOpen = true;
	}

	async function handleSaved() {
		await Promise.all([
			managedLlmStore.loadDockerEngines(),
			managedLlmStore.loadEngineCapacities(),
		]);
	}

	async function probeEngine(engine: DockerEngine) {
		await managedLlmStore.probeEngine(engine.id);
	}

	async function remove(engine: DockerEngine) {
		const ok = await showConfirm({
			title: `Delete engine '${engine.name}'?`,
			message: 'Any instances pinned to it must be moved first.',
			confirmLabel: 'Delete',
			variant: 'destructive'
		});
		if (!ok) return;
		await managedLlmStore.deleteEngine(engine.id);
	}

	async function setDefault(engine: DockerEngine) {
		if (engine.isDefault) return;
		await managedLlmStore.updateEngine(engine.id, { isDefault: true });
		await managedLlmStore.loadDockerEngines();
	}

	async function refresh() {
		await Promise.all([
			managedLlmStore.loadDockerEngines(),
			managedLlmStore.loadEngineCapacities(),
			managedLlmStore.loadInstances(),
		]);
	}

	// Color for a stacked allocation segment. Deterministic per instance id
	// so the same instance gets the same color every time the snapshot
	// refreshes — mental-model continuity for the admin.
	const PALETTE = [
		'bg-cyan-500', 'bg-emerald-500', 'bg-amber-500',
		'bg-fuchsia-500', 'bg-sky-500', 'bg-lime-500',
		'bg-rose-500', 'bg-indigo-500', 'bg-orange-500',
	];
	function segColor(instanceId: number): string {
		return PALETTE[Math.abs(instanceId) % PALETTE.length];
	}

	function fmtGb(mb: number): string {
		if (!mb || mb <= 0) return '0';
		return (mb / 1024).toFixed(mb >= 10240 ? 0 : 1);
	}

	function relTime(iso: string | null): string {
		if (!iso) return 'never';
		const diff = Date.now() - new Date(iso).getTime();
		if (diff < 0) return 'just now';
		if (diff < 60_000) return `${Math.floor(diff / 1000)}s ago`;
		if (diff < 3_600_000) return `${Math.floor(diff / 60_000)}m ago`;
		if (diff < 86_400_000) return `${Math.floor(diff / 3_600_000)}h ago`;
		return new Date(iso).toLocaleDateString();
	}
</script>

<Card>
	<CardHeader>
		<div class="flex items-start justify-between gap-4">
			<div>
				<CardTitle class="flex items-center gap-2">
					<HardDrive class="h-5 w-5" /> Infrastructure
				</CardTitle>
				<CardDescription>
					Docker engines that host managed llama-server instances. Expand a row to see
					per-GPU capacity and live allocations. Remote engines use mutual TLS —
					allocations update in real time as instances start and stop.
				</CardDescription>
			</div>
			<div class="flex gap-2">
				<Button variant="outline" size="sm" onclick={refresh}>
					<RefreshCw class="h-4 w-4 mr-1" /> Refresh
				</Button>
				<Button size="sm" onclick={openCreate}>
					<Plus class="h-4 w-4 mr-1" /> Add engine
				</Button>
			</div>
		</div>
	</CardHeader>

	<CardContent>
		{#if managedLlmStore.dockerEngines.length === 0}
			<div class="text-sm text-muted-foreground py-10 text-center">
				No engines configured. The local Docker socket is seeded on first boot; add a
				remote engine to schedule instances onto LAN GPU hosts.
			</div>
		{:else}
			<div class="space-y-3">
				{#each managedLlmStore.dockerEngines as engine (engine.id)}
					{@const open = expanded.has(engine.id)}
					{@const cap = managedLlmStore.engineCapacities[engine.id]}
					{@const probe = managedLlmStore.probeState[engine.id]}
					{@const probing = probe?.status === 'running'}
					{@const isRemote = engine.uri.startsWith('tcp://')}
					{@const gpus = cap?.gpus ?? []}

					<div class="border rounded-lg">
						<button type="button" class="w-full flex items-start justify-between gap-4 p-3 text-left"
							onclick={() => toggle(engine.id)}>
							<div class="min-w-0 flex-1">
								<div class="flex items-center gap-2 flex-wrap">
									{#if open}
										<ChevronDown class="h-4 w-4 text-muted-foreground flex-shrink-0" />
									{:else}
										<ChevronRight class="h-4 w-4 text-muted-foreground flex-shrink-0" />
									{/if}
									<Server class="h-4 w-4 text-muted-foreground flex-shrink-0" />
									<span class="font-medium">{engine.name}</span>
									{#if engine.isDefault}
										<Badge class="bg-primary/20 text-primary border border-primary/40">Default</Badge>
									{/if}
									{#if probing}
										<Badge class="bg-amber-500/20 text-amber-200 border border-amber-500/40">
											<Loader2 class="h-3 w-3 mr-1 animate-spin" />
											Probing{probe?.stage ? ` · ${probe.stage}` : '…'}
										</Badge>
									{:else if engine.isReachable}
										<Badge class="bg-emerald-500/20 text-emerald-200 border border-emerald-500/40">
											<CircleCheck class="h-3 w-3 mr-1" /> Reachable
										</Badge>
									{:else if engine.lastChecked}
										<Badge variant="destructive"><CircleX class="h-3 w-3 mr-1" /> Offline</Badge>
									{:else}
										<Badge variant="outline">Not probed</Badge>
									{/if}
									{#if isRemote && engine.hasTlsClientCert}
										<Badge variant="secondary" class="text-xs">
											<ShieldCheck class="h-3 w-3 mr-1" /> mTLS
										</Badge>
									{/if}
									{#if gpus.length > 0}
										<Badge class="bg-amber-500/20 text-amber-200 border border-amber-500/40">
											<Zap class="h-3 w-3 mr-1" /> {gpus.length} GPU{gpus.length === 1 ? '' : 's'}
										</Badge>
									{/if}
								</div>
								<div class="text-xs font-mono text-muted-foreground mt-1 ml-6 truncate">
									{engine.uri}
								</div>
								<div class="text-xs text-muted-foreground mt-0.5 ml-6">
									Last probed {relTime(engine.lastChecked)}
								</div>
								{#if engine.lastError}
									<div class="text-xs text-destructive mt-1 ml-6">{engine.lastError}</div>
								{/if}
							</div>

							<div role="none" onclick={(ev) => ev.stopPropagation()} onkeydown={(ev) => ev.stopPropagation()}>
								<DropdownMenu>
									<DropdownMenuTrigger>
										<Button size="sm" variant="ghost" class="h-8 w-8 p-0" aria-label="Engine actions">
											<MoreVertical class="h-4 w-4" />
										</Button>
									</DropdownMenuTrigger>
									<DropdownMenuContent align="end">
										<DropdownMenuItem onclick={() => probeEngine(engine)} disabled={probing}>
											<RefreshCw class="h-4 w-4 mr-2" /> {probing ? 'Probing…' : 'Probe now'}
										</DropdownMenuItem>
										<DropdownMenuItem onclick={() => openEdit(engine)}>
											<Pencil class="h-4 w-4 mr-2" /> Edit
										</DropdownMenuItem>
										{#if !engine.isDefault}
											<DropdownMenuItem onclick={() => setDefault(engine)}>
												<Crown class="h-4 w-4 mr-2" /> Make default
											</DropdownMenuItem>
										{/if}
										{#if !engine.isDefault}
											<DropdownMenuSeparator />
											<DropdownMenuItem onclick={() => remove(engine)} class="text-destructive">
												<Trash2 class="h-4 w-4 mr-2" /> Delete
											</DropdownMenuItem>
										{/if}
									</DropdownMenuContent>
								</DropdownMenu>
							</div>
						</button>

						{#if open}
							<div class="border-t px-3 py-3 space-y-3">
								{#if gpus.length === 0}
									<div class="text-sm text-muted-foreground flex items-center gap-2 py-4">
										{#if probing}
											<Loader2 class="h-4 w-4 animate-spin" />
											Probing — stage: {probe?.stage ?? 'connect'}
										{:else if !engine.isReachable}
											<CircleX class="h-4 w-4 text-destructive" />
											Engine unreachable. Use "Probe now" once the daemon is up.
										{:else}
											<CircleX class="h-4 w-4" /> No NVIDIA devices detected.
										{/if}
										<Button class="ml-auto" size="sm" variant="outline" onclick={() => probeEngine(engine)}
											disabled={probing}>
											{#if probing}
												<Loader2 class="h-4 w-4 mr-1 animate-spin" /> Probing…
											{:else}
												<Zap class="h-4 w-4 mr-1" /> Probe now
											{/if}
										</Button>
									</div>
								{:else}
									{#each gpus as gpu (gpu.ref)}
										{@const total = gpu.totalMemoryMB}
										{@const reserved = gpu.reservedMemoryMB}
										{@const pct = total > 0 ? Math.min(100, (reserved / total) * 100) : 0}
										<div class="space-y-1">
											<div class="flex items-center justify-between text-sm">
												<div class="flex items-center gap-2 min-w-0">
													<span class="font-mono text-xs w-10 flex-shrink-0 text-muted-foreground">
														#{gpu.ref}
													</span>
													<span class="truncate">{gpu.name}</span>
												</div>
												<span class="text-xs text-muted-foreground whitespace-nowrap flex-shrink-0 ml-4">
													{fmtGb(reserved)} / {fmtGb(total)} GB
													<span class="mx-1">·</span>
													{pct.toFixed(0)}%
												</span>
											</div>

											<!-- Stacked bar — one coloured segment per owning instance -->
											<div class="h-2 bg-muted rounded overflow-hidden flex">
												{#if gpu.allocations.length === 0}
													<div class="h-full w-full bg-transparent"></div>
												{:else}
													{#each gpu.allocations as alloc (alloc.managedInstanceId)}
														{@const segPct = total > 0 ? (alloc.reservedMemoryMB / total) * 100 : 0}
														<div
															class="h-full {segColor(alloc.managedInstanceId)} transition-all"
															style:width="{segPct}%"
															title="{alloc.instanceName} · {fmtGb(alloc.reservedMemoryMB)} GB"
														></div>
													{/each}
												{/if}
											</div>

											{#if gpu.allocations.length > 0}
												<div class="flex flex-wrap gap-1 mt-1">
													{#each gpu.allocations as alloc (alloc.managedInstanceId)}
														<span class="inline-flex items-center gap-1.5 text-[11px] rounded-full bg-muted/60 pl-1 pr-2 py-0.5">
															<span class="h-2 w-2 rounded-full {segColor(alloc.managedInstanceId)}"></span>
															{alloc.instanceName}
															<span class="text-muted-foreground">· {fmtGb(alloc.reservedMemoryMB)} GB</span>
														</span>
													{/each}
												</div>
											{/if}
										</div>
									{/each}
								{/if}
							</div>
						{/if}
					</div>
				{/each}
			</div>
		{/if}
	</CardContent>
</Card>

<EngineFormDialog bind:open={dialogOpen} mode={dialogMode} engine={dialogEngine} onSaved={handleSaved} />
