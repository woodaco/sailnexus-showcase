import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen, waitFor } from '@testing-library/svelte';
import { tick } from 'svelte';

// Polyfill Web Animations API for happy-dom
if (!Element.prototype.animate) {
  (Element.prototype as any).animate = function () {
    return {
      cancel() {}, finish() {}, pause() {}, play() {}, reverse() {},
      onfinish: null, finished: Promise.resolve(), currentTime: 0, playState: 'finished'
    };
  };
}

const mockProfile = {
  scraperId: 1,
  scraperName: 'TestScraper',
  learningMaturity: 'intermediate',
  activeRules: 3,
  totalRules: 5,
  averagePerformance: 0.82,
  strengths: [],
  improvementAreas: []
};

function makeMockStore(overrides: { scraperProfiles?: typeof mockProfile[]; scraperProfilesTotalCount?: number } = {}) {
  return {
    scraperProfiles: overrides.scraperProfiles ?? [],
    scraperProfilesTotalCount: overrides.scraperProfilesTotalCount ?? 0
  };
}

import ScrapersTab from '../ScrapersTab.svelte';

describe('ScrapersTab pagination indicator', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('shows "Showing N of M scraper profiles" when loaded count differs from total', async () => {
    const store = makeMockStore({
      scraperProfiles: [mockProfile, { ...mockProfile, scraperId: 2, scraperName: 'ScraperB' }, { ...mockProfile, scraperId: 3, scraperName: 'ScraperC' }],
      scraperProfilesTotalCount: 41
    });

    render(ScrapersTab, {
      props: {
        store: store as any,
        onRefresh: vi.fn(),
        onOptimize: vi.fn()
      }
    });

    await tick();

    await waitFor(() => {
      expect(screen.getByText(/Showing 3 of 41 scraper profiles/)).toBeInTheDocument();
    });
  });

  it('shows the same count when loaded equals total', async () => {
    const store = makeMockStore({
      scraperProfiles: [mockProfile],
      scraperProfilesTotalCount: 1
    });

    render(ScrapersTab, {
      props: {
        store: store as any,
        onRefresh: vi.fn(),
        onOptimize: vi.fn()
      }
    });

    await tick();

    await waitFor(() => {
      expect(screen.getByText(/Showing 1 of 1 scraper profiles/)).toBeInTheDocument();
    });
  });

  it('does not show the pagination line when no profiles are loaded', async () => {
    const store = makeMockStore({
      scraperProfiles: [],
      scraperProfilesTotalCount: 0
    });

    render(ScrapersTab, {
      props: {
        store: store as any,
        onRefresh: vi.fn(),
        onOptimize: vi.fn()
      }
    });

    await tick();

    expect(screen.queryByText(/Showing \d+ of \d+ scraper profiles/)).not.toBeInTheDocument();
  });
});
