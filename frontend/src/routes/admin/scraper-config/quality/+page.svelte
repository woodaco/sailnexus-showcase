<script lang="ts">
	import { onMount } from 'svelte';
	import { RefreshCw, Save, RotateCcw, ShieldAlert } from '@lucide/svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError,
		AdminConfirm
	} from '$lib/components/admin/shell';
	import {
		getQualityThresholds,
		updateQualityThresholds,
		resetQualityThresholds,
		type QualityThresholdsConfiguration,
		type UpdateQualityThresholdsRequest
	} from '$lib/services/qualityThresholdsService';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('QualityThresholdsPage');

	type FormState = Omit<QualityThresholdsConfiguration, 'id' | 'createdAt' | 'updatedAt'>;

	let config = $state<QualityThresholdsConfiguration | null>(null);
	let form = $state<FormState | null>(null);
	let loadError = $state<string | null>(null);
	let loading = $state(true);
	let saving = $state(false);
	let resetting = $state(false);
	let resetConfirmOpen = $state(false);

	// Inline validation errors keyed by form field.
	let fieldErrors = $state<Partial<Record<keyof FormState, string>>>({});

	async function load() {
		loading = true;
		loadError = null;
		try {
			const fresh = await getQualityThresholds();
			config = fresh;
			form = toForm(fresh);
			fieldErrors = {};
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Failed to load quality thresholds';
			loadError = msg;
			log.error('load quality thresholds failed', { err });
		} finally {
			loading = false;
		}
	}

	function toForm(c: QualityThresholdsConfiguration): FormState {
		const { id: _id, createdAt: _ca, updatedAt: _ua, ...rest } = c;
		return { ...rest };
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

		// Ranges that must be 0..1 inclusive.
		const probabilities: (keyof FormState)[] = [
			'minConfidenceScore',
			'confidenceValidityThreshold',
			'successRateThreshold',
			'fieldSuccessRateThreshold',
			'extractionAutoApprovalThreshold',
			'extractionReviewThreshold',
			'extractionRejectionThreshold'
		];
		for (const k of probabilities) {
			const v = form[k] as number;
			if (Number.isNaN(v) || v < 0 || v > 1) {
				errors[k] = 'Must be between 0 and 1';
			}
		}

		// Quality scores expected positive percentage-like values (0–100).
		const scores: (keyof FormState)[] = [
			'sailboatQualityThreshold',
			'generalQualityThreshold',
			'boatListingThreshold',
			'yachtListingThreshold'
		];
		for (const k of scores) {
			const v = form[k] as number;
			if (Number.isNaN(v) || v < 0 || v > 100) {
				errors[k] = 'Must be between 0 and 100';
			}
		}

		// Extraction tiers must be ordered: rejection < review < auto-approval.
		if (
			!Number.isNaN(form.extractionRejectionThreshold) &&
			!Number.isNaN(form.extractionReviewThreshold) &&
			form.extractionRejectionThreshold >= form.extractionReviewThreshold
		) {
			errors.extractionReviewThreshold = 'Must be greater than rejection threshold';
		}
		if (
			!Number.isNaN(form.extractionReviewThreshold) &&
			!Number.isNaN(form.extractionAutoApprovalThreshold) &&
			form.extractionReviewThreshold >= form.extractionAutoApprovalThreshold
		) {
			errors.extractionAutoApprovalThreshold = 'Must be greater than review threshold';
		}

		// Year range.
		if (form.minimumYear >= form.maximumYear) {
			errors.maximumYear = 'Must be greater than minimum year';
		}
		// Price range.
		if (form.minPrice < 0) errors.minPrice = 'Cannot be negative';
		if (form.maxPrice <= form.minPrice) errors.maxPrice = 'Must be greater than min price';
		// Length range.
		if (form.minLength <= 0) errors.minLength = 'Must be positive';
		if (form.maxLength <= form.minLength) errors.maxLength = 'Must be greater than min length';

		// RequiredFields must be valid JSON array.
		try {
			const parsed = JSON.parse(form.requiredFields);
			if (!Array.isArray(parsed) || !parsed.every((x) => typeof x === 'string')) {
				errors.requiredFields = 'Must be a JSON array of strings';
			}
		} catch {
			errors.requiredFields = 'Must be valid JSON';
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
			const payload: UpdateQualityThresholdsRequest = { ...form };
			const fresh = await updateQualityThresholds(payload);
			config = fresh;
			form = toForm(fresh);
			fieldErrors = {};
			toastStore.success('Saved', 'Quality thresholds updated.');
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Save failed';
			toastStore.error('Save failed', msg);
			log.error('save quality thresholds failed', { err });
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
			const fresh = await resetQualityThresholds();
			config = fresh;
			form = toForm(fresh);
			fieldErrors = {};
			toastStore.success('Defaults restored', 'All thresholds reverted to system defaults.');
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Reset failed';
			toastStore.error('Reset failed', msg);
			log.error('reset quality thresholds failed', { err });
		} finally {
			resetting = false;
			resetConfirmOpen = false;
		}
	}

	function numField(key: keyof FormState, value: string) {
		if (!form) return;
		const n = value === '' ? NaN : Number(value);
		// Decimals come back as number too; storing NaN here is fine — validate
		// will surface the error before save.
		(form as Record<keyof FormState, unknown>)[key] = n;
	}
</script>

<svelte:head>
	<title>Quality thresholds — Admin</title>
</svelte:head>

<AdminPage
	title="Quality thresholds"
	description="Tune the score / confidence / range gates that govern which extracted listings get auto-approved, queued for review, or rejected outright."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Scraper config' },
		{ label: 'Quality thresholds' }
	]}
>
	{#snippet actions()}
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			onclick={load}
			disabled={loading || saving || resetting}
			data-testid="quality-reload"
		>
			<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			Reload
		</button>
	{/snippet}

	{#if loading}
		<AdminLoading label="Loading thresholds…" />
	{:else if loadError}
		<AdminError title="Couldn't load thresholds" message={loadError} onRetry={load} />
	{:else if form && config}
		<div class="flex flex-col gap-6" data-testid="quality-thresholds-page">
			<AdminSection
				title="Quality scores (0–100)"
				description="Listings below these scores are flagged as low quality and held back from public surfaces."
			>
				<div class="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
					{#each [
						{ key: 'sailboatQualityThreshold' as const, label: 'Sailboat' },
						{ key: 'generalQualityThreshold' as const, label: 'General' },
						{ key: 'boatListingThreshold' as const, label: 'Boat listing' },
						{ key: 'yachtListingThreshold' as const, label: 'Yacht listing' }
					] as { key, label } (key)}
						{@render numericField(key, label, 0, 100, 0.5)}
					{/each}
				</div>
			</AdminSection>

			<AdminSection
				title="Confidence & success rates (0.0 – 1.0)"
				description="Per-field confidence and overall success-rate gates. Scraper auto-disables when sustained below these."
			>
				<div class="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
					{#each [
						{ key: 'minConfidenceScore' as const, label: 'Min confidence' },
						{ key: 'confidenceValidityThreshold' as const, label: 'Confidence validity' },
						{ key: 'successRateThreshold' as const, label: 'Success rate' },
						{ key: 'fieldSuccessRateThreshold' as const, label: 'Field success rate' }
					] as { key, label } (key)}
						{@render numericField(key, label, 0, 1, 0.01)}
					{/each}
				</div>
			</AdminSection>

			<AdminSection
				title="Extraction review tiers (0.0 – 1.0)"
				description="Auto-approval > review > rejection. Reordered tiers refuse to save."
			>
				<div class="grid grid-cols-1 gap-4 sm:grid-cols-3">
					{#each [
						{ key: 'extractionRejectionThreshold' as const, label: 'Reject below' },
						{ key: 'extractionReviewThreshold' as const, label: 'Review below' },
						{ key: 'extractionAutoApprovalThreshold' as const, label: 'Auto-approve at' }
					] as { key, label } (key)}
						{@render numericField(key, label, 0, 1, 0.01)}
					{/each}
				</div>
			</AdminSection>

			<AdminSection
				title="Year, price, and length ranges"
				description="Hard guards. Anything outside these bounds is rejected before reaching the queue."
			>
				<div class="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-3">
					{@render numericField('minimumYear', 'Minimum year', 1800, 2100, 1)}
					{@render numericField('maximumYear', 'Maximum year', 1800, 2100, 1)}
					{@render numericField('minPrice', 'Min price (USD)', 0, 1_000_000_000, 1)}
					{@render numericField('maxPrice', 'Max price (USD)', 0, 1_000_000_000, 1)}
					{@render numericField('minLength', 'Min length (ft)', 0, 1000, 0.1)}
					{@render numericField('maxLength', 'Max length (ft)', 0, 1000, 0.1)}
				</div>
			</AdminSection>

			<AdminSection
				title="Required fields"
				description="JSON array of field names that must be present for an extraction to be valid."
			>
				<label class="block text-xs uppercase tracking-wide text-cyan-300/70" for="required-fields">
					RequiredFields (JSON)
				</label>
				<textarea
					id="required-fields"
					rows="3"
					bind:value={form.requiredFields}
					class="mt-1 w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-2 font-mono text-sm text-cyan-50 focus:border-cyan-400/60 focus:outline-none"
					data-testid="required-fields-input"
				></textarea>
				{#if fieldErrors.requiredFields}
					<p class="mt-1 text-xs text-rose-300" data-testid="required-fields-error">
						{fieldErrors.requiredFields}
					</p>
				{/if}
			</AdminSection>

			<div
				class="sticky bottom-0 -mx-4 flex items-center justify-between gap-3 border-t border-cyan-400/15 bg-slate-950/95 px-4 py-3 backdrop-blur sm:-mx-6 sm:px-6"
				data-testid="quality-thresholds-savebar"
			>
				<div class="flex items-center gap-2 text-xs text-cyan-300/70">
					<ShieldAlert class="h-4 w-4" />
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
						data-testid="quality-reset-button"
					>
						<RotateCcw class="h-4 w-4" />
						Reset to defaults
					</button>
					<button
						type="button"
						class="inline-flex items-center gap-2 rounded-md border border-cyan-400/20 bg-slate-900/40 px-3 py-1.5 text-sm text-cyan-200 hover:text-cyan-100 disabled:opacity-50"
						onclick={onDiscard}
						disabled={!dirty || saving || resetting}
						data-testid="quality-discard-button"
					>
						Discard
					</button>
					<button
						type="button"
						class="inline-flex items-center gap-2 rounded-md border border-emerald-400/40 bg-emerald-500/20 px-3 py-1.5 text-sm font-medium text-emerald-100 hover:bg-emerald-500/30 disabled:opacity-40"
						onclick={onSave}
						disabled={!dirty || saving || resetting}
						data-testid="quality-save-button"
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
	title="Reset quality thresholds?"
	description="Every threshold returns to its compiled-in default. Current values are overwritten."
	confirmLabel={resetting ? 'Resetting…' : 'Reset to defaults'}
	destructive
	onConfirm={onReset}
/>

{#snippet numericField(key: keyof FormState, label: string, min: number, max: number, step: number)}
	{@const v = form?.[key] as number | undefined}
	{@const err = fieldErrors[key]}
	<div>
		<label class="block text-xs uppercase tracking-wide text-cyan-300/70" for={`qt-${String(key)}`}>
			{label}
		</label>
		<input
			id={`qt-${String(key)}`}
			type="number"
			{min}
			{max}
			{step}
			value={Number.isFinite(v as number) ? v : ''}
			oninput={(e) => numField(key, (e.currentTarget as HTMLInputElement).value)}
			class="mt-1 w-full rounded-md border bg-slate-900/60 px-3 py-2 font-mono text-sm text-cyan-50 focus:outline-none {err
				? 'border-rose-400/50 focus:border-rose-400'
				: 'border-cyan-400/20 focus:border-cyan-400/60'}"
			data-testid={`qt-input-${String(key)}`}
		/>
		{#if err}
			<p class="mt-1 text-xs text-rose-300" data-testid={`qt-error-${String(key)}`}>{err}</p>
		{/if}
	</div>
{/snippet}
