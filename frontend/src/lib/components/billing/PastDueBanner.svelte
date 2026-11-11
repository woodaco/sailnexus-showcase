<script lang="ts">
  /**
   * S08 (FIND-101): the app-shell banner for a failed renewal payment.
   *
   * Inside the grace window the subscriber still has their plan: the banner says
   * when it will stop and how to keep it. Past the window (or once Stripe marks the
   * subscription unpaid) the plan's features are paused: the banner says what was
   * lost and that updating the card restores it. Either way it links to the card
   * update on the billing page (the payment-method section, which S09 turns into the
   * Stripe-hosted portal).
   */
  import { AlertTriangle } from '@lucide/svelte';
  import { formatDate } from '$lib/utils/dateUtils';
  import { isInPastDueGrace, type PastDueNotice } from '$lib/types/subscription';

  interface Props {
    notice: PastDueNotice | null;
    /** Display name of the plan at stake; defaults to the plan id, capitalised. */
    planName?: string;
    /** Where "Update payment method" goes. */
    updateHref?: string;
    /** The instant to judge the grace window against (tests pin it). */
    now?: Date;
  }

  let {
    notice,
    planName,
    updateHref = '/app/billing#payment-method',
    now = undefined
  }: Props = $props();

  function titleCase(id: string): string {
    return id
      .split(/[-_\s]+/)
      .filter(Boolean)
      .map((w) => w.charAt(0).toUpperCase() + w.slice(1))
      .join(' ');
  }

  let name = $derived(planName || (notice ? titleCase(notice.planId) : ''));
  let inGrace = $derived(isInPastDueGrace(notice, now ?? new Date()));
  let deadline = $derived(
    notice?.graceEndsAt
      ? formatDate(notice.graceEndsAt, { month: 'long', day: 'numeric', year: 'numeric' })
      : ''
  );
</script>

{#if notice}
  <div
    role="alert"
    data-testid="past-due-banner"
    data-state={inGrace ? 'grace' : 'lapsed'}
    class="flex flex-col gap-3 border-b px-4 py-3 text-sm sm:flex-row sm:items-center sm:justify-between {inGrace
      ? 'border-yellow-500/40 bg-yellow-500/10 text-yellow-900 dark:text-yellow-100'
      : 'border-destructive/40 bg-destructive/10 text-destructive'}"
  >
    <div class="flex items-start gap-3">
      <AlertTriangle class="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true" />
      <p data-testid="past-due-message">
        {#if inGrace}
          <strong>Your last payment failed.</strong>
          Update your payment method{deadline ? ` by ${deadline}` : ''} to keep {name}.
          We'll retry the charge automatically once your card is updated.
        {:else}
          <strong>Your {name} features are paused</strong> because we couldn't collect your payment.
          Update your payment method to restore them.
        {/if}
      </p>
    </div>
    <a
      href={updateHref}
      data-testid="past-due-update-card"
      class="inline-flex shrink-0 items-center justify-center rounded-md bg-primary px-3 py-1.5 text-sm font-medium text-primary-foreground hover:bg-primary/90 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
    >
      Update payment method
    </a>
  </div>
{/if}
