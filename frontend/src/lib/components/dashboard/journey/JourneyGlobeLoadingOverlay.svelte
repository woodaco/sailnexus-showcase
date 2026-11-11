<script lang="ts">
	// Loading skeleton overlay for the voyage globe — ambient gradient + shimmer
	// + decorative placeholder waypoint dots while Leaflet initializes.
</script>

<div
	class="absolute inset-0 flex items-center justify-center bg-slate-950 z-[500] overflow-hidden"
	aria-busy="true"
	aria-label="Loading the voyage globe"
>
	<!-- Ambient ocean gradient skeleton -->
	<div class="absolute inset-0 bg-gradient-to-br from-slate-950 via-ocean-950 to-slate-900"></div>
	<!-- Horizontal shimmer sweep -->
	<div class="absolute inset-0 globe-skeleton-shimmer"></div>
	<!-- Decorative placeholder waypoint dots -->
	<div class="absolute inset-0 pointer-events-none">
		{#each Array.from({ length: 8 }) as _, i}
			{@const left = 15 + ((i * 97) % 70)}
			{@const top = 25 + ((i * 53) % 50)}
			<div
				class="absolute w-2 h-2 rounded-full bg-ocean-400/50"
				style="left: {left}%; top: {top}%; box-shadow: 0 0 10px rgba(56, 189, 248, 0.4); animation: globe-dot-pulse {1.8 + (i % 3) * 0.4}s ease-in-out infinite; animation-delay: {(i * 150) % 1500}ms;"
			></div>
		{/each}
	</div>
	<!-- Loading label -->
	<div class="relative flex flex-col items-center">
		<div class="relative mb-3">
			<div class="absolute inset-0 rounded-full bg-ocean-500/30 blur-2xl animate-pulse"></div>
			<svg class="relative w-12 h-12 text-ocean-300 animate-spin" fill="none" viewBox="0 0 24 24">
				<circle class="opacity-20" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="3" />
				<path class="opacity-90" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4z" />
			</svg>
		</div>
		<p class="text-ocean-200 font-semibold text-sm tracking-wide">Loading the map</p>
		<p class="text-ocean-200 text-[11px] mt-1">Plotting your entries</p>
	</div>
</div>

<style>
	@keyframes globe-skeleton-shimmer {
		0%   { transform: translateX(-100%); }
		100% { transform: translateX(100%); }
	}
	.globe-skeleton-shimmer {
		background: linear-gradient(
			90deg,
			transparent 0%,
			rgba(56, 189, 248, 0.08) 50%,
			transparent 100%
		);
		animation: globe-skeleton-shimmer 2.4s ease-in-out infinite;
	}
	@keyframes globe-dot-pulse {
		0%, 100% { transform: scale(1); opacity: 0.5; }
		50%      { transform: scale(1.6); opacity: 0.9; }
	}
	@media (prefers-reduced-motion: reduce) {
		.globe-skeleton-shimmer { animation: none !important; }
	}
</style>
