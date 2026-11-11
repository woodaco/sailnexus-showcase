<script lang="ts">
	import { fade } from 'svelte/transition';
	import { CheckCheck, XCircle, X, Sailboat } from '@lucide/svelte';
	import * as Tabs from '$lib/components/ui/tabs';
	import * as Button from '$lib/components/ui/button';

	interface Props {
		typeTab: 'listings' | 'boats';
		extractedListingsCount: number;
		extractedBoatsCount: number;
		listingsHasSelected: boolean;
		listingsSelectedCount: number;
		boatsHasSelected: boolean;
		boatsSelectedCount: number;
		onTypeTabChange: (tab: string) => void;
		onListingsBulkApprove: () => void;
		onListingsBulkReject: () => void;
		onListingsClearSelection: () => void;
		onBoatsBulkApprove: () => void;
		onBoatsBulkReject: () => void;
		onBoatsClearSelection: () => void;
	}

	let {
		typeTab,
		extractedListingsCount,
		extractedBoatsCount,
		listingsHasSelected,
		listingsSelectedCount,
		boatsHasSelected,
		boatsSelectedCount,
		onTypeTabChange,
		onListingsBulkApprove,
		onListingsBulkReject,
		onListingsClearSelection,
		onBoatsBulkApprove,
		onBoatsBulkReject,
		onBoatsClearSelection
	}: Props = $props();
</script>

<div class="cyber-card p-4">
	<div class="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4">
		<Tabs.Root value={typeTab} onValueChange={onTypeTabChange} class="w-full lg:w-auto">
			<Tabs.List class="bg-gray-100 dark:bg-slate-800/50 border border-gray-200 dark:border-cyan-400/20">
				<Tabs.Trigger value="listings" class="data-[state=active]:bg-cyan-500/20 data-[state=active]:text-cyan-300 flex items-center gap-2">
					<Sailboat class="w-4 h-4" />
					Listings
					{#if extractedListingsCount > 0}
						<span class="ml-1 px-1.5 py-0.5 text-xs bg-purple-500 text-white rounded-full">{extractedListingsCount}</span>
					{/if}
				</Tabs.Trigger>
				<Tabs.Trigger value="boats" class="data-[state=active]:bg-cyan-500/20 data-[state=active]:text-cyan-300 flex items-center gap-2">
					<Sailboat class="w-4 h-4" />
					Boats
					{#if extractedBoatsCount > 0}
						<span class="ml-1 px-1.5 py-0.5 text-xs bg-orange-500 text-white rounded-full">{extractedBoatsCount}</span>
					{/if}
				</Tabs.Trigger>
			</Tabs.List>
		</Tabs.Root>

		{#if typeTab === 'listings' && listingsHasSelected}
			<div class="flex items-center gap-3" transition:fade={{ duration: 150 }}>
				<span class="text-sm text-cyan-300/70">{listingsSelectedCount} selected</span>
				<Button.Root size="sm" class="bg-green-600 hover:bg-green-700" onclick={onListingsBulkApprove}>
					<CheckCheck class="w-4 h-4 mr-2" />
					Approve All
				</Button.Root>
				<Button.Root size="sm" variant="destructive" onclick={onListingsBulkReject}>
					<XCircle class="w-4 h-4 mr-2" />
					Reject All
				</Button.Root>
				<Button.Root size="sm" variant="ghost" onclick={onListingsClearSelection} class="text-cyan-300/70">
					<X class="w-4 h-4" />
				</Button.Root>
			</div>
		{/if}

		{#if typeTab === 'boats' && boatsHasSelected}
			<div class="flex items-center gap-3" transition:fade={{ duration: 150 }}>
				<span class="text-sm text-cyan-300/70">{boatsSelectedCount} selected</span>
				<Button.Root size="sm" class="bg-green-600 hover:bg-green-700" onclick={onBoatsBulkApprove}>
					<CheckCheck class="w-4 h-4 mr-2" />
					Approve All
				</Button.Root>
				<Button.Root size="sm" variant="destructive" onclick={onBoatsBulkReject}>
					<XCircle class="w-4 h-4 mr-2" />
					Reject All
				</Button.Root>
				<Button.Root size="sm" variant="ghost" onclick={onBoatsClearSelection} class="text-cyan-300/70">
					<X class="w-4 h-4" />
				</Button.Root>
			</div>
		{/if}
	</div>
</div>
