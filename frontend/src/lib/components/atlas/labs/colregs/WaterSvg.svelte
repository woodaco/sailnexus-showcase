<script lang="ts">
	/**
	 * Water-view SVG for the COLREGS lab. Pure visual: vessels, wind indicator,
	 * fog overlay, channel buoys, maneuver path. The coordinator drives state
	 * via props and binds `svgEl` for GSAP animation.
	 */
	import {
		vesselPath,
		vesselFill,
		headingArrow,
		isChannelScenario,
		isFogScenario,
		getManeuverPath
	} from './svg-helpers';
	import { SVG_W, SVG_H, type Scenario } from './types';

	interface Props {
		scenario: Scenario;
		submitted: boolean;
		svgEl: SVGSVGElement | undefined;
	}

	let { scenario, submitted, svgEl = $bindable() }: Props = $props();

	const wavePatternId = 'colregs-waves';
	const fogPatternId = 'colregs-fog';
</script>

<svg
	bind:this={svgEl}
	viewBox="0 0 {SVG_W} {SVG_H}"
	width="600"
	height="400"
	class="rounded-2xl border border-neutral-800 mx-auto block select-none"
	role="img"
	aria-label="Vessel encounter diagram for {scenario.title}"
>
	<defs>
		<pattern id={wavePatternId} x="0" y="0" width="60" height="20" patternUnits="userSpaceOnUse">
			<path d="M0,10 Q15,0 30,10 Q45,20 60,10" fill="none" stroke="#1e3a5f" stroke-width="0.5" opacity="0.4" />
		</pattern>
		<radialGradient id={fogPatternId} cx="50%" cy="50%" r="50%">
			<stop offset="0%" stop-color="#94a3b8" stop-opacity="0.0" />
			<stop offset="60%" stop-color="#94a3b8" stop-opacity="0.15" />
			<stop offset="100%" stop-color="#94a3b8" stop-opacity="0.5" />
		</radialGradient>
		<marker id="heading-arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="6" markerHeight="6" orient="auto">
			<path d="M0,0 L10,5 L0,10 Z" fill="#64748b" />
		</marker>
		<marker id="maneuver-arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="6" markerHeight="6" orient="auto">
			<path d="M0,0 L10,5 L0,10 Z" fill="#22d3ee" />
		</marker>
	</defs>

	<rect x="0" y="0" width={SVG_W} height={SVG_H} fill="#0c1a2e" />
	<rect x="0" y="0" width={SVG_W} height={SVG_H} fill="url(#{wavePatternId})" />

	{#if isChannelScenario(scenario)}
		{#each [60, 140, 220, 300] as by}
			<circle cx="200" cy={by} r="5" fill="#ef4444" stroke="#fca5a5" stroke-width="1" opacity="0.8" />
		{/each}
		{#each [60, 140, 220, 300] as by}
			<circle cx="400" cy={by} r="5" fill="#22c55e" stroke="#86efac" stroke-width="1" opacity="0.8" />
		{/each}
		<line x1="200" y1="10" x2="200" y2="390" stroke="#ef4444" stroke-width="1" stroke-dasharray="8,6" opacity="0.3" />
		<line x1="400" y1="10" x2="400" y2="390" stroke="#22c55e" stroke-width="1" stroke-dasharray="8,6" opacity="0.3" />
		<line x1="300" y1="10" x2="300" y2="390" stroke="#fbbf24" stroke-width="0.5" stroke-dasharray="4,8" opacity="0.2" />
	{/if}

	{#if isFogScenario(scenario)}
		<rect x="0" y="0" width={SVG_W} height={SVG_H} fill="url(#{fogPatternId})" />
		<circle cx={scenario.vesselB.x} cy={scenario.vesselB.y} r="80" fill="none" stroke="#22d3ee" stroke-width="0.5" stroke-dasharray="3,5" opacity="0.3" />
		<circle cx={scenario.vesselB.x} cy={scenario.vesselB.y} r="160" fill="none" stroke="#22d3ee" stroke-width="0.5" stroke-dasharray="3,5" opacity="0.2" />
		<text x={scenario.vesselB.x + 85} y={scenario.vesselB.y - 5} fill="#22d3ee" font-size="8" opacity="0.4">1 nm</text>
		<text x={scenario.vesselB.x + 165} y={scenario.vesselB.y - 5} fill="#22d3ee" font-size="8" opacity="0.3">2 nm</text>
	{/if}

	{#if scenario.showWind && scenario.windAngle !== undefined}
		{@const windRad = ((scenario.windAngle - 90) * Math.PI) / 180}
		{@const wx1 = 60}
		{@const wy1 = 40}
		{@const wx2 = wx1 + Math.cos(windRad) * 50}
		{@const wy2 = wy1 + Math.sin(windRad) * 50}
		<g opacity="0.8">
			<text x={wx1 - 10} y={wy1 - 10} fill="#fbbf24" font-size="11" font-weight="600">WIND</text>
			<line x1={wx1} y1={wy1} x2={wx2} y2={wy2} stroke="#fbbf24" stroke-width="2.5" stroke-linecap="round" />
			{#if true}
				{@const angle = Math.atan2(wy2 - wy1, wx2 - wx1)}
				<polygon
					points="{wx2},{wy2} {wx2 - 8 * Math.cos(angle - 0.4)},{wy2 - 8 * Math.sin(angle - 0.4)} {wx2 - 8 * Math.cos(angle + 0.4)},{wy2 - 8 * Math.sin(angle + 0.4)}"
					fill="#fbbf24"
				/>
			{/if}
		</g>
	{/if}

	{#if true}
		{@const vA = scenario.vesselA}
		{@const headA = headingArrow(vA.x, vA.y, vA.heading, 35)}
		<g class="vessel-group" transform="translate({vA.x}, {vA.y})">
			<line x1="0" y1="0" x2={headA.ex - vA.x} y2={headA.ey - vA.y} stroke="#64748b" stroke-width="1.5" stroke-dasharray="4,3" marker-end="url(#heading-arrow)" opacity="0.6" />
			<g transform="rotate({vA.heading})">
				<path d={vesselPath(vA.type)} fill={vesselFill(vA.type, false)} stroke="#64748b" stroke-width="1" />
				{#if vA.type === 'sail'}
					<line x1="0" y1="-12" x2="0" y2="8" stroke="#94a3b8" stroke-width="1.5" />
					<path d="M0,-12 Q10,-4 0,6" fill="none" stroke="#38bdf8" stroke-width="1.5" />
				{/if}
				{#if vA.type === 'fishing'}
					<line x1="6" y1="-6" x2="18" y2="-10" stroke="#a3e635" stroke-width="1" stroke-dasharray="2,2" />
					<line x1="-6" y1="-6" x2="-18" y2="-10" stroke="#a3e635" stroke-width="1" stroke-dasharray="2,2" />
				{/if}
				{#if vA.type === 'ram'}
					<circle cx="12" cy="-8" r="3" fill="#1e293b" stroke="#fbbf24" stroke-width="1" />
					<polygon points="12,0 15,4 12,8 9,4" fill="#1e293b" stroke="#fbbf24" stroke-width="1" />
					<circle cx="12" cy="14" r="3" fill="#1e293b" stroke="#fbbf24" stroke-width="1" />
				{/if}
				{#if vA.type === 'nuc'}
					<circle cx="11" cy="-4" r="3.5" fill="#ef4444" opacity="0.9" />
					<circle cx="11" cy="6" r="3.5" fill="#ef4444" opacity="0.9" />
				{/if}
				<circle cx="-5" cy="-4" r="2.5" fill="#ef4444" opacity="0.85" />
				<circle cx="5" cy="-4" r="2.5" fill="#22c55e" opacity="0.85" />
			</g>
			<text x="0" y="26" text-anchor="middle" fill="#94a3b8" font-size="10" font-weight="500">{vA.label}</text>
		</g>
	{/if}

	{#if true}
		{@const vB = scenario.vesselB}
		{@const headB = headingArrow(vB.x, vB.y, vB.heading, 35)}
		<g class="vessel-group" transform="translate({vB.x}, {vB.y})">
			<line x1="0" y1="0" x2={headB.ex - vB.x} y2={headB.ey - vB.y} stroke="#38bdf8" stroke-width="1.5" stroke-dasharray="4,3" marker-end="url(#heading-arrow)" opacity="0.7" />
			<circle cx="0" cy="0" r="22" fill="none" stroke="#38bdf8" stroke-width="1.5" stroke-dasharray="3,3" opacity="0.4" />
			<g transform="rotate({vB.heading})">
				<path d={vesselPath(vB.type)} fill={vesselFill(vB.type, true)} stroke="#38bdf8" stroke-width="1.5" />
				{#if vB.type === 'sail'}
					<line x1="0" y1="-12" x2="0" y2="8" stroke="#e2e8f0" stroke-width="1.5" />
					<path d="M0,-12 Q10,-4 0,6" fill="none" stroke="#38bdf8" stroke-width="1.5" />
				{/if}
				<circle cx="-5" cy="-4" r="2.5" fill="#ef4444" opacity="0.85" />
				<circle cx="5" cy="-4" r="2.5" fill="#22c55e" opacity="0.85" />
			</g>
			<text x="0" y="26" text-anchor="middle" fill="#38bdf8" font-size="10" font-weight="600">{vB.label}</text>
		</g>
	{/if}

	{#if submitted}
		<path
			class="result-path"
			d={getManeuverPath(scenario)}
			fill="none"
			stroke="#22d3ee"
			stroke-width="2.5"
			stroke-dasharray="200"
			stroke-dashoffset="200"
			stroke-linecap="round"
			marker-end="url(#maneuver-arrow)"
			opacity="0.8"
		/>
	{/if}

	<g>
		<rect x="10" y={SVG_H - 65} width={SVG_W - 20} height="55" rx="8" fill="#0f172a" fill-opacity="0.85" stroke="#1e3a5f" stroke-width="1" />
		<text x="20" y={SVG_H - 42} fill="#e2e8f0" font-size="11" font-weight="500">
			{#each scenario.description.length > 90 ? [scenario.description.slice(0, 90), scenario.description.slice(90)] : [scenario.description] as line, i}
				<tspan x="20" dy={i === 0 ? 0 : 14}>{line}</tspan>
			{/each}
		</text>
	</g>
</svg>
