<script lang="ts">
  import { goto } from '$app/navigation';
  import { XCircle, ArrowLeft, CreditCard } from '@lucide/svelte';
  import { Button } from '$lib/components/ui/button';
</script>

<svelte:head>
  <title>Checkout Canceled — SailNexus</title>
</svelte:head>

<div class="min-h-screen bg-gradient-to-b from-background to-muted/20 flex items-center justify-center px-4">
  <div class="text-center space-y-8 max-w-lg">
    <!-- Cancel Icon -->
    <div class="w-20 h-20 rounded-full bg-muted text-muted-foreground mx-auto flex items-center justify-center">
      <XCircle class="w-10 h-10" />
    </div>

    <!-- Message -->
    <div class="space-y-3">
      <h1 class="text-2xl font-bold">Checkout Canceled</h1>
      <p class="text-muted-foreground">
        No charges were made to your account. You can try again anytime.
      </p>
    </div>

    <!-- Reassurance -->
    <div class="bg-card border rounded-xl p-6 text-left space-y-4">
      <h3 class="font-semibold">Questions about our plans?</h3>
      <ul class="space-y-3 text-sm text-muted-foreground">
        <li class="flex items-start gap-3">
          <CreditCard class="w-5 h-5 mt-0.5 flex-shrink-0 text-primary" />
          <span>You can cancel anytime with no questions asked</span>
        </li>
        <li class="flex items-start gap-3">
          <svg class="w-5 h-5 mt-0.5 flex-shrink-0 text-primary" fill="none" stroke="currentColor" viewBox="0 0 24 24">
            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 15v2m-6 4h12a2 2 0 002-2v-6a2 2 0 00-2-2H6a2 2 0 00-2 2v6a2 2 0 002 2zm10-10V7a4 4 0 00-8 0v4h8z" />
          </svg>
          <span>Your payment is secured by Stripe</span>
        </li>
        <li class="flex items-start gap-3">
          <svg class="w-5 h-5 mt-0.5 flex-shrink-0 text-primary" fill="none" stroke="currentColor" viewBox="0 0 24 24">
            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M8 12h.01M12 12h.01M16 12h.01M21 12c0 4.418-4.03 8-9 8a9.863 9.863 0 01-4.255-.949L3 20l1.395-3.72C3.512 15.042 3 13.574 3 12c0-4.418 4.03-8 9-8s9 3.582 9 8z" />
          </svg>
          <span>Our support team is here to help with any questions</span>
        </li>
      </ul>
    </div>

    <!-- Action Buttons -->
    <div class="flex flex-col sm:flex-row gap-3 justify-center">
      <Button size="lg" onclick={() => goto('/pricing')}>
        <ArrowLeft class="w-4 h-4 mr-2" />
        Back to Pricing
      </Button>
      <Button size="lg" variant="outline" onclick={() => goto('/app')}>
        Go to Dashboard
      </Button>
    </div>

    <!-- Free Plan Note -->
    <p class="text-sm text-muted-foreground">
      You can continue using SailNexus for free with our basic features.
    </p>
  </div>
</div>
