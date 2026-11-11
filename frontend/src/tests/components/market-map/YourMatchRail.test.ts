import { describe, it, expect } from 'vitest';
import { render } from '@testing-library/svelte';
import YourMatchRail from '$lib/components/market-map/YourMatchRail.svelte';
import type { FavoriteSegment, SegmentBoat } from '$lib/types/marketMap';

const sampleBoat: SegmentBoat = {
  boatListingId: 1,
  title: 'Cool boat',
  make: 'Beneteau',
  model: '393',
  year: 2005,
  price: 90_000,
  lengthFt: 39,
  city: 'Annapolis',
  state: 'MD',
  latitude: null,
  longitude: null,
  imageUrl: null,
  sourceUrl: null,
  similarityScore: 0.92,
  priceResidual: 12_000,
  isRepresentative: false,
};

const sampleFavoriteSegment: FavoriteSegment = {
  segmentId: 'seg-1',
  segmentLabel: 'Mid-size coastal cruisers',
  marketCategory: 'Cruiser',
  favoriteCount: 2,
  totalBoatsInSegment: 38,
  centroidPriceP50: 105_000,
};

describe('YourMatchRail', () => {
  it('shows the favorite-more-boats CTA when user has < 3 favorites', () => {
    const { container } = render(YourMatchRail, {
      props: {
        favoriteSegments: [],
        favoriteOutliers: [],
        favoritesCount: 1,
        loading: false,
      },
    });
    expect(container.textContent).toContain("Favorite a few boats");
  });

  it('lists the user’s favorite segments when populated', () => {
    const { container } = render(YourMatchRail, {
      props: {
        favoriteSegments: [sampleFavoriteSegment],
        favoriteOutliers: [],
        favoritesCount: 3,
        loading: false,
      },
    });
    expect(container.textContent).toContain('Mid-size coastal cruisers');
    expect(container.textContent).toContain('2 / 38');
  });

  it('surfaces deals when user has ≥3 favorites and outliers exist', () => {
    const { container } = render(YourMatchRail, {
      props: {
        favoriteSegments: [sampleFavoriteSegment],
        favoriteOutliers: [sampleBoat],
        favoritesCount: 3,
        loading: false,
      },
    });
    expect(container.textContent).toContain('Deals in your segments');
    expect(container.textContent).toContain('Cool boat');
  });

  it('does not surface deals when favorites < 3, regardless of outliers', () => {
    const { container } = render(YourMatchRail, {
      props: {
        favoriteSegments: [],
        favoriteOutliers: [sampleBoat],
        favoritesCount: 2,
        loading: false,
      },
    });
    expect(container.textContent).not.toContain('Deals in your segments');
  });
});
