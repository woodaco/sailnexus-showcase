import { describe, it, expect, vi } from 'vitest';
import { render, screen } from '@testing-library/svelte';
import { tick } from 'svelte';
import InsightsTab from '../InsightsTab.svelte';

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
    marketInsights: null,
    marketTrends: null,
    inventoryAnalysis: null,
    ...overrides
  };
}

describe('InsightsTab — price distribution rendering', () => {
  it('renders min/avg/median/max prices via formatPriceCompact', async () => {
    render(InsightsTab, {
      props: makeProps({
        marketInsights: {
          totalListings: 1200,
          avgPrice: 350000,
          medianPrice: 310000,
          minPrice: 125000,
          maxPrice: 850000,
          topMakes: []
        },
        marketTrends: {
          period: 'Q4 2024',
          averagePrice: 340000,
          priceChange: 2.3,
          totalListings: 1200,
          soldListings: 85
        }
      })
    });

    await tick();

    // Price labels
    expect(screen.getByText('Minimum')).toBeTruthy();
    expect(screen.getByText('Average')).toBeTruthy();
    expect(screen.getByText('Median')).toBeTruthy();
    expect(screen.getByText('Maximum')).toBeTruthy();

    // Compact prices — formatPriceCompact rounds sub-thousand, uses K for thousands, M for millions
    expect(screen.getByText('$125K')).toBeTruthy();   // 125000
    expect(screen.getByText('$350K')).toBeTruthy();   // 350000
    expect(screen.getByText('$310K')).toBeTruthy();   // 310000
    expect(screen.getByText('$850K')).toBeTruthy();   // 850000
  });

  it('renders M-bucket prices for values >= 1M', async () => {
    render(InsightsTab, {
      props: makeProps({
        marketInsights: {
          totalListings: 50,
          avgPrice: 2500000,
          medianPrice: 2100000,
          minPrice: 1500000,
          maxPrice: 4200000,
          topMakes: []
        },
        marketTrends: {
          period: 'Q4 2024',
          averagePrice: 2400000,
          priceChange: 1.5,
          totalListings: 50,
          soldListings: 5
        }
      })
    });

    await tick();

    expect(screen.getByText('$1.5M')).toBeTruthy();
    expect(screen.getByText('$2.5M')).toBeTruthy();
    expect(screen.getByText('$2.1M')).toBeTruthy();
    expect(screen.getByText('$4.2M')).toBeTruthy();
  });

  it('renders sub-thousand prices as whole dollars', async () => {
    render(InsightsTab, {
      props: makeProps({
        marketInsights: {
          totalListings: 10,
          avgPrice: 769,
          medianPrice: 500,
          minPrice: 100,
          maxPrice: 999,
          topMakes: []
        },
        marketTrends: {
          period: 'Q4 2024',
          averagePrice: 700,
          priceChange: 0.5,
          totalListings: 10,
          soldListings: 1
        }
      })
    });

    await tick();

    expect(screen.getByText('$100')).toBeTruthy();
    expect(screen.getByText('$769')).toBeTruthy();
    expect(screen.getByText('$500')).toBeTruthy();
    expect(screen.getByText('$999')).toBeTruthy();
  });

  it('renders 0 when marketInsights is null (fallback in template)', async () => {
    render(InsightsTab, {
      props: makeProps({
        marketInsights: null,
        marketTrends: {
          period: 'Q4 2024',
          averagePrice: 300000,
          priceChange: 1.0,
          totalListings: 100,
          soldListings: 10
        }
      })
    });

    await tick();

    // All four price fields fall back to 0 → '$0'
    expect(screen.getAllByText('$0').length).toBe(4);
  });
});

describe('InsightsTab — top manufacturers rendering', () => {
  it('renders make name and count from topMakes array', async () => {
    render(InsightsTab, {
      props: makeProps({
        marketInsights: {
          totalListings: 1200,
          avgPrice: 350000,
          medianPrice: 310000,
          minPrice: 125000,
          maxPrice: 850000,
          topMakes: [
            { name: 'Beneteau', count: 42, avgPrice: 180000, change: 5 },
            { name: 'Jeanneau', count: 35, avgPrice: 160000, change: -2 },
            { name: 'Hunter', count: 28, avgPrice: 120000, change: 3 },
            { name: 'Catalina', count: 22, avgPrice: 95000, change: 1 },
            { name: 'Lagoon', count: 18, avgPrice: 320000, change: 7 }
          ]
        },
        marketTrends: {
          period: 'Q4 2024',
          averagePrice: 340000,
          priceChange: 2.3,
          totalListings: 1200,
          soldListings: 85
        }
      })
    });

    await tick();

    // Make names render as text (not [object Object])
    expect(screen.getByText('Beneteau')).toBeTruthy();
    expect(screen.getByText('Jeanneau')).toBeTruthy();
    expect(screen.getByText('Hunter')).toBeTruthy();
    expect(screen.getByText('Catalina')).toBeTruthy();
    expect(screen.getByText('Lagoon')).toBeTruthy();

    // Counts render as text
    expect(screen.getByText('42')).toBeTruthy();
    expect(screen.getByText('35')).toBeTruthy();
    expect(screen.getByText('28')).toBeTruthy();
    expect(screen.getByText('22')).toBeTruthy();
    expect(screen.getByText('18')).toBeTruthy();
  });

  it('renders "No data available" when topMakes is empty', async () => {
    render(InsightsTab, {
      props: makeProps({
        marketInsights: {
          totalListings: 0,
          avgPrice: 0,
          medianPrice: 0,
          minPrice: 0,
          maxPrice: 0,
          topMakes: []
        },
        marketTrends: {
          period: 'Q4 2024',
          averagePrice: 300000,
          priceChange: 0,
          totalListings: 0,
          soldListings: 0
        }
      })
    });

    await tick();

    expect(screen.getByText('No data available')).toBeTruthy();
  });

  it('truncates topMakes to 5 entries', async () => {
    render(InsightsTab, {
      props: makeProps({
        marketInsights: {
          totalListings: 500,
          avgPrice: 200000,
          medianPrice: 180000,
          minPrice: 80000,
          maxPrice: 600000,
          topMakes: [
            { name: 'Beneteau', count: 100, avgPrice: 180000, change: 5 },
            { name: 'Jeanneau', count: 80, avgPrice: 160000, change: -2 },
            { name: 'Hunter', count: 60, avgPrice: 120000, change: 3 },
            { name: 'Catalina', count: 50, avgPrice: 95000, change: 1 },
            { name: 'Lagoon', count: 40, avgPrice: 320000, change: 7 },
            { name: 'Princess', count: 30, avgPrice: 280000, change: -1 },
            { name: 'Azimut', count: 20, avgPrice: 350000, change: 4 }
          ]
        },
        marketTrends: {
          period: 'Q4 2024',
          averagePrice: 340000,
          priceChange: 2.3,
          totalListings: 500,
          soldListings: 50
        }
      })
    });

    await tick();

    // Top 5 should appear
    expect(screen.getByText('Beneteau')).toBeTruthy();
    expect(screen.getByText('Jeanneau')).toBeTruthy();
    expect(screen.getByText('Hunter')).toBeTruthy();
    expect(screen.getByText('Catalina')).toBeTruthy();
    expect(screen.getByText('Lagoon')).toBeTruthy();
    // 6th and 7th should NOT appear
    expect(screen.queryByText('Princess')).toBeNull();
    expect(screen.queryByText('Azimut')).toBeNull();
  });

  it('renders make names and counts even when avgPrice and change are missing', async () => {
    render(InsightsTab, {
      props: makeProps({
        marketInsights: {
          totalListings: 500,
          avgPrice: 200000,
          medianPrice: 180000,
          minPrice: 80000,
          maxPrice: 600000,
          topMakes: [
            { name: 'TestMaker', count: 10 }
          ]
        },
        marketTrends: {
          period: 'Q4 2024',
          averagePrice: 340000,
          priceChange: 2.3,
          totalListings: 500,
          soldListings: 50
        }
      })
    });

    await tick();

    // The component reads make.name and make.count; avgPrice/change are optional
    expect(screen.getByText('TestMaker')).toBeTruthy();
    expect(screen.getByText('10')).toBeTruthy();
  });
});

describe('InsightsTab — inventory analysis rendering', () => {
  it('renders inventory analysis metrics when provided', async () => {
    render(InsightsTab, {
      props: makeProps({
        marketInsights: {
          totalListings: 500,
          avgPrice: 200000,
          medianPrice: 180000,
          minPrice: 80000,
          maxPrice: 600000,
          topMakes: []
        },
        marketTrends: {
          period: 'Q4 2024',
          averagePrice: 340000,
          priceChange: 2.3,
          totalListings: 500,
          soldListings: 50
        },
        inventoryAnalysis: {
          totalInventory: 1250,
          averageDaysOnMarket: 45,
          turnoverRate: '12.3% quarterly'
        }
      })
    });

    await tick();

    expect(screen.getByText('Total Inventory')).toBeTruthy();
    expect(screen.getByText('1,250')).toBeTruthy();
    expect(screen.getByText('Avg Days on Market')).toBeTruthy();
    expect(screen.getByText('45')).toBeTruthy();
    expect(screen.getByText('Turnover Rate')).toBeTruthy();
    expect(screen.getByText('12.3% quarterly')).toBeTruthy();
  });

  it('renders "--" for missing inventoryAnalysis fields', async () => {
    render(InsightsTab, {
      props: makeProps({
        marketInsights: {
          totalListings: 500,
          avgPrice: 200000,
          medianPrice: 180000,
          minPrice: 80000,
          maxPrice: 600000,
          topMakes: []
        },
        marketTrends: {
          period: 'Q4 2024',
          averagePrice: 340000,
          priceChange: 2.3,
          totalListings: 500,
          soldListings: 50
        },
        inventoryAnalysis: {
          totalInventory: 1250,
          averageDaysOnMarket: undefined,
          turnoverRate: undefined
        }
      })
    });

    await tick();

    expect(screen.getByText('Total Inventory')).toBeTruthy();
    expect(screen.getByText('1,250')).toBeTruthy();
    expect(screen.getByText('Avg Days on Market')).toBeTruthy();
    // Both averageDaysOnMarket and turnoverRate render '--'
    expect(screen.getAllByText('--').length).toBe(2);
    expect(screen.getByText('Turnover Rate')).toBeTruthy();
  });
});

describe('InsightsTab — empty state', () => {
  it('shows loading message when marketTrends is null', async () => {
    render(InsightsTab, {
      props: makeProps({
        marketInsights: null,
        marketTrends: null,
        inventoryAnalysis: null
      })
    });

    await tick();

    expect(screen.getByText('Loading market insights...')).toBeTruthy();
  });
});
