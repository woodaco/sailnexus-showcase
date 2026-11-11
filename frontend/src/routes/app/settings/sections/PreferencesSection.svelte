<script lang="ts">
	import Card from '$lib/components/ui/Card.svelte';
	import Toggle from '$lib/components/ui/Toggle.svelte';
	import ThemeSelector from '$lib/components/settings/ThemeSelector.svelte';

	type Preferences = {
		currency: 'USD' | 'EUR' | 'GBP';
		lengthUnit: 'feet' | 'meters';
		theme: 'light' | 'dark' | 'auto';
		defaultSearchRadius: number;
		resultsPerPage: number;
		showPriceHistory: boolean;
		autoSaveSearches: boolean;
	};

	type Props = {
		preferences: Preferences;
		currencies: { value: string; label: string }[];
		onThemeChange: (theme: 'light' | 'dark' | 'auto') => void;
	};

	let { preferences = $bindable(), currencies, onThemeChange }: Props = $props();
</script>

<div data-testid="preferences-section">
	<Card>
		<h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-6">Display Preferences</h2>

		<div class="space-y-6">
			<div
				class="form-group w-full focus-within:ring-2 focus-within:ring-primary/20 transition-all duration-200 rounded-lg"
			>
				<label
					for="currency-select"
					class="form-label transition-all duration-200 ease-out text-ocean-600 dark:text-ocean-400"
				>
					Currency
				</label>
				<select
					id="currency-select"
					bind:value={preferences.currency}
					class="input w-full"
					data-testid="currency-select"
				>
					{#each currencies as curr}
						<option value={curr.value}>{curr.label}</option>
					{/each}
				</select>
			</div>

			<div
				class="form-group w-full focus-within:ring-2 focus-within:ring-primary/20 transition-all duration-200 rounded-lg"
			>
				<label
					for="length-unit-select"
					class="form-label transition-all duration-200 ease-out text-ocean-600 dark:text-ocean-400"
				>
					Length Unit
				</label>
				<select
					id="length-unit-select"
					bind:value={preferences.lengthUnit}
					class="input w-full"
					data-testid="length-unit-select"
				>
					<option value="feet">Feet (ft)</option>
					<option value="meters">Meters (m)</option>
				</select>
			</div>

			<ThemeSelector bind:value={preferences.theme} onchange={onThemeChange} />

			<div class="space-y-4">
				<Toggle
					label="Show Price History"
					description="Display historical price data on boat listings"
					bind:checked={preferences.showPriceHistory}
					data-testid="toggle-price-history"
				/>

				<Toggle
					label="Auto-save Searches"
					description="Automatically save your search criteria"
					bind:checked={preferences.autoSaveSearches}
					data-testid="toggle-auto-save"
				/>
			</div>
		</div>
	</Card>
</div>
