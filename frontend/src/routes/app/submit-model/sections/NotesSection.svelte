<script lang="ts">
  import { FileText } from '@lucide/svelte';
  import * as Accordion from '$lib/components/ui/accordion';
  import { submissionStore } from '$lib/stores/submissionStore.svelte';

  interface Props {
    textareaClass: string;
  }

  let { textareaClass }: Props = $props();
  let draft = $derived(submissionStore.modelDraft);
</script>

<Accordion.Item value="notes" class="border rounded-lg overflow-hidden bg-card">
  <Accordion.Trigger class="flex items-center gap-3 w-full p-4 hover:bg-muted/50 transition-colors">
    <div class="p-2 bg-gray-100 dark:bg-gray-900/30 rounded-lg">
      <FileText class="w-4 h-4 text-gray-600 dark:text-gray-400" />
    </div>
    <span class="font-medium">Notes & History</span>
  </Accordion.Trigger>
  <Accordion.Content class="p-4 pt-0 border-t">
    <div class="space-y-4">
      <div class="space-y-2">
        <label for="historical-notes" class="text-sm font-medium">Historical Notes</label>
        <textarea
          id="historical-notes"
          value={draft.historicalNotes}
          oninput={(e) => submissionStore.updateModelDraft('historicalNotes', (e.target as HTMLTextAreaElement).value)}
          class={textareaClass}
          placeholder="Background information about this model's history, design philosophy, etc."
          rows="3"
        ></textarea>
      </div>
      <div class="space-y-2">
        <label for="additional-notes" class="text-sm font-medium">Additional Notes</label>
        <textarea
          id="additional-notes"
          value={draft.notes}
          oninput={(e) => submissionStore.updateModelDraft('notes', (e.target as HTMLTextAreaElement).value)}
          class={textareaClass}
          placeholder="Any other relevant information"
          rows="2"
        ></textarea>
      </div>
    </div>
  </Accordion.Content>
</Accordion.Item>
