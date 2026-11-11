<script lang="ts">
	import { onMount } from 'svelte';
	import {
		AlertTriangle,
		CheckCircle2,
		Download,
		FileWarning,
		PackageOpen,
		Upload,
		XCircle
	} from '@lucide/svelte';
	import {
		AdminPage,
		AdminSection,
		AdminLoading,
		AdminError
	} from '$lib/components/admin/shell';
	import {
		downloadConfigurationFile,
		getConfigurationSections,
		importConfiguration,
		validateConfigurationImport,
		type ConfigurationExportPayload,
		type ConfigurationImportResult,
		type ConfigurationSectionInfo
	} from '$lib/services/configurationImportExportService';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('ConfigImportExportPage');
	const VERIFY_TEXT = 'IMPORT';

	let sections = $state<ConfigurationSectionInfo[]>([]);
	let sectionsLoading = $state(true);
	let sectionsError = $state<string | null>(null);

	let selectedExportSections = $state<Set<string>>(new Set());
	let exporting = $state(false);

	let pastedJson = $state('');
	let parsedPayload = $state<ConfigurationExportPayload | null>(null);
	let parseError = $state<string | null>(null);
	let validating = $state(false);
	let validationResult = $state<ConfigurationImportResult | null>(null);

	let selectedImportSections = $state<Set<string>>(new Set());
	let confirmOpen = $state(false);
	let verifyInput = $state('');
	let verifyInputEl: HTMLInputElement | null = $state(null);
	let applying = $state(false);

	async function loadSections() {
		sectionsLoading = true;
		sectionsError = null;
		try {
			sections = await getConfigurationSections();
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Failed to load sections';
			sectionsError = msg;
			log.error('load sections failed', { err });
		} finally {
			sectionsLoading = false;
		}
	}

	onMount(loadSections);

	function toggleExportSection(name: string) {
		const next = new Set(selectedExportSections);
		if (next.has(name)) next.delete(name);
		else next.add(name);
		selectedExportSections = next;
	}

	function toggleImportSection(name: string) {
		const next = new Set(selectedImportSections);
		if (next.has(name)) next.delete(name);
		else next.add(name);
		selectedImportSections = next;
	}

	async function onDownload() {
		exporting = true;
		try {
			const list = Array.from(selectedExportSections);
			await downloadConfigurationFile(list.length > 0 ? list : undefined);
			toastStore.success(
				'Export downloaded',
				list.length > 0
					? `Wrote ${list.length} section${list.length === 1 ? '' : 's'} to disk.`
					: 'Wrote the full configuration to disk.'
			);
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Export failed';
			toastStore.error('Export failed', msg);
			log.error('export failed', { err });
		} finally {
			exporting = false;
		}
	}

	function parsePastedJson(): ConfigurationExportPayload | null {
		parseError = null;
		const text = pastedJson.trim();
		if (!text) {
			parseError = 'Paste an exported configuration JSON first.';
			return null;
		}
		try {
			const parsed = JSON.parse(text);
			if (typeof parsed !== 'object' || parsed === null || Array.isArray(parsed)) {
				parseError = 'Top-level JSON must be an object matching ConfigurationExportDto.';
				return null;
			}
			return parsed as ConfigurationExportPayload;
		} catch (err) {
			parseError = err instanceof Error ? err.message : 'Invalid JSON';
			return null;
		}
	}

	async function handleFileChosen(e: Event) {
		const input = e.target as HTMLInputElement;
		const file = input.files?.[0];
		if (!file) return;
		try {
			const text = await file.text();
			pastedJson = text;
			parsedPayload = parsePastedJson();
		} catch (err) {
			parseError = err instanceof Error ? err.message : 'Failed to read file';
		} finally {
			// Reset so the same file can be re-uploaded.
			input.value = '';
		}
	}

	async function onValidate() {
		const payload = parsePastedJson();
		parsedPayload = payload;
		if (!payload) return;
		validating = true;
		validationResult = null;
		try {
			validationResult = await validateConfigurationImport(payload);
			if (validationResult.success) {
				toastStore.success('Validation passed', 'The payload is structurally valid.');
			} else {
				toastStore.error(
					'Validation issues',
					`${validationResult.validationErrors.length} error(s) found.`
				);
			}
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Validation failed';
			toastStore.error('Validation failed', msg);
			log.error('validation failed', { err });
		} finally {
			validating = false;
		}
	}

	function openApplyConfirm() {
		if (!parsedPayload) return;
		confirmOpen = true;
		verifyInput = '';
		queueMicrotask(() => verifyInputEl?.focus());
	}

	function closeApplyConfirm() {
		confirmOpen = false;
		verifyInput = '';
	}

	function handleDialogKeydown(e: KeyboardEvent) {
		if (!confirmOpen || applying) return;
		if (e.key === 'Escape') closeApplyConfirm();
		else if (e.key === 'Enter' && verifyOk) void applyImport();
	}

	async function applyImport() {
		if (!parsedPayload || verifyInput.trim() !== VERIFY_TEXT) return;
		applying = true;
		try {
			const list = Array.from(selectedImportSections);
			const result = await importConfiguration({
				payload: parsedPayload,
				validateOnly: false,
				sectionsToImport: list.length > 0 ? list : undefined
			});
			validationResult = result;
			if (result.success) {
				toastStore.success(
					'Configuration applied',
					`${result.changedSettingsCount} setting${
						result.changedSettingsCount === 1 ? '' : 's'
					} updated across ${result.importedSections.length} section${
						result.importedSections.length === 1 ? '' : 's'
					}.`
				);
				closeApplyConfirm();
			} else {
				toastStore.error('Import failed', result.message || 'See validation errors below.');
			}
		} catch (err) {
			const msg = err instanceof Error ? err.message : 'Apply failed';
			toastStore.error('Import failed', msg);
			log.error('apply import failed', { err });
		} finally {
			applying = false;
		}
	}

	const canValidate = $derived(pastedJson.trim().length > 0 && !validating);
	const canApply = $derived(
		!!parsedPayload && !!validationResult && validationResult.success && !applying
	);
	const verifyOk = $derived(verifyInput.trim() === VERIFY_TEXT);
</script>

<svelte:head>
	<title>Configuration import / export — Admin</title>
</svelte:head>

<AdminPage
	title="Configuration import / export"
	description="Move SailNexus configuration between environments. Export everything (or just specific sections), validate a payload before applying, and import with section-level granularity."
	breadcrumbs={[
		{ label: 'Admin', href: '/admin' },
		{ label: 'Settings' },
		{ label: 'Import / export' }
	]}
>
	{#if sectionsLoading}
		<AdminLoading label="Loading sections…" />
	{:else if sectionsError}
		<AdminError title="Couldn't load sections" message={sectionsError} onRetry={loadSections} />
	{:else}
		<div class="flex flex-col gap-6" data-testid="config-import-export-page">
			<AdminSection
				title="Export"
				description="Leave every section unchecked to export the full configuration. Sensitive fields (API keys, connection strings) are always redacted server-side."
			>
				<div class="grid grid-cols-1 gap-2 sm:grid-cols-2 lg:grid-cols-3">
					{#each sections as section (section.name)}
						<label
							class="flex items-start gap-2 rounded-md border border-cyan-400/15 bg-slate-900/40 p-3 text-sm transition-colors hover:border-cyan-400/30"
						>
							<input
								type="checkbox"
								class="mt-1 accent-cyan-400"
								checked={selectedExportSections.has(section.name)}
								onchange={() => toggleExportSection(section.name)}
								data-testid={`export-section-${section.name}`}
							/>
							<span>
								<span class="block font-medium text-cyan-100">{section.name}</span>
								<span class="block text-xs text-cyan-300/70">{section.description}</span>
							</span>
						</label>
					{/each}
				</div>

				<div class="mt-4 flex items-center gap-3">
					<button
						type="button"
						class="inline-flex items-center gap-2 rounded-md border border-cyan-400/40 bg-cyan-500/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-500/20 disabled:opacity-40"
						onclick={onDownload}
						disabled={exporting}
						data-testid="export-download-button"
					>
						<Download class="h-4 w-4" />
						{exporting ? 'Exporting…' : 'Download JSON'}
					</button>
					<span class="text-xs text-cyan-300/60">
						{selectedExportSections.size > 0
							? `${selectedExportSections.size} section${selectedExportSections.size === 1 ? '' : 's'} selected`
							: 'Full export (every section)'}
					</span>
				</div>
			</AdminSection>

			<AdminSection
				title="Import"
				description="Paste an exported JSON payload (or upload a .json file). Validate before applying — server-side validation surfaces errors per field, per section."
			>
				<div class="mb-3 flex flex-wrap items-center gap-2">
					<label
						class="inline-flex cursor-pointer items-center gap-2 rounded-md border border-cyan-400/20 bg-slate-900/40 px-3 py-1.5 text-sm text-cyan-200 hover:bg-cyan-400/10"
					>
						<Upload class="h-4 w-4" />
						<span>Upload .json</span>
						<input
							type="file"
							accept="application/json,.json"
							class="hidden"
							onchange={handleFileChosen}
							data-testid="import-file-input"
						/>
					</label>
					<span class="text-xs text-cyan-300/60">
						or paste below
					</span>
				</div>
				<label class="sr-only" for="import-textarea">Configuration JSON</label>
				<textarea
					id="import-textarea"
					rows="10"
					bind:value={pastedJson}
					placeholder={'{\n  "version": "1.0",\n  "systemSettings": { ... }\n}'}
					class="w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-2 font-mono text-xs text-cyan-50 focus:border-cyan-400/60 focus:outline-none"
					data-testid="import-json-textarea"
				></textarea>
				{#if parseError}
					<p class="mt-2 flex items-center gap-1.5 text-xs text-rose-300" data-testid="import-parse-error">
						<XCircle class="h-3.5 w-3.5" /> {parseError}
					</p>
				{/if}

				<div class="mt-4 grid grid-cols-1 gap-2 sm:grid-cols-2 lg:grid-cols-3">
					{#each sections as section (section.name)}
						<label
							class="flex items-start gap-2 rounded-md border border-cyan-400/15 bg-slate-900/40 p-3 text-sm transition-colors hover:border-cyan-400/30"
						>
							<input
								type="checkbox"
								class="mt-1 accent-cyan-400"
								checked={selectedImportSections.has(section.name)}
								onchange={() => toggleImportSection(section.name)}
								data-testid={`import-section-${section.name}`}
							/>
							<span>
								<span class="block font-medium text-cyan-100">{section.name}</span>
								<span class="block text-xs text-cyan-300/70">{section.description}</span>
							</span>
						</label>
					{/each}
				</div>
				<p class="mt-2 text-xs text-cyan-300/60">
					Leave every section unchecked to apply every section present in the payload.
				</p>

				<div class="mt-4 flex flex-wrap items-center gap-3">
					<button
						type="button"
						class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-40"
						onclick={onValidate}
						disabled={!canValidate}
						data-testid="import-validate-button"
					>
						<FileWarning class="h-4 w-4" />
						{validating ? 'Validating…' : 'Validate'}
					</button>
					<button
						type="button"
						class="inline-flex items-center gap-2 rounded-md border border-amber-400/40 bg-amber-500/20 px-3 py-1.5 text-sm font-medium text-amber-100 hover:bg-amber-500/30 disabled:opacity-40"
						onclick={openApplyConfirm}
						disabled={!canApply}
						data-testid="import-apply-button"
					>
						<PackageOpen class="h-4 w-4" />
						Apply
					</button>
				</div>
			</AdminSection>

			{#if validationResult}
				<AdminSection title="Validation result">
					<div
						class="mb-3 flex items-center gap-2 rounded-md border px-3 py-2 text-sm {validationResult.success
							? 'border-emerald-400/40 bg-emerald-400/10 text-emerald-100'
							: 'border-rose-400/40 bg-rose-400/10 text-rose-100'}"
						role="status"
						data-testid="import-result-banner"
					>
						{#if validationResult.success}
							<CheckCircle2 class="h-4 w-4" />
						{:else}
							<XCircle class="h-4 w-4" />
						{/if}
						{validationResult.message || (validationResult.success ? 'OK' : 'Validation failed')}
					</div>

					{#if validationResult.warnings.length > 0}
						<div class="mb-3 rounded-md border border-amber-400/30 bg-amber-400/10 px-3 py-2 text-xs text-amber-100">
							<p class="mb-1 flex items-center gap-1.5 font-medium">
								<AlertTriangle class="h-3.5 w-3.5" /> Warnings ({validationResult.warnings.length})
							</p>
							<ul class="list-disc space-y-0.5 pl-5">
								{#each validationResult.warnings as warning (warning)}
									<li>{warning}</li>
								{/each}
							</ul>
						</div>
					{/if}

					{#if validationResult.validationErrors.length > 0}
						<div class="overflow-x-auto rounded-md border border-rose-400/30">
							<table class="min-w-full divide-y divide-rose-400/30 text-left text-xs">
								<thead class="bg-rose-500/10">
									<tr>
										<th class="px-3 py-2 font-medium text-rose-100">Section</th>
										<th class="px-3 py-2 font-medium text-rose-100">Field</th>
										<th class="px-3 py-2 font-medium text-rose-100">Error</th>
										<th class="px-3 py-2 font-medium text-rose-100">Provided</th>
									</tr>
								</thead>
								<tbody class="divide-y divide-rose-400/10">
									{#each validationResult.validationErrors as err, i (i)}
										<tr class="bg-slate-900/40">
											<td class="px-3 py-1.5 font-mono text-cyan-200">{err.section}</td>
											<td class="px-3 py-1.5 font-mono text-cyan-200">{err.field}</td>
											<td class="px-3 py-1.5 text-rose-100">{err.error}</td>
											<td class="px-3 py-1.5 font-mono text-cyan-300/80">{err.providedValue ?? '—'}</td>
										</tr>
									{/each}
								</tbody>
							</table>
						</div>
					{/if}

					{#if validationResult.importedSections.length > 0 || validationResult.skippedSections.length > 0}
						<dl class="mt-3 grid grid-cols-1 gap-3 text-xs sm:grid-cols-2">
							<div>
								<dt class="uppercase tracking-wide text-cyan-300/70">
									{validationResult.success ? 'Imported sections' : 'Sections that would import'}
								</dt>
								<dd class="font-mono text-emerald-200">
									{validationResult.importedSections.length > 0
										? validationResult.importedSections.join(', ')
										: '—'}
								</dd>
							</div>
							<div>
								<dt class="uppercase tracking-wide text-cyan-300/70">Skipped sections</dt>
								<dd class="font-mono text-amber-200">
									{validationResult.skippedSections.length > 0
										? validationResult.skippedSections.join(', ')
										: '—'}
								</dd>
							</div>
						</dl>
					{/if}
				</AdminSection>
			{/if}
		</div>
	{/if}
</AdminPage>

<svelte:window onkeydown={handleDialogKeydown} />

{#if confirmOpen}
	<div
		class="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/70 backdrop-blur-sm"
		role="presentation"
		onclick={(e) => {
			if (e.target === e.currentTarget && !applying) closeApplyConfirm();
		}}
	>
		<div
			class="w-full max-w-md rounded-lg border border-amber-400/30 bg-slate-950 p-5 shadow-xl"
			role="dialog"
			aria-modal="true"
			aria-labelledby="import-confirm-title"
			data-testid="import-confirm-dialog"
		>
			<h2 id="import-confirm-title" class="mb-1 text-base font-semibold text-amber-200">
				Apply configuration?
			</h2>
			<p class="mb-3 text-sm text-cyan-300/70">
				This rewrites the matching sections of live configuration. Existing values are overwritten.
				Type <strong class="text-amber-100">{VERIFY_TEXT}</strong> to confirm.
			</p>
			<label for="import-verify" class="sr-only">Type {VERIFY_TEXT} to confirm</label>
			<input
				id="import-verify"
				type="text"
				bind:value={verifyInput}
				bind:this={verifyInputEl}
				autocomplete="off"
				spellcheck="false"
				placeholder={VERIFY_TEXT}
				class="mb-4 w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-2 font-mono text-sm text-cyan-100 placeholder-cyan-300/30 focus:border-amber-400/60 focus:outline-none"
				data-testid="import-verify-input"
			/>
			<div class="flex justify-end gap-2">
				<button
					type="button"
					class="rounded-md border border-cyan-400/20 bg-slate-900/40 px-3 py-1.5 text-sm text-cyan-200 hover:text-cyan-100"
					onclick={closeApplyConfirm}
					disabled={applying}
				>
					Cancel
				</button>
				<button
					type="button"
					class="rounded-md border border-amber-400/40 bg-amber-500/20 px-3 py-1.5 text-sm font-medium text-amber-100 hover:bg-amber-500/30 disabled:opacity-40"
					onclick={applyImport}
					disabled={!verifyOk || applying}
					data-testid="import-confirm-button"
				>
					{applying ? 'Applying…' : 'Apply'}
				</button>
			</div>
		</div>
	</div>
{/if}
