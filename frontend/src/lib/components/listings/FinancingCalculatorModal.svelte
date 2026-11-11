<script lang="ts">
	import { logger } from '$lib/utils/logger';
  import { untrack } from 'svelte';
  import { Calculator, User, Mail, Check, AlertCircle, PiggyBank, TrendingUp, Loader2 } from '@lucide/svelte';
  import * as Dialog from '$lib/components/ui/dialog';
  import * as Button from '$lib/components/ui/button';
  import { Label } from '$lib/components/ui/label';
  import { Input } from '$lib/components/ui/input';
  import apiService from '$lib/services/apiService';
  import { formatPrice } from '$lib/types/boat';

  interface Props {
    isOpen: boolean;
    onClose: () => void;
    boatId: number;
    boatTitle?: string;
    boatPrice: number;
    userInfo?: { name?: string; email?: string; phone?: string } | null;
  }

  let {
    isOpen = $bindable(),
    onClose,
    boatId,
    boatTitle = '',
    boatPrice,
    userInfo = null
  }: Props = $props();

  const creditTiers = [
    { value: 'Excellent', label: 'Excellent (750+)', apr: 6.5 },
    { value: 'Good', label: 'Good (700-749)', apr: 7.5 },
    { value: 'Fair', label: 'Fair (650-699)', apr: 10.0 },
    { value: 'Poor', label: 'Poor (below 650)', apr: 13.0 }
  ];

  const loanTerms = [
    { months: 60, label: '5 Years' },
    { months: 120, label: '10 Years' },
    { months: 180, label: '15 Years' },
    { months: 240, label: '20 Years' }
  ];

  const _initUserInfo = untrack(() => userInfo);
  let contactName = $state(_initUserInfo?.name || '');
  let contactEmail = $state(_initUserInfo?.email || '');
  let contactPhone = $state(_initUserInfo?.phone || '');
  let downPaymentPercent = $state(20);
  let loanTermMonths = $state(120);
  let creditScoreRange = $state<'Excellent' | 'Good' | 'Fair' | 'Poor'>('Good');
  let wantsPartnerContact = $state(false);
  let isSubmitting = $state(false);
  let submitSuccess = $state(false);
  let error = $state<string | null>(null);

  // Derived calculations
  let selectedApr = $derived(creditTiers.find(t => t.value === creditScoreRange)?.apr || 7.5);
  let downPayment = $derived(boatPrice * (downPaymentPercent / 100));
  let loanAmount = $derived(boatPrice - downPayment);
  let monthlyRate = $derived(selectedApr / 100 / 12);

  let monthlyPayment = $derived.by(() => {
    if (monthlyRate === 0) return loanAmount / loanTermMonths;
    const rateMultiplier = Math.pow(1 + monthlyRate, loanTermMonths);
    return loanAmount * (monthlyRate * rateMultiplier) / (rateMultiplier - 1);
  });

  let totalInterest = $derived(monthlyPayment * loanTermMonths - loanAmount);
  let totalCost = $derived(boatPrice + totalInterest);

  $effect(() => {
    if (isOpen) {
      contactName = userInfo?.name || '';
      contactEmail = userInfo?.email || '';
      contactPhone = userInfo?.phone || '';
      downPaymentPercent = 20;
      loanTermMonths = 120;
      creditScoreRange = 'Good';
      wantsPartnerContact = false;
      submitSuccess = false;
      error = null;
    }
  });

  async function handleSubmit() {
    if (!contactName || !contactEmail) {
      error = 'Please fill in your contact information';
      return;
    }

    isSubmitting = true;
    error = null;

    try {
      const response = await apiService.post(`/listings/${boatId}/financing-inquiry`, {
        contactName,
        contactEmail,
        contactPhone,
        boatPrice,
        downPaymentPercent,
        loanTermMonths,
        creditScoreRange,
        wantsPartnerContact
      });

      if (response.success) {
        submitSuccess = true;
        setTimeout(() => {
          onClose();
        }, 2000);
      } else {
        error = response.error || 'Failed to submit inquiry';
      }
    } catch (err) {
      logger.error('Error submitting financing inquiry:', err);
      error = err instanceof Error ? err.message : 'Failed to submit inquiry';
    } finally {
      isSubmitting = false;
    }
  }
</script>

<Dialog.Root bind:open={isOpen} onOpenChange={(open) => { if (!open) onClose(); }}>
  <Dialog.Content class="sm:max-w-2xl">
    <Dialog.Header>
      <Dialog.Title class="flex items-center gap-2">
        <Calculator class="w-5 h-5 text-amber-500" />
        Financing Calculator
      </Dialog.Title>
      <Dialog.Description>
        Estimate your monthly payments for {boatTitle}
      </Dialog.Description>
    </Dialog.Header>

    {#if submitSuccess}
      <div class="py-8 text-center">
        <div class="w-16 h-16 mx-auto mb-4 rounded-full bg-amber-100 dark:bg-amber-900 flex items-center justify-center">
          <Check class="w-8 h-8 text-amber-600 dark:text-amber-400" />
        </div>
        <h3 class="text-lg font-semibold text-amber-600 dark:text-amber-400">Inquiry Submitted!</h3>
        <p class="text-sm text-neutral-500 mt-2">
          {wantsPartnerContact ? 'A financing partner will contact you within 1-2 business days.' : 'Your financing estimate has been saved.'}
        </p>
      </div>
    {:else}
      <div class="py-4 max-h-[70vh] overflow-y-auto">
        {#if error}
          <div class="p-3 mb-4 rounded-lg bg-red-50 dark:bg-red-900/20 border border-red-200 dark:border-red-800">
            <div class="flex items-center gap-2 text-red-600 dark:text-red-400 text-sm">
              <AlertCircle class="w-4 h-4" />
              {error}
            </div>
          </div>
        {/if}

        <div class="grid md:grid-cols-2 gap-6">
          <!-- Calculator Panel -->
          <div class="space-y-4">
            <h4 class="font-semibold text-neutral-900 dark:text-white flex items-center gap-2">
              <Calculator class="w-4 h-4" />
              Loan Parameters
            </h4>

            <!-- Boat Price Display -->
            <div class="p-4 rounded-lg bg-neutral-100 dark:bg-neutral-800">
              <div class="text-sm text-neutral-500">Boat Price</div>
              <div class="text-2xl font-bold text-neutral-900 dark:text-white">{formatPrice(boatPrice)}</div>
            </div>

            <!-- Down Payment Slider -->
            <div class="space-y-2">
              <div class="flex justify-between">
                <Label>Down Payment</Label>
                <span class="text-sm font-medium">{downPaymentPercent}% ({formatPrice(downPayment)})</span>
              </div>
              <input
                type="range"
                bind:value={downPaymentPercent}
                min="10"
                max="50"
                step="5"
                class="w-full h-2 rounded-lg appearance-none cursor-pointer bg-neutral-200 dark:bg-neutral-700 accent-amber-500"
              />
              <div class="flex justify-between text-xs text-neutral-500">
                <span>10%</span>
                <span>50%</span>
              </div>
            </div>

            <!-- Loan Term -->
            <div class="space-y-2">
              <Label>Loan Term</Label>
              <div class="grid grid-cols-4 gap-2">
                {#each loanTerms as term}
                  <button
                    type="button"
                    onclick={() => loanTermMonths = term.months}
                    class="px-3 py-2 text-sm rounded-lg border transition-colors {loanTermMonths === term.months ? 'border-amber-500 bg-amber-50 dark:bg-amber-900/20 text-amber-700 dark:text-amber-300' : 'border-neutral-200 dark:border-neutral-700 hover:border-amber-300'}"
                  >
                    {term.label}
                  </button>
                {/each}
              </div>
            </div>

            <!-- Credit Score -->
            <div class="space-y-2">
              <Label>Credit Score Range</Label>
              <div class="grid gap-2">
                {#each creditTiers as tier}
                  <label class="flex items-center justify-between cursor-pointer p-3 rounded-lg border {creditScoreRange === tier.value ? 'border-amber-500 bg-amber-50 dark:bg-amber-900/20' : 'border-neutral-200 dark:border-neutral-700 hover:border-amber-300'}">
                    <div class="flex items-center gap-2">
                      <input type="radio" bind:group={creditScoreRange} value={tier.value} class="accent-amber-500" />
                      <span class="text-sm font-medium">{tier.label}</span>
                    </div>
                    <span class="text-sm text-amber-600 dark:text-amber-400">{tier.apr}% APR</span>
                  </label>
                {/each}
              </div>
            </div>
          </div>

          <!-- Results Panel -->
          <div class="space-y-4">
            <h4 class="font-semibold text-neutral-900 dark:text-white flex items-center gap-2">
              <TrendingUp class="w-4 h-4" />
              Payment Estimate
            </h4>

            <!-- Monthly Payment Highlight -->
            <div class="p-6 rounded-xl bg-gradient-to-br from-amber-500 to-orange-500 text-white">
              <div class="text-sm opacity-90">Estimated Monthly Payment</div>
              <div class="text-4xl font-bold mt-1">{formatPrice(monthlyPayment)}</div>
              <div class="text-sm opacity-75 mt-2">for {loanTermMonths / 12} years at {selectedApr}% APR</div>
            </div>

            <!-- Breakdown -->
            <div class="space-y-3">
              <div class="flex justify-between py-2 border-b border-neutral-200 dark:border-neutral-700">
                <span class="text-neutral-600 dark:text-neutral-400">Loan Amount</span>
                <span class="font-medium">{formatPrice(loanAmount)}</span>
              </div>
              <div class="flex justify-between py-2 border-b border-neutral-200 dark:border-neutral-700">
                <span class="text-neutral-600 dark:text-neutral-400">Down Payment</span>
                <span class="font-medium text-green-600">{formatPrice(downPayment)}</span>
              </div>
              <div class="flex justify-between py-2 border-b border-neutral-200 dark:border-neutral-700">
                <span class="text-neutral-600 dark:text-neutral-400">Total Interest</span>
                <span class="font-medium text-red-600">{formatPrice(totalInterest)}</span>
              </div>
              <div class="flex justify-between py-2 text-lg">
                <span class="font-semibold">Total Cost</span>
                <span class="font-bold">{formatPrice(totalCost)}</span>
              </div>
            </div>

            <!-- Contact Info for Inquiry -->
            <div class="pt-4 border-t border-neutral-200 dark:border-neutral-700 space-y-3">
              <h5 class="text-sm font-medium text-neutral-700 dark:text-neutral-300">Save This Estimate</h5>

              <div class="grid grid-cols-2 gap-2">
                <div class="relative">
                  <User class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400" />
                  <Input bind:value={contactName} placeholder="Your name" class="pl-10 text-sm" />
                </div>
                <div class="relative">
                  <Mail class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400" />
                  <Input type="email" bind:value={contactEmail} placeholder="Email" class="pl-10 text-sm" />
                </div>
              </div>

              <label class="flex items-center gap-2 p-3 rounded-lg border border-neutral-200 dark:border-neutral-700 cursor-pointer hover:border-amber-300">
                <input type="checkbox" bind:checked={wantsPartnerContact} class="accent-amber-500" />
                <div>
                  <div class="text-sm font-medium">Contact me about financing options</div>
                  <div class="text-xs text-neutral-500">A financing partner will reach out within 1-2 days</div>
                </div>
              </label>
            </div>
          </div>
        </div>
      </div>

      <Dialog.Footer>
        <Button.Root variant="outline" onclick={onClose} disabled={isSubmitting}>
          Close
        </Button.Root>
        <Button.Root onclick={handleSubmit} disabled={isSubmitting || !contactName || !contactEmail} class="bg-amber-600 hover:bg-amber-700">
          {#if isSubmitting}
            <Loader2 class="h-4 w-4 animate-spin mr-2" />
            Saving...
          {:else}
            <PiggyBank class="w-4 h-4 mr-2" />
            Save Estimate
          {/if}
        </Button.Root>
      </Dialog.Footer>
    {/if}
  </Dialog.Content>
</Dialog.Root>
