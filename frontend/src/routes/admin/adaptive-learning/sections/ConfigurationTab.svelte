<script lang="ts">
	import { AdminSection } from '$lib/components/admin/shell';

	export interface LocalConfig {
		adaptationStrategy: 'conservative' | 'balanced' | 'aggressive';
		learningRate: number;
		confidenceThreshold: number;
		maxRulesPerScraper: number;
		autoOptimization: boolean;
		optimizationFrequency: 'daily' | 'weekly' | 'monthly';
		performanceThreshold: number;
		feedbackIncorporation: boolean;
		experimentalFeatures: boolean;
	}

	interface Props {
		config: LocalConfig;
		saving: boolean;
		onChange: (next: LocalConfig) => void;
		onSave: () => void;
		onReset: () => void;
	}

	const { config, saving, onChange, onSave, onReset }: Props = $props();

	function update<K extends keyof LocalConfig>(key: K, value: LocalConfig[K]) {
		onChange({ ...config, [key]: value });
	}

	const inputClass =
		'w-full rounded-md border border-cyan-400/20 bg-slate-900/60 px-3 py-2 text-sm text-cyan-100 focus:border-cyan-400/60 focus:outline-none';
	const labelClass = 'flex flex-col gap-1 text-xs font-medium text-cyan-200';
</script>

<div class="flex flex-col gap-6" data-testid="config-form">
	<AdminSection
		title="Learning parameters"
		description="Knobs that govern how the optimizer weighs new evidence vs existing rule confidence."
	>
		<div class="grid gap-4 md:grid-cols-3">
			<label class={labelClass}>
				Adaptation strategy
				<select
					class={inputClass}
					value={config.adaptationStrategy}
					onchange={(e) =>
						update(
							'adaptationStrategy',
							(e.currentTarget as HTMLSelectElement).value as LocalConfig['adaptationStrategy']
						)}
				>
					<option value="conservative">Conservative — slow, high-confidence changes</option>
					<option value="balanced">Balanced</option>
					<option value="aggressive">Aggressive — fast adaptation, more churn</option>
				</select>
			</label>
			<label class={labelClass}>
				Learning rate
				<input
					type="number"
					min="0.01"
					max="1"
					step="0.01"
					class={inputClass}
					data-testid="config-learning-rate"
					value={config.learningRate}
					oninput={(e) => update('learningRate', Number((e.currentTarget as HTMLInputElement).value))}
				/>
			</label>
			<label class={labelClass}>
				Confidence threshold
				<input
					type="number"
					min="0.1"
					max="1"
					step="0.1"
					class={inputClass}
					value={config.confidenceThreshold}
					oninput={(e) =>
						update('confidenceThreshold', Number((e.currentTarget as HTMLInputElement).value))}
				/>
			</label>
			<label class={labelClass}>
				Max rules per scraper
				<input
					type="number"
					min="1"
					max="100"
					class={inputClass}
					value={config.maxRulesPerScraper}
					oninput={(e) =>
						update('maxRulesPerScraper', Number((e.currentTarget as HTMLInputElement).value))}
				/>
			</label>
		</div>
	</AdminSection>

	<AdminSection
		title="Optimization settings"
		description="Whether the optimizer runs on its own + how often. Manual triggers from the Scrapers tab always work regardless."
	>
		<div class="grid gap-4 md:grid-cols-3">
			<label class="flex items-center gap-2 text-sm text-cyan-200">
				<input
					type="checkbox"
					class="h-4 w-4 rounded border-cyan-400/30 bg-slate-900/60 text-cyan-400 focus:ring-cyan-400/40"
					checked={config.autoOptimization}
					onchange={(e) =>
						update('autoOptimization', (e.currentTarget as HTMLInputElement).checked)}
				/>
				Auto-optimization
			</label>
			<label class={labelClass}>
				Optimization frequency
				<select
					class={inputClass}
					value={config.optimizationFrequency}
					onchange={(e) =>
						update(
							'optimizationFrequency',
							(e.currentTarget as HTMLSelectElement).value as LocalConfig['optimizationFrequency']
						)}
				>
					<option value="daily">Daily</option>
					<option value="weekly">Weekly</option>
					<option value="monthly">Monthly</option>
				</select>
			</label>
			<label class={labelClass}>
				Min performance threshold
				<input
					type="number"
					min="0.1"
					max="1"
					step="0.1"
					class={inputClass}
					value={config.performanceThreshold}
					oninput={(e) =>
						update('performanceThreshold', Number((e.currentTarget as HTMLInputElement).value))}
				/>
			</label>
			<label class="flex items-center gap-2 text-sm text-cyan-200">
				<input
					type="checkbox"
					class="h-4 w-4 rounded border-cyan-400/30 bg-slate-900/60 text-cyan-400 focus:ring-cyan-400/40"
					checked={config.feedbackIncorporation}
					onchange={(e) =>
						update('feedbackIncorporation', (e.currentTarget as HTMLInputElement).checked)}
				/>
				Incorporate moderator feedback
			</label>
			<label class="flex items-center gap-2 text-sm text-cyan-200">
				<input
					type="checkbox"
					class="h-4 w-4 rounded border-cyan-400/30 bg-slate-900/60 text-cyan-400 focus:ring-cyan-400/40"
					checked={config.experimentalFeatures}
					onchange={(e) =>
						update('experimentalFeatures', (e.currentTarget as HTMLInputElement).checked)}
				/>
				Enable experimental features
			</label>
		</div>
	</AdminSection>

	<div class="flex flex-wrap gap-2">
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-cyan-400/30 bg-cyan-400/10 px-3 py-1.5 text-sm font-medium text-cyan-100 hover:bg-cyan-400/20 disabled:opacity-50"
			data-testid="config-save"
			onclick={onSave}
			disabled={saving}
		>
			{saving ? '⏳ Saving…' : '💾 Save configuration'}
		</button>
		<button
			type="button"
			class="inline-flex items-center gap-2 rounded-md border border-slate-400/30 bg-slate-400/10 px-3 py-1.5 text-sm font-medium text-slate-100 hover:bg-slate-400/20 disabled:opacity-50"
			data-testid="config-reset"
			onclick={onReset}
			disabled={saving}
		>
			🔄 Reset to defaults
		</button>
	</div>
</div>
