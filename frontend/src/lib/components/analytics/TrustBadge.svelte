<script lang="ts">
	import { Shield, ShieldCheck, ShieldAlert, ShieldQuestion } from '@lucide/svelte';

	interface Props {
		score?: number | null;
		size?: 'xs' | 'sm';
		showLabel?: boolean;
	}

	const { score = null, size = 'xs', showLabel = false }: Props = $props();

	const tier = $derived.by(() => {
		if (score == null) return 'unknown';
		const n = Number(score);
		if (n >= 80) return 'trusted';
		if (n >= 50) return 'caution';
		return 'risky';
	});

	const config: Record<string, { label: string; tooltip: string; classes: string; Icon: typeof Shield }> = {
		trusted: {
			label: 'Trusted',
			tooltip:
				'LLM authenticity check rates this listing as trustworthy (≥80). Matches pricing, specs and history consistent with legitimate listings.',
			classes: 'text-green-600 dark:text-green-400',
			Icon: ShieldCheck
		},
		caution: {
			label: 'Caution',
			tooltip:
				'LLM authenticity check flagged mixed signals (50–79). Worth a second look before inquiring.',
			classes: 'text-amber-600 dark:text-amber-400',
			Icon: ShieldAlert
		},
		risky: {
			label: 'Risky',
			tooltip:
				'LLM authenticity check flagged this listing as potentially fraudulent or misleading (<50). Proceed carefully.',
			classes: 'text-red-600 dark:text-red-400',
			Icon: ShieldAlert
		},
		unknown: {
			label: 'Unverified',
			tooltip: 'Authenticity has not been checked yet — open the deal drawer to trigger verification.',
			classes: 'text-neutral-500 dark:text-neutral-400',
			Icon: ShieldQuestion
		}
	};

	const cfg = $derived(config[tier]);
	const iconSize = $derived(size === 'xs' ? 'w-3.5 h-3.5' : 'w-4 h-4');
</script>

<span
	class="inline-flex items-center gap-1 {cfg.classes}"
	title={score != null ? `${cfg.tooltip} (score: ${Math.round(Number(score))})` : cfg.tooltip}
	aria-label={`Authenticity: ${cfg.label}`}
>
	<cfg.Icon class={iconSize} />
	{#if showLabel}
		<span class="text-[10px] font-semibold uppercase tracking-wide">{cfg.label}</span>
	{/if}
</span>
