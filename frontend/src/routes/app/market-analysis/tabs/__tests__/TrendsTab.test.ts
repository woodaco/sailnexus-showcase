import { describe, it, expect, vi } from 'vitest';
import { render, screen } from '@testing-library/svelte';
import { tick } from 'svelte';
import TrendsTab from '../TrendsTab.svelte';

// Polyfill Web Animations API for happy-dom
if (!Element.prototype.animate) {
  (Element.prototype as any).animate = function () {
    return {
      cancel() {}, finish() {}, pause() {}, play() {}, reverse() {},
      onfinish: null, finished: Promise.resolve(), currentTime: 0, playState: 'finished'
    };
  };
}

function makeProps(overrides: Record<string, unknown>) {
  return {
    pricePredictions: null,
    seasonalPatterns: null,
    onLoadPredictions: vi.fn(),
    onLoadSeasonalPatterns: vi.fn(),
    ...overrides
  };
}

describe('TrendsTab — InsufficientData branch', () => {
  it('renders statusReason when provided', async () => {
    render(TrendsTab, {
      props: makeProps({
        pricePredictions: {
          status: 'InsufficientData',
          statusReason: 'Not enough comparable listings in this segment.'
        }
      })
    });
    await tick();

    expect(screen.getByText('No prediction available')).toBeTruthy();
    expect(screen.getByText('Not enough comparable listings in this segment.')).toBeTruthy();
  });

  it('renders fallback text when statusReason is null', async () => {
    render(TrendsTab, {
      props: makeProps({
        pricePredictions: {
          status: 'InsufficientData',
          statusReason: null
        }
      })
    });
    await tick();

    expect(screen.getByText('No prediction available')).toBeTruthy();
    expect(screen.getByText('Insufficient comparable data for this segment.')).toBeTruthy();
  });
});

describe('TrendsTab — normal forecast branch', () => {
  it('renders predicted price, range, and confidence', async () => {
    render(TrendsTab, {
      props: makeProps({
        pricePredictions: {
          status: 'Ok',
          predictedPrice: 450000,
          minPrice: 400000,
          maxPrice: 500000,
          confidenceScore: 0.75,
          factors: ['Strong seasonal demand', 'Low inventory'],
          timeHorizon: '6-Month'
        }
      })
    });
    await tick();

    expect(screen.getByText('6-Month Forecast')).toBeTruthy();
    expect(screen.getByText('$450K')).toBeTruthy();
    expect(screen.getByText('Range: $400K – $500K')).toBeTruthy();
    expect(screen.getByText('Confidence: 75.0%')).toBeTruthy();
  });

  it('renders factors list when present', async () => {
    render(TrendsTab, {
      props: makeProps({
        pricePredictions: {
          status: 'Ok',
          predictedPrice: 300000,
          minPrice: null,
          maxPrice: null,
          confidenceScore: null,
          factors: ['High demand for sailboats', 'Limited supply']
        }
      })
    });
    await tick();

    expect(screen.getByText('Why we predict this')).toBeTruthy();
    expect(screen.getByText('High demand for sailboats')).toBeTruthy();
    expect(screen.getByText('Limited supply')).toBeTruthy();
  });

  it('shows -- for null predictedPrice', async () => {
    render(TrendsTab, {
      props: makeProps({
        pricePredictions: {
          status: 'Ok',
          predictedPrice: null,
          minPrice: null,
          maxPrice: null,
          confidenceScore: null,
          factors: []
        }
      })
    });
    await tick();

    expect(screen.getByText('--')).toBeTruthy();
  });
});

describe('TrendsTab — seasonal patterns panel', () => {
  it('renders peakDemandPeriod and bestSellingMonths when present', async () => {
    render(TrendsTab, {
      props: makeProps({
        pricePredictions: null,
        seasonalPatterns: {
          peakDemandPeriod: 'Summer',
          bestSellingMonths: ['June', 'July', 'August']
        }
      })
    });
    await tick();

    expect(screen.getByText('Peak Demand: Summer')).toBeTruthy();
    expect(screen.getByText('Best-selling months: June, July, August')).toBeTruthy();
  });

  it('shows "not enough history" message when peakDemandPeriod is falsy', async () => {
    render(TrendsTab, {
      props: makeProps({
        pricePredictions: null,
        seasonalPatterns: {
          peakDemandPeriod: '',
          bestSellingMonths: []
        }
      })
    });
    await tick();

    expect(
      screen.getByText('Not enough monthly history to detect a seasonal pattern yet.')
    ).toBeTruthy();
  });

  it('shows peakDemandPeriod but no best-selling months line when bestSellingMonths is empty', async () => {
    render(TrendsTab, {
      props: makeProps({
        pricePredictions: null,
        seasonalPatterns: {
          peakDemandPeriod: 'Spring',
          bestSellingMonths: []
        }
      })
    });
    await tick();

    expect(screen.getByText('Peak Demand: Spring')).toBeTruthy();
    // bestSellingMonths line should NOT appear (length check in component)
    expect(screen.queryByText('Best-selling months:')).toBeNull();
  });
});
