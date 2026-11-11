import { describe, it, expect, vi, beforeEach } from 'vitest';
import { updateFavoriteStatus, INTEREST_STATUS_DISPLAY } from '../favoriteStatusService';
import { InterestStatus } from '$lib/types/journey';

vi.mock('../apiService', () => ({
	apiService: {
		patch: vi.fn()
	}
}));

import { apiService } from '../apiService';
const mockedPatch = apiService.patch as ReturnType<typeof vi.fn>;

describe('favoriteStatusService', () => {
	beforeEach(() => {
		mockedPatch.mockReset();
	});

	describe('updateFavoriteStatus', () => {
		it('PATCHes /api/listings/{id}/favorite/status with the numeric status', async () => {
			mockedPatch.mockResolvedValue({
				success: true,
				data: {
					success: true,
					status: 1,
					statusName: 'Pursuing',
					statusChangedAt: '2026-05-10T12:00:00Z'
				}
			});

			await updateFavoriteStatus(42, InterestStatus.Pursuing);

			expect(mockedPatch).toHaveBeenCalledWith('/api/listings/42/favorite/status', {
				status: 1
			});
		});

		it('returns the unwrapped data on success', async () => {
			const payload = {
				success: true,
				status: 0,
				statusName: 'Watching',
				statusChangedAt: '2026-05-10T12:00:00Z'
			};
			mockedPatch.mockResolvedValue({ success: true, data: payload });

			const result = await updateFavoriteStatus(7, InterestStatus.Watching);

			expect(result).toEqual(payload);
		});

		it('returns null when apiService reports success: false', async () => {
			mockedPatch.mockResolvedValue({ success: false, error: '500' });

			const result = await updateFavoriteStatus(7, InterestStatus.Passed);

			expect(result).toBeNull();
		});

		it('returns null when data is missing on a "success: true" envelope', async () => {
			mockedPatch.mockResolvedValue({ success: true });

			const result = await updateFavoriteStatus(7, InterestStatus.Dream);

			expect(result).toBeNull();
		});

		it('forwards each InterestStatusValue as a number, not a stringified enum name', async () => {
			mockedPatch.mockResolvedValue({ success: true, data: { success: true, status: 0, statusName: 'Watching', statusChangedAt: '' } });
			for (const value of Object.values(InterestStatus)) {
				mockedPatch.mockClear();
				await updateFavoriteStatus(1, value);
				const body = mockedPatch.mock.calls[0][1];
				expect(typeof body.status).toBe('number');
				expect(body.status).toBe(value);
			}
		});
	});

	describe('INTEREST_STATUS_DISPLAY', () => {
		it('has an entry for every InterestStatus value', () => {
			for (const value of Object.values(InterestStatus)) {
				expect(INTEREST_STATUS_DISPLAY[value]).toBeDefined();
			}
		});

		it('every entry has the full required shape (label, badgeClass, icon, etc.)', () => {
			for (const value of Object.values(InterestStatus)) {
				const entry = INTEREST_STATUS_DISPLAY[value];
				expect(entry.label).toBeTruthy();
				expect(entry.shortLabel).toBeTruthy();
				expect(entry.description).toBeTruthy();
				expect(entry.badgeClass).toBeTruthy();
				expect(entry.ringClass).toBeTruthy();
				expect(entry.icon).toBeTruthy();
			}
		});

		it('Dream uses the amber accent (canonical color contract)', () => {
			expect(INTEREST_STATUS_DISPLAY[InterestStatus.Dream].badgeClass).toContain('amber');
		});

		it('Pursuing uses the rose accent', () => {
			expect(INTEREST_STATUS_DISPLAY[InterestStatus.Pursuing].badgeClass).toContain('rose');
		});
	});
});
