import { describe, it, expect, vi } from 'vitest';
import { render, fireEvent } from '@testing-library/svelte';
import MarketMapEmptyState from '$lib/components/market-map/MarketMapEmptyState.svelte';

describe('MarketMapEmptyState', () => {
  it('renders the computing variant with the 90-second hint', () => {
    const { container } = render(MarketMapEmptyState, { props: { variant: 'computing' } });
    expect(container.textContent).toContain('Mapping the market');
    expect(container.textContent).toContain('90 seconds');
  });

  it('renders the insufficient variant with a browse-listings CTA', () => {
    const { getByText } = render(MarketMapEmptyState, {
      props: { variant: 'insufficient', boatCount: 30 },
    });
    expect(getByText('Browse all listings')).toBeTruthy();
  });

  it('renders the no-segments variant with fragmented-market copy', () => {
    const { container } = render(MarketMapEmptyState, { props: { variant: 'no-segments' } });
    expect(container.textContent).toContain('too fragmented');
  });

  it('renders the error variant and fires onRetry', async () => {
    const onRetry = vi.fn();
    const { getByText } = render(MarketMapEmptyState, {
      props: { variant: 'error', message: 'API exploded', onRetry },
    });
    expect(getByText('API exploded')).toBeTruthy();
    await fireEvent.click(getByText('Try again'));
    expect(onRetry).toHaveBeenCalled();
  });
});
