<script lang="ts">
	import { Dialog, DialogContent, DialogHeader, DialogTitle } from '$lib/components/ui/dialog';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { formatDateTime } from '$lib/utils/dateUtils';
	import type { LoginHistoryEntryDto } from '$lib/services/apiService';
	import type { User } from '$lib/types/user';

	type Props = {
		open: boolean;
		user: User | null;
		entries: LoginHistoryEntryDto[];
		loading: boolean;
		error: string | null;
	};

	let { open = $bindable(), user, entries, loading, error }: Props = $props();
</script>

<Dialog bind:open>
	<DialogContent class="sm:max-w-2xl">
		<DialogHeader>
			<DialogTitle>
				Login history{user ? ` — ${user.email}` : ''}
			</DialogTitle>
		</DialogHeader>
		<div class="max-h-[60vh] overflow-y-auto" data-testid="login-history-list">
			{#if loading}
				<div class="py-8 text-center text-sm text-gray-500">Loading…</div>
			{:else if error}
				<div class="py-8 text-center text-sm text-red-600">{error}</div>
			{:else if entries.length === 0}
				<div class="py-8 text-center text-sm text-gray-500">No login events recorded.</div>
			{:else}
				<table class="w-full text-sm">
					<thead class="bg-gray-50 dark:bg-gray-800">
						<tr>
							<th class="text-left p-2 font-medium">When</th>
							<th class="text-left p-2 font-medium">Event</th>
							<th class="text-left p-2 font-medium">IP</th>
							<th class="text-left p-2 font-medium">User Agent</th>
							<th class="text-left p-2 font-medium">Result</th>
						</tr>
					</thead>
					<tbody>
						{#each entries as entry, i (i)}
							<tr class="border-b border-gray-100 dark:border-gray-700 align-top">
								<td class="p-2 whitespace-nowrap">{formatDateTime(entry.timestamp)}</td>
								<td class="p-2">{entry.location || 'Login'}</td>
								<td class="p-2 font-mono text-xs">{entry.ipAddress || '—'}</td>
								<td class="p-2 text-xs text-gray-600 dark:text-gray-400 break-all max-w-xs">
									{entry.userAgent || '—'}
								</td>
								<td class="p-2">
									{#if entry.isSuccessful}
										<Badge class="bg-green-100 text-green-800 dark:bg-green-900 dark:text-green-200">Success</Badge>
									{:else}
										<Badge class="bg-red-100 text-red-800 dark:bg-red-900 dark:text-red-200">Failed</Badge>
									{/if}
								</td>
							</tr>
						{/each}
					</tbody>
				</table>
			{/if}
		</div>
	</DialogContent>
</Dialog>
