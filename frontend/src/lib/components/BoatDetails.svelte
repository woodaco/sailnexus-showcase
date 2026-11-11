<script lang="ts">
	import { goto } from '$app/navigation';
	import type { Boat } from '$lib/types/boat';
	import { formatLength } from '$lib/types/boat';
	import * as Dialog from '$lib/components/ui/dialog';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import BoatDescription from '$lib/components/boats/BoatDescription.svelte';
	import {
		Sailboat, Ruler, Calendar, Anchor, Wind, Scale,
		GitCompare, Eye
	} from '@lucide/svelte';

	interface Props {
		boat: Boat;
		showAsModal?: boolean;
		onClose: () => void;
		onCompare?: (boat: Boat) => void;
		isSelected?: boolean;
	}

	let {
		boat,
		showAsModal = true,
		onClose,
		onCompare,
		isSelected = false
	}: Props = $props();

	function viewFullDetails() {
		onClose();
		goto(`/app/boats/${boat.id}`);
	}

	const specCardClass = 'p-3 rounded-lg bg-neutral-50 dark:bg-neutral-800';
</script>

<Dialog.Root open={showAsModal} onOpenChange={(open) => { if (!open) onClose(); }}>
	<Dialog.Content class="max-w-2xl max-h-[85vh] overflow-y-auto">
		<Dialog.Header>
			<Dialog.Title class="flex items-center gap-2 text-xl">
				<Sailboat class="h-5 w-5 text-ocean-600 dark:text-ocean-400" />
				{boat.make} {boat.model}
			</Dialog.Title>
			<Dialog.Description class="text-muted-foreground">
				{boat.boatType || 'Sailboat'} {boat.hullType ? `\u2022 ${boat.hullType}` : ''}
			</Dialog.Description>
		</Dialog.Header>

		<div class="space-y-6 py-4">
			<!-- Image -->
			{#if boat.primaryImageUrl}
				<div class="relative rounded-lg overflow-hidden">
					<img
						src={boat.primaryImageUrl}
						alt="{boat.make} {boat.model}"
						class="w-full h-56 object-cover"
					/>
				</div>
			{/if}

			<!-- Key Specs Grid -->
			<div class="grid grid-cols-2 md:grid-cols-3 gap-4">
				{#if boat.lengthOverall}
					<div class={specCardClass}>
						<div class="flex items-center gap-2 mb-1">
							<Ruler class="h-4 w-4 text-neutral-500" />
							<span class="text-xs text-neutral-500 dark:text-neutral-400">Length</span>
						</div>
						<p class="font-semibold text-neutral-900 dark:text-white">{formatLength(boat.lengthOverall)}</p>
					</div>
				{/if}
				{#if boat.beam}
					<div class={specCardClass}>
						<div class="flex items-center gap-2 mb-1">
							<Scale class="h-4 w-4 text-neutral-500" />
							<span class="text-xs text-neutral-500 dark:text-neutral-400">Beam</span>
						</div>
						<p class="font-semibold text-neutral-900 dark:text-white">{formatLength(boat.beam)}</p>
					</div>
				{/if}
				{#if boat.displacement}
					<div class={specCardClass}>
						<div class="flex items-center gap-2 mb-1">
							<Anchor class="h-4 w-4 text-neutral-500" />
							<span class="text-xs text-neutral-500 dark:text-neutral-400">Displacement</span>
						</div>
						<p class="font-semibold text-neutral-900 dark:text-white">{boat.displacement.toLocaleString()} lbs</p>
					</div>
				{/if}
				{#if boat.yearIntroduced || boat.yearDiscontinued}
					<div class={specCardClass}>
						<div class="flex items-center gap-2 mb-1">
							<Calendar class="h-4 w-4 text-neutral-500" />
							<span class="text-xs text-neutral-500 dark:text-neutral-400">Production</span>
						</div>
						<p class="font-semibold text-neutral-900 dark:text-white">
							{boat.yearIntroduced || '?'} - {boat.yearDiscontinued || 'present'}
						</p>
					</div>
				{/if}
				{#if boat.rigType}
					<div class={specCardClass}>
						<div class="flex items-center gap-2 mb-1">
							<Wind class="h-4 w-4 text-neutral-500" />
							<span class="text-xs text-neutral-500 dark:text-neutral-400">Rig Type</span>
						</div>
						<p class="font-semibold text-neutral-900 dark:text-white">{boat.rigType}</p>
					</div>
				{/if}
				{#if boat.designer}
					<div class={specCardClass}>
						<div class="flex items-center gap-2 mb-1">
							<Sailboat class="h-4 w-4 text-neutral-500" />
							<span class="text-xs text-neutral-500 dark:text-neutral-400">Designer</span>
						</div>
						<p class="font-semibold text-neutral-900 dark:text-white">{boat.designer}</p>
					</div>
				{/if}
			</div>

			<!-- Description -->
			{#if boat.description}
				<div>
					<h4 class="text-sm font-medium text-neutral-700 dark:text-neutral-300 mb-2">Description</h4>
					<BoatDescription
						text={boat.description}
						class="text-sm text-neutral-600 dark:text-neutral-400 line-clamp-4"
					/>
				</div>
			{/if}

			<!-- Tags -->
			{#if boat.hullMaterial || boat.keelType}
				<div class="flex flex-wrap gap-2">
					{#if boat.hullMaterial}
						<Badge variant="secondary">{boat.hullMaterial}</Badge>
					{/if}
					{#if boat.keelType}
						<Badge variant="secondary">{boat.keelType}</Badge>
					{/if}
					{#if boat.hullType}
						<Badge variant="outline">{boat.hullType}</Badge>
					{/if}
				</div>
			{/if}
		</div>

		<!-- Actions -->
		<div class="flex items-center gap-3 pt-2 border-t border-neutral-200 dark:border-neutral-700">
			<Button variant="default" class="flex-1" onclick={viewFullDetails}>
				<Eye class="h-4 w-4 mr-2" />
				View Full Details
			</Button>
			{#if onCompare}
				<Button
					variant={isSelected ? 'secondary' : 'outline'}
					onclick={() => onCompare(boat)}
				>
					<GitCompare class="h-4 w-4 mr-2" />
					{isSelected ? 'Remove' : 'Compare'}
				</Button>
			{/if}
		</div>
	</Dialog.Content>
</Dialog.Root>
