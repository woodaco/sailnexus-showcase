<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { untrack } from 'svelte';
  import { Calendar, Clock, User, Mail, Phone, Check, AlertCircle, Loader2 } from '@lucide/svelte';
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
    boatLocation?: string;
    userInfo?: { name?: string; email?: string; phone?: string } | null;
  }

  let {
    isOpen = $bindable(),
    onClose,
    boatId,
    boatTitle = '',
    boatLocation = '',
    userInfo = null
  }: Props = $props();

  const _initUserInfo = untrack(() => userInfo);
  let contactName = $state(_initUserInfo?.name || '');
  let contactEmail = $state(_initUserInfo?.email || '');
  let contactPhone = $state(_initUserInfo?.phone || '');
  let preferredDate1 = $state('');
  let preferredDate2 = $state('');
  let preferredDate3 = $state('');
  let preferredTimeSlot = $state<'Morning' | 'Afternoon' | 'Evening' | 'Flexible'>('Flexible');
  let notes = $state('');
  let isSubmitting = $state(false);
  let submitSuccess = $state(false);
  let error = $state<string | null>(null);

  // Set default dates to next week
  $effect(() => {
    if (isOpen) {
      contactName = userInfo?.name || '';
      contactEmail = userInfo?.email || '';
      contactPhone = userInfo?.phone || '';

      const today = new Date();
      const nextWeek = new Date(today.getTime() + 7 * 24 * 60 * 60 * 1000);
      preferredDate1 = nextWeek.toISOString().split('T')[0];
      preferredDate2 = '';
      preferredDate3 = '';
      notes = '';
      submitSuccess = false;
      error = null;
    }
  });

  async function handleSubmit() {
    if (!contactName || !contactEmail || !preferredDate1) {
      error = 'Please fill in all required fields';
      return;
    }

    isSubmitting = true;
    error = null;

    try {
      const response = await apiService.post(`/listings/${boatId}/schedule-showing`, {
        contactName,
        contactEmail,
        contactPhone,
        preferredDate1: new Date(preferredDate1).toISOString(),
        preferredDate2: preferredDate2 ? new Date(preferredDate2).toISOString() : null,
        preferredDate3: preferredDate3 ? new Date(preferredDate3).toISOString() : null,
        preferredTimeSlot,
        notes
      });

      if (response.success) {
        submitSuccess = true;
        setTimeout(() => {
          onClose();
        }, 2000);
      } else {
        error = response.error || 'Failed to schedule showing';
      }
    } catch (err) {
      logger.error('Error scheduling showing:', err);
      error = err instanceof Error ? err.message : 'Failed to schedule showing';
    } finally {
      isSubmitting = false;
    }
  }
</script>

<Dialog.Root bind:open={isOpen} onOpenChange={(open) => { if (!open) onClose(); }}>
  <Dialog.Content class="sm:max-w-lg">
    <Dialog.Header>
      <Dialog.Title class="flex items-center gap-2">
        <Calendar class="w-5 h-5 text-green-500" />
        Schedule a Showing
      </Dialog.Title>
      <Dialog.Description>
        Request to view {boatTitle} {boatLocation ? `in ${boatLocation}` : ''}
      </Dialog.Description>
    </Dialog.Header>

    {#if submitSuccess}
      <div class="py-8 text-center">
        <div class="w-16 h-16 mx-auto mb-4 rounded-full bg-green-100 dark:bg-green-900 flex items-center justify-center">
          <Check class="w-8 h-8 text-green-600 dark:text-green-400" />
        </div>
        <h3 class="text-lg font-semibold text-green-600 dark:text-green-400">Request Submitted!</h3>
        <p class="text-sm text-neutral-500 mt-2">You will be contacted to confirm your showing date.</p>
      </div>
    {:else}
      <div class="space-y-4 py-4">
        {#if error}
          <div class="p-3 rounded-lg bg-red-50 dark:bg-red-900/20 border border-red-200 dark:border-red-800">
            <div class="flex items-center gap-2 text-red-600 dark:text-red-400 text-sm">
              <AlertCircle class="w-4 h-4" />
              {error}
            </div>
          </div>
        {/if}

        <div class="grid gap-4">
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

          <!-- Preferred Dates -->
          <div class="space-y-2">
            <Label>Preferred Dates</Label>
            <div class="grid grid-cols-3 gap-2">
              <div>
                <label class="text-xs text-neutral-500" for="showing-date-1">1st Choice *</label>
                <Input id="showing-date-1" type="date" bind:value={preferredDate1} required min={new Date().toISOString().split('T')[0]} />
              </div>
              <div>
                <label class="text-xs text-neutral-500" for="showing-date-2">2nd Choice</label>
                <Input id="showing-date-2" type="date" bind:value={preferredDate2} min={new Date().toISOString().split('T')[0]} />
              </div>
              <div>
                <label class="text-xs text-neutral-500" for="showing-date-3">3rd Choice</label>
                <Input id="showing-date-3" type="date" bind:value={preferredDate3} min={new Date().toISOString().split('T')[0]} />
              </div>
            </div>
          </div>

          <!-- Time Slot -->
          <div class="space-y-2">
            <Label>Preferred Time</Label>
            <div class="flex flex-wrap gap-2">
              {#each ['Morning', 'Afternoon', 'Evening', 'Flexible'] as slot}
                <label class="flex items-center gap-2 cursor-pointer px-3 py-2 rounded-lg border {preferredTimeSlot === slot ? 'border-green-500 bg-green-50 dark:bg-green-900/20' : 'border-neutral-200 dark:border-neutral-700'}">
                  <input type="radio" bind:group={preferredTimeSlot} value={slot} class="accent-green-500" />
                  <Clock class="w-4 h-4 {preferredTimeSlot === slot ? 'text-green-500' : 'text-neutral-400'}" />
                  <span class="text-sm">{slot}</span>
                </label>
              {/each}
            </div>
          </div>

          <!-- Notes -->
          <div class="space-y-2">
            <Label for="notes">Additional Notes</Label>
            <Textarea
              id="notes"
              bind:value={notes}
              rows={3}
              placeholder="Any special requests or questions about the showing..."
            />
          </div>
        </div>
      </div>

      <Dialog.Footer>
        <Button.Root variant="outline" onclick={onClose} disabled={isSubmitting}>
          Cancel
        </Button.Root>
        <Button.Root onclick={handleSubmit} disabled={isSubmitting} class="bg-green-600 hover:bg-green-700">
          {#if isSubmitting}
            <Loader2 class="h-4 w-4 animate-spin mr-2" />
            Submitting...
          {:else}
            <Calendar class="w-4 h-4 mr-2" />
            Request Showing
          {/if}
        </Button.Root>
      </Dialog.Footer>
    {/if}
  </Dialog.Content>
</Dialog.Root>
