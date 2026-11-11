<script lang="ts">
	import {
		BAR_GAP,
		BAR_H,
		LEVELS,
		MAX_W,
		MIN_W,
		SVG_H,
		SVG_W,
		TOP_Y,
		type Relation
	} from './types';

	interface Props {
		activeRank: number | null;
		hoveredRank: number | null;
		selectedRank: number | null;
		encounterMode: boolean;
		encounterA: number | null;
		encounterB: number | null;
		getRelation: (rank: number) => Relation;
		onSelect: (rank: number) => void;
		onHover: (rank: number | null) => void;
	}

	let {
		activeRank,
		selectedRank,
		encounterMode,
		encounterA,
		encounterB,
		getRelation,
		onSelect,
		onHover
	}: Props = $props();
</script>

<svg viewBox="0 0 {SVG_W} {SVG_H}" class="w-full max-w-[520px] mx-auto" role="img"
	 aria-label="COLREGS Rule 18 pecking order: NUC at top, power-driven vessel at bottom">
	<defs>
		<linearGradient id="po-bg" x1="0" y1="0" x2="0" y2="1">
			<stop offset="0%" stop-color="#0f172a" />
			<stop offset="100%" stop-color="#020617" />
		</linearGradient>
		<filter id="po-glow" x="-10%" y="-20%" width="120%" height="140%">
			<feGaussianBlur in="SourceGraphic" stdDeviation="3" result="blur" />
			<feMerge><feMergeNode in="blur" /><feMergeNode in="SourceGraphic" /></feMerge>
		</filter>
		<filter id="po-pulse" x="-15%" y="-25%" width="130%" height="150%">
			<feGaussianBlur in="SourceGraphic" stdDeviation="4" result="blur" />
			<feMerge><feMergeNode in="blur" /><feMergeNode in="SourceGraphic" /></feMerge>
		</filter>
	</defs>

	<rect x="0" y="0" width={SVG_W} height={SVG_H} rx="12" fill="url(#po-bg)" />

	<text x={SVG_W / 2} y="18" text-anchor="middle" fill="#94a3b8" font-size="9" font-weight="600" letter-spacing="0.08em">
		MOST PRIVILEGED
	</text>

	{#each LEVELS as level, i}
		{#if i < LEVELS.length - 1}
			{@const fromY = TOP_Y + i * (BAR_H + BAR_GAP) + BAR_H}
			{@const toY = TOP_Y + (i + 1) * (BAR_H + BAR_GAP)}
			{@const midX = SVG_W / 2}
			{@const relation = getRelation(level.rank)}
			{@const showArrow = activeRank !== null && relation === 'self'}
			<line
				x1={midX} y1={fromY + 1}
				x2={midX} y2={toY - 1}
				stroke={showArrow ? '#ef4444' : '#334155'}
				stroke-width={showArrow ? 2 : 1}
				stroke-dasharray={showArrow ? '0' : '3 3'}
				opacity={showArrow ? 0.8 : 0.3}
			/>
			{#if showArrow}
				<polygon
					points="{midX - 4},{toY - 5} {midX},{toY - 1} {midX + 4},{toY - 5}"
					fill="#ef4444"
					opacity="0.8"
				/>
			{/if}
		{/if}
	{/each}

	{#each LEVELS as level, i}
		{@const barW = MAX_W - ((MAX_W - MIN_W) * i) / (LEVELS.length - 1)}
		{@const barX = (SVG_W - barW) / 2}
		{@const barY = TOP_Y + i * (BAR_H + BAR_GAP)}
		{@const relation = getRelation(level.rank)}
		{@const isActive = activeRank !== null}
		{@const isEncounterSelected = encounterMode && (encounterA === level.rank || encounterB === level.rank)}
		{@const opacity = encounterMode
			? (isEncounterSelected ? 1 : (encounterA !== null ? 0.35 : 0.85))
			: (!isActive ? 1 : relation === 'self' ? 1 : relation === 'i-give-way-to' ? 0.85 : relation === 'gives-way-to-me' ? 0.4 : 0.3)}
		{@const showGlow = (!encounterMode && relation === 'self') || isEncounterSelected}

		<g
			role="button"
			tabindex="0"
			onmouseenter={() => { if (selectedRank === null && !encounterMode) onHover(level.rank); }}
			onmouseleave={() => { if (selectedRank === null && !encounterMode) onHover(null); }}
			onclick={() => onSelect(level.rank)}
			onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); onSelect(level.rank); } }}
			style="cursor: pointer; opacity: {opacity}; transition: opacity 0.3s ease, transform 0.2s ease;"
			filter={showGlow ? 'url(#po-glow)' : 'none'}
		>
			<rect
				x={barX}
				y={barY}
				width={barW}
				height={BAR_H}
				rx="8"
				fill={level.bgColor}
				stroke={level.color}
				stroke-width={showGlow ? '2.5' : '0.8'}
				stroke-opacity={showGlow ? 1 : 0.4}
			>
				{#if isEncounterSelected}
					<animate attributeName="stroke-opacity" values="1;0.5;1" dur="1.5s" repeatCount="indefinite" />
				{/if}
			</rect>

			<text
				x={barX + 16}
				y={barY + BAR_H / 2 + 1}
				dominant-baseline="central"
				fill={level.color}
				font-size="18"
				font-weight="800"
				opacity="0.4"
			>{level.rank}</text>

			<text
				x={barX + 42}
				y={barY + BAR_H / 2 + 1}
				dominant-baseline="central"
				font-size="16"
			>{level.icon}</text>

			<text
				x={barX + 64}
				y={barY + 20}
				fill={level.color}
				font-size="12"
				font-weight="700"
			>{level.name}</text>
			<text
				x={barX + 64}
				y={barY + 35}
				fill="#94a3b8"
				font-size="9"
			>{level.description.length > 55 ? level.description.slice(0, 55) + '…' : level.description}</text>

			{#if !encounterMode && relation === 'i-give-way-to'}
				<text
					x={barX + barW - 12}
					y={barY + BAR_H / 2 + 1}
					dominant-baseline="central"
					text-anchor="end"
					fill="#ef4444"
					font-size="9"
					font-weight="700"
				>GIVES WAY {'↑'}</text>
			{:else if !encounterMode && relation === 'gives-way-to-me'}
				<text
					x={barX + barW - 12}
					y={barY + BAR_H / 2 + 1}
					dominant-baseline="central"
					text-anchor="end"
					fill="#22c55e"
					font-size="9"
					font-weight="700"
				>MUST YIELD {'↓'}</text>
			{/if}

			{#if encounterMode && encounterA === level.rank}
				<text
					x={barX + barW - 12}
					y={barY + BAR_H / 2 + 1}
					dominant-baseline="central"
					text-anchor="end"
					fill={level.color}
					font-size="9"
					font-weight="800"
				>VESSEL A</text>
			{:else if encounterMode && encounterB === level.rank}
				<text
					x={barX + barW - 12}
					y={barY + BAR_H / 2 + 1}
					dominant-baseline="central"
					text-anchor="end"
					fill={level.color}
					font-size="9"
					font-weight="800"
				>VESSEL B</text>
			{/if}
		</g>
	{/each}

	<text x={SVG_W / 2} y={TOP_Y + LEVELS.length * (BAR_H + BAR_GAP) + 8} text-anchor="middle" fill="#94a3b8" font-size="9" font-weight="600" letter-spacing="0.08em">
		MUST GIVE WAY TO ALL ABOVE
	</text>

	<line x1="14" y1={TOP_Y + 10} x2="14" y2={TOP_Y + LEVELS.length * (BAR_H + BAR_GAP) - BAR_GAP - 10} stroke="#475569" stroke-width="1.5" opacity="0.4" />
	<polygon points="10,{TOP_Y + 10} 14,{TOP_Y + 2} 18,{TOP_Y + 10}" fill="#475569" opacity="0.4" />
	<polygon points="10,{TOP_Y + LEVELS.length * (BAR_H + BAR_GAP) - BAR_GAP - 10} 14,{TOP_Y + LEVELS.length * (BAR_H + BAR_GAP) - BAR_GAP - 2} 18,{TOP_Y + LEVELS.length * (BAR_H + BAR_GAP) - BAR_GAP - 10}" fill="#475569" opacity="0.4" />
	<text x="14" y={TOP_Y + LEVELS.length * (BAR_H + BAR_GAP) / 2} text-anchor="middle" fill="#475569" font-size="7" font-weight="600" transform="rotate(-90, 14, {TOP_Y + LEVELS.length * (BAR_H + BAR_GAP) / 2})" opacity="0.5">PRIVILEGE</text>
</svg>
