<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { ChevronDown, ChevronUp, RefreshCw, Save } from '@lucide/svelte';

	interface Props {
		totalRouteCount: number;
		hasAnyChanges: boolean;
		saving: string | null;
		showDetails: boolean;
		onSaveAll: () => void;
		onToggleDetails: () => void;
	}

	let {
		totalRouteCount,
		hasAnyChanges,
		saving,
		showDetails,
		onSaveAll,
		onToggleDetails
	}: Props = $props();
</script>

<div class="flex items-center justify-between flex-wrap gap-2">
	<div class="flex items-center gap-2">
		{#if totalRouteCount > 0}
			<Badge variant="outline" class="text-xs">
				{totalRouteCount} route{totalRouteCount !== 1 ? 's' : ''} configured
			</Badge>
		{:else}
			<Badge variant="outline" class="text-xs text-muted-foreground">
				No routing configured — add servers and providers to each model type
			</Badge>
		{/if}
		{#if hasAnyChanges}
			<Badge variant="default" class="text-xs bg-amber-500/15 text-amber-700 dark:text-amber-300 border-amber-500/30">
				Unsaved changes
			</Badge>
		{/if}
	</div>
	<div class="flex items-center gap-2">
		{#if hasAnyChanges}
			<Button size="sm" onclick={onSaveAll} disabled={saving !== null} class="h-7 text-xs">
				{#if saving}
					<RefreshCw class="h-3 w-3 mr-1 animate-spin" />
					Saving...
				{:else}
					<Save class="h-3 w-3 mr-1" />
					Save All
				{/if}
			</Button>
		{/if}
		<button
			type="button"
			class="flex items-center gap-1 text-xs text-muted-foreground hover:text-foreground transition-colors px-2 py-1 rounded-md hover:bg-muted/50"
			onclick={onToggleDetails}
		>
			{showDetails ? 'Less' : 'Details'}
			{#if showDetails}
				<ChevronUp class="h-3.5 w-3.5" />
			{:else}
				<ChevronDown class="h-3.5 w-3.5" />
			{/if}
		</button>
	</div>
</div>
