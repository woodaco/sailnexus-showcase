vi.mock('$lib/stores/authStore.svelte', () => {
  // token is a read-only getter on the real store; back the mock with a
  // closure variable so tests can drive it via authStore.token = ...
  let _token: string | null = null;
  return {
    authStore: {
      get token() { return _token; },
      set token(v: string | null) { _token = v; },
    },
  };
});

vi.mock('../apiService', () => ({
  apiService: {
    getCsrfHeaders: vi.fn(async () => ({ 'X-CSRF-TOKEN': 'csrf-abc' })),
    get: vi.fn(),
    post: vi.fn(),
  },
}));

import { getPersonalizedRecommendations, trackUserInteraction } from '../recommendationService';
import { authStore } from '$lib/stores/authStore.svelte';
import { apiService } from '../apiService';

// authStore.token is a read-only getter in production; the mock above backs it
// with a writable setter, so drive it through a writable-typed handle.
const mockAuth = authStore as unknown as { token: string | null };

describe('getPersonalizedRecommendations', () => {
  const mockedGet = vi.mocked(apiService.get);

  beforeEach(() => {
    mockedGet.mockReset();
    mockAuth.token = null;
  });

  it('GETs /api/recommendations/personalized via apiService with the supplied query params', async () => {
    mockedGet.mockResolvedValue({ success: true, data: { recommendations: [] } } as never);

    const params = new URLSearchParams({ category: 'cruiser', maxPrice: '50000' });
    await getPersonalizedRecommendations(params);

    expect(mockedGet).toHaveBeenCalledWith(
      '/api/recommendations/personalized?category=cruiser&maxPrice=50000',
    );
  });

  it('returns the unwrapped envelope data on success', async () => {
    const data = { recommendations: [{ boatId: 1 }] };
    mockedGet.mockResolvedValue({ success: true, data } as never);

    const result = await getPersonalizedRecommendations(new URLSearchParams());
    expect(result).toEqual(data);
  });

  it('throws with the envelope error when the response is unsuccessful', async () => {
    mockedGet.mockResolvedValue({ success: false, error: 'Unauthorized' } as never);
    await expect(getPersonalizedRecommendations(new URLSearchParams())).rejects.toThrow(/Unauthorized/);
  });

  it('throws when success is true but data is missing', async () => {
    mockedGet.mockResolvedValue({ success: true } as never);
    await expect(getPersonalizedRecommendations(new URLSearchParams())).rejects.toThrow(
      /Failed to load recommendations/,
    );
  });
});

describe('trackUserInteraction', () => {
  const mockedPost = vi.mocked(apiService.post);

  beforeEach(() => {
    mockedPost.mockReset();
    mockAuth.token = null;
  });

  it('POSTs to /api/recommendations/interaction, remapping boatListingId -> boatId and dropping properties', async () => {
    mockedPost.mockResolvedValue({ success: true } as never);

    await trackUserInteraction({
      boatListingId: 42,
      interactionType: 'click',
      properties: { source: 'recommendations' },
    });

    expect(mockedPost).toHaveBeenCalledTimes(1);
    expect(mockedPost).toHaveBeenCalledWith('/api/recommendations/interaction', {
      boatId: 42,
      interactionType: 'click',
    });
  });

  it('returns true when the envelope reports success', async () => {
    mockedPost.mockResolvedValue({ success: true } as never);
    await expect(trackUserInteraction({ boatListingId: 1, interactionType: 'view' })).resolves.toBe(true);
  });

  it('returns false when the envelope reports failure', async () => {
    mockedPost.mockResolvedValue({ success: false } as never);
    await expect(trackUserInteraction({ boatListingId: 1, interactionType: 'view' })).resolves.toBe(false);
  });
});
