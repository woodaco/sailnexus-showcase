<script lang="ts">
  import { Check, Sparkles, Zap, Info } from '@lucide/svelte';
  import * as Card from '$lib/components/ui/card';
  import { Button } from '$lib/components/ui/button';
  import Badge from '$lib/components/ui/badge/badge.svelte';
  import { cn } from '$lib/utils';
  import type { SubscriptionPlan } from '$lib/types/subscription';
  import { formatPrice, formatLimit } from '$lib/types/subscription';
  import { planPriceFor, annualSavingsPercent } from '$lib/utils/billingInterval';

  interface Props {
    plan: SubscriptionPlan;
    currentPlanId?: string;
    onSelect: (planId: string) => void;
    isLoading?: boolean;
    isAnnual?: boolean;
    onContactSales?: () => void;
  }

  let { plan, currentPlanId, onSelect, isLoading = false, isAnnual = false, onContactSales }: Props = $props();

  let isCurrentPlan = $derived(currentPlanId === plan.id);
  let isDowngrade = $derived(
    currentPlanId && ['basic', 'pro', 'enterprise'].includes(currentPlanId) &&
    (plan.id === 'free' ||
     (currentPlanId === 'enterprise' && plan.id !== 'enterprise') ||
     (currentPlanId === 'pro' && ['free', 'basic'].includes(plan.id)))
  );

  // S05 (FIND-082): annual shows the catalog's annual price — the amount checkout
  // charges — not a client-side "monthly × 10". A plan not sold annually keeps its
  // monthly price and says so.
  let annualPrice = $derived(isAnnual && plan.price > 0 ? planPriceFor(plan, 'year') : null);

  let displayPrice = $derived(annualPrice ?? plan.price);

  let displayInterval = $derived(annualPrice !== null ? 'year' : plan.interval);

  let savings = $derived(annualPrice !== null ? annualSavingsPercent(plan) : null);

  let hoveredFeature = $state<string | null>(null);

  const featureDescriptions: Record<string, string> = {
    'Basic boat search': 'Search through thousands of boat listings with basic filters.',
    '5 saved boats': 'Save up to 5 boats to your favorites list for quick access.',
    '5 saved favorites': 'Save up to 5 boats to your favorites list for quick access.',
    'Email alerts': 'Receive email notifications when new boats match your criteria.',
    '1 price alert (email)': 'Receive one email notification when a boat price changes.',
    'Unlimited saved boats': 'Save as many boats as you want to your favorites list.',
    'Advanced search filters': 'Filter by hull type, keel, rigging, year range, and more.',
    'Price history charts': 'View historical price trends for any boat listing over time.',
    'Price predictions': 'AI-powered price predictions to help you find the best deals.',
    'Market analysis reports': 'Get detailed market reports with pricing insights and trends.',
    'Market intelligence & trends': 'Get detailed market intelligence with pricing insights and trend analysis.',
    'Priority support': 'Get faster response times from our dedicated support team.',
    'All Pro features': 'Includes every feature available in the Pro plan.',
    'Everything in Basic': 'Includes every feature available in the Basic plan.',
    'Everything in Pro': 'Includes every feature available in the Pro plan.',
    'Everything in Free': 'Includes every feature available in the Free plan.',
    'API access': 'Programmatic access to our boat data and market intelligence APIs.',
    'Custom integrations': 'Build custom integrations with your existing tools and workflows.',
    'Custom scrapers': 'Create and manage custom web scrapers for boat listing sources.',
    'Dedicated account manager': 'A personal account manager to help with your specific needs.',
    'SLA guarantee': 'Guaranteed uptime and response times with our service level agreement.',
    'Browse ALL listings': 'Search through our complete database of boat listings.',
    'Search with all filters': 'Use all available search filters to find your perfect boat.',
    'View full boat details': 'Access complete details for every boat listing.',
    'View price history': 'See how boat prices have changed over time.',
    'AI-powered recommendations': 'Get personalized boat recommendations powered by AI.',
    'Similar boats finder': 'Discover boats similar to ones you like.',
    'Natural language search': 'Search for boats using natural language queries.',
    'SMS notifications': 'Receive SMS alerts for price changes and new listings.',
    'Unlimited alerts & searches': 'No limits on the number of alerts and saved searches.',
    'Excel/PDF export': 'Export boat data to Excel and PDF formats.',
    'CSV export': 'Export boat data to CSV format.',
    'Bulk export': 'Export large amounts of boat data at once.',
  };

  function handleSelect() {
    if (!isCurrentPlan && !isLoading) {
      onSelect(plan.id);
    }
  }

  function getButtonText(): string {
    if (isCurrentPlan) return 'Manage Subscription';
    if (plan.id === 'free') return 'Get Started';
    if (isDowngrade) return 'Downgrade';
    return 'Upgrade Now';
  }

  function getButtonVariant(): 'default' | 'outline' | 'secondary' {
    if (isCurrentPlan) return 'secondary';
    if (plan.isPopular) return 'default';
    return 'outline';
  }
</script>

<Card.Root
  class={cn(
    "relative flex flex-col h-full transition-all duration-200",
    plan.isPopular && "border-primary shadow-lg scale-[1.02]",
    isCurrentPlan && "border-green-500 bg-green-50/5"
  )}
  data-testid="plan-card-{plan.id}"
>
  {#if plan.isPopular}
    <div class="absolute -top-3 left-1/2 -translate-x-1/2">
      <Badge class="bg-primary text-primary-foreground px-3 py-1" data-testid="popular-badge">
        <Sparkles class="w-3 h-3 mr-1" />
        Most Popular
      </Badge>
    </div>
  {/if}

  {#if isCurrentPlan}
    <div class="absolute -top-3 right-4">
      <Badge variant="outline" class="bg-green-500/10 border-green-500 text-green-600 px-3 py-1" data-testid="current-badge">
        <Check class="w-3 h-3 mr-1" />
        Current
      </Badge>
    </div>
  {/if}

  <Card.Header class="text-center pb-2">
    <Card.Title class="text-2xl font-bold" data-testid="plan-name">{plan.name}</Card.Title>
    <Card.Description class="text-muted-foreground">
      {plan.description}
    </Card.Description>
  </Card.Header>

  <Card.Content class="flex-1 space-y-6">
    <!-- Pricing -->
    <div class="text-center">
      <div class="flex items-baseline justify-center gap-1">
        <span class="text-4xl font-bold" data-testid="plan-price">
          {displayPrice === 0 ? 'Free' : formatPrice(displayPrice, plan.currency)}
        </span>
        {#if displayPrice > 0}
          <span class="text-muted-foreground" data-testid="plan-interval">per {displayInterval}</span>
        {:else}
          <span class="text-muted-foreground" data-testid="plan-interval">forever</span>
        {/if}
      </div>
      {#if savings !== null}
        <div class="savings-badge mt-2" data-testid="savings-badge">
          <Badge variant="outline" class="text-green-600 border-green-500 bg-green-500/10 text-xs">
            Save {savings}%
          </Badge>
        </div>
      {:else if isAnnual && plan.price > 0}
        <p class="text-xs text-muted-foreground mt-2" data-testid="monthly-only-note">Billed monthly only</p>
      {/if}
      {#if plan.trialPeriodDays > 0}
        <p class="text-sm text-muted-foreground mt-1">
          {plan.trialPeriodDays}-day free trial
        </p>
      {/if}
    </div>

    <!-- Limits Summary -->
    <div class="grid grid-cols-3 gap-2 py-4 border-y border-border/50">
      <div class="text-center">
        <div class="text-lg font-semibold">
          {formatLimit(plan.maxFavorites ?? 5)}
        </div>
        <div class="text-xs text-muted-foreground">Favorites</div>
      </div>
      <div class="text-center">
        <div class="text-lg font-semibold">
          {formatLimit(plan.maxAlerts ?? 0)}
        </div>
        <div class="text-xs text-muted-foreground">Alerts</div>
      </div>
      <div class="text-center">
        <div class="text-lg font-semibold">
          {formatLimit(plan.maxSavedSearches ?? 0)}
        </div>
        <div class="text-xs text-muted-foreground">Searches</div>
      </div>
    </div>

    <!-- Features List -->
    <ul class="space-y-3" data-testid="plan-features">
      {#each plan.features as feature}
        <li class="flex items-start gap-3 relative">
          <div class="rounded-full p-0.5 bg-green-500/10 text-green-600 mt-0.5">
            <Check class="w-3.5 h-3.5" />
          </div>
          <span class="text-sm text-muted-foreground flex-1">{feature}</span>
          {#if featureDescriptions[feature]}
            <button type="button"
              class="feature-info-icon text-muted-foreground hover:text-foreground transition-colors"
              aria-label="Info"
              onmouseenter={() => hoveredFeature = feature}
              onmouseleave={() => hoveredFeature = null}
              onfocus={() => hoveredFeature = feature}
              onblur={() => hoveredFeature = null}
            >
              <Info class="w-3.5 h-3.5" />
            </button>
          {/if}
          {#if hoveredFeature === feature && featureDescriptions[feature]}
            <div role="tooltip" class="tooltip absolute right-0 top-6 z-10 bg-popover text-popover-foreground text-xs p-2 rounded-md shadow-md border max-w-48">
              {featureDescriptions[feature]}
            </div>
          {/if}
        </li>
      {/each}
    </ul>
  </Card.Content>

  <Card.Footer class="pt-4 flex flex-col gap-2">
    <Button
      variant={getButtonVariant()}
      class={cn(
        "w-full",
        plan.isPopular && !isCurrentPlan && "bg-primary hover:bg-primary/90"
      )}
      disabled={isCurrentPlan || isLoading}
      onclick={handleSelect}
      data-testid="plan-button"
    >
      {#if isLoading}
        <div class="w-4 h-4 border-2 border-current border-t-transparent rounded-full animate-spin mr-2"></div>
      {:else if plan.isPopular && !isCurrentPlan}
        <Zap class="w-4 h-4 mr-2" />
      {/if}
      {getButtonText()}
    </Button>
    {#if plan.id === 'enterprise' && onContactSales}
      <button type="button"
        class="text-sm text-muted-foreground hover:text-foreground underline transition-colors"
        onclick={onContactSales}
        data-testid="contact-sales"
      >
        Contact Sales
      </button>
    {/if}
  </Card.Footer>
</Card.Root>
