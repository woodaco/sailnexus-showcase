<script lang="ts">
	/**
	 * Per-server slider override control. Null = inherit global default.
	 *
	 * Layout stays compact even in narrow 3-column grids: the label row
	 * shows the effective value next to the name, the slider itself is
	 * full-width, and the reset button lives at the right edge. Global
	 * default hint lives in the reset button's tooltip, not as a line
	 * of text below — that extra line multiplied by many fields was
	 * creating visual noise.
	 */
	import { Label } from '$lib/components/ui/label';
	import { Button } from '$lib/components/ui/button';
	import { RotateCcw } from '@lucide/svelte';

	let {
		label,
		globalDefault,
		value = $bindable(),
		min,
		max,
		step = 1,
		id,
	}: {
		label: string;
		globalDefault: number | null | undefined;
		value: number | null | undefined;
		min: number;
		max: number;
		step?: number;
		id?: string;
	} = $props();

	const inputId = $derived(id ?? `override-${label.replace(/\s+/g, '-').toLowerCase()}`);
	const effective = $derived(value ?? globalDefault ?? min);
	const isOverride = $derived(value !== null && value !== undefined);

	function onInput(e: Event) {
		const n = Number((e.currentTarget as HTMLInputElement).value);
		value = Number.isFinite(n) ? n : null;
	}

	function fmt(n: number | null | undefined): string {
		if (n == null) return '—';
		return Number.isInteger(n) ? n.toLocaleString() : n.toFixed(2);
	}
</script>

<div class="space-y-1 min-w-0">
	<div class="flex items-baseline gap-2 min-w-0">
		<Label for={inputId} class="truncate">{label}</Label>
		<span
			class="ml-auto text-[10px] px-1.5 py-0.5 rounded border whitespace-nowrap tabular-nums
				{isOverride
					? 'text-amber-600 dark:text-amber-400 border-amber-400/40 bg-amber-500/10'
					: 'text-muted-foreground border-border/40 bg-muted/30'}"
		>
			{fmt(effective)}
		</span>
	</div>
	<div class="flex items-center gap-1.5">
		<input
			id={inputId}
			type="range"
			{min}
			{max}
			{step}
			value={value ?? globalDefault ?? min}
			oninput={onInput}
			class="flex-1 accent-primary h-2 min-w-0"
		/>
		<Button
			type="button"
			variant="ghost"
			size="icon"
			disabled={!isOverride}
			onclick={() => (value = null)}
			title={globalDefault != null
				? `Reset to global default (${fmt(globalDefault)})`
				: 'Reset'}
			class="h-6 w-6 flex-shrink-0"
		>
			<RotateCcw class="h-3 w-3" />
		</Button>
	</div>
</div>
