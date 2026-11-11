<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle, CardDescription } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import { Camera, FileSearch, Play, Square, Trash2, FileText, Loader2 } from '@lucide/svelte';

	interface Props {
		isRunning: boolean;
		actionInProgress: string | null;
		hasSubprocessOutput: boolean;
		onCapture: () => void;
		onExtract: () => void;
		onFullRun: () => void;
		onCancel: () => void;
		onClearSeedData: () => void;
		onViewLogs: () => void;
	}
	let {
		isRunning,
		actionInProgress,
		hasSubprocessOutput,
		onCapture,
		onExtract,
		onFullRun,
		onCancel,
		onClearSeedData,
		onViewLogs
	}: Props = $props();
</script>

<Card>
	<CardHeader class="pb-3">
		<CardTitle class="text-sm font-medium">Pipeline Controls</CardTitle>
		<CardDescription>Trigger pipeline operations or view diagnostic logs</CardDescription>
	</CardHeader>
	<CardContent>
		<div class="flex flex-wrap gap-2">
			<Button size="sm" onclick={onCapture} disabled={isRunning || actionInProgress !== null}>
				{#if actionInProgress === 'capture'}
					<Loader2 class="h-4 w-4 mr-2 animate-spin" />
				{:else}
					<Camera class="h-4 w-4 mr-2" />
				{/if}
				Capture HTML
			</Button>

			<Button size="sm" onclick={onExtract} disabled={isRunning || actionInProgress !== null}>
				{#if actionInProgress === 'extract'}
					<Loader2 class="h-4 w-4 mr-2 animate-spin" />
				{:else}
					<FileSearch class="h-4 w-4 mr-2" />
				{/if}
				Extract Data
			</Button>

			<Button size="sm" onclick={onFullRun} disabled={isRunning || actionInProgress !== null}>
				{#if actionInProgress === 'run'}
					<Loader2 class="h-4 w-4 mr-2 animate-spin" />
				{:else}
					<Play class="h-4 w-4 mr-2" />
				{/if}
				Full Run
			</Button>

			<div class="w-px h-8 bg-border self-center"></div>

			<Button size="sm" variant="destructive" onclick={onCancel} disabled={!isRunning || actionInProgress === 'cancel'}>
				{#if actionInProgress === 'cancel'}
					<Loader2 class="h-4 w-4 mr-2 animate-spin" />
				{:else}
					<Square class="h-4 w-4 mr-2" />
				{/if}
				Stop
			</Button>

			<Button size="sm" variant="outline" onclick={onClearSeedData} disabled={isRunning || actionInProgress !== null}>
				{#if actionInProgress === 'clear'}
					<Loader2 class="h-4 w-4 mr-2 animate-spin" />
				{:else}
					<Trash2 class="h-4 w-4 mr-2" />
				{/if}
				Clear Seed Data
			</Button>

			<div class="w-px h-8 bg-border self-center"></div>

			<Button size="sm" variant="ghost" onclick={onViewLogs} disabled={!hasSubprocessOutput}>
				<FileText class="h-4 w-4 mr-2" />
				View Logs
			</Button>
		</div>
	</CardContent>
</Card>
