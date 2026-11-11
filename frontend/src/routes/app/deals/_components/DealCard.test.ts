import { describe, it, expect } from 'vitest';
import { render, screen } from '@testing-library/svelte';
import DealCard from './DealCard.svelte';
import type { BoatListing } from '$lib/types/boat';

// Polyfill Web Animations API for happy-dom (used by Svelte transitions).
if (!Element.prototype.animate) {
  (Element.prototype as any).animate = function () {
    return {
      cancel() {},
      finish() {},
      pause() {},
      play() {},
      reverse() {},
      onfinish: null,
      finished: Promise.resolve(),
      currentTime: 0,
      playState: 'finished'
    };
  };
}

// Builds a DealListing carrying both a listing price and a deal analysis with a
// price-per-foot, so a single render exercises both the headline price
// (data-testid="deal-price") and the "/ft" line the component renders from
// deal.dealAnalysis.pricePerFoot. The fix under test (FIND-005) threads
// deal.currency through to formatPriceCompact; reverting it collapses every
// one of these back to a hard-coded "$".
function makeDeal(overrides: Record<string, unknown>): BoatListing {
  const base = {
    id: 1,
    year: 2019,
    make: 'Hallberg-Rassy',
    model: 'HR 44',
    price: 289500,
    currency: 'EUR',
    lengthOverall: 44,
    location: 'Saint-Malo, FR',
    mainImageUrl: null,
    dealAnalysis: {
      boatId: 1,
      dealScore: 82,
      pricePerFoot: 769.231,
      priceVsMarket: -8.4,
      priceChangePercent: -5.1,
      hasRecentPriceReduction: false,
      daysOnMarket: 90,
      marketComparison: null,
      analysis: 'Priced below its 44ft peer group.',
      strengths: ['Solid build', 'Good systems'],
      concerns: ['Aging rigging'],
      recommendation: 'Strong value at this price point.',
      generatedAt: '2026-10-20T00:00:00Z'
    },
    ...overrides
  };
  return base as unknown as BoatListing;
}

describe('DealCard — listing price renders in the listing currency (FIND-005)', () => {
  it('renders a EUR listing price with the euro sign, not a dollar', () => {
    const { container } = render(DealCard, {
      props: { deal: makeDeal({ currency: 'EUR' }), onView: () => {}, onFavorite: () => {}, onExplain: () => {} }
    });

    const price = screen.getByTestId('deal-price');
    expect(price.textContent).toContain('€');
    expect(price.textContent).not.toContain('$');
    // The price/ft line derives from the same currency and must not show "$".
    expect(container.textContent).toContain('€769/ft');
    expect(container.textContent).not.toContain('$');
  });

  it('renders a GBP listing price with the pound sign, not a dollar', () => {
    render(DealCard, {
      props: { deal: makeDeal({ currency: 'GBP' }), onView: () => {}, onFavorite: () => {}, onExplain: () => {} }
    });

    const price = screen.getByTestId('deal-price');
    expect(price.textContent).toContain('£');
    expect(price.textContent).not.toContain('$');
  });

  it('renders a USD listing price with the dollar sign', () => {
    render(DealCard, {
      props: { deal: makeDeal({ currency: 'USD' }), onView: () => {}, onFavorite: () => {}, onExplain: () => {} }
    });

    const price = screen.getByTestId('deal-price');
    expect(price.textContent).toContain('$');
    // The price/ft line follows the listing currency too.
    expect(document.body.textContent).toContain('$769/ft');
  });

  it('defaults to the dollar sign when a listing carries no currency', () => {
    render(DealCard, {
      props: { deal: makeDeal({ currency: undefined }), onView: () => {}, onFavorite: () => {}, onExplain: () => {} }
    });

    const price = screen.getByTestId('deal-price');
    expect(price.textContent).toContain('$');
    expect(price.textContent).not.toContain('€');
    expect(price.textContent).not.toContain('£');
  });
});
