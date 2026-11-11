<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Dialog, DialogContent, DialogHeader, DialogTitle } from '$lib/components/ui/dialog';
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import { AlertTriangle } from '@lucide/svelte';
	import type { User } from '$lib/types/user';
	import type { BulkAction } from './BulkActionsBar.svelte';

	type Props = {
		open: boolean;
		pendingBulkAction: BulkAction | null;
		selectedCount: number;
		users: User[];
		selectedUserIds: Set<string>;
		onCancel: () => void;
		onConfirm: () => void;
	};

	let {
		open = $bindable(),
		pendingBulkAction,
		selectedCount,
		users,
		selectedUserIds,
		onCancel,
		onConfirm
	}: Props = $props();

	function getBulkActionLabel(action: string | null): string {
		switch (action) {
			case 'delete':
				return 'Delete';
			case 'enable':
				return 'Enable';
			case 'disable':
				return 'Disable';
			case 'lock':
				return 'Lock';
			case 'unlock':
				return 'Unlock';
			default:
				return 'Action';
		}
	}
</script>

<Dialog bind:open>
	<DialogContent class="sm:max-w-lg">
		<DialogHeader>
			<DialogTitle>Confirm Bulk {getBulkActionLabel(pendingBulkAction)}</DialogTitle>
		</DialogHeader>
		<div class="space-y-4">
			<Alert variant={pendingBulkAction === 'delete' ? 'destructive' : 'default'}>
				<AlertTriangle class="h-4 w-4" />
				<AlertDescription>
					{#if pendingBulkAction === 'delete'}
						You are about to permanently delete {selectedCount} user(s). This action cannot be undone.
					{:else if pendingBulkAction === 'enable'}
						You are about to enable {selectedCount} user account(s).
					{:else if pendingBulkAction === 'disable'}
						You are about to disable {selectedCount} user account(s). They will not be able to log in.
					{:else if pendingBulkAction === 'lock'}
						You are about to lock {selectedCount} user account(s). They will be prevented from logging in.
					{:else if pendingBulkAction === 'unlock'}
						You are about to unlock {selectedCount} user account(s).
					{/if}
				</AlertDescription>
			</Alert>

			<div class="max-h-48 overflow-y-auto border rounded-md p-2">
				<p class="text-sm font-medium mb-2">Selected users:</p>
				<ul class="text-sm space-y-1">
					{#each users.filter((u) => selectedUserIds.has(u.id)) as user}
						<li class="flex items-center gap-2">
							<span>{user.firstName} {user.lastName}</span>
							<span class="text-gray-500">({user.email})</span>
						</li>
					{/each}
				</ul>
			</div>

			<div class="flex justify-end gap-2">
				<Button variant="outline" onclick={onCancel}>Cancel</Button>
				<Button variant={pendingBulkAction === 'delete' ? 'destructive' : 'default'} onclick={onConfirm}>
					{getBulkActionLabel(pendingBulkAction)}
					{selectedCount} User(s)
				</Button>
			</div>
		</div>
	</DialogContent>
</Dialog>
