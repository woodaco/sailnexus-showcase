<script lang="ts">
	import { onMount } from 'svelte';
	import { onPoll } from '$lib/utils/pollingManager';
	import { Card, CardContent, CardHeader, CardTitle, CardDescription } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as AlertDialog from '$lib/components/ui/alert-dialog';
	import { Cpu, Zap, Play, Square, RotateCw, Trash2, Plus, AlertTriangle, Terminal, RefreshCw } from '@lucide/svelte';
	import { managedLlmStore } from '$lib/stores/managedLlmStore.svelte';
	import type { ManagedInstance } from '$lib/types/managedLlm';
	import InstanceCreateDialog from './InstanceCreateDialog.svelte';
	import InstanceDetailDrawer from './InstanceDetailDrawer.svelte';

	let createOpen = $state(false);
	let detailOpenId = $state<number | null>(null);
	let deleteConfirmId = $state<number | null>(null);
	const deleteConfirmInstance = $derived(
		deleteConfirmId !== null ? managedLlmStore.instances.find(i => i.id === deleteConfirmId) ?? null : null
	);

	onMount(() => {
		managedLlmStore.registerEventHandlers();
		managedLlmStore.refreshAll();
		const stopList = onPoll('medium', () => managedLlmStore.loadInstances());
		// Per-spec: 5s interval for the per-row liveness badge. Cleaned up
		// on unmount via the returned teardown.
		void managedLlmStore.refreshAllInstanceHealth();
		const healthTimer = window.setInterval(() => {
			void managedLlmStore.refreshAllInstanceHealth();
		}, 5000);
		return () => {
			stopList();
			window.clearInterval(healthTimer);
		};
	});

	type HealthTone = 'green' | 'amber' | 'red' | 'gray';

	function healthTone(inst: ManagedInstance): HealthTone {
		const snap = managedLlmStore.instanceHealth[inst.id];
		// No probe yet — fall back to status alone so the dot isn't blank.
		if (!snap) {
			if (inst.status === 'Running') return 'amber';
			if (inst.status === 'Failed' || inst.status === 'Crashed') return 'red';
			return 'gray';
		}
		if (snap.healthy && inst.status === 'Running') return 'green';
		if (inst.status === 'Failed' || inst.status === 'Crashed') return 'red';
		// Status says it should be live but the probe disagrees, or the
		// instance is mid-transition (Starting/Stopping).
		return 'amber';
	}

	function healthDotClass(tone: HealthTone): string {
		switch (tone) {
			case 'green': return 'bg-emerald-500 shadow-[0_0_6px_rgba(16,185,129,0.7)]';
			case 'amber': return 'bg-amber-400 shadow-[0_0_6px_rgba(251,191,36,0.7)]';
			case 'red':   return 'bg-red-500 shadow-[0_0_6px_rgba(239,68,68,0.7)]';
			default:      return 'bg-muted-foreground/40';
		}
	}

	function healthTitle(inst: ManagedInstance): string {
		const snap = managedLlmStore.instanceHealth[inst.id];
		if (!snap) return `${inst.status} — awaiting first health probe`;
		const ageSecs = Math.max(0, Math.floor((Date.now() - new Date(snap.checkedAt).getTime()) / 1000));
		const latency = snap.latencyMs != null ? `, ${snap.latencyMs}ms` : '';
		const head = snap.healthy ? 'Healthy' : 'Unhealthy';
		const tail = snap.error ? ` — ${snap.error}` : '';
		return `${head} (${snap.status}${latency}, checked ${ageSecs}s ago)${tail}`;
	}

	function statusVariant(status: string): 'default' | 'secondary' | 'destructive' | 'outline' {
		switch (status) {
			case 'Running': return 'default';
			case 'Starting':
			case 'Stopping': return 'secondary';
			case 'Failed':
			case 'Crashed': return 'destructive';
			default: return 'outline';
		}
	}

	function formatBytes(bytes: number): string {
		if (!bytes) return '0';
		const k = 1024;
		const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
		const i = Math.floor(Math.log(bytes) / Math.log(k));
		return `${(bytes / Math.pow(k, i)).toFixed(1)} ${sizes[i]}`;
	}

	function uptime(inst: ManagedInstance): string {
		if (inst.status !== 'Running' || !inst.lastStartedAt) return '—';
		const started = new Date(inst.lastStartedAt).getTime();
		const secs = Math.floor((Date.now() - started) / 1000);
		if (secs < 60) return `${secs}s`;
		if (secs < 3600) return `${Math.floor(secs / 60)}m`;
		if (secs < 86400) return `${Math.floor(secs / 3600)}h`;
		return `${Math.floor(secs / 86400)}d`;
	}

	const instances = $derived(managedLlmStore.instances);
	const runtimeAvailable = $derived(managedLlmStore.runtimeAvailable);
	const liveStats = $derived(managedLlmStore.liveStats);
</script>

<Card>
	<CardHeader>
		<div class="flex items-start justify-between">
			<div>
				<CardTitle>Managed llama-server instances</CardTitle>
				<CardDescription>
					Spawn and supervise llama-server containers directly from the app.
					Each instance auto-registers as an LLM server for the router.
				</CardDescription>
			</div>
			<div class="flex gap-2">
				<Button variant="outline" onclick={() => managedLlmStore.refreshAll()}>Refresh</Button>
				<Button onclick={() => createOpen = true} disabled={runtimeAvailable === false}>
					<Plus class="h-4 w-4 mr-1" /> New instance
				</Button>
			</div>
		</div>
	</CardHeader>
	<CardContent>
		{#if runtimeAvailable === false}
			<div class="flex gap-3 items-start p-4 rounded-lg bg-amber-500/10 border border-amber-500/30 mb-4">
				<AlertTriangle class="h-5 w-5 text-amber-400 flex-shrink-0 mt-0.5" />
				<div class="text-sm flex-1">
					<p class="font-medium text-amber-100">Managed LLM runtime is unavailable</p>
					<p class="text-muted-foreground">
						The Docker socket is not reachable. Check that Docker is running and that
						<code>ManagedLlm.DockerSocketPath</code> in appsettings points to a valid socket
						(see <code>docs/MANAGED_LLM_SETUP.md</code>).
						External servers (BFG Ollama, cloud providers) keep working as usual.
					</p>
				</div>
				<Button size="sm" variant="ghost" onclick={() => managedLlmStore.loadAvailability()} title="Re-check">
					<RefreshCw class="h-4 w-4" />
				</Button>
			</div>
		{/if}

		{#if instances.length === 0}
			<div class="text-center py-12 text-muted-foreground">
				<Cpu class="h-12 w-12 mx-auto opacity-30 mb-3" />
				<p>No managed instances yet.</p>
				<p class="text-sm">Download a model in the Models tab, then create an instance here.</p>
			</div>
		{:else}
			<div class="overflow-x-auto">
				<table class="w-full text-sm">
					<thead>
						<tr class="border-b text-left text-muted-foreground">
							<th class="py-2 px-2 w-6" aria-label="Health"></th>
							<th class="py-2 px-2">Name</th>
							<th class="py-2 px-2">Model</th>
							<th class="py-2 px-2">Variant</th>
							<th class="py-2 px-2">Status</th>
							<th class="py-2 px-2">Port</th>
							<th class="py-2 px-2">CPU</th>
							<th class="py-2 px-2">Mem</th>
							<th class="py-2 px-2">Uptime</th>
							<th class="py-2 px-2 text-right">Actions</th>
						</tr>
					</thead>
					<tbody>
						{#each instances as inst (inst.id)}
							{@const stats = liveStats[inst.id]}
							<tr class="border-b border-border/40">
								<td class="py-2 px-2">
									<span
										class="inline-block h-2.5 w-2.5 rounded-full {healthDotClass(healthTone(inst))}"
										role="status"
										aria-label={healthTitle(inst)}
										title={healthTitle(inst)}
									></span>
								</td>
								<td class="py-2 px-2 font-medium">{inst.name}</td>
								<td class="py-2 px-2 text-muted-foreground">{inst.modelFile?.displayName ?? '—'}</td>
								<td class="py-2 px-2">
									{#if inst.variant === 'Cuda'}
										<Badge class="bg-purple-500/20 text-purple-200 border border-purple-500/40"><Zap class="h-3 w-3 mr-1" /> CUDA</Badge>
									{:else}
										<Badge variant="outline">CPU</Badge>
									{/if}
								</td>
								<td class="py-2 px-2">
									<Badge variant={statusVariant(inst.status)}>{inst.status}</Badge>
								</td>
								<td class="py-2 px-2 font-mono">{inst.hostPort}</td>
								<td class="py-2 px-2">{stats ? `${stats.cpuPercent.toFixed(1)}%` : '—'}</td>
								<td class="py-2 px-2">{stats ? formatBytes(stats.memBytes) : '—'}</td>
								<td class="py-2 px-2">{uptime(inst)}</td>
								<td class="py-2 px-2 text-right">
									<div class="inline-flex gap-1">
										<Button size="sm" variant="ghost" onclick={() => detailOpenId = inst.id} title="Details & logs">
											<Terminal class="h-4 w-4" />
										</Button>
										{#if inst.status === 'Running' || inst.status === 'Starting'}
											<Button size="sm" variant="ghost" onclick={() => managedLlmStore.restartInstance(inst.id)} title="Restart">
												<RotateCw class="h-4 w-4" />
											</Button>
											<Button size="sm" variant="ghost" onclick={() => managedLlmStore.stopInstance(inst.id)} title="Stop">
												<Square class="h-4 w-4" />
											</Button>
										{:else}
											<Button size="sm" variant="ghost" onclick={() => managedLlmStore.startInstance(inst.id)} title="Start">
												<Play class="h-4 w-4" />
											</Button>
										{/if}
										<Button size="sm" variant="ghost" onclick={() => deleteConfirmId = inst.id} title="Delete">
											<Trash2 class="h-4 w-4 text-destructive" />
										</Button>
									</div>
								</td>
							</tr>
							{#if inst.lastError && inst.status !== 'Running'}
								<tr>
									<td colspan="10" class="px-2 pb-2 text-xs text-destructive">
										Last error: {inst.lastError}
									</td>
								</tr>
							{/if}
						{/each}
					</tbody>
				</table>
			</div>
		{/if}
	</CardContent>
</Card>

{#if createOpen}
	<InstanceCreateDialog bind:open={createOpen} />
{/if}

{#if detailOpenId !== null}
	<InstanceDetailDrawer bind:instanceId={detailOpenId} />
{/if}

<AlertDialog.Root open={deleteConfirmId !== null} onOpenChange={(v) => { if (!v) deleteConfirmId = null; }}>
	<AlertDialog.Content>
		<AlertDialog.Header>
			<AlertDialog.Title>Delete managed instance?</AlertDialog.Title>
			<AlertDialog.Description>
				{#if deleteConfirmInstance}
					This will stop and remove the Docker container <code>{deleteConfirmInstance.name}</code>,
					drop its auto-created <code>LlmServer</code> row, and clear its route entries.
					The model file <code>{deleteConfirmInstance.modelFile?.displayName ?? 'unknown'}</code>
					stays on disk — delete it separately from the Models tab if you no longer need it.
				{/if}
			</AlertDialog.Description>
		</AlertDialog.Header>
		<AlertDialog.Footer>
			<AlertDialog.Cancel onclick={() => deleteConfirmId = null}>Cancel</AlertDialog.Cancel>
			<AlertDialog.Action onclick={async () => {
				if (deleteConfirmId !== null) {
					const id = deleteConfirmId;
					deleteConfirmId = null;
					await managedLlmStore.deleteInstance(id);
				}
			}}>Delete</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
