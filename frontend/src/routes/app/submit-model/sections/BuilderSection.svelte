<script lang="ts">
  import { Award } from '@lucide/svelte';
  import * as Accordion from '$lib/components/ui/accordion';
  import { submissionStore } from '$lib/stores/submissionStore.svelte';

  interface Props {
    inputClass: string;
    selectClass: string;
  }

  let { inputClass, selectClass }: Props = $props();
  let draft = $derived(submissionStore.modelDraft);

  const buildQualities = ['Production', 'Semi-Custom', 'Custom'];
</script>

<Accordion.Item value="builder" class="border rounded-lg overflow-hidden bg-card">
  <Accordion.Trigger class="flex items-center gap-3 w-full p-4 hover:bg-muted/50 transition-colors">
    <div class="p-2 bg-amber-100 dark:bg-amber-900/30 rounded-lg">
      <Award class="w-4 h-4 text-amber-600 dark:text-amber-400" />
    </div>
    <span class="font-medium">Designer & Builder</span>
  </Accordion.Trigger>
  <Accordion.Content class="p-4 pt-0 border-t">
    <div class="grid grid-cols-1 sm:grid-cols-2 gap-4">
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-designer">Designer</label>
        <input
          id="model-designer"
          type="text"
          value={draft.designer}
          oninput={(e) => submissionStore.updateModelDraft('designer', (e.target as HTMLInputElement).value)}
          class={inputClass}
          placeholder="e.g., Gerry Douglas"
        />
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-builder">Builder</label>
        <input
          id="model-builder"
          type="text"
          value={draft.builder}
          oninput={(e) => submissionStore.updateModelDraft('builder', (e.target as HTMLInputElement).value)}
          class={inputClass}
          placeholder="e.g., Catalina Yachts"
        />
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-build-quality">Build Quality</label>
        <select
          id="model-build-quality"
          value={draft.buildQuality}
          onchange={(e) => submissionStore.updateModelDraft('buildQuality', (e.target as HTMLSelectElement).value)}
          class={selectClass}
        >
          <option value="">Select...</option>
          {#each buildQualities as quality}
            <option value={quality}>{quality}</option>
          {/each}
        </select>
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-units-built">Units Built</label>
        <input
          id="model-units-built"
          type="number"
          min="0"
          max="999999"
          value={draft.unitsBuilt || ''}
          oninput={(e) => submissionStore.updateModelDraft('unitsBuilt', parseInt((e.target as HTMLInputElement).value) || null)}
          class={inputClass}
          placeholder="e.g., 350"
        />
      </div>
    </div>
  </Accordion.Content>
</Accordion.Item>
