<script lang="ts">
	const items = [
		{ label: '< 8kt', color: '#22c55e' },
		{ label: '8-15kt', color: '#4ade80' },
		{ label: '15-20kt', color: '#facc15' },
		{ label: '20-25kt', color: '#f97316' },
		{ label: '25+kt', color: '#ef4444' }
	];
</script>

<div class="rounded-xl border border-neutral-700/40 bg-[#0c1425]/50 p-3">
	<h4 class="text-[10px] uppercase tracking-wider text-neutral-600 font-medium mb-2">
		Wind Speed Legend
	</h4>
	<div class="flex flex-wrap gap-3 text-xs">
		{#each items as item}
			<div class="flex items-center gap-1.5">
				<div
					class="w-3 h-3 rounded-full"
					style="background: {item.color}; opacity: 0.8"
				></div>
				<span class="text-neutral-400">{item.label}</span>
			</div>
		{/each}
	</div>
</div>
