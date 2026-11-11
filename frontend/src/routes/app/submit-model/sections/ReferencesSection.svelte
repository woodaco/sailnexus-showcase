<script lang="ts">
  import { Link } from '@lucide/svelte';
  import * as Accordion from '$lib/components/ui/accordion';
  import { submissionStore } from '$lib/stores/submissionStore.svelte';

  interface Props {
    inputClass: string;
  }

  let { inputClass }: Props = $props();
  let draft = $derived(submissionStore.modelDraft);
</script>

<Accordion.Item value="references" class="border rounded-lg overflow-hidden bg-card">
  <Accordion.Trigger class="flex items-center gap-3 w-full p-4 hover:bg-muted/50 transition-colors">
    <div class="p-2 bg-cyan-100 dark:bg-cyan-900/30 rounded-lg">
      <Link class="w-4 h-4 text-cyan-600 dark:text-cyan-400" />
    </div>
    <span class="font-medium">External References</span>
  </Accordion.Trigger>
  <Accordion.Content class="p-4 pt-0 border-t">
    <div class="space-y-4">
      <p class="text-sm text-muted-foreground">
        Optional links to help verify the information (helps with faster approval)
      </p>
      <div class="grid grid-cols-1 gap-4">
        <div class="space-y-2">
          <label class="text-sm font-medium" for="model-sailboatdata-url">SailboatData URL</label>
          <input
            id="model-sailboatdata-url"
            type="url"
            value={draft.sailboatDataUrl}
            oninput={(e) => submissionStore.updateModelDraft('sailboatDataUrl', (e.target as HTMLInputElement).value)}
            class={inputClass}
            placeholder="https://sailboatdata.com/..."
          />
        </div>
        <div class="space-y-2">
          <label class="text-sm font-medium" for="model-wikipedia-url">Wikipedia URL</label>
          <input
            id="model-wikipedia-url"
            type="url"
            value={draft.wikipediaUrl}
            oninput={(e) => submissionStore.updateModelDraft('wikipediaUrl', (e.target as HTMLInputElement).value)}
            class={inputClass}
            placeholder="https://en.wikipedia.org/wiki/..."
          />
        </div>
        <div class="space-y-2">
          <label class="text-sm font-medium" for="model-official-website">Official Website</label>
          <input
            id="model-official-website"
            type="url"
            value={draft.officialWebsite}
            oninput={(e) => submissionStore.updateModelDraft('officialWebsite', (e.target as HTMLInputElement).value)}
            class={inputClass}
            placeholder="https://..."
          />
        </div>
      </div>
    </div>
  </Accordion.Content>
</Accordion.Item>
