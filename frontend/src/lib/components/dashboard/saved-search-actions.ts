/**
 * Saved-search action helpers for the dashboard coordinator.
 *
 * Pure logic: given the api service + notifications + a small mutator
 * for the local saved-searches list, these helpers run/edit/share/duplicate/
 * delete/format saved searches. The coordinator wires them up with its own
 * `$state` setters via the `update` callback.
 */
import { goto } from '$app/navigation';
import { apiService, type SavedSearchDto } from '$lib/services/apiService';
import { notifications } from '$lib/stores/toastStore.svelte';
import { logger } from '$lib/utils/logger';
import {
	listingRequestToUrlParams,
	boatModelCriteriaToUrlParams,
	parseListingSearchCriteria,
	parseModelSearchCriteria
} from '$lib/utils/savedSearchConversion';

export interface SavedSearchListMutator {
	get: () => SavedSearchDto[];
	set: (next: SavedSearchDto[]) => void;
}

export async function runSavedSearch(
	searchId: number,
	list: SavedSearchListMutator
): Promise<void> {
	const search = list.get().find((s) => s.id === searchId);

	const params =
		search?.searchType === 'models'
			? boatModelCriteriaToUrlParams(parseModelSearchCriteria(search?.searchCriteria))
			: listingRequestToUrlParams(parseListingSearchCriteria(search?.searchCriteria));
	params.set('searchId', String(searchId));

	try {
		// Fire-and-forget — navigate regardless of run-record success.
		apiService.runSavedSearch(searchId).catch((err) => {
			logger.error('Failed to record saved search run:', err);
		});

		notifications.add({
			type: 'info',
			title: 'Running Search',
			message: 'Navigating to search results...'
		});

		const basePath = search?.searchType === 'models' ? '/app/boats' : '/app/boat-listings';
		goto(`${basePath}?${params.toString()}`);
	} catch (error) {
		logger.error('Failed to run saved search:', error);
		notifications.add({
			type: 'error',
			title: 'Search Failed',
			message: 'An error occurred while running the search'
		});
	}
}

export async function deleteSavedSearch(
	searchId: number,
	searchName: string,
	list: SavedSearchListMutator
): Promise<boolean> {
	try {
		const result = await apiService.deleteSavedSearch(searchId);
		if (result.success) {
			list.set(list.get().filter((s) => s.id !== searchId));
			notifications.add({
				type: 'success',
				title: 'Search Deleted',
				message: `"${searchName}" has been deleted`,
				duration: 10000
			});
			return true;
		}
		notifications.add({
			type: 'error',
			title: 'Delete Failed',
			message: result.error || 'Failed to delete saved search'
		});
		return false;
	} catch (error) {
		logger.error('Failed to delete saved search:', error);
		notifications.add({
			type: 'error',
			title: 'Delete Failed',
			message: 'An error occurred while deleting the search'
		});
		return false;
	}
}

export async function duplicateSavedSearch(
	search: SavedSearchDto,
	list: SavedSearchListMutator
): Promise<SavedSearchDto | null> {
	try {
		const isModels = search.searchType === 'models';
		const request = {
			name: search.name + ' (Copy)',
			searchCriteria: isModels ? undefined : parseListingSearchCriteria(search.searchCriteria),
			boatModelCriteria: isModels ? parseModelSearchCriteria(search.searchCriteria) : undefined,
			notificationEnabled: search.alertEnabled ?? false,
			alertFrequency: search.alertFrequency || 24,
			searchType: search.searchType || 'listings'
		};
		const response = await apiService.createSavedSearch(request);
		if (response.success && response.data) {
			const created = response.data as SavedSearchDto;
			list.set([...list.get(), created]);
			notifications.add({
				type: 'success',
				title: 'Search Duplicated',
				message: `"${search.name}" has been duplicated`,
				duration: 10000
			});
			return created;
		}
		notifications.add({
			type: 'error',
			title: 'Duplicate Failed',
			message: response.error || 'Failed to duplicate saved search'
		});
		return null;
	} catch (error) {
		logger.error('Failed to duplicate saved search:', error);
		notifications.add({
			type: 'error',
			title: 'Duplicate Failed',
			message: 'An error occurred while duplicating the search'
		});
		return null;
	}
}

export function buildShareUrl(search: SavedSearchDto): string {
	const params =
		search.searchType === 'models'
			? boatModelCriteriaToUrlParams(parseModelSearchCriteria(search.searchCriteria))
			: listingRequestToUrlParams(parseListingSearchCriteria(search.searchCriteria));
	const basePath = search.searchType === 'models' ? '/app/boats' : '/app/boat-listings';
	return `${window.location.origin}${basePath}?${params.toString()}`;
}

export async function copyShareUrl(url: string): Promise<void> {
	try {
		await navigator.clipboard.writeText(url);
	} catch (err) {
		logger.debug('clipboard.writeText unavailable, using execCommand fallback', { error: String(err) });
		const textArea = document.createElement('textarea');
		textArea.value = url;
		document.body.appendChild(textArea);
		textArea.select();
		document.execCommand('copy');
		document.body.removeChild(textArea);
	}
	notifications.add({
		type: 'success',
		title: 'Link Copied',
		message: 'Search link has been copied to your clipboard'
	});
}

export function formatSearchCriteria(
	rawCriteria: Record<string, unknown> | object
): { label: string; value: string }[] {
	if (!rawCriteria) return [];
	const criteria = rawCriteria as Record<string, unknown>;
	const formatted: { label: string; value: string }[] = [];

	if (criteria.query) formatted.push({ label: 'Search', value: String(criteria.query) });
	if (criteria.make || (criteria.makes as string[] | undefined)?.length) {
		formatted.push({
			label: 'Make',
			value:
				(criteria.makes as string[] | undefined)?.join(', ') || String(criteria.make)
		});
	}
	if (criteria.model) formatted.push({ label: 'Model', value: String(criteria.model) });
	if (criteria.minPrice || criteria.maxPrice) {
		const min = criteria.minPrice ? `$${Number(criteria.minPrice).toLocaleString()}` : '$0';
		const max = criteria.maxPrice ? `$${Number(criteria.maxPrice).toLocaleString()}` : 'Any';
		formatted.push({ label: 'Price', value: `${min} - ${max}` });
	}
	if (criteria.minLength || criteria.maxLength) {
		const min = criteria.minLength ? `${criteria.minLength}'` : "0'";
		const max = criteria.maxLength ? `${criteria.maxLength}'` : 'Any';
		formatted.push({ label: 'Length', value: `${min} - ${max}` });
	}
	if (criteria.minYear || criteria.maxYear) {
		const min = criteria.minYear || 'Any';
		const max = criteria.maxYear || 'Any';
		formatted.push({ label: 'Year', value: `${min} - ${max}` });
	}
	if (criteria.location) formatted.push({ label: 'Location', value: String(criteria.location) });
	if (criteria.bluewaterOnly) formatted.push({ label: 'Bluewater', value: 'Yes' });

	return formatted;
}
