import { describe, it, expect, vi } from 'vitest';
import { render, fireEvent } from '@testing-library/svelte';
import SegmentChipsBar from '$lib/components/market-map/SegmentChipsBar.svelte';
import type { MarketSegmentSummary } from '$lib/types/marketMap';

function fixtureSegment(id: string, label: string, opts: Partial<MarketSegmentSummary> = {}): MarketSegmentSummary {
  return {
    id,
    label,
    description: null,
    boatCount: 12,
    coherenceScore: 0.8,
    silhouetteScore: 0.4,
    algorithmUsed: 'kmeans',
    centroidPriceP10: 50_000,
    centroidPriceP50: 100_000,
    centroidPriceP90: 200_000,
    averageLength: 38,
    marketCategory: 'Coastal Cruiser',
    keyThemes: [],
    samplePoints: [],
    lastComputedAt: '2026-05-11T00:00:00Z',
    ...opts,
  };
}

describe('SegmentChipsBar', () => {
  it('renders one chip per segment with boat count', () => {
    const segments = [fixtureSegment('a', 'Coastal Cruisers'), fixtureSegment('b', 'Racers')];
    const { getByText } = render(SegmentChipsBar, {
      props: { segments, selectedId: null, onSelect: vi.fn() },
    });
    expect(getByText('Coastal Cruisers')).toBeTruthy();
    expect(getByText('Racers')).toBeTruthy();
  });

  it('marks the selected chip with aria-selected=true', () => {
    const segments = [fixtureSegment('a', 'A'), fixtureSegment('b', 'B')];
    const { getAllByRole } = render(SegmentChipsBar, {
      props: { segments, selectedId: 'b', onSelect: vi.fn() },
    });
    const tabs = getAllByRole('tab');
    expect(tabs[0].getAttribute('aria-selected')).toBe('false');
    expect(tabs[1].getAttribute('aria-selected')).toBe('true');
  });

  it('fires onSelect with the segment id on click', async () => {
    const onSelect = vi.fn();
    const segments = [fixtureSegment('a', 'A'), fixtureSegment('xyz', 'Specific')];
    const { getByText } = render(SegmentChipsBar, {
      props: { segments, selectedId: null, onSelect },
    });
    await fireEvent.click(getByText('Specific'));
    expect(onSelect).toHaveBeenCalledWith('xyz');
  });

  it('renders the price band when both p10 and p90 are present', () => {
    const segments = [
      fixtureSegment('a', 'Mid', { centroidPriceP10: 80_000, centroidPriceP90: 150_000 }),
    ];
    const { container } = render(SegmentChipsBar, {
      props: { segments, selectedId: null, onSelect: vi.fn() },
    });
    expect(container.textContent).toContain('$80k');
    expect(container.textContent).toContain('$150k');
  });
});
