<script lang="ts">
  import { Anchor } from '@lucide/svelte';
  import * as Accordion from '$lib/components/ui/accordion';
  import { submissionStore } from '$lib/stores/submissionStore.svelte';

  interface Props {
    selectClass: string;
  }

  let { selectClass }: Props = $props();
  let draft = $derived(submissionStore.modelDraft);

  const hullTypes = ['Monohull', 'Catamaran', 'Trimaran'];
  const hullMaterials = ['Fiberglass', 'Steel', 'Aluminum', 'Wood', 'Carbon Fiber', 'Composite', 'Other'];
  const rigTypes = ['Sloop', 'Cutter', 'Ketch', 'Yawl', 'Schooner', 'Cat Rig', 'Other'];
  const keelTypes = ['Fin', 'Full', 'Wing', 'Bulb', 'Centerboard', 'Swing', 'Shoal Draft', 'Other'];
</script>

<Accordion.Item value="hull" class="border rounded-lg overflow-hidden bg-card">
  <Accordion.Trigger class="flex items-center gap-3 w-full p-4 hover:bg-muted/50 transition-colors">
    <div class="p-2 bg-green-100 dark:bg-green-900/30 rounded-lg">
      <Anchor class="w-4 h-4 text-green-600 dark:text-green-400" />
    </div>
    <span class="font-medium">Hull & Configuration</span>
  </Accordion.Trigger>
  <Accordion.Content class="p-4 pt-0 border-t">
    <div class="grid grid-cols-2 sm:grid-cols-4 gap-4">
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-hull-type">Hull Type</label>
        <select
          id="model-hull-type"
          value={draft.hullType}
          onchange={(e) => submissionStore.updateModelDraft('hullType', (e.target as HTMLSelectElement).value)}
          class={selectClass}
        >
          <option value="">Select...</option>
          {#each hullTypes as type}
            <option value={type}>{type}</option>
          {/each}
        </select>
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-hull-material">Hull Material</label>
        <select
          id="model-hull-material"
          value={draft.hullMaterial}
          onchange={(e) => submissionStore.updateModelDraft('hullMaterial', (e.target as HTMLSelectElement).value)}
          class={selectClass}
        >
          <option value="">Select...</option>
          {#each hullMaterials as material}
            <option value={material}>{material}</option>
          {/each}
        </select>
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-keel-type">Keel Type</label>
        <select
          id="model-keel-type"
          value={draft.keelType}
          onchange={(e) => submissionStore.updateModelDraft('keelType', (e.target as HTMLSelectElement).value)}
          class={selectClass}
        >
          <option value="">Select...</option>
          {#each keelTypes as keel}
            <option value={keel}>{keel}</option>
          {/each}
        </select>
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-rig-type">Rig Type</label>
        <select
          id="model-rig-type"
          value={draft.rigType}
          onchange={(e) => submissionStore.updateModelDraft('rigType', (e.target as HTMLSelectElement).value)}
          class={selectClass}
        >
          <option value="">Select...</option>
          {#each rigTypes as rig}
            <option value={rig}>{rig}</option>
          {/each}
        </select>
      </div>
    </div>
  </Accordion.Content>
</Accordion.Item>
