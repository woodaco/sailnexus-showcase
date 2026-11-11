<script lang="ts">
	import { onMount } from 'svelte';
	import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { showConfirm } from '$lib/stores/confirmDialog.svelte';
	import ConfigurationTab, { type LocalConfig } from '../sections/ConfigurationTab.svelte';

	let saving = $state(false);

	// Local form state. Null until the store hydrates from the backend —
	// renders "Loading…" rather than flashing fake defaults that snap to
	// real values a moment later.
	let config = $state<LocalConfig | null>(null);

	function syncLocal() {
		const c = adaptiveLearningStore.configuration;
		// Treat completely-empty config as "still loading" so we don't
		// briefly paint defaults before the real values land.
		if (!c || Object.keys(c).length === 0) {
			config = null;
			return;
		}
		config = {
			adaptationStrategy: c.adaptationStrategy ?? 'balanced',
				learningRate: c.learningRate ?? 0.1,
			confidenceThreshold: c.confidenceThreshold ?? 0.7,
			maxRulesPerScraper: c.maxRulesPerScraper ?? 50,
			autoOptimization: c.autoOptimization ?? true,
			optimizationFrequency: c.optimizationFrequency ?? 'weekly',
			performanceThreshold: c.performanceThreshold ?? 0.6,
				feedbackIncorporation: c.feedbackIncorporation ?? true,
				experimentalFeatures: c.experimentalFeatures ?? false
		};
	}

	// Re-sync whenever the store's configuration changes (after the
	// initial load from +layout.svelte or after a reset).
	$effect(() => {
		// Read the store inside the effect so Svelte tracks it.
		void adaptiveLearningStore.configuration;
		syncLocal();
	});

	onMount(syncLocal);

	async function handleSave() {
		if (!config) return;
		try {
			saving = true;
			await adaptiveLearningStore.updateConfiguration(config);
		} catch {
			// Store already shows error notification.
		} finally {
			saving = false;
		}
	}

	async function handleReset() {
		// Real reset: POST /learning/configuration/reset, then mirror the
		// returned defaults into the local form so the inputs reflect what
		// the backend just wrote. No "click Save to apply" half-measure.
		const confirmed = await showConfirm({
			title: 'Reset configuration?',
			message:
				'This will overwrite the current configuration in the database with built-in defaults.',
			confirmLabel: 'Reset',
			variant: 'destructive'
		});
		if (!confirmed) return;

		try {
			saving = true;
			await adaptiveLearningStore.resetConfiguration();
			syncLocal();
			notifications.add({
				type: 'success',
				title: 'Configuration Reset',
				message: 'Adaptive learning configuration restored to defaults.',
				duration: 3000
			});
		} catch {
			// Store already shows error notification.
		} finally {
			saving = false;
		}
	}
</script>

{#if config}
	<ConfigurationTab
		{config}
		{saving}
		onChange={(next) => (config = next)}
		onSave={handleSave}
		onReset={handleReset}
	/>
{:else}
	<p class="loading" data-testid="config-loading">Loading configuration…</p>
{/if}

<style>
	.loading { padding: 2rem; color: #6b7280; font-style: italic; }
</style>
