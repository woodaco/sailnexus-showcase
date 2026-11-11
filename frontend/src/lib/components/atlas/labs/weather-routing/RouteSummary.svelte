<script lang="ts">
	import { fade, fly } from 'svelte/transition';
	import { MapPin, CheckCircle2, AlertTriangle, Fuel } from '@lucide/svelte';
	import { haversineNauticalMiles } from '../../../dashboard/journey/journeyGeoUtils';
	import { formatTime } from './routing';
	import type { Waypoint, RouteEval, Scenario } from './types';

	interface Props {
		waypoints: Waypoint[];
		evaluation: RouteEval | null;
		scenario: Scenario;
	}

	const { waypoints, evaluation, scenario }: Props = $props();
</script>

{#if waypoints.length >= 2}
	<div
		class="rounded-xl border border-neutral-700/50 bg-[#0c1425] p-4"
		transition:fade={{ duration: 200 }}
	>
		<h4
			class="text-xs uppercase tracking-wider text-neutral-500 font-medium mb-3 flex items-center gap-1.5"
		>
			<MapPin class="w-3 h-3" />
			Route Summary
		</h4>
		{#if evaluation}
			<div class="grid grid-cols-2 gap-3 text-sm">
				<div>
					<span class="text-neutral-500 text-xs">Legs</span>
					<div class="text-neutral-200 font-semibold">{evaluation.legs.length}</div>
				</div>
				<div>
					<span class="text-neutral-500 text-xs">Total Distance</span>
					<div class="text-neutral-200 font-semibold">
						{evaluation.totalDistance.toFixed(1)} nm
					</div>
				</div>
				<div>
					<span class="text-neutral-500 text-xs">ETA</span>
					<div class="text-neutral-200 font-semibold">{formatTime(evaluation.totalTime)}</div>
				</div>
				<div>
					<span class="text-neutral-500 text-xs">Avg VMG</span>
					<div class="text-neutral-200 font-semibold">
						{evaluation.avgVMG.toFixed(1)} kt
					</div>
				</div>
				<div>
					<span class="text-neutral-500 text-xs">Comfort</span>
					<div
						class="font-semibold {evaluation.avgComfort >= 70
							? 'text-emerald-400'
							: evaluation.avgComfort >= 50
								? 'text-amber-400'
								: 'text-red-400'}"
					>
						{evaluation.avgComfort.toFixed(0)}%
					</div>
				</div>
				<div>
					<span class="text-neutral-500 text-xs">Motoring</span>
					<div class="text-neutral-200 font-semibold flex items-center gap-1">
						<Fuel class="w-3 h-3 text-neutral-500" />
						{evaluation.fuelHours.toFixed(1)}h
					</div>
				</div>
			</div>

			<div class="mt-3 pt-3 border-t border-neutral-700/40">
				{#if evaluation.passed}
					<div
						class="flex items-center gap-2 text-emerald-400"
						transition:fly={{ y: 6, duration: 300 }}
					>
						<CheckCircle2 class="w-5 h-5" />
						<span class="text-sm font-semibold">Route Approved</span>
					</div>
				{:else}
					<div
						class="flex items-center gap-2 text-red-400"
						transition:fly={{ y: 6, duration: 300 }}
					>
						<AlertTriangle class="w-5 h-5" />
						<span class="text-sm font-semibold">Route Needs Adjustment</span>
					</div>
				{/if}
			</div>

			<div class="mt-2 space-y-1.5">
				{#each evaluation.feedback as fb}
					<p
						class="text-xs {evaluation.passed
							? 'text-emerald-400/80'
							: 'text-amber-400/80'} leading-relaxed"
					>
						{fb}
					</p>
				{/each}
			</div>

			{#if evaluation.legs.length > 0}
				<div class="mt-3 pt-2 border-t border-neutral-700/30">
					<h5 class="text-[10px] uppercase tracking-wider text-neutral-600 mb-2">
						Leg Details
					</h5>
					<div class="space-y-1 max-h-36 overflow-y-auto">
						{#each evaluation.legs as leg, i}
							<div class="flex items-center gap-2 text-[11px] py-0.5">
								<span
									class="w-4 h-4 rounded-full flex items-center justify-center text-[9px] font-bold"
									style="background: {leg.color}20; color: {leg.color}"
								>
									{i + 1}
								</span>
								<span class="text-neutral-400">{leg.distance.toFixed(1)}nm</span>
								<span class="text-neutral-600">{leg.bearing.toFixed(0)}&deg;</span>
								<span class="text-neutral-400">{leg.boatSpeed.toFixed(1)}kt</span>
								{#if leg.motoring}
									<span class="text-amber-500 text-[9px]">MOTOR</span>
								{/if}
								<span class="ml-auto" style="color: {leg.color}">{leg.comfort}%</span>
							</div>
						{/each}
					</div>
				</div>
			{/if}
		{:else}
			{@const previewDist = waypoints.reduce(
				(sum, wp, i) => (i === 0 ? 0 : sum + haversineNauticalMiles(waypoints[i - 1], wp)),
				0
			)}
			<div class="text-sm text-neutral-400">
				<span class="text-neutral-200 font-semibold">{waypoints.length}</span> waypoints,
				<span class="text-neutral-200 font-semibold">{previewDist.toFixed(1)}</span> nm total.
				Click <span class="text-ocean-400">Evaluate Route</span> to analyze.
			</div>
		{/if}
	</div>
{:else}
	<div
		class="rounded-xl border border-dashed border-neutral-700/40 bg-[#0c1425]/50 p-4 text-center text-sm text-neutral-500"
		transition:fade={{ duration: 200 }}
	>
		<MapPin class="w-5 h-5 mx-auto mb-2 text-neutral-600" />
		Click on the map to place waypoints.<br />
		Start at <span class="text-ocean-400 font-semibold">{scenario.harbors[0].name}</span> and end
		at <span class="text-ocean-400 font-semibold"
			>{scenario.harbors[scenario.harbors.length - 1].name}</span
		>.
	</div>
{/if}
