<script lang="ts">
	import { onMount } from 'svelte';
	import { RefreshCw, RotateCcw, Save, Sliders } from '@lucide/svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError,
		AdminConfirm
	} from '$lib/components/admin/shell';
	import {
		getScrapingBehavior,
		resetScrapingBehavior,
		updateScrapingBehavior,
		type ScrapingBehaviorConfiguration,
		type UpdateScrapingBehaviorRequest
	} from '$lib/services/scrapingBehaviorService';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('ScrapingBehaviorPage');

	type FormState = Omit<ScrapingBehaviorConfiguration, 'id' | 'createdAt' | 'updatedAt'>;

	let config = $state<ScrapingBehaviorConfiguration | null>(null);
	let form = $state<FormState | null>(null);
	let loading = $state(true);
	let loadError = $state<string | null>(null);
	let saving = $state(false);
	let resetting = $state(false);
	let resetConfirmOpen = $state(false);
	let fieldErrors = $state<Partial<Record<keyof FormState, string>>>({});

	function toForm(c: ScrapingBehaviorConfiguration): FormState {
		const { id: _id, createdAt: _ca, updatedAt: _ua, ...rest } = c;
		return { ...rest };
	}

	async function load() {
		loading = true;
		loadError = null;
		try {
			const fresh = await getScrapingBehavior();
			config = fresh;
			form = toForm(fresh);
			fieldErrors = {};
		} catch (err) {
			loadError = err instanceof Error ? err.message : 'Failed to load configuration';
			log.error('load scraping behavior failed', { err });
		} finally {
			loading = false;
		}
	}

	onMount(load);

	const dirty = $derived.by(() => {
		if (!config || !form) return false;
		const base = toForm(config);
		return (Object.keys(base) as (keyof FormState)[]).some((k) => base[k] !== form![k]);
	});

	function validate(): boolean {
		if (!form) return false;
		const errors: Partial<Record<keyof FormState, string>> = {};

		// Every numeric field must be a non-negative integer; many have stricter
		// upper bounds — but the bare minimum is "must be >= 0 and finite".
		const numericKeys: (keyof FormState)[] = [
			'defaultPageTimeoutMs',
			'boatDataPageTimeoutMs',
			'discoveryPageTimeoutMs',
			'listingPageTimeoutMs',
			'shortPageTimeoutMs',
			'minRequestDelayMs',
			'maxRequestDelayMs',
			'pageNavigationDelayMs',
			'shortDelayMs',
			'discoveryDelayMs',
			'templateMaxPages',
			'templateMinDelayMs',
			'templateMaxDelayMs',
			'sessionRotationInterval',
			'defaultRequestsPerMinute',
			'defaultItemsPerMinute',
			'defaultScrapeTimeSeconds',
			'minValidYear',
			'maxValidLength',
			'qualityFlagMissingFieldCount',
			'qualityFlagMinScore',
			'maxConcurrentImageDownloads',
			'maxImageSizeBytes'
		];
		for (const k of numericKeys) {
			const v = form[k];
			if (typeof v !== 'number' || Number.isNaN(v) || v < 0) {
				errors[k] = 'Must be a non-negative number';
			}
		}

		// Delay min/max ordering.
		if (form.minRequestDelayMs > form.maxRequestDelayMs) {
			errors.maxRequestDelayMs = 'Must be ≥ min request delay';
		}
		if (form.templateMinDelayMs > form.templateMaxDelayMs) {
			errors.templateMaxDelayMs = 'Must be ≥ template min delay';
		}
		if (form.qualityFlagMinScore > 100) {
			errors.qualityFlagMinScore = 'Must be ≤ 100';
		}
		if (form.minValidYear < 1800 || form.minValidYear > 2100) {
			errors.minValidYear = 'Must be between 1800 and 2100';
		}

		fieldErrors = errors;
		return Object.keys(errors).length === 0;
	}

	async function onSave() {
		if (!form || !validate()) {
			toastStore.error('Validation failed', 'Fix the highlighted fields and try again.');
			return;
		}
		saving = true;
		try {
			const payload: UpdateScrapingBehaviorRequest = { ...form };
			const fresh = await updateScrapingBehavior(payload);
			config = fresh;
			form = toForm(fresh);
			fieldErrors = {};
			toastStore.success('Saved', 'Scraping behavior updated. Python config reload triggered.');
		} catch (err) {
			toastStore.error('Save failed', err instanceof Error ? err.message : 'Save failed');
			log.error('save failed', { err });
		} finally {
			saving = false;
		}
	}

	function onDiscard() {
		if (!config) return;
		form = toForm(config);
		fieldErrors = {};
	}

	async function onReset() {
		resetting = true;
		try {
			const fresh = await resetScrapingBehavior();
			config = fresh;
			form = toForm(fresh);
			fieldErrors = {};
			toastStore.success('Defaults restored', 'Scraping behavior reverted to system defaults.');
		} catch (err) {
			toastStore.error('Reset failed', err instanceof Error ? err.message : 'Reset failed');
		} finally {
			resetting = false;
			resetConfirmOpen = false;
		}
	}

	function numField(key: keyof FormState, value: string) {
		if (!form) return;
		const n = value === '' ? NaN : Number(value);
		(form as Record<keyof FormState, unknown>)[key] = n;
	}

	type GroupedKey = { key: keyof FormState; label: string; hint?: string };
	const groups: { title: string; description: string; fields: GroupedKey[] }[] = [
		{
			title: 'Page timeouts (ms)',
			description: 'Per-context page load timeouts. BoatData is intentionally the highest because boat detail pages defer-load galleries.',
			fields: [
				{ key: 'defaultPageTimeoutMs', label: 'Default' },
				{ key: 'boatDataPageTimeoutMs', label: 'Boat data' },
				{ key: 'discoveryPageTimeoutMs', label: 'Discovery' },
				{ key: 'listingPageTimeoutMs', label: 'Listing' },
				{ key: 'shortPageTimeoutMs', label: 'Short' }
			]
		},
		{
			title: 'Request delays (ms)',
			description: 'Throttle inserted between consecutive requests. Min/max randomized; min must be ≤ max.',
			fields: [
				{ key: 'minRequestDelayMs', label: 'Min request delay' },
				{ key: 'maxRequestDelayMs', label: 'Max request delay' },
				{ key: 'pageNavigationDelayMs', label: 'Page navigation' },
				{ key: 'shortDelayMs', label: 'Short delay' },
				{ key: 'discoveryDelayMs', label: 'Discovery delay' }
			]
		},
		{
			title: 'Template generation',
			description: 'Bounds on the one-shot template-learning runs that produce extraction templates.',
			fields: [
				{ key: 'templateMaxPages', label: 'Max pages' },
				{ key: 'templateMinDelayMs', label: 'Min delay (ms)' },
				{ key: 'templateMaxDelayMs', label: 'Max delay (ms)' },
				{ key: 'sessionRotationInterval', label: 'Session rotation interval (pages)' }
			]
		},
		{
			title: 'Performance defaults',
			description: 'Used for new-scraper profile estimation until real-run telemetry overrides them.',
			fields: [
				{ key: 'defaultRequestsPerMinute', label: 'Requests / min' },
				{ key: 'defaultItemsPerMinute', label: 'Items / min' },
				{ key: 'defaultScrapeTimeSeconds', label: 'Avg scrape time (s)' }
			]
		},
		{
			title: 'Data validation',
			description: 'Hard guards on extracted boat data. Listings outside these are flagged for review.',
			fields: [
				{ key: 'minValidYear', label: 'Min valid year' },
				{ key: 'maxValidLength', label: 'Max valid length (ft)' },
				{ key: 'qualityFlagMissingFieldCount', label: 'Quality flag missing-field count' },
				{ key: 'qualityFlagMinScore', label: 'Quality flag min score (0–100)' }
			]
		},
		{
			title: 'Image handling',
			description: 'Per-listing image pipeline limits — caps concurrency on the download fan-out and rejects oversized blobs.',
			fields: [
				{ key: 'maxConcurrentImageDownloads', label: 'Max concurrent downloads' },
				{ key: 'maxImageSizeBytes', label: 'Max image size (bytes)' }
			]
		}
	];
</script>

<svelte:head>
	<title>Scraping behavior — Admin</title>
</svelte:head>

<AdminPage
	title="Scraping behavior"
	description="Page timeouts, request throttling, template-generation bounds, and image-pipeline limits. Saves trigger a Python ConfigLoader hot-reload so the live workers pick up new values without restart."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Scraper config' },
		{ label: 'Scraping behavior' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={load}
			disabled={loading || saving || resetting}
			data-testid="behavior-reload"
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Reload
		</button>
	{/snippet}

	{#if loading}
		<AdminLoading label="Loading configuration…" />
	{:else if loadError}
		<AdminError title="Couldn't load configuration" message={loadError} onRetry={load} />
	{:else if form && config}
		<div class="flex flex-col gap-6" data-testid="scraping-behavior-page">
			{#each groups as group (group.title)}
				<AdminSection title={group.title} description={group.description}>
					<div class="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
						{#each group.fields as field (field.key)}
							{@const v = form?.[field.key]}
							{@const err = fieldErrors[field.key]}
							<div>
								<label
									class="block text-xs uppercase tracking-wide text-cyan-300/70"
									for={`sb-${String(field.key)}`}
								>
									{field.label}
								</label>
								<input
									id={`sb-${String(field.key)}`}
									type="number"
									min="0"
									step="1"
									value={typeof v === 'number' && Number.isFinite(v) ? v : ''}
									oninput={(e) =>
										numField(field.key, (e.currentTarget as HTMLInputElement).value)}
									class="mt-1 w-full rounded-md border bg-slate-900/60 px-3 py-2 font-mono text-sm text-cyan-50 focus:outline-none {err
										? 'border-rose-400/50 focus:border-rose-400'
										: 'border-cyan-400/20 focus:border-cyan-400/60'}"
									data-testid={`sb-input-${String(field.key)}`}
								/>
								{#if err}
									<p
										class="mt-1 text-xs text-rose-300"
										data-testid={`sb-error-${String(field.key)}`}
									>
										{err}
									</p>
								{/if}
							</div>
						{/each}
					</div>
				</AdminSection>
			{/each}

			<div
				class="sticky bottom-0 -mx-4 flex items-center justify-between gap-3 border-t border-cyan-400/15 bg-slate-950/95 px-4 py-3 backdrop-blur sm:-mx-6 sm:px-6"
				data-testid="scraping-behavior-savebar"
			>
				<div class="flex items-center gap-2 text-xs text-cyan-300/70">
					<Sliders class="h-4 w-4" />
					{#if dirty}
						<span class="text-amber-200">Unsaved changes</span>
					{:else if config.updatedAt}
						<span>Last saved {new Date(config.updatedAt).toLocaleString()}</span>
					{:else}
						<span>Up to date</span>
					{/if}
				</div>
				<div class="flex items-center gap-2">
					<button
						type="button"
						class="inline-flex items-center gap-2 rounded-md border border-rose-400/30 bg-rose-400/10 px-3 py-1.5 text-sm text-rose-100 hover:bg-rose-400/20 disabled:opacity-50"
						onclick={() => (resetConfirmOpen = true)}
						disabled={saving || resetting}
						data-testid="behavior-reset-button"
					>
						<RotateCcw class="h-4 w-4" />
						Reset to defaults
					</button>
					<button
						type="button"
						class="inline-flex items-center gap-2 rounded-md border border-cyan-400/20 bg-slate-900/40 px-3 py-1.5 text-sm text-cyan-200 hover:text-cyan-100 disabled:opacity-50"
						onclick={onDiscard}
						disabled={!dirty || saving || resetting}
						data-testid="behavior-discard-button"
					>
						Discard
					</button>
					<button
						type="button"
						class="inline-flex items-center gap-2 rounded-md border border-emerald-400/40 bg-emerald-500/20 px-3 py-1.5 text-sm font-medium text-emerald-100 hover:bg-emerald-500/30 disabled:opacity-40"
						onclick={onSave}
						disabled={!dirty || saving || resetting}
						data-testid="behavior-save-button"
					>
						<Save class="h-4 w-4" />
						{saving ? 'Saving…' : 'Save'}
					</button>
				</div>
			</div>
		</div>
	{/if}
</AdminPage>

<AdminConfirm
	bind:open={resetConfirmOpen}
	title="Reset scraping behavior?"
	description="Every value returns to its compiled-in default. Current values are overwritten and Python services hot-reload."
	confirmLabel={resetting ? 'Resetting…' : 'Reset to defaults'}
	destructive
	onConfirm={onReset}
/>
