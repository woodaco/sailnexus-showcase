<script lang="ts">
	import { Card, CardContent } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Progress } from '$lib/components/ui/progress';
	import { UserCheck, UserX, Lock, Unlock, Trash2, Users } from '@lucide/svelte';

	export type BulkAction = 'delete' | 'enable' | 'disable' | 'lock' | 'unlock';

	type Props = {
		selectedCount: number;
		bulkActionInProgress: boolean;
		bulkProgress: number;
		onClearSelection: () => void;
		onInitiate: (action: BulkAction) => void;
	};

	let { selectedCount, bulkActionInProgress, bulkProgress, onClearSelection, onInitiate }: Props = $props();
</script>

<Card class="mb-4 border-blue-500 dark:border-blue-400" data-testid="bulk-actions-bar">
	<CardContent class="py-3">
		<div class="flex items-center justify-between">
			<div class="flex items-center gap-2">
				<Badge variant="outline" class="text-blue-600 dark:text-blue-400">
					<Users class="h-3 w-3 mr-1" />
					{selectedCount} selected
				</Badge>
				<Button variant="ghost" size="sm" onclick={onClearSelection}>Clear Selection</Button>
			</div>
			<div class="flex items-center gap-2">
				<Button variant="outline" size="sm" onclick={() => onInitiate('enable')} disabled={bulkActionInProgress}>
					<UserCheck class="h-4 w-4 mr-1" /> Enable All
				</Button>
				<Button variant="outline" size="sm" onclick={() => onInitiate('disable')} disabled={bulkActionInProgress}>
					<UserX class="h-4 w-4 mr-1" /> Disable All
				</Button>
				<Button variant="outline" size="sm" onclick={() => onInitiate('lock')} disabled={bulkActionInProgress}>
					<Lock class="h-4 w-4 mr-1" /> Lock All
				</Button>
				<Button variant="outline" size="sm" onclick={() => onInitiate('unlock')} disabled={bulkActionInProgress}>
					<Unlock class="h-4 w-4 mr-1" /> Unlock All
				</Button>
				<Button variant="destructive" size="sm" onclick={() => onInitiate('delete')} disabled={bulkActionInProgress}>
					<Trash2 class="h-4 w-4 mr-1" /> Delete All
				</Button>
			</div>
		</div>
		{#if bulkActionInProgress}
			<div class="mt-3" data-testid="bulk-progress">
				<Progress value={bulkProgress} class="h-2" />
				<p class="text-xs text-gray-500 mt-1">Processing... {bulkProgress}%</p>
			</div>
		{/if}
	</CardContent>
</Card>
