/**
 * Single source of truth for all role name strings.
 * These MUST mirror the C# RoleNames class in Constants/RoleNames.cs exactly.
 */

export const RoleNames = {
	Admin: 'Admin',
	SuperAdmin: 'SuperAdmin',
	Moderator: 'Moderator',
	Support: 'Support',
	Pro: 'Pro',
	User: 'User'
} as const;

export type RoleName = (typeof RoleNames)[keyof typeof RoleNames];

/**
 * S17 (FIND-088): roles only a SuperAdmin may grant or revoke. Mirrors
 * RoleHierarchyRules.PrivilegedRoles in Services/Users/RoleHierarchyGuard.cs —
 * the server is the authority; the SPA only avoids offering what it would refuse.
 */
export const PrivilegedRoles: readonly RoleName[] = [RoleNames.Admin, RoleNames.SuperAdmin];

/** Roles an actor holding `actorRoles` may not toggle in the role editor. */
export function lockedRolesFor(actorRoles: readonly string[] | undefined): string[] {
	return actorRoles?.includes(RoleNames.SuperAdmin) ? [] : [...PrivilegedRoles];
}

/** Whether `actorRoles` may trigger, retry or delete a background job (FIND-070). */
export function canManageSystemJobs(actorRoles: readonly string[] | undefined): boolean {
	return !!actorRoles?.some((r) => r === RoleNames.Admin || r === RoleNames.SuperAdmin);
}
