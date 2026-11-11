/**
 * Shared state between the moderation layout shell and its two tab pages.
 * The layout owns the four submission counts (rendered in the stats card row
 * and used for sidebar/tab badges) plus the refresh-all action; each tab page
 * decrements the relevant counter when it processes an item.
 */
export const ADMIN_MODERATION_CONTEXT = Symbol('admin-moderation-context');

export interface AdminModerationContext {
	readonly userListingsCount: number;
	readonly userBoatsCount: number;
	readonly extractedListingsCount: number;
	readonly extractedBoatsCount: number;
	readonly anyLoading: boolean;
	adjustUserListings(delta: number): void;
	adjustUserBoats(delta: number): void;
	adjustExtractedListings(delta: number): void;
	adjustExtractedBoats(delta: number): void;
	refreshCounts(): Promise<void>;
}
