<script lang="ts">
  import { onMount } from 'svelte';
  import { goto } from '$app/navigation';
  import { Anchor, Zap, Shield, Headphones } from '@lucide/svelte';
  import { subscriptionStore } from '$lib/stores/subscriptionStore.svelte';
  import { authStore } from '$lib/stores/authStore.svelte';
  import PricingCard from '$lib/components/pricing/PricingCard.svelte';
  import SeoHead from '$lib/components/common/SeoHead.svelte';
  import { cn } from '$lib/utils';
  import { Button } from '$lib/components/ui/button';
  import { SUBSCRIPTION_EXISTS, planChangeUrl } from '$lib/utils/planChange';
  import { annualSavingsPercent } from '$lib/utils/billingInterval';

  let isAnnual = $state(false);
  let showComparison = $state(false);
  let showContactSales = $state(false);
  let openFaqIndex = $state<number | null>(null);
  let comparisonAnchor = $state<HTMLDivElement | null>(null);

  // Pre-filled mailto URL for the Contact Sales modal. Encoded subject/body
  // give a recipient meaningful triage info from the lead instead of a blank
  // message body.
  const contactSalesMailto =
    'mailto:sales@sailnexus.com' +
    '?subject=' +
    encodeURIComponent('SailNexus Enterprise inquiry') +
    '&body=' +
    encodeURIComponent(
      [
        'Hi SailNexus sales team,',
        '',
        "I'm interested in the SailNexus Enterprise plan and would like to discuss:",
        '',
        '- Use case / team size:',
        '- Expected listing volume:',
        '- Integration / API needs:',
        '- Timeline:',
        '',
        'Thanks,',
      ].join('\n')
    );

  // Toggle the comparison table and, when opening, scroll it into view on
  // the next microtask so the user sees the expansion happen instead of a
  // silent state flip below the fold.
  function toggleComparison() {
    showComparison = !showComparison;
    if (showComparison) {
      queueMicrotask(() => {
        comparisonAnchor?.scrollIntoView({ behavior: 'smooth', block: 'start' });
      });
    }
  }

  // Close Contact Sales modal on Escape. Listener is attached only while the
  // modal is open and removed when the modal closes or the component unmounts.
  $effect(() => {
    if (!showContactSales) return;
    const onKeydown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        showContactSales = false;
      }
    };
    window.addEventListener('keydown', onKeydown);
    return () => window.removeEventListener('keydown', onKeydown);
  });

  const faqItems: { question: string; answer: string }[] = [
    {
      question: 'Can I upgrade or downgrade at any time?',
      answer:
        'Yes! You can change your plan at any time. When upgrading, you will be charged the prorated difference. When downgrading, your new rate will apply at the next billing cycle.',
    },
    {
      question: 'What payment methods do you accept?',
      answer:
        'We accept all major credit cards (Visa, MasterCard, American Express) through our secure Stripe integration.',
    },
    {
      question: 'Is there a free trial?',
      answer:
        'Our Free plan is free forever! Pro plans may include a trial period - check the plan details above.',
    },
    {
      question: 'What happens when I cancel?',
      answer:
        'You will continue to have access until the end of your billing period. After that, you will be moved to the Free plan. Your saved data will be preserved.',
    },
    {
      question: 'Do you offer refunds?',
      answer:
        'Yes, we offer a 30-day money-back guarantee on all paid plans. If you are not satisfied, contact us for a full refund within the first 30 days of your subscription.',
    },
  ];

  // W3-4: hardcoded defaultPlans removed — drifted from the backend catalog
  // (SubscriptionPlanCatalog) and silently lied to users about Free-tier
  // limits. Plans now load exclusively from /api/subscription/plans. The
  // loading state is honest; on a real load failure the error UI surfaces
  // instead of a confidently-wrong plan card.

  onMount(async () => {
    try {
      await subscriptionStore.fetchPlans();
    } catch {
      // fetchPlans owns its own error state — nothing extra to do.
    }
    if (authStore.isAuthenticated) {
      try {
        await subscriptionStore.fetchStatus();
      } catch {
        // Status fetch optional
      }
    }
  });

  async function handlePlanSelect(planId: string) {
    if (!authStore.isAuthenticated) {
      // Redirect to register with plan and billing preference preserved
      const billing = isAnnual ? "annual" : "monthly";
      goto(`/register?plan=${encodeURIComponent(planId)}&billing=${billing}`);
      return;
    }

    if (planId === 'free') {
      // For free plan, redirect to dashboard
      goto('/app');
      return;
    }

    // Create Stripe Checkout session and redirect. S05 (FIND-082): the toggle's
    // interval is the interval the session bills on.
    const result = await subscriptionStore.createCheckoutSession(planId, isAnnual ? 'year' : 'month');
    if (result.success && result.url) {
      // Redirect to Stripe's hosted checkout page
      window.location.href = result.url;
    } else if (result.code === SUBSCRIPTION_EXISTS) {
      // S03 (FIND-083): already subscribed — change plan on the live subscription.
      goto(planChangeUrl(planId, isAnnual ? 'year' : 'month'));
    } else {
      // Fallback to local checkout page when Stripe is unavailable
      const billingParam = isAnnual ? "&billing=annual" : "";
      goto(`/checkout?plan=${planId}${billingParam}`);
    }
  }

  let sortedPlans = $derived(
    [...subscriptionStore.plans]
      // Defence in depth: S06 (FIND-104) took internal/E2E plans out of the
      // public catalog, so /plans no longer returns them; never show one if an
      // older backend does.
      .filter((p) => !p.id.startsWith('test-'))
      .sort((a, b) => a.price - b.price)
  );

  // S05 (FIND-082): the toggle's saving is the catalog's (best across paid plans),
  // not a hardcoded figure; the toggle is hidden when no plan is sold annually.
  let annualSavings = $derived(
    sortedPlans.reduce<number | null>((best, plan) => {
      const saving = annualSavingsPercent(plan);
      return saving !== null && (best === null || saving > best) ? saving : best;
    }, null)
  );
  let offersAnnual = $derived(
    sortedPlans.length === 0 || sortedPlans.some((plan) => typeof plan.annualPrice === 'number')
  );

  let currentPlanId = $derived(
    authStore.isAuthenticated
      ? (subscriptionStore.currentSubscription?.planId ||
         authStore.user?.subscription?.plan?.toLowerCase() ||
         'free')
      : ''
  );

  // W13-1: feature comparison table is now driven entirely by the backend
  // SubscriptionPlanCatalog (via /api/subscription/plans). Each row is one
  // capability; cells project either a numeric limit (`Unlimited`/`-`/`N`)
  // or a boolean feature flag (✓/✗). When the catalog gains a new feature
  // flag, add a row here and the table updates without touching markup.
  type LimitRow = { kind: 'limit'; label: string; field: 'maxFavorites' | 'maxAlerts' | 'maxSavedSearches' };
  type FlagRow = { kind: 'flag'; label: string; field: 'canUseAI' | 'canUseSMS' | 'canExportCSV' | 'canExportExcelPdf' | 'canCreateScrapers' | 'canAccessAPI' };
  type ComparisonRow = LimitRow | FlagRow;

  const comparisonRows: ComparisonRow[] = [
    { kind: 'limit', label: 'Saved favorites',     field: 'maxFavorites' },
    { kind: 'limit', label: 'Price alerts',        field: 'maxAlerts' },
    { kind: 'limit', label: 'Saved searches',      field: 'maxSavedSearches' },
    { kind: 'flag',  label: 'AI recommendations',  field: 'canUseAI' },
    { kind: 'flag',  label: 'SMS notifications',   field: 'canUseSMS' },
    { kind: 'flag',  label: 'CSV export',          field: 'canExportCSV' },
    { kind: 'flag',  label: 'Excel / PDF export',  field: 'canExportExcelPdf' },
    { kind: 'flag',  label: 'Custom scrapers',     field: 'canCreateScrapers' },
    { kind: 'flag',  label: 'API access',          field: 'canAccessAPI' },
  ];

  function formatLimitCell(value: number): string {
    if (value === -1) return 'Unlimited';
    if (value === 0) return '—';
    return value.toLocaleString();
  }
</script>

<SeoHead
  title="Pricing — SailNexus"
  description="Choose the perfect plan for your sailboat search. From free to enterprise, find the features you need."
  canonicalPath="/pricing"
/>

<div class="min-h-screen bg-gradient-to-b from-background to-muted/20">
  <!-- Hero Section -->
  <div class="container-wide pt-16 pb-12">
    <div class="text-center max-w-3xl mx-auto">
      <div class="inline-flex items-center gap-2 px-4 py-2 rounded-full bg-primary/10 text-primary text-sm font-medium mb-6">
        <Anchor class="w-4 h-4" />
        Simple, transparent pricing
      </div>
      <h1 class="text-4xl md:text-5xl font-bold tracking-tight mb-4">
        Find Your Perfect Plan
      </h1>
      <p class="text-xl text-muted-foreground mb-8">
        From casual browsers to professional dealers, we have a plan that fits your needs.
        All plans include our powerful boat search and market intelligence tools.
      </p>

      <!-- Billing Toggle -->
      {#if offersAnnual}
      <div class="billing-toggle inline-flex items-center gap-4 p-1 bg-muted rounded-lg" data-testid="billing-toggle">
        <button type="button"
          class={cn("px-4 py-2 rounded-md transition-all", !isAnnual && "bg-background shadow")}
          onclick={() => isAnnual = false}
          data-testid="billing-monthly"
        >
          Monthly
        </button>
        <button type="button"
          class={cn("px-4 py-2 rounded-md transition-all", isAnnual && "bg-background shadow")}
          onclick={() => isAnnual = true}
          data-testid="billing-annual"
        >
          Annual
          {#if annualSavings !== null}
            <span class="ml-2 text-xs text-green-600 dark:text-green-400 font-medium annual-discount" data-testid="annual-discount-label">Save {annualSavings}%</span>
          {/if}
        </button>
      </div>
      {/if}
    </div>
  </div>

  <!-- Pricing Cards -->
  <div class="container-wide pb-16">
    {#if subscriptionStore.loading.plans && sortedPlans.length === 0}
      <div class="flex justify-center items-center py-16">
        <div class="w-8 h-8 border-4 border-primary border-t-transparent rounded-full animate-spin"></div>
      </div>
    {:else if subscriptionStore.errors.plans && sortedPlans.length === 0}
      <div class="text-center py-16">
        <p class="text-destructive mb-4">{subscriptionStore.errors.plans}</p>
        <Button variant="outline" onclick={() => subscriptionStore.fetchPlans()}>
          Try Again
        </Button>
      </div>
    {:else if sortedPlans.length > 0}
      <div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6" data-testid="pricing-cards-grid">
        {#each sortedPlans as plan (plan.id)}
          <PricingCard
            {plan}
            {currentPlanId}
            onSelect={handlePlanSelect}
            isAnnual={isAnnual}
            onContactSales={() => showContactSales = true}
            isLoading={subscriptionStore.loading.checkout}
          />
        {/each}
      </div>
    {:else}
      <div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6" data-testid="pricing-cards-grid">
      </div>
    {/if}
  </div>

  <!-- Feature Comparison -->
  <div class="container-wide py-8 text-center">
    <button type="button" class="text-primary hover:underline font-medium" data-testid="compare-features-btn" onclick={toggleComparison} aria-expanded={showComparison} aria-controls="feature-comparison-anchor">
      {showComparison ? 'Hide comparison' : 'Compare all features'}
    </button>
    <div id="feature-comparison-anchor" bind:this={comparisonAnchor} class="scroll-mt-24"></div>
    {#if showComparison}
      <div data-testid="feature-comparison-table" class="comparison-table mt-8 max-w-4xl mx-auto overflow-x-auto">
        {#if sortedPlans.length > 0}
          <table class="features w-full text-left">
            <thead>
              <tr>
                <th class="p-3">Feature</th>
                {#each sortedPlans as plan (plan.id)}
                  <th class="p-3" data-testid="comparison-header-{plan.id}">{plan.name}</th>
                {/each}
              </tr>
            </thead>
            <tbody>
              {#each comparisonRows as row (row.field)}
                <tr>
                  <td class="p-3">{row.label}</td>
                  {#each sortedPlans as plan (plan.id)}
                    {#if row.kind === 'limit'}
                      <td class="p-3" data-testid="comparison-cell-{plan.id}-{row.field}">
                        {formatLimitCell(plan[row.field])}
                      </td>
                    {:else}
                      <td class="p-3" data-testid="comparison-cell-{plan.id}-{row.field}">
                        {#if plan[row.field]}
                          <svg class="check-icon inline w-4 h-4 text-green-600" aria-label="Included" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M20 6L9 17l-5-5"/></svg>
                          <span class="sr-only">Yes</span>
                        {:else}
                          <svg class="x-icon inline w-4 h-4 text-muted-foreground" aria-label="Not included" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M18 6L6 18M6 6l12 12"/></svg>
                          <span class="sr-only">No</span>
                        {/if}
                      </td>
                    {/if}
                  {/each}
                </tr>
              {/each}
            </tbody>
          </table>
        {:else}
          <p class="text-muted-foreground py-8 text-sm">Plan comparison loads once pricing data is available.</p>
        {/if}
      </div>
    {/if}
  </div>

  <!-- Features Grid -->
  <div class="container-wide py-16 border-t">
    <h2 class="text-2xl font-bold text-center mb-12">Why Choose SailNexus?</h2>
    <div class="grid grid-cols-1 md:grid-cols-3 gap-8">
      <div class="text-center">
        <div class="w-12 h-12 rounded-full bg-primary/10 text-primary mx-auto mb-4 flex items-center justify-center">
          <Zap class="w-6 h-6" />
        </div>
        <h3 class="font-semibold mb-2">AI-Powered Intelligence</h3>
        <p class="text-muted-foreground text-sm">
          Get market insights, price predictions, and personalized recommendations powered by advanced AI.
        </p>
      </div>
      <div class="text-center">
        <div class="w-12 h-12 rounded-full bg-primary/10 text-primary mx-auto mb-4 flex items-center justify-center">
          <Shield class="w-6 h-6" />
        </div>
        <h3 class="font-semibold mb-2">Secure & Private</h3>
        <p class="text-muted-foreground text-sm">
          Your data is encrypted and protected. We never sell your information to third parties.
        </p>
      </div>
      <div class="text-center">
        <div class="w-12 h-12 rounded-full bg-primary/10 text-primary mx-auto mb-4 flex items-center justify-center">
          <Headphones class="w-6 h-6" />
        </div>
        <h3 class="font-semibold mb-2">Dedicated Support</h3>
        <p class="text-muted-foreground text-sm">
          Our team is here to help you find your perfect boat with responsive customer support.
        </p>
      </div>
    </div>
  </div>

  <!-- FAQ Section -->
  <div class="container-wide py-16 border-t" data-testid="faq-section">
    <h2 class="text-2xl font-bold text-center mb-12">Frequently Asked Questions</h2>
    <div class="max-w-3xl mx-auto space-y-6" data-testid="faq-list">
      {#each faqItems as item, i (i)}
        {@const isOpen = openFaqIndex === i}
        {@const buttonId = `faq-question-${i}`}
        {@const panelId = `faq-answer-${i}`}
        <div class="bg-card rounded-lg p-6 border" data-testid="faq-item-{i}">
          <h3 class="font-semibold mb-2">
            <button
              type="button"
              id={buttonId}
              class="w-full text-left cursor-pointer"
              data-testid="faq-question-{i}"
              onclick={() => (openFaqIndex = isOpen ? null : i)}
              aria-expanded={isOpen}
              aria-controls={panelId}
            >
              {item.question}
            </button>
          </h3>
          {#if isOpen}
            <p
              id={panelId}
              role="region"
              aria-labelledby={buttonId}
              class="text-muted-foreground text-sm"
              data-testid="faq-answer-{i}"
            >
              {item.answer}
            </p>
          {/if}
        </div>
      {/each}
    </div>
  </div>

  <!-- Money-back Guarantee -->
  <div class="container-wide py-8 text-center" data-testid="money-back-section">
    <div class="inline-flex items-center gap-2 px-6 py-3 bg-green-500/10 text-green-600 rounded-full border border-green-500/20" data-testid="money-back-badge">
      <Shield class="w-5 h-5" />
      <span class="font-medium" data-testid="money-back-text">30-day money-back guarantee</span>
    </div>
  </div>

  <!-- CTA Section -->
  <div class="container-wide py-16">
    <div class="bg-gradient-to-r from-primary/10 to-primary/5 rounded-2xl p-8 md:p-12 text-center">
      <h2 class="text-2xl md:text-3xl font-bold mb-4">Ready to find your dream boat?</h2>
      <p class="text-muted-foreground mb-8 max-w-2xl mx-auto">
        Join thousands of sailors who use SailNexus to discover, compare, and track sailboats worldwide.
      </p>
      <div class="flex flex-col sm:flex-row gap-4 justify-center">
        {#if authStore.isAuthenticated}
          <Button size="lg" onclick={() => goto('/app')}>
            Go to Dashboard
          </Button>
        {:else}
          <Button size="lg" onclick={() => goto('/register')}>
            Get Started Free
          </Button>
          <Button size="lg" variant="outline" onclick={() => goto('/login')}>
            Sign In
          </Button>
        {/if}
      </div>
    </div>
  </div>

  <!-- Contact Sales Modal -->
  {#if showContactSales}
    <div role="dialog" class="fixed inset-0 z-50 flex items-center justify-center bg-black/50" data-testid="contact-sales-modal">
      <div class="bg-card rounded-lg p-8 max-w-md w-full mx-4 border shadow-lg">
        <h2 class="text-2xl font-bold mb-4">Contact Sales</h2>
        <p class="text-muted-foreground mb-6">
          Get in touch with our sales team for custom enterprise pricing and dedicated support.
          We will reply within one business day.
        </p>
        <div class="space-y-3">
          <a
            href={contactSalesMailto}
            class="inline-flex items-center justify-center w-full rounded-md bg-primary text-primary-foreground hover:bg-primary/90 px-4 py-2 font-medium transition-colors"
            data-testid="contact-sales-email"
            onclick={() => (showContactSales = false)}
          >
            Email Sales
          </a>
          <Button
            variant="outline"
            class="w-full"
            data-testid="contact-sales-form"
            onclick={() => {
              showContactSales = false;
              goto('/contact?topic=enterprise');
            }}
          >
            Open contact form
          </Button>
          <Button
            variant="ghost"
            class="w-full"
            onclick={() => (showContactSales = false)}
          >
            Close
          </Button>
        </div>
      </div>
    </div>
  {/if}
</div>
