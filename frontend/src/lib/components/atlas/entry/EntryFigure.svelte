<script lang="ts">
	/**
	 * Renders the appropriate interactive figure for a codex entry, keyed by
	 * the entry slug. Pure dispatch — extracted from the codex entry page so
	 * the page coordinator stays small.
	 *
	 * W9-10: the slug → figure-component map is resolved lazily. Each codex
	 * entry needs at most one figure, and the previous static-import switch
	 * pulled every figure component into every entry-page chunk. Switching
	 * to a slug → name lookup + dynamic `import()` ships only the figure
	 * required by the slug being viewed.
	 */
	import type { Component } from 'svelte';

	interface Props {
		slug: string;
	}

	let { slug }: Props = $props();

	// Slug → figure-component filename (sans extension) under
	// `$lib/components/atlas/figures/`. Multiple slugs can map to the
	// same figure file because some figures are reused across several
	// related entries. Kept as a static map (not generated from globs)
	// so the slug-list is reviewable in one place.
	const FIGURE_NAME_BY_SLUG: Record<string, string> = (() => {
		const map: Record<string, string> = {};

		const assign = (name: string, slugs: readonly string[]) => {
			for (const s of slugs) map[s] = name;
		};

		assign('PointsOfSailDiagram', ['points-of-sail']);
		assign('WindVectorDiagram', ['apparent-vs-true-wind']);
		assign('HullSpeedGraph', ['hull-speed-formula', 'hull-speed-and-vmg']);
		assign('SailForceDiagram', ['sail-force-basics']);
		assign('BeaufortScaleVisual', ['beaufort-scale']);
		assign('CrossingScenarioDiagram', [
			'colregs-give-way',
			'the-crossing-situation-explained'
		]);
		assign('VesselLightsAtNight', [
			'colregs-rules-20-31-lights-and-shapes',
			'reading-vessel-lights-at-night'
		]);
		assign('PeckingOrderDiagram', ['colregs-rules-11-18-sailing-vessels-in-sight']);
		assign('SoundSignalsReference', ['colregs-rules-32-37-sound-and-light-signals']);
		assign('IalaBuoyageDiagram', ['iala-buoyage']);
		assign('ChartSymbolsReference', ['reading-a-chart', 'reading-a-nautical-chart']);
		assign('CompassRoseDiagram', [
			'compass-rose',
			'magnetic-variation',
			'magnetic-variation-and-deviation'
		]);
		assign('DeadReckoningDiagram', [
			'dead-reckoning',
			'coastal-piloting',
			'coastal-piloting-basics',
			'dead-reckoning-method'
		]);
		assign('ColdFrontDiagram', ['cold-fronts-warm-fronts-occluded']);
		assign('GlobalWindDiagram', ['trade-winds-and-doldrums']);
		assign('MobRecoveryDiagram', ['man-overboard-basics', 'crew-overboard-under-sail']);
		assign('HeavyWeatherDecisionTree', ['heavy-weather-tactics-overview']);
		assign('ColdWaterSurvivalDiagram', ['cold-water-survival']);
		assign('BowlineKnotSteps', ['the-bowline-knot']);
		assign('CleatHitchSteps', ['cleat-hitch']);
		assign('AnchorScopeDiagram', [
			'anchoring-basics',
			'anchoring-scope-and-technique',
			'anchoring-in-depth-and-current'
		]);
		assign('DockingApproachDiagram', ['docking-in-wind-and-current']);
		assign('SailTrimReference', ['sail-trim-upwind', 'sail-trim-basics']);
		assign('RigTypeComparisonDiagram', [
			'rig-types',
			'sloop-cutter-ketch-yawl',
			'sloop-rig-explained',
			'cutter-rig-explained',
			'ketch-and-yawl-divided-rigs',
			'bermudan-vs-gaff-rigs'
		]);
		assign('StartLineTacticsDiagram', [
			'racing-start-tactics',
			'the-start-line',
			'start-line-tactics'
		]);
		assign('KeelTypeComparisonDiagram', [
			'keel-types',
			'keel-type-comparison',
			'full-keel-vs-fin-keel',
			'centerboard-daggerboard-swing-keel-lifting-keel',
			'rudder-types-spade-skeg-keel-hung'
		]);
		assign('MarkRoundingDiagram', ['mark-rounding-rules', 'rounding-the-mark', 'mark-roundings']);
		assign('FigureEightKnotSteps', ['the-figure-eight-knot', 'figure-eight-knot']);
		assign('HullTypeComparisonDiagram', [
			'hull-types',
			'monohull-vs-multihull',
			'monohull-vs-catamaran',
			'displacement-vs-planing-vs-semi-displacement'
		]);
		assign('CloveHitchSteps', ['clove-hitch', 'the-clove-hitch']);
		assign('DieselEngineBasicsDiagram', [
			'diesel-engine-basics',
			'marine-diesel-essentials',
			'marine-diesel-engines-basics'
		]);
		assign('RollingHitchSteps', ['rolling-hitch', 'the-rolling-hitch']);
		assign('PfdTypesReference', ['pfd-types', 'pfd-types-and-selection', 'life-jacket-types']);
		assign('WatchScheduleDiagram', [
			'watch-keeping',
			'watch-schedule-systems',
			'watch-systems-offshore'
		]);
		assign('ElectricalSystemDiagram', [
			'marine-electrical-12v-24v',
			'alternators-solar-wind-hydro-charging'
		]);
		assign('SheetBendSteps', ['sheet-bend', 'double-sheet-bend', 'the-sheet-bend']);
		assign('AnchorBendSteps', ['anchor-bend-fishermans-bend', 'anchor-bend', 'fishermans-bend']);
		assign('RoundTurnHitchSteps', [
			'round-turn-and-two-half-hitches',
			'round-turn-two-half-hitches'
		]);
		assign('CertificationLadderDiagram', [
			'uscg-licensing-oupv-master',
			'rya-competent-crew-to-yachtmaster',
			'asa-certification-levels'
		]);
		assign('DinghyClassComparison', [
			'optimist-dinghy-history',
			'laser-ilca-complete-guide',
			'420-dinghy-class-profile',
			'international-moth-foiling-revolution',
			'hobie-cat-revolution',
			'star-class-gentlemans-yacht'
		]);
		assign('ProductionCruiserComparison', [
			'catalina-yachts-story',
			'hinckley-yachts-legacy',
			'hallberg-rassy-swedish-quality',
			'j-boats-revolution',
			'swan-nautor-finnish-luxury',
			'beneteau-and-jeanneau-french-giants',
			'island-packet-and-pacific-seacraft'
		]);
		assign('OffshoreRacingClassCards', [
			'imoca-60-class-profile',
			'class-40-accessible-offshore-racing',
			'mini-650-and-mini-transat'
		]);
		assign('FoilingExplainerDiagram', ['foiling-revolution']);
		assign('HurricaneTrackingDiagram', [
			'hurricane-season-atlantic-complete',
			'tropical-cyclones-seasons-and-tracks'
		]);
		assign('GribWindBarbReference', ['using-grib-files-practically']);
		assign('CloudIdentificationChart', ['reading-clouds-for-sailors']);
		assign('BarometerTrendsDiagram', [
			'barometer-trends-detailed',
			'barometer-reading-and-trends'
		]);
		assign('SeaBreezeCycleDiagram', [
			'sea-breezes-and-thermal-effects',
			'microclimate-effects-coastal'
		]);
		assign('HarnessAndTetherDiagram', ['harnesses-and-tethers', 'harness-and-tether-basics']);
		assign('LiferaftDeploymentDiagram', ['liferafts-ocean-vs-coastal', 'liferaft-deployment']);
		assign('FireExtinguisherClassDiagram', ['fire-at-sea', 'fire-prevention-and-response']);
		assign('EpribPlbDiagram', ['epirbs-and-plbs', 'emergency-beacons-epirb-plb']);
		assign('ShipEvolutionTimeline', [
			'egyptian-maritime-history',
			'phoenician-maritime-empire',
			'great-ocean-liners-and-end-of-sail'
		]);
		assign('FamousVesselProfile', [
			'joshua-slocum-spray',
			'robin-knox-johnston-suhaili-1968',
			'bernard-moitessier-the-long-way',
			'francis-chichester-gipsy-moth'
		]);
		assign('AgeOfSailShipComparison', [
			'clipper-ship-era',
			'british-royal-navy-age-of-sail',
			'spanish-treasure-fleets'
		]);
		assign('AmericasCupEvolution', [
			'the-americas-cup-history',
			'americas-cup-ac75-foiling-era',
			'j-class-americas-cup-giants',
			'12-metre-americas-cup-era',
			'americas-cup-ac75-foiling-monohull'
		]);

		// Region-keyed CruisingGroundMapCard slugs — handled separately
		// because the component needs a region prop.
		map['caribbean-cruising-grounds'] = 'CruisingGroundMapCard';
		map['caribbean-cruising-calendar'] = 'CruisingGroundMapCard';
		map['mediterranean-cruising-grounds'] = 'CruisingGroundMapCard';
		map['mediterranean-cruising-calendar'] = 'CruisingGroundMapCard';
		map['pacific-northwest-cruising'] = 'CruisingGroundMapCard';

		return map;
	})();

	// Per-slug region prop for the CruisingGroundMapCard.
	const CRUISING_REGION_BY_SLUG: Record<string, string> = {
		'caribbean-cruising-grounds': 'caribbean',
		'caribbean-cruising-calendar': 'caribbean',
		'mediterranean-cruising-grounds': 'mediterranean',
		'mediterranean-cruising-calendar': 'mediterranean',
		'pacific-northwest-cruising': 'pacific-nw'
	};

	// Per-slug vessel prop for the FamousVesselProfile (slug doubles as vessel id).
	const FAMOUS_VESSEL_SLUGS = new Set<string>([
		'joshua-slocum-spray',
		'robin-knox-johnston-suhaili-1968',
		'bernard-moitessier-the-long-way',
		'francis-chichester-gipsy-moth'
	]);

	type LoadedFigure = {
		component: Component<Record<string, unknown>>;
		props: Record<string, unknown>;
	};

	const figureName = $derived(FIGURE_NAME_BY_SLUG[slug] ?? null);

	const figurePromise = $derived.by<Promise<LoadedFigure | null> | null>(() => {
		if (!figureName) return null;
		const cachedName = figureName;
		const cachedSlug = slug;
		return (async () => {
			// Vite's dynamic-import analysis needs a literal directory in the
			// expression to enumerate possible chunks — `./figures/${name}.svelte`
			// gives it that bound while still emitting one chunk per figure.
			const mod = (await import(`../figures/${cachedName}.svelte`)) as {
				default: Component<Record<string, unknown>>;
			};
			const props: Record<string, unknown> = {};
			if (cachedName === 'CruisingGroundMapCard') {
				const region = CRUISING_REGION_BY_SLUG[cachedSlug];
				if (region) props.region = region;
			} else if (cachedName === 'FamousVesselProfile' && FAMOUS_VESSEL_SLUGS.has(cachedSlug)) {
				props.vessel = cachedSlug;
			}
			return { component: mod.default, props };
		})();
	});
</script>

{#if figurePromise}
	{#await figurePromise then loaded}
		{#if loaded}
			{@const Figure = loaded.component}
			<Figure {...loaded.props} />
		{/if}
	{/await}
{/if}
