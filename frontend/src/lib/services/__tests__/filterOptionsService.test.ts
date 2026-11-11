vi.mock('../apiService', () => ({
  apiService: {
    get: vi.fn(),
  },
}));

import { getBoatSpecificationFilterOptions } from '../filterOptionsService';
import { apiService } from '../apiService';

describe('getBoatSpecificationFilterOptions', () => {
  it('hits the /api/boats/filter-options endpoint via apiService', async () => {
    vi.mocked(apiService.get).mockResolvedValue({
      success: true,
      data: { makes: ['Catalina'], categories: ['Cruiser'] },
    });

    await getBoatSpecificationFilterOptions();

    expect(apiService.get).toHaveBeenCalledWith('/api/boats/filter-options');
  });

  it('returns the unwrapped data on success', async () => {
    const payload = {
      makes: ['Catalina', 'Beneteau'],
      categories: ['Cruiser', 'Racer'],
      hullTypes: ['Mono'],
      conditions: ['Used'],
      keelTypes: ['Fin'],
      rigTypes: ['Sloop'],
      designers: ['Frers'],
      builders: ['Catalina Yachts'],
    };
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: payload });

    const result = await getBoatSpecificationFilterOptions();
    expect(result).toEqual(payload);
  });

  it('throws with the API error message on success: false', async () => {
    vi.mocked(apiService.get).mockResolvedValue({ success: false, error: 'Forbidden' });
    await expect(getBoatSpecificationFilterOptions()).rejects.toThrow('Forbidden');
  });

  it('throws a generic message when success is true but data is missing', async () => {
    vi.mocked(apiService.get).mockResolvedValue({ success: true, data: undefined });
    await expect(getBoatSpecificationFilterOptions()).rejects.toThrow(/Filter options request failed/);
  });

  it('throws a generic message when success is false and no error string is provided', async () => {
    vi.mocked(apiService.get).mockResolvedValue({ success: false });
    await expect(getBoatSpecificationFilterOptions()).rejects.toThrow(/Filter options request failed/);
  });
});
