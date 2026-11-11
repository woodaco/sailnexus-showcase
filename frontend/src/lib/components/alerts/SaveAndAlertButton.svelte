<script lang="ts">
	import { Bookmark, Bell, X, Loader2 } from '@lucide/svelte';
	import * as Button from '$lib/components/ui/button';
	import { apiService, AlertSubscriptionKind } from '$lib/services/apiService';
	import type { CreateSavedSearchRequest } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import type { BoatFilters, BoatModelSearchCriteria } from '$lib/types/boat';

	const log = logger.scoped('SaveAndAlertButton');

	interface Props {
		searchFilters: BoatFilters;
		onSaved?: (savedSearchId: number) => void;
	}

	let { searchFilters, onSaved }: Props = $props();

	let showPopover = $state(false);
	let saving = $state(false);
	let searchName = $state('');
	let frequency = $state<'immediate' | 'daily' | 'weekly'>('daily');
	let popoverEl = $state<HTMLDivElement | null>(null);

	// Auto-generate a readable name from the current filters
	let autoName = $derived(generateName(searchFilters));

	function generateName(filters: BoatFilters): string {
		const parts: string[] = [];

		// Make(s)
		if (filters.make && filters.make.length > 0) {
			if (filters.make.length === 1) {
				parts.push(filters.make[0]);
			} else if (filters.make.length <= 2) {
				parts.push(filters.make.join(' & '));
			} else {
				parts.push(`${filters.make[0]} +${filters.make.length - 1} more`);
			}
		}

		// Model
		if (filters.model) {
			parts.push(filters.model);
		}

		// Category
		if (filters.category && filters.category.length > 0) {
			parts.push(filters.category[0]);
		}

		// Length range (only if meaningfully constrained)
		if (filters.lengthRange) {
			const [minLen, maxLen] = filters.lengthRange;
			if (minLen > 20 && maxLen < 200) {
				parts.push(`${minLen}-${maxLen}ft`);
			} else if (minLen > 20) {
				parts.push(`${minLen}ft+`);
			} else if (maxLen < 200) {
				parts.push(`under ${maxLen}ft`);
			}
		}

		// Year range (only if meaningfully constrained)
		if (filters.yearRange) {
			const [minYear, maxYear] = filters.yearRange;
			const currentYear = new Date().getFullYear();
			if (minYear > 1970 && maxYear < currentYear) {
				parts.push(`${minYear}-${maxYear}`);
			} else if (minYear > 1970) {
				parts.push(`${minYear}+`);
			} else if (maxYear < currentYear) {
				parts.push(`pre-${maxYear}`);
			}
		}

		// Blue water
		if (filters.blueWater) {
			parts.push('bluewater');
		}

		// Search query
		if (filters.search) {
			parts.push(`"${filters.search}"`);
		}

		if (parts.length === 0) {
			return 'All Boats Search';
		}

		return parts.join(' ');
	}

	// Map frequency label to numeric hours for the API
	const FREQUENCY_HOURS = {
		immediate: 1,
		daily: 24,
		weekly: 168
	} as const satisfies Record<'immediate' | 'daily' | 'weekly', number>;

	function frequencyToHours(freq: 'immediate' | 'daily' | 'weekly'): number {
		return FREQUENCY_HOURS[freq];
	}

	// Convert local BoatFilters to BoatModelSearchCriteria for the saved search API
	function filtersToModelCriteria(filters: BoatFilters): BoatModelSearchCriteria {
		const criteria: BoatModelSearchCriteria = {};

		if (filters.search) criteria.query = filters.search;
		if (filters.make && filters.make.length > 0) criteria.makes = filters.make;
		if (filters.model) criteria.model = filters.model;
		if (filters.lengthRange) {
			criteria.minLength = filters.lengthRange[0];
			criteria.maxLength = filters.lengthRange[1];
		}
		if (filters.yearRange) {
			criteria.minYear = filters.yearRange[0];
			criteria.maxYear = filters.yearRange[1];
		}
		if (filters.hullType && filters.hullType.length > 0) criteria.hullTypes = filters.hullType;
		if (filters.rigType && filters.rigType.length > 0) criteria.rigTypes = filters.rigType;
		if (filters.keelType && filters.keelType.length > 0) criteria.keelTypes = filters.keelType;
		if (filters.designer && filters.designer.length > 0) criteria.designers = filters.designer;
		if (filters.builder && filters.builder.length > 0) criteria.builders = filters.builder;
		if (filters.blueWater) criteria.blueWaterCapable = true;

		return criteria;
	}

	function openPopover() {
		// Pre-populate the name field with auto-generated name
		searchName = autoName;
		frequency = 'daily';
		showPopover = true;
	}

	function closePopover() {
		showPopover = false;
		saving = false;
	}

	function handleKeydown(event: KeyboardEvent) {
		if (event.key === 'Escape') {
			closePopover();
		}
	}

	function handleClickOutside(event: MouseEvent) {
		if (popoverEl && !popoverEl.contains(event.target as Node)) {
			closePopover();
		}
	}

	// Register and clean up click-outside listener
	$effect(() => {
		if (showPopover) {
			// Delay to avoid the opening click from immediately closing
			const timeout = setTimeout(() => {
				document.addEventListener('click', handleClickOutside, true);
			}, 10);
			return () => {
				clearTimeout(timeout);
				document.removeEventListener('click', handleClickOutside, true);
			};
		}
	});

	async function handleSave() {
		if (!searchName.trim()) {
			searchName = autoName;
		}

		saving = true;

		try {
			// Step 1: Create saved search with alerts enabled
			const savedSearchRequest: CreateSavedSearchRequest = {
				name: searchName.trim(),
				boatModelCriteria: filtersToModelCriteria(searchFilters),
				notificationEnabled: true,
				alertFrequency: frequencyToHours(frequency),
				searchType: 'models'
			};

			const savedSearchResponse = await apiService.createSavedSearch(savedSearchRequest);

			if (!savedSearchResponse.success || !savedSearchResponse.data) {
				throw new Error(savedSearchResponse.error || 'Failed to create saved search');
			}

			const savedSearchId = savedSearchResponse.data.id;

			// Step 2: Create alert subscription from the saved search
			try {
				await apiService.createAlertSubscription({
					kind: AlertSubscriptionKind.SavedSearchWatch,
					name: searchName.trim(),
					criteria: { savedSearchId }
				});
			} catch (err) {
				log.warn('Best-effort alert creation failed; saved search remains', { error: String(err) });
			}

			notifications.add({
				type: 'success',
				title: 'Search Saved with Alerts',
				message: `"${searchName.trim()}" saved. You'll get ${frequency} notifications for new matches.`,
				duration: 8000
			});

			onSaved?.(savedSearchId);
			closePopover();
		} catch (err) {
			notifications.add({
				type: 'error',
				title: 'Save Failed',
				message: err instanceof Error ? err.message : 'Could not save search. Please try again.'
			});
		} finally {
			saving = false;
		}
	}
</script>

<div class="relative inline-block">
	<!-- Main Button -->
	<Button.Root
		variant="secondary"
		size="default"
		onclick={openPopover}
		data-testid="save-and-alert-btn"
		class="bg-emerald-50 border border-emerald-200 text-emerald-700 hover:bg-emerald-100 dark:bg-emerald-900/30 dark:backdrop-blur-md dark:border-emerald-700/50 dark:text-emerald-300 dark:hover:bg-emerald-800/40 hover:scale-105 shadow-sm dark:shadow-xl transition-all duration-300 px-5 py-2.5 text-sm font-semibold"
	>
		<Bookmark class="w-4 h-4 mr-1.5" />
		<Bell class="w-3.5 h-3.5 mr-2 -ml-0.5" />
		Save & Alert
	</Button.Root>

	<!-- Popover -->
	{#if showPopover}
		<!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
		<div
			bind:this={popoverEl}
			data-testid="save-alert-popover"
			onkeydown={handleKeydown}
			role="dialog"
			tabindex="-1"
			aria-label="Save search and create alert"
			class="absolute top-full left-0 mt-2 z-50 w-80 bg-white dark:bg-slate-800 border border-slate-200 dark:border-slate-700 rounded-xl shadow-2xl dark:shadow-black/40 p-4 space-y-4"
		>
			<!-- Arrow indicator -->
			<div class="absolute -top-2 left-6 w-4 h-4 bg-white dark:bg-slate-800 border-l border-t border-slate-200 dark:border-slate-700 rotate-45"></div>

			<!-- Header -->
			<div class="flex items-center justify-between">
				<h3 class="text-sm font-semibold text-slate-900 dark:text-white flex items-center gap-2">
					<Bookmark class="w-4 h-4 text-emerald-600 dark:text-emerald-400" />
					Save & Alert
				</h3>
				<button type="button"
					onclick={closePopover}
					class="p-1 rounded-md text-slate-400 hover:text-slate-600 dark:hover:text-slate-300 hover:bg-slate-100 dark:hover:bg-slate-700 transition-colors"
					aria-label="Close popover"
				>
					<X class="w-4 h-4" />
				</button>
			</div>

			<!-- Name Input -->
			<div class="space-y-1.5">
				<label for="save-alert-name" class="text-xs font-medium text-slate-600 dark:text-slate-400">
					Search Name
				</label>
				<input
					id="save-alert-name"
					bind:value={searchName}
					placeholder={autoName}
					class="w-full px-3 py-2 text-sm rounded-lg border border-slate-200 dark:border-slate-600 bg-white dark:bg-slate-700 text-slate-900 dark:text-white placeholder:text-slate-400 dark:placeholder:text-slate-500 focus:outline-none focus:ring-2 focus:ring-emerald-500/50 focus:border-emerald-500 transition-all"
				/>
			</div>

			<!-- Frequency Selector -->
			<fieldset class="space-y-1.5">
				<legend class="text-xs font-medium text-slate-600 dark:text-slate-400">
					Alert Frequency
				</legend>
				<div class="grid grid-cols-3 gap-1.5" role="radiogroup" aria-label="Alert frequency">
					{#each [
						{ value: 'immediate' as const, label: 'Immediate' },
						{ value: 'daily' as const, label: 'Daily' },
						{ value: 'weekly' as const, label: 'Weekly' }
					] as option}
						<button type="button"
							role="radio"
							aria-checked={frequency === option.value}
							onclick={() => frequency = option.value}
							class="px-3 py-2 text-xs font-medium rounded-lg border transition-all duration-200
								{frequency === option.value
									? 'bg-emerald-50 dark:bg-emerald-900/40 border-emerald-300 dark:border-emerald-600 text-emerald-700 dark:text-emerald-300 ring-1 ring-emerald-300 dark:ring-emerald-600'
									: 'bg-white dark:bg-slate-700 border-slate-200 dark:border-slate-600 text-slate-600 dark:text-slate-400 hover:bg-slate-50 dark:hover:bg-slate-600'
								}"
						>
							{option.label}
						</button>
					{/each}
				</div>
			</fieldset>

			<!-- Save Button -->
			<Button.Root
				onclick={handleSave}
				disabled={saving}
				class="w-full bg-emerald-600 hover:bg-emerald-700 dark:bg-emerald-600 dark:hover:bg-emerald-500 text-white font-semibold text-sm py-2.5 rounded-lg transition-all duration-200 disabled:opacity-50"
			>
				{#if saving}
					<Loader2 class="w-4 h-4 mr-2 animate-spin" />
					Saving...
				{:else}
					<Bell class="w-4 h-4 mr-2" />
					Save & Create Alert
				{/if}
			</Button.Root>
		</div>
	{/if}
</div>
