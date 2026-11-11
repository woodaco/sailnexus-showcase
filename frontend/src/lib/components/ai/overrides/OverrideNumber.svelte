<script lang="ts">
	/**
	 * Per-server numeric override. Null = inherit global default.
	 *
	 * Compact layout: single-line label + effective-value badge + right-aligned
	 * reset button. Global default goes into the input's placeholder and the
	 * reset button's tooltip, not a separate noisy row of help text.
	 */
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Button } from '$lib/components/ui/button';
	import { RotateCcw } from '@lucide/svelte';

	let {
		label,
		globalDefault,
		value = $bindable(),
		min,
		max,
		step,
		id,
	}: {
		label: string;
		globalDefault: number | null | undefined;
		value: number | null | undefined;
		min?: number;
		max?: number;
		step?: number;
		id?: string;
	} = $props();

	const inputId = $derived(id ?? `override-${label.replace(/\s+/g, '-').toLowerCase()}`);
	const effective = $derived(value ?? globalDefault ?? null);
	const isOverride = $derived(value !== null && value !== undefined);

	function onInput(e: Event) {
		const raw = (e.currentTarget as HTMLInputElement).value;
		if (raw === '' || raw === null) {
			value = null;
			return;
		}
		const n = Number(raw);
		value = Number.isFinite(n) ? n : null;
	}
</script>

<div class="space-y-1 min-w-0">
	<div class="flex items-baseline gap-2 min-w-0">
		<Label for={inputId} class="truncate">{label}</Label>
		{#if effective !== null}
			<span
				class="ml-auto text-[10px] px-1.5 py-0.5 rounded border whitespace-nowrap tabular-nums
					{isOverride
						? 'text-amber-600 dark:text-amber-400 border-amber-400/40 bg-amber-500/10'
						: 'text-muted-foreground border-border/40 bg-muted/30'}"
			>
				{effective.toLocaleString()}
			</span>
		{/if}
	</div>
	<div class="flex items-center gap-1.5">
		<Input
			{id}
			type="number"
			{min}
			{max}
			{step}
			value={value ?? ''}
			placeholder={globalDefault != null ? String(globalDefault) : 'inherit'}
			oninput={onInput}
			class="flex-1 min-w-0"
		/>
		<Button
			type="button"
			variant="ghost"
			size="icon"
			disabled={!isOverride}
			onclick={() => (value = null)}
			title={globalDefault != null
				? `Reset to global default (${globalDefault})`
				: 'Reset'}
			class="h-6 w-6 flex-shrink-0"
		>
			<RotateCcw class="h-3 w-3" />
		</Button>
	</div>
</div>
