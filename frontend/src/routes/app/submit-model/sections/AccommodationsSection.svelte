<script lang="ts">
  import { Users } from '@lucide/svelte';
  import * as Accordion from '$lib/components/ui/accordion';
  import { submissionStore } from '$lib/stores/submissionStore.svelte';

  interface Props {
    inputClass: string;
  }

  let { inputClass }: Props = $props();
  let draft = $derived(submissionStore.modelDraft);
</script>

<Accordion.Item value="accommodations" class="border rounded-lg overflow-hidden bg-card">
  <Accordion.Trigger class="flex items-center gap-3 w-full p-4 hover:bg-muted/50 transition-colors">
    <div class="p-2 bg-purple-100 dark:bg-purple-900/30 rounded-lg">
      <Users class="w-4 h-4 text-purple-600 dark:text-purple-400" />
    </div>
    <span class="font-medium">Accommodations & Capacities</span>
  </Accordion.Trigger>
  <Accordion.Content class="p-4 pt-0 border-t">
    <div class="grid grid-cols-2 sm:grid-cols-4 gap-4">
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-berths">Berths</label>
        <input
          id="model-berths"
          type="number"
          min="0"
          max="99"
          value={draft.berths || ''}
          oninput={(e) => submissionStore.updateModelDraft('berths', parseInt((e.target as HTMLInputElement).value) || null)}
          class={inputClass}
          placeholder="6"
        />
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-cabins">Cabins</label>
        <input
          id="model-cabins"
          type="number"
          min="0"
          max="99"
          value={draft.cabins || ''}
          oninput={(e) => submissionStore.updateModelDraft('cabins', parseInt((e.target as HTMLInputElement).value) || null)}
          class={inputClass}
          placeholder="3"
        />
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-heads">Heads</label>
        <input
          id="model-heads"
          type="number"
          min="0"
          max="99"
          value={draft.heads || ''}
          oninput={(e) => submissionStore.updateModelDraft('heads', parseInt((e.target as HTMLInputElement).value) || null)}
          class={inputClass}
          placeholder="2"
        />
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-fuel-capacity">Fuel Capacity</label>
        <div class="relative">
          <input
            id="model-fuel-capacity"
            type="number"
            min="0"
            max="999999"
            value={draft.fuelCapacity || ''}
            oninput={(e) => submissionStore.updateModelDraft('fuelCapacity', parseFloat((e.target as HTMLInputElement).value) || null)}
            class={inputClass}
            placeholder="50"
          />
          <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">gal</span>
        </div>
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-water-capacity">Water Capacity</label>
        <div class="relative">
          <input
            id="model-water-capacity"
            type="number"
            min="0"
            max="999999"
            value={draft.waterCapacity || ''}
            oninput={(e) => submissionStore.updateModelDraft('waterCapacity', parseFloat((e.target as HTMLInputElement).value) || null)}
            class={inputClass}
            placeholder="100"
          />
          <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">gal</span>
        </div>
      </div>
    </div>
  </Accordion.Content>
</Accordion.Item>
