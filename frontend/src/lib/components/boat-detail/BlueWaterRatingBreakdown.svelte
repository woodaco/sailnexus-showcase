<script lang="ts">
	import type { BlueWaterRating } from '$lib/types/boat';
	import { Anchor, Compass, Wind, ShieldCheck } from '@lucide/svelte';

	interface Props {
		rating: BlueWaterRating;
	}

	let { rating }: Props = $props();

	// Weights are documented here as the canonical breakdown shown to users.
	// Sum = 1.0. These mirror the backend BlueWaterRating composite scoring
	// (seaworthiness/self-sufficiency/handling/safety dominate the composite).
	const components = [
		{
			key: 'seaworthinessScore' as const,
			label: 'Seaworthiness',
			description: 'Hull form, ballast ratio, capsize screening — how the boat behaves in heavy weather.',
			weight: 0.35,
			icon: Compass,
			color: 'ocean'
		},
		{
			key: 'selfSufficiencyScore' as const,
			label: 'Self-Sufficiency',
			description: 'Tankage, range, and onboard systems for extended passages without resupply.',
			weight: 0.25,
			icon: Anchor,
			color: 'seafoam'
		},
		{
			key: 'handlingScore' as const,
			label: 'Handling',
			description: 'Helm balance, rig manageability, single-handing characteristics.',
			weight: 0.20,
			icon: Wind,
			color: 'amber'
		},
		{
			key: 'safetyScore' as const,
			label: 'Safety',
			description: 'Cockpit drainage, companionway, jacklines, redundancy of critical systems.',
			weight: 0.20,
			icon: ShieldCheck,
			color: 'red'
		}
	];

	function colorClasses(color: string): { bar: string; chip: string } {
		switch (color) {
			case 'ocean':
				return { bar: 'bg-ocean-500', chip: 'bg-ocean-50 text-ocean-700 dark:bg-ocean-950 dark:text-ocean-300' };
			case 'seafoam':
				return {
					bar: 'bg-seafoam-500',
					chip: 'bg-seafoam-50 text-seafoam-700 dark:bg-seafoam-950 dark:text-seafoam-300'
				};
			case 'amber':
				return {
					bar: 'bg-amber-500',
					chip: 'bg-amber-50 text-amber-700 dark:bg-amber-950 dark:text-amber-300'
				};
			case 'red':
				return {
					bar: 'bg-red-500',
					chip: 'bg-red-50 text-red-700 dark:bg-red-950 dark:text-red-300'
				};
			default:
				return {
					bar: 'bg-neutral-500',
					chip: 'bg-neutral-50 text-neutral-700 dark:bg-neutral-900 dark:text-neutral-300'
				};
		}
	}

	const overall = $derived(rating.overallScore ?? rating.overall ?? 0);

	// Verify weighted sum vs reported overall — a tiny indicator for transparency.
	const computed = $derived(
		components.reduce((sum, c) => sum + (Number(rating[c.key]) || 0) * c.weight, 0)
	);

	function pct(score: number): number {
		return Math.max(0, Math.min(100, (score / 10) * 100));
	}
</script>

<div class="space-y-5">
	<div class="flex items-baseline justify-between">
		<div>
			<h3 class="text-sm font-medium text-neutral-700 dark:text-neutral-300">Composite breakdown</h3>
			<p class="text-xs text-neutral-500 dark:text-neutral-400">
				Weighted contribution of each blue-water capability dimension.
			</p>
		</div>
		<div class="text-right">
			<div class="text-xs text-neutral-500 dark:text-neutral-400">Weighted score</div>
			<div class="text-base font-semibold text-neutral-900 dark:text-white">
				{computed.toFixed(1)}/10
				{#if Math.abs(computed - overall) > 0.15}
					<span class="ml-1 text-xs text-neutral-500 dark:text-neutral-400">
						(reported {overall}/10)
					</span>
				{/if}
			</div>
		</div>
	</div>

	<ul class="space-y-4">
		{#each components as comp (comp.key)}
			{@const score = Number(rating[comp.key]) || 0}
			{@const contrib = score * comp.weight}
			{@const cc = colorClasses(comp.color)}
			<li>
				<div class="flex items-center justify-between mb-1.5">
					<div class="flex items-center gap-2">
						<comp.icon class="w-4 h-4 text-neutral-500 dark:text-neutral-400" />
						<span class="text-sm font-medium text-neutral-800 dark:text-neutral-200">{comp.label}</span>
						<span class="text-[11px] px-1.5 py-0.5 rounded {cc.chip}">
							weight {(comp.weight * 100).toFixed(0)}%
						</span>
					</div>
					<div class="text-sm tabular-nums text-neutral-700 dark:text-neutral-300">
						{score.toFixed(1)}/10
						<span class="ml-2 text-xs text-neutral-500 dark:text-neutral-400">
							→ {contrib.toFixed(2)} pts
						</span>
					</div>
				</div>
				<div
					class="h-2 rounded-full bg-neutral-200 dark:bg-neutral-800 overflow-hidden"
					role="progressbar"
					aria-valuenow={score}
					aria-valuemin={0}
					aria-valuemax={10}
					aria-label={comp.label}
				>
					<div class="h-full {cc.bar} transition-[width] duration-500" style="width: {pct(score)}%"></div>
				</div>
				<p class="mt-1 text-xs text-neutral-500 dark:text-neutral-400">{comp.description}</p>
			</li>
		{/each}
	</ul>

	{#if rating.notes}
		<div class="text-xs text-neutral-600 dark:text-neutral-400 border-t border-neutral-200 dark:border-neutral-800 pt-3">
			<span class="font-medium text-neutral-700 dark:text-neutral-300">Surveyor notes:</span>
			{rating.notes}
		</div>
	{/if}
</div>
