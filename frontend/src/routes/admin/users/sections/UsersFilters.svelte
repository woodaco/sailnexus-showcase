<script lang="ts">
	import { Card, CardContent } from '$lib/components/ui/card';
	import { Input } from '$lib/components/ui/input';
	import * as Select from '$lib/components/ui/select';
	import { Search, UserCheck, UserX, Shield, X } from '@lucide/svelte';

	type Props = {
		searchTerm: string;
		selectedRole: string;
		selectedStatus: string;
		activeFilter: boolean | null;
		hasAlertsFilter: boolean | null;
		onClearAll: () => void;
	};

	let {
		searchTerm = $bindable(),
		selectedRole = $bindable(),
		selectedStatus = $bindable(),
		activeFilter = $bindable(),
		hasAlertsFilter = $bindable(),
		onClearAll
	}: Props = $props();
</script>

<!-- Filters -->
<Card class="mb-6">
	<CardContent class="pt-6">
		<div class="flex gap-4">
			<div class="flex-1">
				<div class="relative">
					<Search class="absolute left-3 top-1/2 transform -translate-y-1/2 h-4 w-4 text-gray-400 dark:text-gray-500" />
					<Input bind:value={searchTerm} placeholder="Search users..." data-testid="user-search" class="pl-10" />
				</div>
			</div>
			<Select.Root type="single" value={selectedRole} onValueChange={(value: string) => (selectedRole = value)}>
				<Select.Trigger class="w-48" data-testid="role-filter">
					<Select.Value placeholder="All Roles" />
				</Select.Trigger>
				<Select.Content>
					<Select.Item value="all">All Roles</Select.Item>
					<Select.Item value="SuperAdmin">Super Admin</Select.Item>
					<Select.Item value="Admin">Admin</Select.Item>
					<Select.Item value="Pro">Pro</Select.Item>
					<Select.Item value="User">User</Select.Item>
				</Select.Content>
			</Select.Root>
			<Select.Root type="single" value={selectedStatus} onValueChange={(value: string) => (selectedStatus = value)}>
				<Select.Trigger class="w-48" data-testid="status-filter">
					<Select.Value placeholder="All Statuses" />
				</Select.Trigger>
				<Select.Content>
					<Select.Item value="all">All Statuses</Select.Item>
					<Select.Item value="Active">Active</Select.Item>
					<Select.Item value="Disabled">Disabled</Select.Item>
					<Select.Item value="Pending">Pending</Select.Item>
				</Select.Content>
			</Select.Root>
		</div>
	</CardContent>
</Card>

<!-- Filter chips -->
<div class="mb-4 flex flex-wrap items-center gap-2" data-testid="filter-chips">
	<span class="text-xs text-gray-500 dark:text-gray-400">Filters:</span>
	<button
		type="button"
		class="inline-flex items-center gap-1 px-3 py-1 rounded-full border text-xs {activeFilter === true
			? 'bg-green-100 text-green-800 border-green-300 dark:bg-green-900 dark:text-green-200 dark:border-green-700'
			: 'border-gray-300 dark:border-gray-600 text-gray-600 dark:text-gray-300'}"
		onclick={() => (activeFilter = activeFilter === true ? null : true)}
		data-testid="chip-active"
	>
		<UserCheck class="h-3 w-3" /> Active
		{#if activeFilter === true}<X class="h-3 w-3 ml-1" />{/if}
	</button>
	<button
		type="button"
		class="inline-flex items-center gap-1 px-3 py-1 rounded-full border text-xs {activeFilter === false
			? 'bg-red-100 text-red-800 border-red-300 dark:bg-red-900 dark:text-red-200 dark:border-red-700'
			: 'border-gray-300 dark:border-gray-600 text-gray-600 dark:text-gray-300'}"
		onclick={() => (activeFilter = activeFilter === false ? null : false)}
		data-testid="chip-inactive"
	>
		<UserX class="h-3 w-3" /> Inactive
		{#if activeFilter === false}<X class="h-3 w-3 ml-1" />{/if}
	</button>
	<button
		type="button"
		class="inline-flex items-center gap-1 px-3 py-1 rounded-full border text-xs {hasAlertsFilter === true
			? 'bg-purple-100 text-purple-800 border-purple-300 dark:bg-purple-900 dark:text-purple-200 dark:border-purple-700'
			: 'border-gray-300 dark:border-gray-600 text-gray-600 dark:text-gray-300'}"
		onclick={() => (hasAlertsFilter = hasAlertsFilter === true ? null : true)}
		data-testid="chip-has-alerts"
	>
		<Shield class="h-3 w-3" /> Has alerts
		{#if hasAlertsFilter === true}<X class="h-3 w-3 ml-1" />{/if}
	</button>
	{#if activeFilter !== null || hasAlertsFilter !== null || selectedRole !== 'all' || selectedStatus !== 'all' || searchTerm.trim()}
		<button
			type="button"
			class="ml-auto text-xs text-blue-600 dark:text-blue-400 hover:underline"
			onclick={onClearAll}
			data-testid="clear-filters"
		>
			Clear all filters
		</button>
	{/if}
</div>
