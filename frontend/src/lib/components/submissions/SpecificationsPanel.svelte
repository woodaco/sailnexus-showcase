<script lang="ts">
  import { Ruler, Anchor, Settings, Users, Droplets, Info } from '@lucide/svelte';
  import * as Accordion from '$lib/components/ui/accordion';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import * as Tooltip from '$lib/components/ui/tooltip';
  import { cn } from '$lib/utils';
  import type { BoatModelSuggestionDto } from '$lib/services/apiService';

  interface Specifications {
    // Dimensions
    lengthOverall: number;
    beam?: number;
    draft?: number;
    displacement?: number;

    // Engine
    engineType?: string;
    engineMake?: string;
    engineHorsepower?: number;
    engineHours?: number;
    engineYear?: number;

    // Hull and Rig
    hullMaterial?: string;
    hullConfiguration?: string;
    rigType?: string;
    keelType?: string;

    // Accommodations
    berths?: number;
    heads?: number;
    cabins?: number;

    // Capacities
    fuelCapacity?: number;
    waterCapacity?: number;
    holdingTankCapacity?: number;
  }

  interface Props {
    specifications: Specifications;
    onchange: (specs: Specifications) => void;
    matchedBoat?: BoatModelSuggestionDto | null;
    disabled?: boolean;
  }

  let {
    specifications,
    onchange,
    matchedBoat = null,
    disabled = false
  }: Props = $props();

  // Determine which fields come from matched boat
  function isFromMatch(field: keyof Specifications): boolean {
    if (!matchedBoat) return false;
    // Map specification fields to matched boat fields
    const matchMap: Record<string, keyof BoatModelSuggestionDto> = {
      lengthOverall: 'lengthOverall',
      rigType: 'rigType',
      hullType: 'hullType'
    };
    const matchField = matchMap[field];
    return matchField ? matchedBoat[matchField] != null : false;
  }

  function updateSpec<K extends keyof Specifications>(field: K, value: Specifications[K]) {
    onchange({
      ...specifications,
      [field]: value
    });
  }

  // Input handlers for numbers
  function handleNumberInput(e: Event, field: keyof Specifications) {
    const input = e.target as HTMLInputElement;
    const value = input.value ? parseFloat(input.value) : undefined;
    updateSpec(field, value as Specifications[typeof field]);
  }

  // Input handlers for integers
  function handleIntInput(e: Event, field: keyof Specifications) {
    const input = e.target as HTMLInputElement;
    const value = input.value ? parseInt(input.value, 10) : undefined;
    updateSpec(field, value as Specifications[typeof field]);
  }

  // Input handlers for strings
  function handleTextInput(e: Event, field: keyof Specifications) {
    const input = e.target as HTMLInputElement | HTMLSelectElement;
    updateSpec(field, input.value as Specifications[typeof field]);
  }

  // Common input class
  const inputClass = cn(
    "w-full px-3 py-2 rounded-lg border bg-background text-sm",
    "focus:outline-none focus:ring-2 focus:ring-primary focus:border-transparent",
    "disabled:opacity-50 disabled:cursor-not-allowed border-input"
  );

  const selectClass = cn(inputClass, "appearance-none cursor-pointer");

  // Options for dropdowns
  const hullMaterials = ['Fiberglass', 'Steel', 'Aluminum', 'Wood', 'Carbon Fiber', 'Composite', 'Other'];
  const hullConfigurations = ['Monohull', 'Catamaran', 'Trimaran'];
  const rigTypes = ['Sloop', 'Cutter', 'Ketch', 'Yawl', 'Schooner', 'Cat Rig', 'Other'];
  const keelTypes = ['Fin', 'Full', 'Wing', 'Bulb', 'Centerboard', 'Swing', 'Shoal Draft', 'Other'];
  const engineTypes = ['Diesel', 'Gas', 'Electric', 'Hybrid', 'Outboard', 'None'];
</script>

<div class="space-y-4">
  {#if matchedBoat}
    <div class="flex items-center gap-2 p-3 bg-blue-50 dark:bg-blue-950/20 rounded-lg border border-blue-200 dark:border-blue-800">
      <Info class="w-4 h-4 text-blue-600 dark:text-blue-400 flex-shrink-0" />
      <p class="text-sm text-blue-700 dark:text-blue-300">
        Some fields are pre-filled from <strong>{matchedBoat.fullName}</strong>. You can override them with listing-specific values.
      </p>
    </div>
  {/if}

  <Accordion.Root type="multiple" class="space-y-2" value={['dimensions']}>
    <!-- Dimensions Section -->
    <Accordion.Item value="dimensions" class="border rounded-lg overflow-hidden">
      <Accordion.Trigger class="flex items-center gap-3 w-full p-4 hover:bg-muted/50 transition-colors">
        <div class="p-2 bg-blue-100 dark:bg-blue-900/30 rounded-lg">
          <Ruler class="w-4 h-4 text-blue-600 dark:text-blue-400" />
        </div>
        <div class="text-left">
          <span class="font-medium">Dimensions</span>
          <span class="text-sm text-muted-foreground ml-2">Length, Beam, Draft</span>
        </div>
      </Accordion.Trigger>
      <Accordion.Content class="p-4 pt-0 border-t">
        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          <!-- Length Overall -->
          <div class="space-y-2">
            <label class="text-sm font-medium flex items-center gap-1" for="spec-length-overall">
              Length Overall <span class="text-destructive">*</span>
              {#if isFromMatch('lengthOverall')}
                <Badge variant="secondary" class="text-xs">from model</Badge>
              {/if}
            </label>
            <div class="relative">
              <input
                id="spec-length-overall"
                type="number"
                step="0.1"
                min="10"
                max="300"
                value={specifications.lengthOverall || ''}
                oninput={(e) => handleNumberInput(e, 'lengthOverall')}
                {disabled}
                class={inputClass}
                placeholder="e.g., 38"
              />
              <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">ft</span>
            </div>
          </div>

          <!-- Beam -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-beam">Beam</label>
            <div class="relative">
              <input
                id="spec-beam"
                type="number"
                step="0.1"
                min="5"
                max="80"
                value={specifications.beam || ''}
                oninput={(e) => handleNumberInput(e, 'beam')}
                {disabled}
                class={inputClass}
                placeholder="e.g., 12.5"
              />
              <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">ft</span>
            </div>
          </div>

          <!-- Draft -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-draft">Draft</label>
            <div class="relative">
              <input
                id="spec-draft"
                type="number"
                step="0.1"
                min="0.5"
                max="20"
                value={specifications.draft || ''}
                oninput={(e) => handleNumberInput(e, 'draft')}
                {disabled}
                class={inputClass}
                placeholder="e.g., 5.5"
              />
              <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">ft</span>
            </div>
          </div>

          <!-- Displacement -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-displacement">Displacement</label>
            <div class="relative">
              <input
                id="spec-displacement"
                type="number"
                step="100"
                min="1000"
                max="500000"
                value={specifications.displacement || ''}
                oninput={(e) => handleNumberInput(e, 'displacement')}
                {disabled}
                class={inputClass}
                placeholder="e.g., 18000"
              />
              <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">lbs</span>
            </div>
          </div>
        </div>
      </Accordion.Content>
    </Accordion.Item>

    <!-- Hull & Rig Section -->
    <Accordion.Item value="hull-rig" class="border rounded-lg overflow-hidden">
      <Accordion.Trigger class="flex items-center gap-3 w-full p-4 hover:bg-muted/50 transition-colors">
        <div class="p-2 bg-green-100 dark:bg-green-900/30 rounded-lg">
          <Anchor class="w-4 h-4 text-green-600 dark:text-green-400" />
        </div>
        <div class="text-left">
          <span class="font-medium">Hull & Rig</span>
          <span class="text-sm text-muted-foreground ml-2">Material, Configuration, Keel</span>
        </div>
      </Accordion.Trigger>
      <Accordion.Content class="p-4 pt-0 border-t">
        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          <!-- Hull Material -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-hull-material">Hull Material</label>
            <select
              id="spec-hull-material"
              value={specifications.hullMaterial || ''}
              onchange={(e) => handleTextInput(e, 'hullMaterial')}
              {disabled}
              class={selectClass}
            >
              <option value="">Select material</option>
              {#each hullMaterials as material}
                <option value={material}>{material}</option>
              {/each}
            </select>
          </div>

          <!-- Hull Configuration -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-hull-config">Hull Configuration</label>
            <select
              id="spec-hull-config"
              value={specifications.hullConfiguration || ''}
              onchange={(e) => handleTextInput(e, 'hullConfiguration')}
              {disabled}
              class={selectClass}
            >
              <option value="">Select configuration</option>
              {#each hullConfigurations as config}
                <option value={config}>{config}</option>
              {/each}
            </select>
          </div>

          <!-- Rig Type -->
          <div class="space-y-2">
            <label class="text-sm font-medium flex items-center gap-1" for="spec-rig-type">
              Rig Type
              {#if isFromMatch('rigType')}
                <Badge variant="secondary" class="text-xs">from model</Badge>
              {/if}
            </label>
            <select
              id="spec-rig-type"
              value={specifications.rigType || ''}
              onchange={(e) => handleTextInput(e, 'rigType')}
              {disabled}
              class={selectClass}
            >
              <option value="">Select rig type</option>
              {#each rigTypes as rig}
                <option value={rig}>{rig}</option>
              {/each}
            </select>
          </div>

          <!-- Keel Type -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-keel-type">Keel Type</label>
            <select
              id="spec-keel-type"
              value={specifications.keelType || ''}
              onchange={(e) => handleTextInput(e, 'keelType')}
              {disabled}
              class={selectClass}
            >
              <option value="">Select keel type</option>
              {#each keelTypes as keel}
                <option value={keel}>{keel}</option>
              {/each}
            </select>
          </div>
        </div>
      </Accordion.Content>
    </Accordion.Item>

    <!-- Engine Section -->
    <Accordion.Item value="engine" class="border rounded-lg overflow-hidden">
      <Accordion.Trigger class="flex items-center gap-3 w-full p-4 hover:bg-muted/50 transition-colors">
        <div class="p-2 bg-orange-100 dark:bg-orange-900/30 rounded-lg">
          <Settings class="w-4 h-4 text-orange-600 dark:text-orange-400" />
        </div>
        <div class="text-left">
          <span class="font-medium">Engine</span>
          <span class="text-sm text-muted-foreground ml-2">Type, Power, Hours</span>
        </div>
      </Accordion.Trigger>
      <Accordion.Content class="p-4 pt-0 border-t">
        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-4">
          <!-- Engine Type -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-engine-type">Engine Type</label>
            <select
              id="spec-engine-type"
              value={specifications.engineType || ''}
              onchange={(e) => handleTextInput(e, 'engineType')}
              {disabled}
              class={selectClass}
            >
              <option value="">Select type</option>
              {#each engineTypes as type}
                <option value={type}>{type}</option>
              {/each}
            </select>
          </div>

          <!-- Engine Make -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-engine-make">Engine Make</label>
            <input
              id="spec-engine-make"
              type="text"
              value={specifications.engineMake || ''}
              oninput={(e) => handleTextInput(e, 'engineMake')}
              {disabled}
              class={inputClass}
              placeholder="e.g., Yanmar"
            />
          </div>

          <!-- Horsepower -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-horsepower">Horsepower</label>
            <div class="relative">
              <input
                id="spec-horsepower"
                type="number"
                min="0"
                max="2000"
                value={specifications.engineHorsepower || ''}
                oninput={(e) => handleIntInput(e, 'engineHorsepower')}
                {disabled}
                class={inputClass}
                placeholder="e.g., 55"
              />
              <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">hp</span>
            </div>
          </div>

          <!-- Engine Hours -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-engine-hours">Engine Hours</label>
            <div class="relative">
              <input
                id="spec-engine-hours"
                type="number"
                min="0"
                max="50000"
                value={specifications.engineHours || ''}
                oninput={(e) => handleIntInput(e, 'engineHours')}
                {disabled}
                class={inputClass}
                placeholder="e.g., 1200"
              />
              <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">hrs</span>
            </div>
          </div>

          <!-- Engine Year -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-engine-year">Engine Year</label>
            <input
              id="spec-engine-year"
              type="number"
              min="1950"
              max={new Date().getFullYear()}
              value={specifications.engineYear || ''}
              oninput={(e) => handleIntInput(e, 'engineYear')}
              {disabled}
              class={inputClass}
              placeholder="e.g., 2018"
            />
          </div>
        </div>
      </Accordion.Content>
    </Accordion.Item>

    <!-- Accommodations Section -->
    <Accordion.Item value="accommodations" class="border rounded-lg overflow-hidden">
      <Accordion.Trigger class="flex items-center gap-3 w-full p-4 hover:bg-muted/50 transition-colors">
        <div class="p-2 bg-purple-100 dark:bg-purple-900/30 rounded-lg">
          <Users class="w-4 h-4 text-purple-600 dark:text-purple-400" />
        </div>
        <div class="text-left">
          <span class="font-medium">Accommodations</span>
          <span class="text-sm text-muted-foreground ml-2">Berths, Cabins, Heads</span>
        </div>
      </Accordion.Trigger>
      <Accordion.Content class="p-4 pt-0 border-t">
        <div class="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <!-- Berths -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-berths">Berths</label>
            <input
              id="spec-berths"
              type="number"
              min="0"
              max="20"
              value={specifications.berths || ''}
              oninput={(e) => handleIntInput(e, 'berths')}
              {disabled}
              class={inputClass}
              placeholder="e.g., 6"
            />
          </div>

          <!-- Cabins -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-cabins">Cabins</label>
            <input
              id="spec-cabins"
              type="number"
              min="0"
              max="10"
              value={specifications.cabins || ''}
              oninput={(e) => handleIntInput(e, 'cabins')}
              {disabled}
              class={inputClass}
              placeholder="e.g., 3"
            />
          </div>

          <!-- Heads -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-heads">Heads</label>
            <input
              id="spec-heads"
              type="number"
              min="0"
              max="10"
              value={specifications.heads || ''}
              oninput={(e) => handleIntInput(e, 'heads')}
              {disabled}
              class={inputClass}
              placeholder="e.g., 2"
            />
          </div>
        </div>
      </Accordion.Content>
    </Accordion.Item>

    <!-- Capacities Section -->
    <Accordion.Item value="capacities" class="border rounded-lg overflow-hidden">
      <Accordion.Trigger class="flex items-center gap-3 w-full p-4 hover:bg-muted/50 transition-colors">
        <div class="p-2 bg-cyan-100 dark:bg-cyan-900/30 rounded-lg">
          <Droplets class="w-4 h-4 text-cyan-600 dark:text-cyan-400" />
        </div>
        <div class="text-left">
          <span class="font-medium">Capacities</span>
          <span class="text-sm text-muted-foreground ml-2">Fuel, Water, Holding</span>
        </div>
      </Accordion.Trigger>
      <Accordion.Content class="p-4 pt-0 border-t">
        <div class="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <!-- Fuel Capacity -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-fuel-capacity">Fuel Capacity</label>
            <div class="relative">
              <input
                id="spec-fuel-capacity"
                type="number"
                min="0"
                max="2000"
                value={specifications.fuelCapacity || ''}
                oninput={(e) => handleNumberInput(e, 'fuelCapacity')}
                {disabled}
                class={inputClass}
                placeholder="e.g., 50"
              />
              <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">gal</span>
            </div>
          </div>

          <!-- Water Capacity -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-water-capacity">Water Capacity</label>
            <div class="relative">
              <input
                id="spec-water-capacity"
                type="number"
                min="0"
                max="1000"
                value={specifications.waterCapacity || ''}
                oninput={(e) => handleNumberInput(e, 'waterCapacity')}
                {disabled}
                class={inputClass}
                placeholder="e.g., 100"
              />
              <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">gal</span>
            </div>
          </div>

          <!-- Holding Tank -->
          <div class="space-y-2">
            <label class="text-sm font-medium" for="spec-holding-tank">Holding Tank</label>
            <div class="relative">
              <input
                id="spec-holding-tank"
                type="number"
                min="0"
                max="100"
                value={specifications.holdingTankCapacity || ''}
                oninput={(e) => handleNumberInput(e, 'holdingTankCapacity')}
                {disabled}
                class={inputClass}
                placeholder="e.g., 25"
              />
              <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">gal</span>
            </div>
          </div>
        </div>
      </Accordion.Content>
    </Accordion.Item>
  </Accordion.Root>
</div>
