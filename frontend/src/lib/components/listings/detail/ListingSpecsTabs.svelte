<script lang="ts">
  import Card from '$lib/components/ui/Card.svelte';
  import GlossaryText from '$lib/components/atlas/GlossaryText.svelte';
  import {
    formatFeet,
    formatInches,
    formatPounds,
    formatSquareFeet,
    formatGallons,
    formatKnots,
    formatHorsepower,
    formatMeasurement,
    type Measurement,
    type UnitPreference
  } from '$lib/utils/unitFormat';
  import type { BoatListing } from '$lib/types/boat';

  interface Props {
    boat: BoatListing;
    activeTab: string;
    unitPref: UnitPreference;
    onTabChange: (tab: string) => void;
  }

  const { boat, activeTab, unitPref, onTabChange }: Props = $props();

  function pickMeasurement(obj: unknown, key: string): Measurement | null {
    if (!obj || typeof obj !== 'object') return null;
    const v = (obj as Record<string, unknown>)[key];
    if (!v || typeof v !== 'object') return null;
    const m = v as { value?: unknown; unit?: unknown };
    if (typeof m.unit !== 'string') return null;
    if (typeof m.value !== 'number' && typeof m.value !== 'string') return null;
    return { value: m.value, unit: m.unit };
  }

  function fmtLength(measured: Measurement | null | undefined, fallback: number | null | undefined) {
    if (measured) return formatMeasurement(measured, unitPref);
    const f = formatFeet(fallback);
    return f && unitPref === 'metric'
      ? { primary: f.secondary, secondary: f.primary, display: `${f.secondary} (${f.primary})` }
      : f;
  }

  function fmtWeight(measured: Measurement | null | undefined, fallback: number | null | undefined) {
    if (measured) return formatMeasurement(measured, unitPref);
    const p = formatPounds(fallback);
    return p && unitPref === 'metric'
      ? { primary: p.secondary, secondary: p.primary, display: `${p.secondary} (${p.primary})` }
      : p;
  }

  const m = $derived(boat.boat);
  const hasDimensions = $derived(boat.lengthOverall || m?.lengthOverall || boat.lengthWaterline || m?.lengthWaterline || boat.beam || m?.beam || boat.draft || m?.draft || boat.freeboard || boat.displacement || m?.displacement || boat.ballast || m?.ballast || boat.ballastType || m?.ballastType || boat.displacementRatio || m?.displacementLengthRatio || boat.sailAreaDisplacementRatio || m?.sailAreaDisplacementRatio);
  const hasConstruction = $derived(boat.hullMaterial || m?.hullMaterial || boat.hullType || m?.hullTypeDetailed || boat.keelType || m?.keelType || boat.rudderType || boat.rigType || m?.riggingTypeDetailed || boat.designer || m?.designer || boat.builder || m?.builder || boat.hullNumber);
  const hasSystems = $derived(boat.engineType || m?.engineType || boat.engineMake || m?.engine || boat.engineHours || boat.engineHP || m?.engineHP || boat.fuelCapacity || m?.fuelCapacity || boat.waterCapacity || m?.waterCapacity || boat.holdingCapacity || m?.holdingCapacity || boat.berths || m?.berths || boat.heads || m?.heads || boat.cabins || m?.cabins);
  const hasPerformance = $derived(boat.sailArea || m?.sailArea || boat.mainSailArea || m?.sailAreaMain || boat.jibArea || m?.sailAreaJib || boat.spinnakerArea || m?.sailAreaSpinnaker || boat.phrfRating || boat.capsizeScreening || m?.capsizeScreeningFormula || boat.motionComfort || m?.comfortRatio || boat.bridgedeckClearance || m?.hullSpeed);

  const availableTabs = ['Dimensions', 'Construction', 'Systems', 'Performance'];
  const tabHasData = $derived({
    Dimensions: !!hasDimensions,
    Construction: !!hasConstruction,
    Systems: !!hasSystems,
    Performance: !!hasPerformance
  });
  const effectiveTab = $derived(availableTabs.includes(activeTab) ? activeTab : availableTabs[0]);
</script>

<Card data-testid="specifications" class="hover:shadow-md transition-shadow duration-300">
  <div class="p-6">
    <div class="flex items-center justify-between">
      <h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-6">Complete Specifications</h2>
      {#if m}
        <a href="/app/boats/{boat.boatId}" class="text-sm text-ocean-600 dark:text-ocean-400 hover:underline font-medium">
          View Full Model Details &rarr;
        </a>
      {/if}
    </div>
  </div>

  <div class="border-t border-border dark:border-neutral-800">
    <div class="flex flex-wrap justify-center sm:justify-start space-x-4 sm:space-x-8 px-4 sm:px-6 lg:px-8 overflow-x-auto pb-2">
      {#each availableTabs as tab}
        <button type="button"
          onclick={() => onTabChange(tab)}
          class="py-3 border-b-2 text-sm sm:text-base transition-all duration-200 ease-in-out whitespace-nowrap hover:scale-[1.02] active:scale-[0.98]
            {effectiveTab === tab
              ? 'border-ocean-500 text-ocean-600 dark:text-ocean-400 font-medium'
              : 'border-transparent text-neutral-500 dark:text-neutral-400 hover:text-neutral-700 dark:hover:text-neutral-200'}"
        >
          {tab}
        </button>
      {/each}
    </div>
  </div>

  <div class="p-6">
    {#if effectiveTab === 'Dimensions'}
      {#if !tabHasData.Dimensions}
        <p class="text-neutral-500 dark:text-neutral-400 italic">No Dimensions data available for this boat.</p>
      {:else}
        {@const loa = fmtLength(pickMeasurement(boat, 'lengthOverallMeasurement'), boat.lengthOverall ?? m?.lengthOverall)}
        {@const lwl = fmtLength(null, boat.lengthWaterline ?? m?.lengthWaterline)}
        {@const beamFmt = fmtLength(pickMeasurement(boat, 'beamMeasurement'), boat.beam ?? m?.beam)}
        {@const draftFmt = fmtLength(pickMeasurement(boat, 'draftMeasurement'), boat.draft ?? m?.draft)}
        {@const freeboardFmt = fmtLength(null, boat.freeboard)}
        {@const dispFmt = fmtWeight(pickMeasurement(boat, 'displacementMeasurement'), boat.displacement ?? m?.displacement)}
        {@const ballastFmt = fmtWeight(pickMeasurement(boat, 'ballastMeasurement'), boat.ballast ?? m?.ballast)}
        <div class="grid grid-cols-1 md:grid-cols-2 gap-6">
          <div class="space-y-4">
            {#if loa}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Length Overall (LOA)</span>
                <span class="font-medium text-neutral-900 dark:text-white">{loa.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({loa.secondary})</span></span>
              </div>
            {/if}
            {#if lwl}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Length on Waterline (LWL)</span>
                <span class="font-medium text-neutral-900 dark:text-white">{lwl.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({lwl.secondary})</span></span>
              </div>
            {/if}
            {#if beamFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Beam</span>
                <span class="font-medium text-neutral-900 dark:text-white">{beamFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({beamFmt.secondary})</span></span>
              </div>
            {/if}
            {#if draftFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Draft</span>
                <span class="font-medium text-neutral-900 dark:text-white">{draftFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({draftFmt.secondary})</span></span>
              </div>
            {/if}
            {#if freeboardFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Freeboard</span>
                <span class="font-medium text-neutral-900 dark:text-white">{freeboardFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({freeboardFmt.secondary})</span></span>
              </div>
            {/if}
          </div>

          <div class="space-y-4">
            {#if dispFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Displacement</span>
                <span class="font-medium text-neutral-900 dark:text-white">{dispFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({dispFmt.secondary})</span></span>
              </div>
            {/if}
            {#if ballastFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Ballast</span>
                <span class="font-medium text-neutral-900 dark:text-white">{ballastFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({ballastFmt.secondary})</span></span>
              </div>
            {/if}
            {#if boat.ballastType || m?.ballastType}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Ballast Type</span>
                <span class="font-medium text-neutral-900 dark:text-white"><GlossaryText text={boat.ballastType || m?.ballastType || ''} /></span>
              </div>
            {/if}
            {#if boat.displacementRatio || m?.displacementLengthRatio}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Displacement/Length Ratio</span>
                <span class="font-medium text-neutral-900 dark:text-white">{boat.displacementRatio || m?.displacementLengthRatio}</span>
              </div>
            {/if}
            {#if boat.sailAreaDisplacementRatio || m?.sailAreaDisplacementRatio}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Sail Area/Displacement</span>
                <span class="font-medium text-neutral-900 dark:text-white">{boat.sailAreaDisplacementRatio || m?.sailAreaDisplacementRatio}</span>
              </div>
            {/if}
          </div>
        </div>
      {/if}

    {:else if effectiveTab === 'Construction'}
      {#if !tabHasData.Construction}
        <p class="text-neutral-500 dark:text-neutral-400 italic">No Construction data available for this boat.</p>
      {:else}
        <div class="grid grid-cols-1 md:grid-cols-2 gap-6">
          <div class="space-y-4">
            {#if boat.hullMaterial || m?.hullMaterial}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Hull Material</span>
                <span class="font-medium text-neutral-900 dark:text-white"><GlossaryText text={boat.hullMaterial || m?.hullMaterial || ''} /></span>
              </div>
            {/if}
            {#if boat.hullType || m?.hullTypeDetailed}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Hull Type</span>
                <span class="font-medium text-neutral-900 dark:text-white"><GlossaryText text={boat.hullType || m?.hullTypeDetailed || ''} /></span>
              </div>
            {/if}
            {#if boat.keelType || m?.keelType}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Keel Type</span>
                <span class="font-medium text-neutral-900 dark:text-white"><GlossaryText text={boat.keelType || m?.keelType || ''} /></span>
              </div>
            {/if}
            {#if boat.rudderType}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Rudder Type</span>
                <span class="font-medium text-neutral-900 dark:text-white"><GlossaryText text={boat.rudderType} /></span>
              </div>
            {/if}
          </div>

          <div class="space-y-4">
            {#if boat.rigType || m?.riggingTypeDetailed}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Rig Type</span>
                <span class="font-medium text-neutral-900 dark:text-white"><GlossaryText text={boat.rigType || m?.riggingTypeDetailed || ''} /></span>
              </div>
            {/if}
            {#if boat.designer || m?.designer}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Designer</span>
                <span class="font-medium text-neutral-900 dark:text-white"><GlossaryText text={boat.designer || m?.designerFull || m?.designer || ''} /></span>
              </div>
            {/if}
            {#if boat.builder || m?.builder}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Builder</span>
                <span class="font-medium text-neutral-900 dark:text-white"><GlossaryText text={boat.builder || m?.builder || ''} /></span>
              </div>
            {/if}
            {#if boat.hullNumber}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Hull Number</span>
                <span class="font-medium text-neutral-900 dark:text-white">{boat.hullNumber}</span>
              </div>
            {/if}
            {#if m?.yearIntroduced || m?.yearDiscontinued}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Production Years</span>
                <span class="font-medium text-neutral-900 dark:text-white">{m.yearIntroduced || '?'} &ndash; {m.yearDiscontinued || 'Present'}</span>
              </div>
            {/if}
            {#if m?.unitsBuilt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Units Built</span>
                <span class="font-medium text-neutral-900 dark:text-white">{m.unitsBuilt.toLocaleString()}</span>
              </div>
            {/if}
          </div>
        </div>
      {/if}

    {:else if effectiveTab === 'Systems'}
      {#if !tabHasData.Systems}
        <p class="text-neutral-500 dark:text-neutral-400 italic">No Systems data available for this boat.</p>
      {:else}
        {@const hpFmt = formatHorsepower(boat.engineHP ?? m?.engineHP)}
        {@const fuelFmt = formatGallons(boat.fuelCapacity ?? m?.fuelCapacity)}
        {@const waterFmt = formatGallons(boat.waterCapacity ?? m?.waterCapacity)}
        {@const holdingFmt = formatGallons(boat.holdingCapacity ?? m?.holdingCapacity)}
        <div class="grid grid-cols-1 md:grid-cols-2 gap-6">
          <div class="space-y-4">
            {#if boat.engineType || m?.engineType}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Engine Type</span>
                <span class="font-medium text-neutral-900 dark:text-white"><GlossaryText text={boat.engineType || m?.engineType || ''} /></span>
              </div>
            {/if}
            {#if boat.engineMake || m?.engine}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Engine Make/Model</span>
                <span class="font-medium text-neutral-900 dark:text-white"><GlossaryText text={boat.engineMake || m?.engine || ''} /></span>
              </div>
            {/if}
            {#if boat.engineHours}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Engine Hours</span>
                <span class="font-medium text-neutral-900 dark:text-white">{boat.engineHours}</span>
              </div>
            {/if}
            {#if hpFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Horsepower</span>
                <span class="font-medium text-neutral-900 dark:text-white">{hpFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({hpFmt.secondary})</span></span>
              </div>
            {/if}
            {#if fuelFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Fuel Capacity</span>
                <span class="font-medium text-neutral-900 dark:text-white">{fuelFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({fuelFmt.secondary})</span></span>
              </div>
            {/if}
          </div>

          <div class="space-y-4">
            {#if waterFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Water Capacity</span>
                <span class="font-medium text-neutral-900 dark:text-white">{waterFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({waterFmt.secondary})</span></span>
              </div>
            {/if}
            {#if holdingFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Holding Tank</span>
                <span class="font-medium text-neutral-900 dark:text-white">{holdingFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({holdingFmt.secondary})</span></span>
              </div>
            {/if}
            {#if boat.berths || m?.berths}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Berths</span>
                <span class="font-medium text-neutral-900 dark:text-white">{boat.berths || m?.berths}</span>
              </div>
            {/if}
            {#if boat.heads || m?.heads}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Heads</span>
                <span class="font-medium text-neutral-900 dark:text-white">{boat.heads || m?.heads}</span>
              </div>
            {/if}
            {#if boat.cabins || m?.cabins}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Cabins</span>
                <span class="font-medium text-neutral-900 dark:text-white">{boat.cabins || m?.cabins}</span>
              </div>
            {/if}
          </div>
        </div>
      {/if}

    {:else if effectiveTab === 'Performance'}
      {#if !tabHasData.Performance}
        <p class="text-neutral-500 dark:text-neutral-400 italic">No Performance data available for this boat.</p>
      {:else}
        {@const sailFmt = formatSquareFeet(boat.sailArea ?? m?.sailArea)}
        {@const mainFmt = formatSquareFeet(boat.mainSailArea ?? m?.sailAreaMain)}
        {@const jibFmt = formatSquareFeet(boat.jibArea ?? m?.sailAreaJib)}
        {@const spinFmt = formatSquareFeet(boat.spinnakerArea ?? m?.sailAreaSpinnaker)}
        {@const bridgeFmt = formatInches(boat.bridgedeckClearance)}
        {@const hullSpeedFmt = formatKnots(m?.hullSpeed)}
        <div class="grid grid-cols-1 md:grid-cols-2 gap-6">
          <div class="space-y-4">
            {#if sailFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Sail Area (Main + Jib)</span>
                <span class="font-medium text-neutral-900 dark:text-white">{sailFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({sailFmt.secondary})</span></span>
              </div>
            {/if}
            {#if mainFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Main Sail Area</span>
                <span class="font-medium text-neutral-900 dark:text-white">{mainFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({mainFmt.secondary})</span></span>
              </div>
            {/if}
            {#if jibFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Jib Area</span>
                <span class="font-medium text-neutral-900 dark:text-white">{jibFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({jibFmt.secondary})</span></span>
              </div>
            {/if}
            {#if spinFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Spinnaker Area</span>
                <span class="font-medium text-neutral-900 dark:text-white">{spinFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({spinFmt.secondary})</span></span>
              </div>
            {/if}
          </div>

          <div class="space-y-4">
            {#if boat.phrfRating}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">PHRF Rating</span>
                <span class="font-medium text-neutral-900 dark:text-white">{boat.phrfRating}</span>
              </div>
            {/if}
            {#if boat.capsizeScreening || m?.capsizeScreeningFormula}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Capsize Screening</span>
                <span class="font-medium text-neutral-900 dark:text-white">{boat.capsizeScreening || m?.capsizeScreeningFormula}</span>
              </div>
            {/if}
            {#if boat.motionComfort || m?.comfortRatio}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">{m?.comfortRatio && !boat.motionComfort ? 'Comfort Ratio' : 'Motion Comfort'}</span>
                <span class="font-medium text-neutral-900 dark:text-white">{boat.motionComfort || m?.comfortRatio}</span>
              </div>
            {/if}
            {#if bridgeFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Bridgedeck Clearance</span>
                <span class="font-medium text-neutral-900 dark:text-white">{bridgeFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({bridgeFmt.secondary})</span></span>
              </div>
            {/if}
            {#if hullSpeedFmt}
              <div class="flex justify-between py-2 border-b border-neutral-100 dark:border-neutral-800 hover:bg-muted/20 rounded px-1 -mx-1 transition-colors duration-150">
                <span class="text-neutral-600 dark:text-neutral-400">Hull Speed</span>
                <span class="font-medium text-neutral-900 dark:text-white">{hullSpeedFmt.primary} <span class="text-neutral-500 dark:text-neutral-400 font-normal">({hullSpeedFmt.secondary})</span></span>
              </div>
            {/if}
          </div>
        </div>
      {/if}
    {/if}
  </div>
</Card>
