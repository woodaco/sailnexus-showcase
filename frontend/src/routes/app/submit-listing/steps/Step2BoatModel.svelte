<script lang="ts">
  import { AlertCircle, Check, Ship } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import { cn } from '$lib/utils';
  import BoatModelMatcher from '$lib/components/submissions/BoatModelMatcher.svelte';
  import { submissionStore } from '$lib/stores/submissionStore.svelte';
  import type { BoatModelSuggestionDto } from '$lib/services/apiService';

  interface Props {
    showCreateModelForm: boolean;
    inputClass: string;
    onMatch: (boat: BoatModelSuggestionDto | null) => void;
    onCreateNew: (data: { make: string; model: string }) => void;
  }

  const { showCreateModelForm, inputClass, onMatch, onCreateNew }: Props = $props();

  const draft = $derived(submissionStore.listingDraft);
  const matchedBoat = $derived(submissionStore.listingMatchedBoat);
</script>

<div class="space-y-6">
  <!-- Model Selection Status -->
  {#if !draft.matchedBoatId && !showCreateModelForm}
    <div class="flex items-center gap-2 p-3 bg-amber-50 dark:bg-amber-950/20 rounded-lg border border-amber-200 dark:border-amber-800">
      <AlertCircle class="w-4 h-4 text-amber-600 dark:text-amber-400 flex-shrink-0" />
      <p class="text-sm text-amber-700 dark:text-amber-300">
        You must <strong>select a boat model</strong> from suggestions OR <strong>create a new model</strong> to continue.
      </p>
    </div>
  {:else if draft.matchedBoatId}
    <div class="flex items-center gap-2 p-3 bg-green-50 dark:bg-green-950/20 rounded-lg border border-green-200 dark:border-green-800">
      <Check class="w-4 h-4 text-green-600 dark:text-green-400 flex-shrink-0" />
      <p class="text-sm text-green-700 dark:text-green-300">
        Matched to an existing boat model. <strong>{matchedBoat?.fullName}</strong>
      </p>
    </div>
  {:else if showCreateModelForm}
    <div class="flex items-center gap-2 p-3 bg-blue-50 dark:bg-blue-950/20 rounded-lg border border-blue-200 dark:border-blue-800">
      <Ship class="w-4 h-4 text-blue-600 dark:text-blue-400 flex-shrink-0" />
      <p class="text-sm text-blue-700 dark:text-blue-300">
        Creating a new boat model. Please fill in the details below.
      </p>
    </div>
  {/if}

  <BoatModelMatcher
    onmatch={onMatch}
    oncreatenew={onCreateNew}
    initialMake={draft.make}
    initialModel={draft.model}
  />

  <!-- Year -->
  <div class="space-y-2">
    <label class="text-sm font-medium" for="listing-year">
      Model Year <span class="text-destructive">*</span>
    </label>
    <input
      id="listing-year"
      type="number"
      min="1900"
      max={new Date().getFullYear() + 1}
      value={draft.year || ''}
      oninput={(e) => submissionStore.updateListingDraft('year', parseInt((e.target as HTMLInputElement).value) || null)}
      class={cn(inputClass, "max-w-[150px]")}
      placeholder="e.g., 2018"
    />
  </div>

  <!-- Inline New Model Form -->
  {#if showCreateModelForm && draft.newBoatModel}
    {@const m = draft.newBoatModel}
    <Card.Root class="border-primary/20 bg-primary/5">
      <Card.Header>
        <Card.Title class="text-base">New Boat Model Details</Card.Title>
        <Card.Description>
          Provide basic information for this new boat model
        </Card.Description>
      </Card.Header>
      <Card.Content class="space-y-4">
        <!-- Dimensions Row -->
        <div class="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <div class="space-y-2">
            <label class="text-sm font-medium" for="listing-length">Length Overall <span class="text-destructive">*</span></label>
            <div class="relative">
              <input
                id="listing-length"
                type="number"
                step="0.1"
                min="10"
                max="300"
                value={m.lengthOverall || ''}
                oninput={(e) => {
                  const val = parseFloat((e.target as HTMLInputElement).value) || null;
                  if (draft.newBoatModel) {
                    submissionStore.updateListingDraft('newBoatModel', { ...draft.newBoatModel, lengthOverall: val });
                  }
                }}
                class={inputClass}
                placeholder="e.g., 38"
              />
              <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">ft</span>
            </div>
          </div>
          <div class="space-y-2">
            <label class="text-sm font-medium" for="listing-beam">Beam</label>
            <div class="relative">
              <input
                id="listing-beam"
                type="number"
                step="0.1"
                min="5"
                max="80"
                value={m.beam || ''}
                oninput={(e) => {
                  const val = parseFloat((e.target as HTMLInputElement).value) || null;
                  if (draft.newBoatModel) {
                    submissionStore.updateListingDraft('newBoatModel', { ...draft.newBoatModel, beam: val });
                  }
                }}
                class={inputClass}
                placeholder="e.g., 12.5"
              />
              <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">ft</span>
            </div>
          </div>
          <div class="space-y-2">
            <label class="text-sm font-medium" for="listing-draft">Draft</label>
            <div class="relative">
              <input
                id="listing-draft"
                type="number"
                step="0.1"
                min="0.5"
                max="20"
                value={m.draft || ''}
                oninput={(e) => {
                  const val = parseFloat((e.target as HTMLInputElement).value) || null;
                  if (draft.newBoatModel) {
                    submissionStore.updateListingDraft('newBoatModel', { ...draft.newBoatModel, draft: val });
                  }
                }}
                class={inputClass}
                placeholder="e.g., 5.5"
              />
              <span class="absolute right-3 top-1/2 -translate-y-1/2 text-sm text-muted-foreground">ft</span>
            </div>
          </div>
        </div>

        <!-- Configuration Row -->
        <div class="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <div class="space-y-2">
            <label class="text-sm font-medium" for="listing-hull-type">Hull Type</label>
            <select
              id="listing-hull-type"
              value={m.hullType || ''}
              onchange={(e) => {
                if (draft.newBoatModel) {
                  submissionStore.updateListingDraft('newBoatModel', { ...draft.newBoatModel, hullType: (e.target as HTMLSelectElement).value });
                }
              }}
              class={inputClass}
            >
              <option value="">Select hull type</option>
              <option value="Monohull">Monohull</option>
              <option value="Catamaran">Catamaran</option>
              <option value="Trimaran">Trimaran</option>
            </select>
          </div>
          <div class="space-y-2">
            <label class="text-sm font-medium" for="listing-rig-type">Rig Type</label>
            <select
              id="listing-rig-type"
              value={m.rigType || ''}
              onchange={(e) => {
                if (draft.newBoatModel) {
                  submissionStore.updateListingDraft('newBoatModel', { ...draft.newBoatModel, rigType: (e.target as HTMLSelectElement).value });
                }
              }}
              class={inputClass}
            >
              <option value="">Select rig type</option>
              <option value="Sloop">Sloop</option>
              <option value="Cutter">Cutter</option>
              <option value="Ketch">Ketch</option>
              <option value="Yawl">Yawl</option>
              <option value="Schooner">Schooner</option>
              <option value="Cat Rig">Cat Rig</option>
              <option value="Other">Other</option>
            </select>
          </div>
          <div class="space-y-2">
            <label class="text-sm font-medium" for="listing-keel-type">Keel Type</label>
            <select
              id="listing-keel-type"
              value={m.keelType || ''}
              onchange={(e) => {
                if (draft.newBoatModel) {
                  submissionStore.updateListingDraft('newBoatModel', { ...draft.newBoatModel, keelType: (e.target as HTMLSelectElement).value });
                }
              }}
              class={inputClass}
            >
              <option value="">Select keel type</option>
              <option value="Fin">Fin</option>
              <option value="Full">Full</option>
              <option value="Wing">Wing</option>
              <option value="Bulb">Bulb</option>
              <option value="Centerboard">Centerboard</option>
              <option value="Swing">Swing</option>
              <option value="Shoal Draft">Shoal Draft</option>
              <option value="Other">Other</option>
            </select>
          </div>
        </div>

        <!-- Designer Row -->
        <div class="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <div class="space-y-2">
            <label class="text-sm font-medium" for="listing-designer">Designer</label>
            <input
              id="listing-designer"
              type="text"
              value={m.designer || ''}
              oninput={(e) => {
                if (draft.newBoatModel) {
                  submissionStore.updateListingDraft('newBoatModel', { ...draft.newBoatModel, designer: (e.target as HTMLInputElement).value });
                }
              }}
              class={inputClass}
              placeholder="e.g., Gerry Douglas"
            />
          </div>
        </div>
        <p class="text-xs text-muted-foreground">
          Providing more specifications helps match buyers with boats and improves data quality.
        </p>
      </Card.Content>
    </Card.Root>
  {/if}
</div>
