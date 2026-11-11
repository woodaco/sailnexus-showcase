<script lang="ts">
	interface Props {
		label: string;
		idPrefix: string;
		min: number;
		max: number;
		step?: number;
		value: [number, number];
		unit?: string;
		minPlaceholder?: string;
		maxPlaceholder?: string;
		minTestId?: string;
		maxTestId?: string;
		onCommit: () => void;
	}

	let {
		label,
		idPrefix,
		min,
		max,
		step = 1,
		value = $bindable(),
		unit,
		minPlaceholder = 'Min',
		maxPlaceholder = 'Max',
		minTestId,
		maxTestId,
		onCommit
	}: Props = $props();

	function setMin(v: number) {
		if (v >= min && v < value[1]) value = [v, value[1]];
	}
	function setMax(v: number) {
		if (v > value[0] && v <= max) value = [value[0], v];
	}
</script>

<div class="space-y-2">
	<label for="{idPrefix}-slider">{label}</label>
	<div class="flex items-center gap-2 text-sm">
		<div class="flex-1">
			<label class="sr-only" for="{idPrefix}-min">Minimum {label}</label>
			<div class="relative">
				<input
					id="{idPrefix}-min"
					type="number"
					{min}
					max={value[1]}
					{step}
					value={value[0]}
					oninput={(e) => setMin(parseInt(e.currentTarget.value) || min)}
					onchange={onCommit}
					class="w-full px-2 py-1.5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
					placeholder={minPlaceholder}
					data-testid={minTestId}
				/>
				{#if unit}
					<span class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs">{unit}</span>
				{/if}
			</div>
		</div>
		<span class="text-muted-foreground">—</span>
		<div class="flex-1">
			<label class="sr-only" for="{idPrefix}-max">Maximum {label}</label>
			<div class="relative">
				<input
					id="{idPrefix}-max"
					type="number"
					min={value[0]}
					{max}
					{step}
					value={value[1]}
					oninput={(e) => setMax(parseInt(e.currentTarget.value) || max)}
					onchange={onCommit}
					class="w-full px-2 py-1.5 text-xs text-center border border-border rounded-md bg-background focus:outline-none focus:ring-1 focus:ring-primary"
					placeholder={maxPlaceholder}
					data-testid={maxTestId}
				/>
				{#if unit}
					<span class="absolute right-2 top-1/2 -translate-y-1/2 text-muted-foreground text-xs">{unit}</span>
				{/if}
			</div>
		</div>
	</div>
	<div class="relative pt-1 range-slider-track">
		<div class="flex gap-2">
			<input
				type="range"
				{min}
				{max}
				{step}
				value={value[0]}
				oninput={(e) => setMin(parseInt(e.currentTarget.value))}
				onchange={onCommit}
				class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
			/>
			<input
				type="range"
				{min}
				{max}
				{step}
				value={value[1]}
				oninput={(e) => setMax(parseInt(e.currentTarget.value))}
				onchange={onCommit}
				class="flex-1 h-2 bg-muted rounded-lg appearance-none cursor-pointer accent-primary"
			/>
		</div>
	</div>
</div>
