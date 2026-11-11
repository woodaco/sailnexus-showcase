<script lang="ts">
	import { ENCOUNTER_SVG_H, ENCOUNTER_SVG_W, type Level } from './types';

	interface Props {
		giveWay: Level;
		standOn: Level;
		ruling: string;
		animProgress: number;
		onReplay: () => void;
	}

	let { giveWay: gw, standOn: so, ruling, animProgress, onReplay }: Props = $props();

	let easeP = $derived(animProgress < 0.5
		? 2 * animProgress * animProgress
		: 1 - Math.pow(-2 * animProgress + 2, 2) / 2);
</script>

<div class="max-w-[520px] mx-auto">
	<svg viewBox="0 0 {ENCOUNTER_SVG_W} {ENCOUNTER_SVG_H}" class="w-full" role="img" aria-label="Encounter between {gw.abbrev} and {so.abbrev}">
		<defs>
			<radialGradient id="enc-water" cx="50%" cy="50%" r="50%">
				<stop offset="0%" stop-color="#0c1e3a" />
				<stop offset="100%" stop-color="#020a18" />
			</radialGradient>
			<pattern id="enc-waves" x="0" y="0" width="24" height="24" patternUnits="userSpaceOnUse">
				<path d="M0,12 Q6,10 12,12 Q18,14 24,12" stroke="#1e3a5f" stroke-width="0.5" fill="none" opacity="0.4" />
			</pattern>
		</defs>

		<rect width={ENCOUNTER_SVG_W} height={ENCOUNTER_SVG_H} rx="10" fill="url(#enc-water)" />
		<rect width={ENCOUNTER_SVG_W} height={ENCOUNTER_SVG_H} rx="10" fill="url(#enc-waves)" />

		<circle cx={ENCOUNTER_SVG_W / 2} cy={ENCOUNTER_SVG_H / 2} r="20" fill="#ef4444" fill-opacity="0.08" stroke="#ef4444" stroke-width="1" stroke-dasharray="4 3" opacity={0.3 + easeP * 0.5}>
			{#if animProgress >= 0.8}
				<animate attributeName="r" values="18;24;18" dur="1.5s" repeatCount="indefinite" />
			{/if}
		</circle>

		{#if true}
			{@const gwStartX = 60}
			{@const gwEndX = 60 + 100 * easeP}
			{@const gwTurnY = animProgress > 0.6
				? ENCOUNTER_SVG_H / 2 + (animProgress - 0.6) * 80
				: ENCOUNTER_SVG_H / 2}
			{@const gwRot = animProgress > 0.6
				? 90 + (animProgress - 0.6) * 120
				: 90}
			<g transform="translate({gwEndX}, {gwTurnY}) rotate({gwRot})">
				<path d="M0,-12 L5,7 L3,10 L-3,10 L-5,7 Z" fill={gw.color} stroke="#fff" stroke-width="0.5" stroke-opacity="0.4" />
				<line x1="0" y1="-10" x2="0" y2="7" stroke="#fff" stroke-width="0.8" stroke-opacity="0.4" />
			</g>
			<text x={gwEndX} y={gwTurnY + 20} text-anchor="middle" fill={gw.color} font-size="9" font-weight="700">{gw.icon} {gw.abbrev}</text>
			<text x={gwEndX} y={gwTurnY + 30} text-anchor="middle" fill="#ef4444" font-size="7" font-weight="600">GIVE-WAY</text>

			<line x1={gwStartX} y1={ENCOUNTER_SVG_H / 2} x2={gwEndX - 15} y2={ENCOUNTER_SVG_H / 2} stroke={gw.color} stroke-width="1.5" stroke-dasharray="4 3" opacity="0.4" />
		{/if}

		{#if true}
			{@const soStartX = ENCOUNTER_SVG_W - 60}
			{@const soEndX = soStartX - 100 * easeP}
			<g transform="translate({soEndX}, {ENCOUNTER_SVG_H / 2}) rotate(270)">
				<path d="M0,-12 L5,7 L3,10 L-3,10 L-5,7 Z" fill={so.color} stroke="#fff" stroke-width="0.5" stroke-opacity="0.4" />
				<line x1="0" y1="-10" x2="0" y2="7" stroke="#fff" stroke-width="0.8" stroke-opacity="0.4" />
			</g>
			<text x={soEndX} y={ENCOUNTER_SVG_H / 2 + 20} text-anchor="middle" fill={so.color} font-size="9" font-weight="700">{so.icon} {so.abbrev}</text>
			<text x={soEndX} y={ENCOUNTER_SVG_H / 2 + 30} text-anchor="middle" fill="#22c55e" font-size="7" font-weight="600">STAND-ON</text>

			<line x1={soStartX} y1={ENCOUNTER_SVG_H / 2} x2={soEndX + 15} y2={ENCOUNTER_SVG_H / 2} stroke={so.color} stroke-width="1.5" stroke-dasharray="4 3" opacity="0.4" />

			{#if animProgress > 0.6}
				{@const gwEndXForTurn = 60 + 100 * easeP}
				<path
					d="M {gwEndXForTurn + 8} {ENCOUNTER_SVG_H / 2} Q {gwEndXForTurn + 15} {ENCOUNTER_SVG_H / 2 + 15} {gwEndXForTurn + 5} {ENCOUNTER_SVG_H / 2 + 25}"
					fill="none" stroke="#06b6d4" stroke-width="1.5" stroke-dasharray="3 2" opacity={Math.min(1, (animProgress - 0.6) * 3)}
				/>
			{/if}
		{/if}
	</svg>
</div>

<div class="max-w-[520px] mx-auto rounded-lg border p-3 space-y-1"
	style="border-color: {so.color}40; background: {so.color}08">
	<div class="flex items-center gap-2 text-sm font-bold" style="color: {so.color}">
		<span class="text-base">{gw.icon}</span>
		<span style="color: #ef4444">{gw.abbrev}</span>
		<span class="text-neutral-500">vs</span>
		<span class="text-base">{so.icon}</span>
		<span style="color: #22c55e">{so.abbrev}</span>
	</div>
	<p class="text-sm text-neutral-600 dark:text-neutral-400">{ruling}</p>
	<button
		type="button"
		onclick={onReplay}
		class="px-3 py-1 text-xs font-medium rounded border border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900 transition-colors"
	>Replay</button>
</div>
