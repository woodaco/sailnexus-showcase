<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { untrack } from 'svelte';
  import { ClipboardCheck, User, Mail, Phone, Check, AlertCircle, Anchor } from '@lucide/svelte';
  import * as Dialog from '$lib/components/ui/dialog';
  import * as Button from '$lib/components/ui/button';
  import { Label } from '$lib/components/ui/label';
  import { Input } from '$lib/components/ui/input';
  import { Textarea } from '$lib/components/ui/textarea';
  import apiService from '$lib/services/apiService';

  interface Props {
    isOpen: boolean;
    onClose: () => void;
    boatId: number;
    boatTitle?: string;
    userInfo?: { name?: string; email?: string; phone?: string } | null;
  }

  let {
    isOpen = $bindable(),
    onClose,
    boatId,
    boatTitle = '',
    userInfo = null
  }: Props = $props();

  const surveyTypes = [
    { value: 'PrePurchase', label: 'Pre-Purchase Survey', description: 'Comprehensive inspection before buying' },
    { value: 'Insurance', label: 'Insurance Survey', description: 'Required for marine insurance' },
    { value: 'Condition', label: 'Condition Survey', description: 'General assessment of current state' },
    { value: 'Appraisal', label: 'Appraisal Survey', description: 'Determine fair market value' }
  ];

  const _initUserInfo = untrack(() => userInfo);
  let contactName = $state(_initUserInfo?.name || '');
  let contactEmail = $state(_initUserInfo?.email || '');
  let contactPhone = $state(_initUserInfo?.phone || '');
  let surveyType = $state<'PrePurchase' | 'Insurance' | 'Condition' | 'Appraisal'>('PrePurchase');
  let preferredSurveyor = $state('');
  let preferredStartDate = $state('');
  let preferredEndDate = $state('');
  let specialRequirements = $state('');
  let isSubmitting = $state(false);
  let submitSuccess = $state(false);
  let error = $state<string | null>(null);

  $effect(() => {
    if (isOpen) {
      contactName = userInfo?.name || '';
      contactEmail = userInfo?.email || '';
      contactPhone = userInfo?.phone || '';

      const today = new Date();
      const twoWeeks = new Date(today.getTime() + 14 * 24 * 60 * 60 * 1000);
      preferredStartDate = twoWeeks.toISOString().split('T')[0];
      preferredEndDate = '';
      preferredSurveyor = '';
      specialRequirements = '';
      submitSuccess = false;
      error = null;
    }
  });

  async function handleSubmit() {
    if (!contactName || !contactEmail || !preferredStartDate) {
      error = 'Please fill in all required fields';
      return;
    }

    isSubmitting = true;
    error = null;

    try {
      const response = await apiService.post(`/listings/${boatId}/request-survey`, {
        contactName,
        contactEmail,
        contactPhone,
        surveyType,
        preferredSurveyor,
        preferredStartDate: new Date(preferredStartDate).toISOString(),
        preferredEndDate: preferredEndDate ? new Date(preferredEndDate).toISOString() : null,
        specialRequirements
      });

      if (response.success) {
        submitSuccess = true;
        setTimeout(() => {
          onClose();
        }, 2000);
      } else {
        error = response.error || 'Failed to request survey';
      }
    } catch (err) {
      logger.error('Error requesting survey:', err);
      error = err instanceof Error ? err.message : 'Failed to request survey';
    } finally {
      isSubmitting = false;
    }
  }
</script>

<Dialog.Root bind:open={isOpen} onOpenChange={(open) => { if (!open) onClose(); }}>
  <Dialog.Content class="sm:max-w-lg">
    <Dialog.Header>
      <Dialog.Title class="flex items-center gap-2">
        <ClipboardCheck class="w-5 h-5 text-purple-500" />
        Request Marine Survey
      </Dialog.Title>
      <Dialog.Description>
        Schedule a professional survey for {boatTitle}
      </Dialog.Description>
    </Dialog.Header>

    {#if submitSuccess}
      <div class="py-8 text-center">
        <div class="w-16 h-16 mx-auto mb-4 rounded-full bg-purple-100 dark:bg-purple-900 flex items-center justify-center">
          <Check class="w-8 h-8 text-purple-600 dark:text-purple-400" />
        </div>
        <h3 class="text-lg font-semibold text-purple-600 dark:text-purple-400">Request Submitted!</h3>
        <p class="text-sm text-neutral-500 mt-2">A surveyor will contact you to schedule the inspection.</p>
      </div>
    {:else}
      <div class="space-y-4 py-4 max-h-[60vh] overflow-y-auto">
        {#if error}
          <div class="p-3 rounded-lg bg-red-50 dark:bg-red-900/20 border border-red-200 dark:border-red-800">
            <div class="flex items-center gap-2 text-red-600 dark:text-red-400 text-sm">
              <AlertCircle class="w-4 h-4" />
              {error}
            </div>
          </div>
        {/if}

        <div class="grid gap-4">
          <!-- Survey Type -->
          <div class="space-y-2">
            <Label>Survey Type *</Label>
            <div class="grid gap-2">
              {#each surveyTypes as type}
                <label class="flex items-start gap-3 cursor-pointer p-3 rounded-lg border {surveyType === type.value ? 'border-purple-500 bg-purple-50 dark:bg-purple-900/20' : 'border-neutral-200 dark:border-neutral-700 hover:border-purple-300'}">
                  <input type="radio" bind:group={surveyType} value={type.value} class="mt-1 accent-purple-500" />
                  <div>
                    <div class="font-medium text-sm">{type.label}</div>
                    <div class="text-xs text-neutral-500">{type.description}</div>
                  </div>
                </label>
              {/each}
            </div>
          </div>

          <!-- Contact Info -->
          <div class="grid grid-cols-2 gap-3">
            <div class="space-y-2">
              <Label for="name">Your Name *</Label>
              <div class="relative">
                <User class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400" />
                <Input id="name" bind:value={contactName} placeholder="John Smith" class="pl-10" required />
              </div>
            </div>
            <div class="space-y-2">
              <Label for="email">Email *</Label>
              <div class="relative">
                <Mail class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400" />
                <Input id="email" type="email" bind:value={contactEmail} placeholder="you@example.com" class="pl-10" required />
              </div>
            </div>
          </div>

          <div class="space-y-2">
            <Label for="phone">Phone (Optional)</Label>
            <div class="relative">
              <Phone class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400" />
              <Input id="phone" type="tel" bind:value={contactPhone} placeholder="(555) 123-4567" class="pl-10" />
            </div>
          </div>

          <!-- Date Range -->
          <div class="space-y-2">
            <Label>Preferred Survey Timeframe</Label>
            <div class="grid grid-cols-2 gap-2">
              <div>
                <label class="text-xs text-neutral-500" for="survey-start-date">Start Date *</label>
                <Input id="survey-start-date" type="date" bind:value={preferredStartDate} required min={new Date().toISOString().split('T')[0]} />
              </div>
              <div>
                <label class="text-xs text-neutral-500" for="survey-end-date">End Date (Optional)</label>
                <Input id="survey-end-date" type="date" bind:value={preferredEndDate} min={preferredStartDate || new Date().toISOString().split('T')[0]} />
              </div>
            </div>
          </div>

          <!-- Preferred Surveyor -->
          <div class="space-y-2">
            <Label for="surveyor">Preferred Surveyor (Optional)</Label>
            <div class="relative">
              <Anchor class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400" />
              <Input id="surveyor" bind:value={preferredSurveyor} placeholder="Leave blank for recommendations" class="pl-10" />
            </div>
          </div>

          <!-- Special Requirements -->
          <div class="space-y-2">
            <Label for="requirements">Special Requirements</Label>
            <Textarea
              id="requirements"
              bind:value={specialRequirements}
              rows={3}
              placeholder="Any specific areas of concern, sea trial requirements, etc."
            />
          </div>
        </div>
      </div>

      <Dialog.Footer>
        <Button.Root variant="outline" onclick={onClose} disabled={isSubmitting}>
          Cancel
        </Button.Root>
        <Button.Root onclick={handleSubmit} disabled={isSubmitting} class="bg-purple-600 hover:bg-purple-700">
          {#if isSubmitting}
            <span class="animate-spin mr-2">...</span>
            Submitting...
          {:else}
            <ClipboardCheck class="w-4 h-4 mr-2" />
            Request Survey
          {/if}
        </Button.Root>
      </Dialog.Footer>
    {/if}
  </Dialog.Content>
</Dialog.Root>
