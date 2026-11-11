import { vi, describe, it, expect, beforeEach, beforeAll } from 'vitest';
import { render, screen, fireEvent, waitFor, within } from '@testing-library/svelte';
import type { User } from '$lib/types/user';

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/stores', () => ({
	page: {
		subscribe: vi.fn((fn: Function) => {
			fn({
				url: new URL('http://localhost/admin/users'),
				params: {},
				route: { id: '/admin/users' },
				status: 200,
				error: null,
				data: {},
				form: null
			});
			return () => {};
		})
	}
}));

const mockGetAllUsers = vi.fn();
const mockGetAvailableRoles = vi.fn();
const mockCreateUser = vi.fn();
const mockUpdateUser = vi.fn();
const mockDeleteUser = vi.fn();
const mockResetUserPassword = vi.fn();
const mockSendPasswordResetEmail = vi.fn();
const mockBulkDeleteUsers = vi.fn();
const mockLockUser = vi.fn();
const mockUnlockUser = vi.fn();

vi.mock('$lib/services/apiService', () => ({
	apiService: {
		getAllUsers: (...args: unknown[]) => mockGetAllUsers(...args),
		getAvailableRoles: (...args: unknown[]) => mockGetAvailableRoles(...args),
		createUser: (...args: unknown[]) => mockCreateUser(...args),
		updateUser: (...args: unknown[]) => mockUpdateUser(...args),
		deleteUser: (...args: unknown[]) => mockDeleteUser(...args),
		resetUserPassword: (...args: unknown[]) => mockResetUserPassword(...args),
		sendPasswordResetEmail: (...args: unknown[]) => mockSendPasswordResetEmail(...args),
		bulkDeleteUsers: (...args: unknown[]) => mockBulkDeleteUsers(...args),
		lockUser: (...args: unknown[]) => mockLockUser(...args),
		unlockUser: (...args: unknown[]) => mockUnlockUser(...args),
		get: vi.fn().mockResolvedValue({ data: [], success: true }),
		post: vi.fn().mockResolvedValue({ success: true }),
		put: vi.fn().mockResolvedValue({ success: true }),
		delete: vi.fn().mockResolvedValue({ success: true })
	}
}));

const mockNotificationsAdd = vi.fn();
vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: mockNotificationsAdd, remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: {
    success: vi.fn(),
    error: vi.fn(),
    warning: vi.fn(),
    info: vi.fn(),
    boat: vi.fn(),
    clear: vi.fn(),
    add: vi.fn()
  },
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
  boat: vi.fn(),
  clear: vi.fn()
}));

vi.mock('$lib/stores/authStore.svelte', () => ({
	authStore: {
		isAuthenticated: true,
		user: { id: '1', email: 'admin@test.com' },
		isAdmin: vi.fn().mockReturnValue(true),
		hasRole: vi.fn().mockReturnValue(true),
		beginImpersonation: vi.fn()
	}
}));

vi.mock('$lib/utils/logger', () => {
	const scopedLogger = { info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn(), log: vi.fn() };
	const loggerObj = {
		info: vi.fn(),
		warn: vi.fn(),
		error: vi.fn(),
		debug: vi.fn(),
		log: vi.fn(),
		scoped: vi.fn(() => scopedLogger)
	};
	return { logger: loggerObj, default: loggerObj };
});

// Helpers

// The DataTable shell renders row actions in both the desktop table and the
// mobile card list, so testids like `delete-user-btn` resolve to two nodes
// per row. Tests only care about clicking *a* button, so pick the first.
function firstByTestId(testId: string): HTMLElement {
	const els = screen.getAllByTestId(testId);
	return els[0] as HTMLElement;
}

function makeUser(overrides: Partial<User> = {}): User {
	return {
		id: 'u1',
		email: 'john@example.com',
		firstName: 'John',
		lastName: 'Doe',
		createdDate: '2025-01-15T10:30:00Z',
		lastLoginDate: '2025-06-01T14:00:00Z',
		emailAlerts: true,
		smsAlerts: false,
		pushNotifications: false,
		roles: ['User'],
		status: 'Active',
		isActive: true,
		twoFactorEnabled: false,
		...overrides
	};
}

function makeSuperAdmin(overrides: Partial<User> = {}): User {
	return makeUser({
		id: 'sa1',
		email: 'super@example.com',
		firstName: 'Super',
		lastName: 'Admin',
		roles: ['SuperAdmin', 'Admin'],
		status: 'Active',
		isActive: true,
		...overrides
	});
}

const sampleUsers: User[] = [
	makeUser({ id: 'u1', firstName: 'John', lastName: 'Doe', email: 'john@example.com', roles: ['User'], status: 'Active' }),
	makeUser({ id: 'u2', firstName: 'Jane', lastName: 'Smith', email: 'jane@example.com', roles: ['Admin'], status: 'Active' }),
	makeUser({ id: 'u3', firstName: 'Bob', lastName: 'Wilson', email: 'bob@example.com', roles: ['Pro'], status: 'Disabled', isActive: false }),
	makeUser({ id: 'u4', firstName: 'Alice', lastName: 'Brown', email: 'alice@example.com', roles: ['User'], status: 'Pending' }),
	makeSuperAdmin({ id: 'sa1', firstName: 'Super', lastName: 'Admin', email: 'super@example.com' })
];

const sampleRoles = ['SuperAdmin', 'Admin', 'Pro', 'User'];

function setupDefaultMocks(users: User[] = sampleUsers, roles: string[] = sampleRoles) {
	mockGetAllUsers.mockResolvedValue({
		success: true,
		data: { items: users, page: 1, pageSize: users.length, totalCount: users.length, totalPages: 1 }
	});
	mockGetAvailableRoles.mockResolvedValue({ success: true, data: roles });
}

// Pre-import the page component so the module transform cost isn't paid per-test
let AdminUsersPage: typeof import('../+page.svelte').default;

async function renderPage(opts: { waitForLoad?: boolean } = {}) {
	const waitForLoad = opts.waitForLoad !== false;
	if (!AdminUsersPage) {
		AdminUsersPage = (await import('../+page.svelte')).default;
	}
	const result = render(AdminUsersPage);
	if (waitForLoad) {
		// Wait for onMount to complete (loadUsers + loadRoles)
		await waitFor(() => {
			expect(mockGetAllUsers).toHaveBeenCalled();
		});
		// Let async operations and re-renders settle
		await new Promise(r => setTimeout(r, 10));
	}
	return result;
}

// Tests

describe('Admin Users Page', () => {
	beforeAll(async () => {
		// Pre-import the heavy component so the module transform cost is paid once.
		// The page has many shadcn-ui imports that take a long time to transform.
		// Set up basic mocks for the initial import's onMount
		mockGetAllUsers.mockResolvedValue({
			success: true,
			data: { items: [], page: 1, pageSize: 0, totalCount: 0, totalPages: 0 }
		});
		mockGetAvailableRoles.mockResolvedValue({ success: true, data: [] });
		AdminUsersPage = (await import('../+page.svelte')).default;
	}, 60000);

	beforeEach(() => {
		vi.clearAllMocks();
		// Mock URL.createObjectURL and URL.revokeObjectURL for export tests
		globalThis.URL.createObjectURL = vi.fn().mockReturnValue('blob:mock-url');
		globalThis.URL.revokeObjectURL = vi.fn();
	});

	// Data Loading

	describe('data loading', () => {
		it('calls getAllUsers on mount', async () => {
			setupDefaultMocks();
			await renderPage();
			expect(mockGetAllUsers).toHaveBeenCalled();
		});

		it('calls getAvailableRoles on mount', async () => {
			setupDefaultMocks();
			await renderPage();
			expect(mockGetAvailableRoles).toHaveBeenCalledTimes(1);
		});

		it('shows error notification when loadUsers fails', async () => {
			mockGetAllUsers.mockRejectedValue(new Error('Network error'));
			mockGetAvailableRoles.mockResolvedValue({ success: true, data: sampleRoles });
			await renderPage({ waitForLoad: true });
			await waitFor(() => {
				expect(mockNotificationsAdd).toHaveBeenCalledWith(
					expect.objectContaining({ type: 'error', message: 'Error loading users' })
				);
			});
		});

		it('renders user management heading after data loads', async () => {
			setupDefaultMocks();
			await renderPage();
			expect(screen.getByText('Users & roles')).toBeInTheDocument();
		});
	});

	// User List Rendering

	describe('user list rendering', () => {
		it('renders user items for each user', async () => {
			setupDefaultMocks();
			await renderPage();
			await waitFor(() => {
				const userItems = screen.getAllByTestId('user-item');
				expect(userItems.length).toBe(sampleUsers.length);
			});
		});

		it('displays user names correctly', async () => {
			setupDefaultMocks();
			await renderPage();
			await waitFor(() => {
				const names = screen.getAllByTestId('user-name');
				expect(names[0]).toHaveTextContent('John Doe');
				expect(names[1]).toHaveTextContent('Jane Smith');
			});
		});

		it('displays user emails correctly', async () => {
			setupDefaultMocks();
			await renderPage();
			await waitFor(() => {
				const emails = screen.getAllByTestId('user-email');
				expect(emails[0]).toHaveTextContent('john@example.com');
				expect(emails[1]).toHaveTextContent('jane@example.com');
			});
		});

		it('displays user statuses correctly', async () => {
			setupDefaultMocks();
			await renderPage();
			await waitFor(() => {
				const statuses = screen.getAllByTestId('user-status');
				expect(statuses[0]).toHaveTextContent('Active');
				expect(statuses[2]).toHaveTextContent('Disabled');
				expect(statuses[3]).toHaveTextContent('Pending');
			});
		});

		it('displays user display roles as highest priority', async () => {
			setupDefaultMocks();
			await renderPage();
			await waitFor(() => {
				const roles = screen.getAllByTestId('user-role');
				expect(roles[0]).toHaveTextContent('User');
				expect(roles[1]).toHaveTextContent('Admin');
				expect(roles[2]).toHaveTextContent('Pro');
				// SuperAdmin user should show SuperAdmin
				expect(roles[4]).toHaveTextContent('SuperAdmin');
			});
		});

		it('shows total and filtered user counts in header', async () => {
			setupDefaultMocks();
			await renderPage();
			await waitFor(() => {
				expect(screen.getByText(/5 total/)).toBeInTheDocument();
				expect(screen.getByText(/5 shown/)).toBeInTheDocument();
			});
		});
	});

	// Pure Function Behavior (tested via rendered output)

	describe('getRoleColor (via rendered role badges)', () => {
		it('applies purple class for SuperAdmin role badge', async () => {
			setupDefaultMocks([makeSuperAdmin()]);
			await renderPage();
			await waitFor(() => {
				const roleBadge = screen.getByTestId('user-role');
				expect(roleBadge.className).toContain('purple');
			});
		});

		it('applies blue class for Admin role badge', async () => {
			setupDefaultMocks([makeUser({ roles: ['Admin'] })]);
			await renderPage();
			await waitFor(() => {
				const roleBadge = screen.getByTestId('user-role');
				expect(roleBadge.className).toContain('blue');
			});
		});

		it('applies amber class for Pro role badge', async () => {
			setupDefaultMocks([makeUser({ roles: ['Pro'] })]);
			await renderPage();
			await waitFor(() => {
				const roleBadge = screen.getByTestId('user-role');
				expect(roleBadge.className).toContain('amber');
			});
		});

		it('applies gray class for User role badge', async () => {
			setupDefaultMocks([makeUser({ roles: ['User'] })]);
			await renderPage();
			await waitFor(() => {
				const roleBadge = screen.getByTestId('user-role');
				expect(roleBadge.className).toContain('gray');
			});
		});
	});

	describe('getStatusColor (via rendered status badges)', () => {
		it('applies green class for Active status badge', async () => {
			setupDefaultMocks([makeUser({ status: 'Active' })]);
			await renderPage();
			await waitFor(() => {
				const statusBadge = screen.getByTestId('user-status');
				expect(statusBadge.className).toContain('green');
			});
		});

		it('applies red class for Disabled status badge', async () => {
			setupDefaultMocks([makeUser({ status: 'Disabled' })]);
			await renderPage();
			await waitFor(() => {
				const statusBadge = screen.getByTestId('user-status');
				expect(statusBadge.className).toContain('red');
			});
		});

		it('applies yellow class for Pending status badge', async () => {
			setupDefaultMocks([makeUser({ status: 'Pending' })]);
			await renderPage();
			await waitFor(() => {
				const statusBadge = screen.getByTestId('user-status');
				expect(statusBadge.className).toContain('yellow');
			});
		});
	});

	describe('formatDate (via rendered dates)', () => {
		it('shows "N/A" for users without lastLoginDate', async () => {
			// formatDateTime returns 'N/A' for empty/null dates (see dateUtils.ts).
			setupDefaultMocks([makeUser({ lastLoginDate: '' })]);
			await renderPage();
			await waitFor(() => {
				expect(screen.getAllByText('N/A').length).toBeGreaterThan(0);
			});
		});

		it('formats valid dates in en-US locale', async () => {
			setupDefaultMocks([makeUser({ createdDate: '2025-01-15T10:30:00Z', lastLoginDate: '2025-06-01T14:00:00Z' })]);
			await renderPage();
			await waitFor(() => {
				// Check that at least one of the date formats is present (locale-dependent)
				const userRow = screen.getByTestId('user-item');
				expect(userRow.textContent).toMatch(/Jan|Jun/);
			});
		});
	});

	describe('getUserDisplayRole (via rendered output)', () => {
		it('returns SuperAdmin when user has SuperAdmin and Admin roles', async () => {
			setupDefaultMocks([makeUser({ roles: ['Admin', 'SuperAdmin', 'User'] })]);
			await renderPage();
			await waitFor(() => {
				expect(screen.getByTestId('user-role')).toHaveTextContent('SuperAdmin');
			});
		});

		it('returns Admin when user has Admin and User roles but not SuperAdmin', async () => {
			setupDefaultMocks([makeUser({ roles: ['User', 'Admin'] })]);
			await renderPage();
			await waitFor(() => {
				expect(screen.getByTestId('user-role')).toHaveTextContent('Admin');
			});
		});

		it('returns Pro when user has Pro and User roles', async () => {
			setupDefaultMocks([makeUser({ roles: ['User', 'Pro'] })]);
			await renderPage();
			await waitFor(() => {
				expect(screen.getByTestId('user-role')).toHaveTextContent('Pro');
			});
		});
	});

	// Search & Filter

	describe('search and filter', () => {
		it('filters users by name when typing in search', async () => {
			setupDefaultMocks();
			await renderPage();
			const searchInput = screen.getByTestId('user-search');
			await fireEvent.input(searchInput, { target: { value: 'John' } });
			await waitFor(() => {
				const userItems = screen.getAllByTestId('user-item');
				expect(userItems.length).toBe(1);
				expect(screen.getByTestId('user-name')).toHaveTextContent('John Doe');
			});
		});

		it('filters users by email when typing in search', async () => {
			setupDefaultMocks();
			await renderPage();
			const searchInput = screen.getByTestId('user-search');
			await fireEvent.input(searchInput, { target: { value: 'jane@' } });
			await waitFor(() => {
				const userItems = screen.getAllByTestId('user-item');
				expect(userItems.length).toBe(1);
				expect(screen.getByTestId('user-email')).toHaveTextContent('jane@example.com');
			});
		});

		it('search is case-insensitive', async () => {
			setupDefaultMocks();
			await renderPage();
			const searchInput = screen.getByTestId('user-search');
			await fireEvent.input(searchInput, { target: { value: 'bob' } });
			await waitFor(() => {
				const userItems = screen.getAllByTestId('user-item');
				expect(userItems.length).toBe(1);
				expect(screen.getByTestId('user-name')).toHaveTextContent('Bob Wilson');
			});
		});

		it('shows no user rows when search matches nothing', async () => {
			setupDefaultMocks();
			await renderPage();
			const searchInput = screen.getByTestId('user-search');
			await fireEvent.input(searchInput, { target: { value: 'nonexistentuser' } });
			await waitFor(() => {
				const userItems = screen.queryAllByTestId('user-item');
				expect(userItems.length).toBe(0);
			});
		});

		it('searches by full name (first + last combined)', async () => {
			setupDefaultMocks();
			await renderPage();
			const searchInput = screen.getByTestId('user-search');
			await fireEvent.input(searchInput, { target: { value: 'John Doe' } });
			await waitFor(() => {
				const userItems = screen.getAllByTestId('user-item');
				expect(userItems.length).toBe(1);
			});
		});

		it('updates shown count when filters are applied', async () => {
			setupDefaultMocks();
			await renderPage();
			const searchInput = screen.getByTestId('user-search');
			await fireEvent.input(searchInput, { target: { value: 'John' } });
			await waitFor(() => {
				expect(screen.getByText(/1 shown/)).toBeInTheDocument();
			});
		});
	});

	// CRUD Operations

	describe('create user', () => {
		it('opens create dialog when Add User button is clicked', async () => {
			setupDefaultMocks();
			await renderPage();
			const addBtn = screen.getByText('Add User');
			await fireEvent.click(addBtn);
			await waitFor(() => {
				expect(screen.getByText('Create New User')).toBeInTheDocument();
			});
		});
	});

	describe('delete user', () => {
		it('calls deleteUser API when confirmed via AlertDialog', async () => {
			setupDefaultMocks([makeUser({ id: 'u1', firstName: 'John', lastName: 'Doe' })]);
			mockDeleteUser.mockResolvedValue({ success: true });

			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('delete-user-btn')).toBeInTheDocument();
			});
			// Click delete button to open AlertDialog
			await fireEvent.click(firstByTestId('delete-user-btn'));
			// Wait for AlertDialog to appear and click the destructive "Delete" action button
			await waitFor(() => {
				expect(screen.getByRole('alertdialog')).toBeInTheDocument();
			});
			const dialog = screen.getByRole('alertdialog');
			const confirmBtn = within(dialog).getByRole('button', { name: 'Delete' });
			await fireEvent.click(confirmBtn);
			await waitFor(() => {
				expect(mockDeleteUser).toHaveBeenCalledWith('u1');
			});
		});

		it('does not call deleteUser API when cancelled via AlertDialog', async () => {
			setupDefaultMocks([makeUser({ id: 'u1', firstName: 'John', lastName: 'Doe' })]);

			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('delete-user-btn')).toBeInTheDocument();
			});
			// Click delete button to open AlertDialog
			await fireEvent.click(firstByTestId('delete-user-btn'));
			// Wait for AlertDialog to appear and click the Cancel button
			await waitFor(() => {
				expect(screen.getByRole('alertdialog')).toBeInTheDocument();
			});
			const dialog = screen.getByRole('alertdialog');
			const cancelBtn = within(dialog).getByRole('button', { name: 'Cancel' });
			await fireEvent.click(cancelBtn);
			expect(mockDeleteUser).not.toHaveBeenCalled();
		});

		it('shows success notification after delete', async () => {
			setupDefaultMocks([makeUser({ id: 'u1', firstName: 'Test', lastName: 'User' })]);
			mockDeleteUser.mockResolvedValue({ success: true });

			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('delete-user-btn')).toBeInTheDocument();
			});
			// Click delete button to open AlertDialog
			await fireEvent.click(firstByTestId('delete-user-btn'));
			await waitFor(() => {
				expect(screen.getByRole('alertdialog')).toBeInTheDocument();
			});
			const dialog = screen.getByRole('alertdialog');
			const confirmBtn = within(dialog).getByRole('button', { name: 'Delete' });
			await fireEvent.click(confirmBtn);
			await waitFor(() => {
				expect(mockNotificationsAdd).toHaveBeenCalledWith(
					expect.objectContaining({ type: 'success', message: 'User deleted successfully' })
				);
			});
		});

		it('shows error notification when delete fails', async () => {
			setupDefaultMocks([makeUser({ id: 'u1', firstName: 'John', lastName: 'Doe' })]);
			mockDeleteUser.mockResolvedValue({ success: false });

			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('delete-user-btn')).toBeInTheDocument();
			});
			// Click delete button to open AlertDialog
			await fireEvent.click(firstByTestId('delete-user-btn'));
			await waitFor(() => {
				expect(screen.getByRole('alertdialog')).toBeInTheDocument();
			});
			const dialog = screen.getByRole('alertdialog');
			const confirmBtn = within(dialog).getByRole('button', { name: 'Delete' });
			await fireEvent.click(confirmBtn);
			await waitFor(() => {
				expect(mockNotificationsAdd).toHaveBeenCalledWith(
					expect.objectContaining({ type: 'error', message: 'Failed to delete user' })
				);
			});
		});

		it('does not show delete button for SuperAdmin users', async () => {
			setupDefaultMocks([makeSuperAdmin()]);
			await renderPage();
			await waitFor(() => {
				expect(screen.getByTestId('user-item')).toBeInTheDocument();
			});
			expect(screen.queryByTestId('delete-user-btn')).not.toBeInTheDocument();
		});
	});

	describe('toggle user status', () => {
		it('calls updateUser to disable an active user', async () => {
			setupDefaultMocks([makeUser({ id: 'u1', status: 'Active', isActive: true })]);
			mockUpdateUser.mockResolvedValue({ success: true, data: makeUser({ id: 'u1', status: 'Disabled', isActive: false }) });

			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('disable-user')).toBeInTheDocument();
			});
			await fireEvent.click(firstByTestId('disable-user'));
			await waitFor(() => {
				expect(mockUpdateUser).toHaveBeenCalledWith('u1', expect.objectContaining({ isActive: false }));
			});
		});

		it('calls updateUser to enable a disabled user', async () => {
			setupDefaultMocks([makeUser({ id: 'u2', status: 'Disabled', isActive: false })]);
			mockUpdateUser.mockResolvedValue({ success: true, data: makeUser({ id: 'u2', status: 'Active', isActive: true }) });

			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('enable-user')).toBeInTheDocument();
			});
			await fireEvent.click(firstByTestId('enable-user'));
			await waitFor(() => {
				expect(mockUpdateUser).toHaveBeenCalledWith('u2', expect.objectContaining({ isActive: true }));
			});
		});

		it('does not show toggle status button for SuperAdmin users', async () => {
			setupDefaultMocks([makeSuperAdmin()]);
			await renderPage();
			await waitFor(() => {
				expect(screen.getByTestId('user-item')).toBeInTheDocument();
			});
			expect(screen.queryByTestId('disable-user')).not.toBeInTheDocument();
			expect(screen.queryByTestId('enable-user')).not.toBeInTheDocument();
		});
	});

	describe('edit user', () => {
		it('opens edit dialog when edit button is clicked', async () => {
			setupDefaultMocks([makeUser({ id: 'u1', firstName: 'John', lastName: 'Doe' })]);
			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('edit-user')).toBeInTheDocument();
			});
			await fireEvent.click(firstByTestId('edit-user'));
			await waitFor(() => {
				expect(screen.getByText('Edit User')).toBeInTheDocument();
			});
		});
	});

	// Bulk Operations

	describe('bulk operations', () => {
		it('does not show bulk actions bar when no users selected', async () => {
			setupDefaultMocks();
			await renderPage();
			await waitFor(() => {
				expect(screen.getAllByTestId('user-item').length).toBeGreaterThan(0);
			});
			expect(screen.queryByTestId('bulk-actions-bar')).not.toBeInTheDocument();
		});

		it('does not render destructive actions for SuperAdmin users', async () => {
			setupDefaultMocks([makeSuperAdmin()]);
			await renderPage();
			await waitFor(() => {
				expect(screen.getByTestId('user-item')).toBeInTheDocument();
			});
			// SuperAdmin rows omit delete/disable/enable buttons. Selection is
			// still permitted; protection is enforced at action time.
			expect(screen.queryByTestId('delete-user-btn')).not.toBeInTheDocument();
			expect(screen.queryByTestId('disable-user')).not.toBeInTheDocument();
			expect(screen.queryByTestId('enable-user')).not.toBeInTheDocument();
		});
	});

	// Password Reset

	describe('password reset', () => {
		it('opens reset password dialog when reset button is clicked', async () => {
			setupDefaultMocks([makeUser({ id: 'u1', firstName: 'John', lastName: 'Doe', email: 'john@example.com' })]);
			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('reset-password-btn')).toBeInTheDocument();
			});
			await fireEvent.click(firstByTestId('reset-password-btn'));
			await waitFor(() => {
				// The dialog should show the "New Password" label and the user info
				expect(screen.getByLabelText('New Password')).toBeInTheDocument();
				expect(screen.getByLabelText('Confirm Password')).toBeInTheDocument();
			});
		});

		it('calls sendPasswordResetEmail when email reset button is clicked', async () => {
			setupDefaultMocks([makeUser({ id: 'u1', email: 'john@example.com' })]);
			mockSendPasswordResetEmail.mockResolvedValue({ success: true });

			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('send-reset-email-btn')).toBeInTheDocument();
			});
			await fireEvent.click(firstByTestId('send-reset-email-btn'));
			await waitFor(() => {
				expect(mockSendPasswordResetEmail).toHaveBeenCalledWith('u1');
			});
		});

		it('shows success notification after sending password reset email', async () => {
			setupDefaultMocks([makeUser({ id: 'u1', email: 'john@example.com' })]);
			mockSendPasswordResetEmail.mockResolvedValue({ success: true });

			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('send-reset-email-btn')).toBeInTheDocument();
			});
			await fireEvent.click(firstByTestId('send-reset-email-btn'));
			await waitFor(() => {
				expect(mockNotificationsAdd).toHaveBeenCalledWith(
					expect.objectContaining({
						type: 'success',
						message: expect.stringContaining('john@example.com')
					})
				);
			});
		});

		it('shows error notification when send reset email fails', async () => {
			setupDefaultMocks([makeUser({ id: 'u1', email: 'john@example.com' })]);
			mockSendPasswordResetEmail.mockRejectedValue(new Error('Failed'));

			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('send-reset-email-btn')).toBeInTheDocument();
			});
			await fireEvent.click(firstByTestId('send-reset-email-btn'));
			await waitFor(() => {
				expect(mockNotificationsAdd).toHaveBeenCalledWith(
					expect.objectContaining({ type: 'error', message: 'Error sending password reset email' })
				);
			});
		});
	});

	// Export

	describe('export users', () => {
		it('triggers export and shows notification when export button is clicked', async () => {
			setupDefaultMocks();

			await renderPage();
			await waitFor(() => {
				expect(screen.getByTestId('export-users-btn')).toBeInTheDocument();
			});
			await fireEvent.click(screen.getByTestId('export-users-btn'));
			await waitFor(() => {
				expect(mockNotificationsAdd).toHaveBeenCalledWith(
					expect.objectContaining({ title: 'Export', message: expect.stringContaining('Exported') })
				);
			});
		});
	});

	// Error Handling

	describe('error handling', () => {
		it('shows error notification when getAllUsers API throws', async () => {
			mockGetAllUsers.mockRejectedValue(new Error('Server down'));
			mockGetAvailableRoles.mockResolvedValue({ success: true, data: sampleRoles });

			await renderPage();
			await waitFor(() => {
				expect(mockNotificationsAdd).toHaveBeenCalledWith(
					expect.objectContaining({ type: 'error', message: 'Error loading users' })
				);
			});
		});

		it('handles updateUser API failure gracefully', async () => {
			setupDefaultMocks([makeUser({ id: 'u1', status: 'Active', isActive: true })]);
			mockUpdateUser.mockRejectedValue(new Error('Update failed'));

			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('disable-user')).toBeInTheDocument();
			});
			await fireEvent.click(firstByTestId('disable-user'));
			await waitFor(() => {
				expect(mockNotificationsAdd).toHaveBeenCalledWith(
					expect.objectContaining({ type: 'error', message: 'Error updating user' })
				);
			});
		});

		it('shows error notification when deleteUser API throws', async () => {
			setupDefaultMocks([makeUser({ id: 'u1', firstName: 'John', lastName: 'Doe' })]);
			mockDeleteUser.mockRejectedValue(new Error('Delete error'));

			await renderPage();
			await waitFor(() => {
				expect(firstByTestId('delete-user-btn')).toBeInTheDocument();
			});
			// Click delete button to open AlertDialog
			await fireEvent.click(firstByTestId('delete-user-btn'));
			await waitFor(() => {
				expect(screen.getByRole('alertdialog')).toBeInTheDocument();
			});
			const dialog = screen.getByRole('alertdialog');
			const confirmBtn = within(dialog).getByRole('button', { name: 'Delete' });
			await fireEvent.click(confirmBtn);
			await waitFor(() => {
				expect(mockNotificationsAdd).toHaveBeenCalledWith(
					expect.objectContaining({ type: 'error', message: 'Error deleting user' })
				);
			});
		});
	});

	// UI Elements

	describe('UI elements', () => {
		it('renders search input with placeholder', async () => {
			setupDefaultMocks();
			await renderPage();
			const searchInput = screen.getByTestId('user-search');
			expect(searchInput).toBeInTheDocument();
			expect(searchInput).toHaveAttribute('placeholder', 'Search users...');
		});

		it('renders user table with correct column headers', async () => {
			setupDefaultMocks();
			await renderPage();
			const table = screen.getByTestId('user-list');
			expect(table).toBeInTheDocument();
			// Headers render inside the desktop table; mobile cards omit them.
			expect(screen.getByRole('button', { name: /Sort by Name/i })).toBeInTheDocument();
			expect(screen.getByRole('button', { name: /Sort by Email/i })).toBeInTheDocument();
			// Non-sortable headers render as plain text in <th>.
			expect(screen.getByText('Role')).toBeInTheDocument();
			expect(screen.getByRole('button', { name: /Sort by Status/i })).toBeInTheDocument();
			expect(screen.getByText('2FA')).toBeInTheDocument();
			expect(screen.getByRole('button', { name: /Sort by Last login/i })).toBeInTheDocument();
			expect(screen.getByRole('button', { name: /Sort by Created/i })).toBeInTheDocument();
			// Actions header is sr-only.
			expect(screen.getByText('Actions')).toBeInTheDocument();
		});

		it('renders Export button', async () => {
			setupDefaultMocks();
			await renderPage();
			expect(screen.getByTestId('export-users-btn')).toBeInTheDocument();
			expect(screen.getByText('Export')).toBeInTheDocument();
		});

		it('renders Add User button', async () => {
			setupDefaultMocks();
			await renderPage();
			expect(screen.getByText('Add User')).toBeInTheDocument();
		});
	});
});
