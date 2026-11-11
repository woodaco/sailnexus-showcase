import { describe, expect, it } from 'vitest';
import { canManageSystemJobs, lockedRolesFor, PrivilegedRoles, RoleNames } from '../roles';

describe('role hierarchy helpers (S17)', () => {
	it('PrivilegedRoles are exactly Admin and SuperAdmin', () => {
		expect([...PrivilegedRoles].sort()).toEqual([RoleNames.Admin, RoleNames.SuperAdmin].sort());
	});

	it('a SuperAdmin has no locked roles', () => {
		expect(lockedRolesFor([RoleNames.SuperAdmin, RoleNames.Admin])).toEqual([]);
	});

	it('an Admin may not toggle Admin or SuperAdmin', () => {
		expect(lockedRolesFor([RoleNames.Admin]).sort()).toEqual([RoleNames.Admin, RoleNames.SuperAdmin].sort());
	});

	it('an unknown actor is locked out of privileged roles', () => {
		expect(lockedRolesFor(undefined).sort()).toEqual([RoleNames.Admin, RoleNames.SuperAdmin].sort());
	});

	it('only Admin or SuperAdmin manage system jobs', () => {
		expect(canManageSystemJobs([RoleNames.Admin])).toBe(true);
		expect(canManageSystemJobs([RoleNames.SuperAdmin])).toBe(true);
		expect(canManageSystemJobs([RoleNames.Moderator])).toBe(false);
		expect(canManageSystemJobs([RoleNames.Support, RoleNames.User])).toBe(false);
		expect(canManageSystemJobs(undefined)).toBe(false);
	});
});
