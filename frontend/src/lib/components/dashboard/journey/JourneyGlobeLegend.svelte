<script lang="ts">
	import { fly } from 'svelte/transition';
</script>

<div class="absolute top-4 left-4 z-[450] select-none" in:fly={{ y: -10, duration: 500, delay: 300 }}>
	<div
		class="px-3 py-2 rounded-xl bg-slate-900/70 border border-ocean-500/20 backdrop-blur-sm
			shadow-depth-2"
	>
		<div class="text-[9px] uppercase tracking-[0.15em] text-ocean-100 font-bold mb-1.5">
			Waypoints
		</div>
		<div class="grid grid-cols-2 gap-x-3 gap-y-1 text-[10px] text-ocean-100">
			<div class="flex items-center gap-1.5">
				<span class="w-2 h-2 rounded-full bg-sky-400 shadow-[0_0_6px_#38bdf8]"></span>
				<span>Viewed</span>
			</div>
			<div class="flex items-center gap-1.5">
				<span class="w-2 h-2 rounded-full bg-rose-400 shadow-[0_0_6px_#fb7185]"></span>
				<span>Favorited</span>
			</div>
			<div class="flex items-center gap-1.5">
				<span class="w-2 h-2 rounded-full bg-orange-400 shadow-[0_0_6px_#fb923c]"></span>
				<span>Contacted</span>
			</div>
			<div class="flex items-center gap-1.5">
				<span class="w-2 h-2 rounded-full bg-emerald-400 shadow-[0_0_6px_#34d399]"></span>
				<span>Toured</span>
			</div>
			<div class="flex items-center gap-1.5">
				<span class="w-2 h-2 rounded-full bg-teal-400 shadow-[0_0_6px_#14b8a6]"></span>
				<span>Survey</span>
			</div>
			<div class="flex items-center gap-1.5">
				<span class="w-2 h-2 rounded-full bg-amber-400 shadow-[0_0_6px_#fbbf24]"></span>
				<span>Milestone</span>
			</div>
		</div>
	</div>
</div>
