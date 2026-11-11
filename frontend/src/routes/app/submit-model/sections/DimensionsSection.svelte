<script lang="ts">
  import { Ruler } from '@lucide/svelte';
  import * as Accordion from '$lib/components/ui/accordion';
  import { submissionStore } from '$lib/stores/submissionStore.svelte';

  interface Props {
    inputClass: string;
  }

  let { inputClass }: Props = $props();
  let draft = $derived(submissionStore.modelDraft);
</script>

<Accordion.Item value="dimensions" class="border rounded-lg overflow-hidden bg-card">
  <Accordion.Trigger class="flex items-center gap-3 w-full p-4 hover:bg-muted/50 transition-colors">
    <div class="p-2 bg-blue-100 dark:bg-blue-900/30 rounded-lg">
      <Ruler class="w-4 h-4 text-blue-600 dark:text-blue-400" />
    </div>
    <span class="font-medium">Dimensions</span>
  </Accordion.Trigger>
  <Accordion.Content class="p-4 pt-0 border-t">
    <div class="grid grid-cols-2 sm:grid-cols-4 gap-4">
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-length-overall">Length Overall <span class="text-destructive">*</span></label>
        <div class="relative">
          <input
            id="model-length-overall"
            type="number"
            step="0.1"
            min="1"
            max="1000"
            value={draft.lengthOverall || ''}
            oninput={(e) => submissionStore.updateModelDraft('lengthOverall', parseFloat((e.target as HTMLInputElement).value) || null)}
            class={inputClass}
            placeholder="38"
          />
          <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">ft</span>
        </div>
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-lwl">LWL</label>
        <div class="relative">
          <input
            id="model-lwl"
            type="number"
            step="0.1"
            min="1"
            max="1000"
            value={draft.lengthWaterline || ''}
            oninput={(e) => submissionStore.updateModelDraft('lengthWaterline', parseFloat((e.target as HTMLInputElement).value) || null)}
            class={inputClass}
            placeholder="32"
          />
          <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">ft</span>
        </div>
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-beam">Beam</label>
        <div class="relative">
          <input
            id="model-beam"
            type="number"
            step="0.1"
            min="1"
            max="200"
            value={draft.beam || ''}
            oninput={(e) => submissionStore.updateModelDraft('beam', parseFloat((e.target as HTMLInputElement).value) || null)}
            class={inputClass}
            placeholder="12"
          />
          <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">ft</span>
        </div>
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-draft">Draft</label>
        <div class="relative">
          <input
            id="model-draft"
            type="number"
            step="0.1"
            min="0"
            max="100"
            value={draft.draft || ''}
            oninput={(e) => submissionStore.updateModelDraft('draft', parseFloat((e.target as HTMLInputElement).value) || null)}
            class={inputClass}
            placeholder="5.5"
          />
          <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">ft</span>
        </div>
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-displacement">Displacement</label>
        <div class="relative">
          <input
            id="model-displacement"
            type="number"
            min="0"
            max="9999999999"
            value={draft.displacement || ''}
            oninput={(e) => submissionStore.updateModelDraft('displacement', parseFloat((e.target as HTMLInputElement).value) || null)}
            class={inputClass}
            placeholder="18000"
          />
          <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">lbs</span>
        </div>
      </div>
      <div class="space-y-2">
        <label class="text-sm font-medium" for="model-ballast">Ballast</label>
        <div class="relative">
          <input
            id="model-ballast"
            type="number"
            min="0"
            max="9999999999"
            value={draft.ballast || ''}
            oninput={(e) => submissionStore.updateModelDraft('ballast', parseFloat((e.target as HTMLInputElement).value) || null)}
            class={inputClass}
            placeholder="6000"
          />
          <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">lbs</span>
        </div>
      </div>
    </div>
  </Accordion.Content>
</Accordion.Item>
