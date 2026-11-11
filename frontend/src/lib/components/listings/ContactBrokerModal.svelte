<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { untrack } from 'svelte';
  import { Mail, Phone, User, MessageSquare, Check, AlertCircle, Loader2 } from '@lucide/svelte';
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
    brokerName?: string;
    userInfo?: { name?: string; email?: string; phone?: string } | null;
  }

  let {
    isOpen = $bindable(),
    onClose,
    boatId,
    boatTitle = '',
    brokerName = '',
    userInfo = null
  }: Props = $props();

  const _initUserInfo = untrack(() => userInfo);
  let userName = $state(_initUserInfo?.name || '');
  let userEmail = $state(_initUserInfo?.email || '');
  let userPhone = $state(_initUserInfo?.phone || '');
  let preferredContact = $state<'Email' | 'Phone' | 'Either'>('Email');
  let message = $state('');
  let isSubmitting = $state(false);
  let submitSuccess = $state(false);
  let error = $state<string | null>(null);

  $effect(() => {
    if (isOpen) {
      userName = userInfo?.name || '';
      userEmail = userInfo?.email || '';
      userPhone = userInfo?.phone || '';
      message = `Hi,\n\nI'm interested in the ${boatTitle}. I would like to learn more about this listing.\n\nPlease contact me at your earliest convenience.\n\nThank you.`;
      submitSuccess = false;
      error = null;
    }
  });

  async function handleSubmit() {
    if (!userName || !userEmail || !message) {
      error = 'Please fill in all required fields';
      return;
    }

    isSubmitting = true;
    error = null;

    try {
      const response = await apiService.post(`/listings/${boatId}/contact-broker`, {
        userName,
        userEmail,
        userPhone,
        preferredContactMethod: preferredContact,
        message
      });

      if (response.success) {
        submitSuccess = true;
        setTimeout(() => {
          onClose();
        }, 2000);
      } else {
        error = response.error || 'Failed to send inquiry';
      }
    } catch (err) {
      logger.error('Error sending broker inquiry:', err);
      error = err instanceof Error ? err.message : 'Failed to send inquiry';
    } finally {
      isSubmitting = false;
    }
  }
</script>

<Dialog.Root bind:open={isOpen} onOpenChange={(open) => { if (!open) onClose(); }}>
  <Dialog.Content class="sm:max-w-lg">
    <Dialog.Header>
      <Dialog.Title class="flex items-center gap-2">
        <Mail class="w-5 h-5 text-blue-500" />
        Contact Broker
      </Dialog.Title>
      <Dialog.Description>
        Send an inquiry about {boatTitle}
      </Dialog.Description>
    </Dialog.Header>

    {#if submitSuccess}
      <div class="py-8 text-center">
        <div class="w-16 h-16 mx-auto mb-4 rounded-full bg-green-100 dark:bg-green-900 flex items-center justify-center">
          <Check class="w-8 h-8 text-green-600 dark:text-green-400" />
        </div>
        <h3 class="text-lg font-semibold text-green-600 dark:text-green-400">Inquiry Sent!</h3>
        <p class="text-sm text-neutral-500 mt-2">The broker will be notified and will contact you soon.</p>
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
          <div class="space-y-2">
            <Label for="name">Your Name *</Label>
            <div class="relative">
              <User class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400" />
              <Input
                id="name"
                bind:value={userName}
                placeholder="John Smith"
                class="pl-10"
                required
              />
            </div>
          </div>

          <div class="space-y-2">
            <Label for="email">Email *</Label>
            <div class="relative">
              <Mail class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400" />
              <Input
                id="email"
                type="email"
                bind:value={userEmail}
                placeholder="you@example.com"
                class="pl-10"
                required
              />
            </div>
          </div>

          <div class="space-y-2">
            <Label for="phone">Phone (Optional)</Label>
            <div class="relative">
              <Phone class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400" />
              <Input
                id="phone"
                type="tel"
                bind:value={userPhone}
                placeholder="(555) 123-4567"
                class="pl-10"
              />
            </div>
          </div>

          <div class="space-y-2">
            <Label>Preferred Contact Method</Label>
            <div class="flex gap-4">
              <label class="flex items-center gap-2 cursor-pointer">
                <input type="radio" bind:group={preferredContact} value="Email" class="accent-blue-500" />
                <span class="text-sm">Email</span>
              </label>
              <label class="flex items-center gap-2 cursor-pointer">
                <input type="radio" bind:group={preferredContact} value="Phone" class="accent-blue-500" />
                <span class="text-sm">Phone</span>
              </label>
              <label class="flex items-center gap-2 cursor-pointer">
                <input type="radio" bind:group={preferredContact} value="Either" class="accent-blue-500" />
                <span class="text-sm">Either</span>
              </label>
            </div>
          </div>

          <div class="space-y-2">
            <Label for="message">Message *</Label>
            <Textarea
              id="message"
              bind:value={message}
              rows={5}
              placeholder="Your message to the broker..."
              required
            />
          </div>
        </div>
      </div>

      <Dialog.Footer>
        <Button.Root variant="outline" onclick={onClose} disabled={isSubmitting}>
          Cancel
        </Button.Root>
        <Button.Root onclick={handleSubmit} disabled={isSubmitting}>
          {#if isSubmitting}
            <Loader2 class="h-4 w-4 animate-spin mr-2" />
            Sending...
          {:else}
            <MessageSquare class="w-4 h-4 mr-2" />
            Send Inquiry
          {/if}
        </Button.Root>
      </Dialog.Footer>
    {/if}
  </Dialog.Content>
</Dialog.Root>
