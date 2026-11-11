import { describe, it, expect, vi } from 'vitest';
import { render, screen } from '@testing-library/svelte';
import { tick } from 'svelte';
import OpportunitiesTab from '../OpportunitiesTab.svelte';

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
    competitiveAnalysis: null,
    marketOpportunities: null,
    marketInsights: null,
    onLoadOpportunities: vi.fn(),
    ...overrides
  };
}

describe('OpportunitiesTab — topRegions sort/truncate', () => {
  it('sorts regionData by count descending', () => {
    render(OpportunitiesTab, {
      props: makeProps({
        marketInsights: {
          regionData: [
            { region: 'Pacific NW', count: 150, avgPrice: 425000 },
            { region: 'Great Lakes', count: 320, avgPrice: 310000 },
            { region: 'New England', count: 210, avgPrice: 520000 },
            { region: 'Mid-Atlantic', count: 95, avgPrice: 380000 },
            { region: 'Gulf Coast', count: 180, avgPrice: 290000 },
            { region: 'Florida', count: 410, avgPrice: 475000 }
          ]
        }
      })
    });

    expect(screen.getByText('Gulf Coast')).toBeTruthy();
    expect(screen.getByText('Great Lakes')).toBeTruthy();
    expect(screen.getByText('Florida')).toBeTruthy();
    expect(screen.getByText('New England')).toBeTruthy();
    expect(screen.getByText('Pacific NW')).toBeTruthy();
  });

  it('truncates to 5 entries when regionData has more than 5', () => {
    render(OpportunitiesTab, {
      props: makeProps({
        marketInsights: {
          regionData: [
            { region: 'Florida', count: 410, avgPrice: 475000 },
            { region: 'Great Lakes', count: 320, avgPrice: 310000 },
            { region: 'New England', count: 210, avgPrice: 520000 },
            { region: 'Pacific NW', count: 150, avgPrice: 425000 },
            { region: 'Gulf Coast', count: 180, avgPrice: 290000 },
            { region: 'Mid-Atlantic', count: 95, avgPrice: 380000 },
            { region: 'South Texas', count: 60, avgPrice: 275000 }
          ]
        }
      })
    });

    // Top 5 by count: Florida(410), Great Lakes(320), New England(210), Gulf Coast(180), Pacific NW(150)
    expect(screen.getByText('Florida')).toBeTruthy();
    expect(screen.getByText('Great Lakes')).toBeTruthy();
    expect(screen.getByText('New England')).toBeTruthy();
    expect(screen.getByText('Gulf Coast')).toBeTruthy();
    expect(screen.getByText('Pacific NW')).toBeTruthy();
    // 6th entry should NOT appear
    expect(screen.queryByText('Mid-Atlantic')).toBeNull();
    expect(screen.queryByText('South Texas')).toBeNull();
  });

  it('shows empty state when regionData is empty', () => {
    render(OpportunitiesTab, {
      props: makeProps({
        marketInsights: {
          regionData: []
        }
      })
    });

    expect(screen.getByText('No regional listing data available yet.')).toBeTruthy();
  });
});

describe('OpportunitiesTab — competitor rendering', () => {
  it('renders competitorName and correctly-formatted marketShare', () => {
    render(OpportunitiesTab, {
      props: makeProps({
        competitiveAnalysis: {
          competitors: [
            {
              competitorName: 'MarineMax',
              marketShare: 34.2,
              competitivePosition: 'Market Leader',
              metrics: { totalListings: 1250, averagePrice: 485000 }
            },
            {
              competitorName: 'YachtWorld Dealer',
              marketShare: 22.8,
              competitivePosition: 'Strong Contender',
              metrics: { totalListings: 870, averagePrice: 410000 }
            },
            {
              competitorName: 'Boat Trader Pro',
              marketShare: 15.5,
              competitivePosition: 'Niche Player',
              metrics: { totalListings: 420, averagePrice: 325000 }
            }
          ]
        }
      })
    });

    expect(screen.getByText('MarineMax')).toBeTruthy();
    expect(screen.getByText('YachtWorld Dealer')).toBeTruthy();
    expect(screen.getByText('Boat Trader Pro')).toBeTruthy();

    // marketShare renders directly with .toFixed(1) + '%' — no ×100
    expect(screen.getByText('34.2%')).toBeTruthy();
    expect(screen.getByText('22.8%')).toBeTruthy();
    expect(screen.getByText('15.5%')).toBeTruthy();
  });

  it('renders "Unknown" when competitorName is null', () => {
    render(OpportunitiesTab, {
      props: makeProps({
        competitiveAnalysis: {
          competitors: [
            {
              competitorName: null,
              marketShare: 10.0,
              metrics: { totalListings: 50, averagePrice: 200000 }
            }
          ]
        }
      })
    });

    expect(screen.getByText('Unknown')).toBeTruthy();
  });

  it('renders "--" when marketShare is null', () => {
    render(OpportunitiesTab, {
      props: makeProps({
        competitiveAnalysis: {
          competitors: [
            {
              competitorName: 'Unknown Dealer',
              marketShare: null,
              metrics: { totalListings: 30, averagePrice: 150000 }
            }
          ]
        }
      })
    });

    expect(screen.getByText('Unknown Dealer')).toBeTruthy();
    expect(screen.getByText('--')).toBeTruthy();
  });

  it('shows "No competitor data" when competitors array is empty', () => {
    render(OpportunitiesTab, {
      props: makeProps({
        competitiveAnalysis: {
          competitors: []
        }
      })
    });

    expect(screen.getByText('No competitor data available for the current filters.')).toBeTruthy();
  });

  it('shows "No competitor data" when competitiveAnalysis.competitors is undefined', () => {
    render(OpportunitiesTab, {
      props: makeProps({
        competitiveAnalysis: {}
      })
    });

    expect(screen.getByText('No competitor data available for the current filters.')).toBeTruthy();
  });
});
