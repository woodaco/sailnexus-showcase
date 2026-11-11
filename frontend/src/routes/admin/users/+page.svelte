<script lang="ts">
	import { logger } from '$lib/utils/logger';
	import { formatDateTime } from '$lib/utils/dateUtils';
	import { onMount } from 'svelte';
	import { Button } from '$lib/components/ui/button';
	import * as AlertDialog from '$lib/components/ui/alert-dialog';
	import { RefreshCw, Download } from '@lucide/svelte';
	import { apiService, type LoginHistoryEntryDto } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import type { User, CreateUserRequest, UpdateUserRequest } from '$lib/types/user';
	import UserDetailDialog from '$lib/components/admin/UserDetailDialog.svelte';
	import { goto } from '$app/navigation';
	import { browser } from '$app/environment';
	import { authStore } from '$lib/stores/authStore.svelte';
	import { lockedRolesFor } from '$lib/constants/roles';
	import { AdminPage } from '$lib/components/admin/shell';

	import CreateUserDialog from './sections/CreateUserDialog.svelte';
	import EditUserDialog from './sections/EditUserDialog.svelte';
	import BulkActionsBar, { type BulkAction } from './sections/BulkActionsBar.svelte';
	import BulkConfirmDialog from './sections/BulkConfirmDialog.svelte';
	import UsersFilters from './sections/UsersFilters.svelte';
	import UsersTable, { type SortField } from './sections/UsersTable.svelte';
	import UsersPagination from './sections/UsersPagination.svelte';
	import ResetPasswordDialog from './sections/ResetPasswordDialog.svelte';
	import LoginHistoryDialog from './sections/LoginHistoryDialog.svelte';

	let users = $state<User[]>([]);
	let availableRoles = $state<string[]>([]);
	let loading = $state(false);

	let searchTerm = $state('');
	let selectedRole = $state('all');
	let selectedStatus = $state('all');
	let showCreateDialog = $state(false);
	let showEditDialog = $state(false);
	let selectedUser = $state<User | null>(null);

	// Bulk operations state
	let selectedUserIds = $state<Set<string>>(new Set());
	let bulkActionInProgress = $state(false);
	let bulkProgress = $state(0);
	let showBulkConfirmDialog = $state(false);
	let pendingBulkAction = $state<BulkAction | null>(null);

	// Password reset state
	let showResetPasswordDialog = $state(false);
	let resetPasswordUser = $state<User | null>(null);
	let newPassword = $state('');
	let confirmPassword = $state('');
	let resetPasswordLoading = $state(false);

	// Delete user confirmation state
	let showDeleteConfirmDialog = $state(false);
	let pendingDeleteUser = $state<User | null>(null);

	// User detail drawer state
	let showDetailDialog = $state(false);
	let detailUser = $state<User | null>(null);

	// Impersonation + login-history state
	let showImpersonateConfirm = $state(false);
	let impersonateTarget = $state<User | null>(null);
	let impersonating = $state(false);
	let showLoginHistoryDialog = $state(false);
	let loginHistoryUser = $state<User | null>(null);
	let loginHistory = $state<LoginHistoryEntryDto[]>([]);
	let loginHistoryLoading = $state(false);
	let loginHistoryError = $state<string | null>(null);

	const isSuperAdmin = $derived(authStore.hasRole('SuperAdmin'));
	// S17: the server refuses Admin/SuperAdmin grants from a non-SuperAdmin; don't offer them.
	const lockedRoles = $derived(lockedRolesFor(authStore.user?.roles));

	function requestImpersonate(user: User) {
		impersonateTarget = user;
		showImpersonateConfirm = true;
	}

	async function confirmImpersonate() {
		if (!impersonateTarget) return;
		impersonating = true;
		try {
			const response = await apiService.impersonateUser(impersonateTarget.id);
			if (!response.success || !response.data) {
				throw new Error(response.error ?? 'Impersonation request failed');
			}
			const target = impersonateTarget;
			authStore.beginImpersonation(
				response.data.token,
				response.data.targetUserId,
				response.data.targetEmail
			);
			showImpersonateConfirm = false;
			impersonateTarget = null;
			notifications.add({
				type: 'warning',
				title: 'Impersonating user',
				message: `You are now acting as ${target.email}.`,
				duration: 4000
			});
			await goto('/app');
		} catch (err) {
			notifications.add({
				type: 'error',
				title: 'Impersonation failed',
				message: err instanceof Error ? err.message : 'Unknown error',
				duration: 5000
			});
		} finally {
			impersonating = false;
		}
	}

	async function openLoginHistory(user: User) {
		loginHistoryUser = user;
		showLoginHistoryDialog = true;
		loginHistory = [];
		loginHistoryError = null;
		loginHistoryLoading = true;
		try {
			const response = await apiService.getLoginHistory(user.id, 1, 20);
			if (response.success && response.data) {
				loginHistory = response.data.items ?? [];
			} else {
				loginHistoryError = response.error ?? 'Failed to load login history';
			}
		} catch (err) {
			loginHistoryError = err instanceof Error ? err.message : 'Failed to load login history';
		} finally {
			loginHistoryLoading = false;
		}
	}

	// Sort/filter/pagination state
	let sortField = $state<SortField | 'none'>('none');
	let sortOrder = $state<'asc' | 'desc'>('asc');
	let activeFilter = $state<boolean | null>(null);
	let hasAlertsFilter = $state<boolean | null>(null);
	let currentPage = $state(1);
	let pageSize = $state(25);
	const PAGE_SIZE_OPTIONS = [10, 25, 50, 100];

	let urlHydrated = $state(false);

	let newUser = $state({
		firstName: '',
		lastName: '',
		email: '',
		password: '',
		roles: [] as string[],
		sendInvitation: true
	});

	let filteredUsers = $derived(
		users.filter((user) => {
			const term = searchTerm.toLowerCase().trim();
			const firstName = (user.firstName || '').toLowerCase();
			const lastName = (user.lastName || '').toLowerCase();
			const email = (user.email || '').toLowerCase();
			const fullName = `${firstName} ${lastName}`.trim();
			const displayName = (user.displayName || '').toLowerCase();
			const matchesSearch =
				!term ||
				firstName.includes(term) ||
				lastName.includes(term) ||
				email.includes(term) ||
				fullName.includes(term) ||
				(displayName && displayName.includes(term)) ||
				(fullName && term.includes(fullName)) ||
				(displayName && term.includes(displayName));

			const matchesRole = selectedRole === 'all' || user.roles.includes(selectedRole);
			const matchesStatus = selectedStatus === 'all' || user.status === selectedStatus;
			const matchesActive = activeFilter === null || user.isActive === activeFilter;

			return matchesSearch && matchesRole && matchesStatus && matchesActive;
		})
	);

	let sortedUsers = $derived.by(() => {
		if (sortField === 'none') return filteredUsers;
		const field = sortField;
		const dir = sortOrder === 'desc' ? -1 : 1;
		return [...filteredUsers].sort((a, b) => {
			const av = getSortValue(a, field);
			const bv = getSortValue(b, field);
			if (av == null && bv == null) return 0;
			if (av == null) return 1;
			if (bv == null) return -1;
			if (av < bv) return -1 * dir;
			if (av > bv) return 1 * dir;
			return 0;
		});
	});

	let totalPages = $derived(Math.max(1, Math.ceil(sortedUsers.length / pageSize)));
	let pagedUsers = $derived(sortedUsers.slice((currentPage - 1) * pageSize, currentPage * pageSize));

	$effect(() => {
		if (currentPage > totalPages) currentPage = totalPages;
		if (currentPage < 1) currentPage = 1;
	});

	function getSortValue(u: User, field: SortField): string | number | null {
		switch (field) {
			case 'name':
				return `${u.lastName ?? ''} ${u.firstName ?? ''}`.toLowerCase();
			case 'email':
				return (u.email ?? '').toLowerCase();
			case 'createdAt':
				return u.createdDate ? new Date(u.createdDate).getTime() : 0;
			case 'lastLogin':
				return u.lastLoginDate ? new Date(u.lastLoginDate).getTime() : 0;
			case 'status':
				return u.status ?? '';
		}
	}

	function cycleSort(field: SortField) {
		if (sortField !== field) {
			sortField = field;
			sortOrder = 'asc';
			return;
		}
		if (sortOrder === 'asc') {
			sortOrder = 'desc';
			return;
		}
		sortField = 'none';
		sortOrder = 'asc';
	}

	function openDetail(user: User) {
		detailUser = user;
		showDetailDialog = true;
	}

	let selectableUsers = $derived(filteredUsers.filter((u) => !u.roles.includes('SuperAdmin')));
	let allSelected = $derived(
		selectableUsers.length > 0 && selectableUsers.every((u) => selectedUserIds.has(u.id))
	);
	let someSelected = $derived(selectableUsers.some((u) => selectedUserIds.has(u.id)));
	let selectedCount = $derived(selectedUserIds.size);

	onMount(async () => {
		hydrateFromUrl();
		await loadUsers();
		await loadRoles();
	});

	function hydrateFromUrl() {
		if (!browser) return;
		const url = new URL(window.location.href);
		const p = parseInt(url.searchParams.get('page') ?? '', 10);
		if (!isNaN(p) && p > 0) currentPage = p;
		const ps = parseInt(url.searchParams.get('pageSize') ?? '', 10);
		if (!isNaN(ps) && PAGE_SIZE_OPTIONS.includes(ps)) pageSize = ps;
		const s = url.searchParams.get('sort');
		if (s && ['name', 'email', 'createdAt', 'lastLogin', 'status'].includes(s)) {
			sortField = s as SortField;
			const o = url.searchParams.get('order');
			sortOrder = o === 'desc' ? 'desc' : 'asc';
		}
		const role = url.searchParams.get('role');
		if (role) selectedRole = role;
		const status = url.searchParams.get('status');
		if (status) selectedStatus = status;
		const active = url.searchParams.get('active');
		if (active === 'true') activeFilter = true;
		else if (active === 'false') activeFilter = false;
		const hasAlerts = url.searchParams.get('hasAlerts');
		if (hasAlerts === 'true') hasAlertsFilter = true;
		else if (hasAlerts === 'false') hasAlertsFilter = false;
		const q = url.searchParams.get('search');
		if (q) searchTerm = q;
		urlHydrated = true;
	}

	$effect(() => {
		if (!browser || !urlHydrated) return;
		const params = new URLSearchParams();
		if (currentPage !== 1) params.set('page', String(currentPage));
		if (pageSize !== 25) params.set('pageSize', String(pageSize));
		if (sortField !== 'none') {
			params.set('sort', sortField);
			params.set('order', sortOrder);
		}
		if (selectedRole !== 'all') params.set('role', selectedRole);
		if (selectedStatus !== 'all') params.set('status', selectedStatus);
		if (activeFilter !== null) params.set('active', String(activeFilter));
		if (hasAlertsFilter !== null) params.set('hasAlerts', String(hasAlertsFilter));
		if (searchTerm.trim()) params.set('search', searchTerm.trim());
		const qs = params.toString();
		const target = qs ? `?${qs}` : window.location.pathname;
		if (window.location.search !== (qs ? `?${qs}` : '')) {
			void goto(target, { replaceState: true, keepFocus: true, noScroll: true });
		}
	});

	async function loadUsers() {
		try {
			loading = true;
			if (hasAlertsFilter !== null) {
				// Fetch every page of the alerts-filtered set (server-side filter),
				// not just the first 100 — the list paginates client-side.
				const collected: typeof users = [];
				let page = 1;
				let totalCount = 0;
				for (let guard = 0; guard < 1000; guard++) {
					const response = await apiService.getPaginatedUsers({
						page,
						pageSize: 100,
						hasAlerts: hasAlertsFilter
					});
					if (!response.success || !response.data) break;
					collected.push(...response.data.items);
					totalCount = response.data.totalCount;
					if (response.data.items.length === 0 || collected.length >= totalCount) break;
					page++;
				}
				users = collected;
			} else {
				const response = await apiService.getAllUsers();
				if (response.success && response.data) {
					users = response.data.items;
				}
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error loading users', type: 'error' });
		} finally {
			loading = false;
		}
	}

	$effect(() => {
		if (!urlHydrated) return;
		void hasAlertsFilter;
		void loadUsers();
	});

	async function loadRoles() {
		try {
			const response = await apiService.getAvailableRoles();
			if (response.success && response.data) {
				availableRoles = response.data;
			}
		} catch (error) {
			logger.error('Error loading roles:', error);
		}
	}

	function getRoleColor(role: string): string {
		switch (role) {
			case 'SuperAdmin':
				return 'bg-purple-100 text-purple-800 dark:bg-purple-900 dark:text-purple-200';
			case 'Admin':
				return 'bg-blue-100 text-blue-800 dark:bg-blue-900 dark:text-blue-200';
			case 'Pro':
				return 'bg-amber-100 text-amber-800 dark:bg-amber-900 dark:text-amber-200';
			case 'User':
				return 'bg-gray-100 text-gray-800 dark:bg-gray-700 dark:text-gray-200';
			default:
				return 'bg-gray-100 text-gray-800 dark:bg-gray-700 dark:text-gray-200';
		}
	}

	function getStatusColor(status: string): string {
		switch (status) {
			case 'Active':
				return 'bg-green-100 text-green-800 dark:bg-green-900 dark:text-green-200';
			case 'Disabled':
				return 'bg-red-100 text-red-800 dark:bg-red-900 dark:text-red-200';
			case 'Pending':
				return 'bg-yellow-100 text-yellow-800 dark:bg-yellow-900 dark:text-yellow-200';
			default:
				return 'bg-gray-100 text-gray-800 dark:bg-gray-700 dark:text-gray-200';
		}
	}

	const formatDate = (dateString: string) => formatDateTime(dateString);

	function getUserDisplayRole(roles: string[]): string {
		if (roles.includes('SuperAdmin')) return 'SuperAdmin';
		if (roles.includes('Admin')) return 'Admin';
		if (roles.includes('Pro')) return 'Pro';
		if (roles.includes('User')) return 'User';
		return roles[0] || 'User';
	}

	async function createUser() {
		try {
			loading = true;
			const request: CreateUserRequest = {
				email: newUser.email,
				firstName: newUser.firstName,
				lastName: newUser.lastName,
				password: newUser.password,
				roles: newUser.roles,
				sendInvitation: newUser.sendInvitation
			};

			const response = await apiService.createUser(request);
			if (response.success && response.data) {
				users.push(response.data);
				notifications.add({ title: 'Success', message: 'User created successfully', type: 'success' });

				newUser = {
					firstName: '',
					lastName: '',
					email: '',
					password: '',
					roles: [],
					sendInvitation: true
				};
				showCreateDialog = false;
			} else {
				notifications.add({ title: 'Error', message: 'Failed to create user', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error creating user', type: 'error' });
		} finally {
			loading = false;
		}
	}

	async function updateUser(user: User) {
		try {
			loading = true;
			const request: UpdateUserRequest = {
				email: user.email,
				firstName: user.firstName,
				lastName: user.lastName,
				roles: user.roles,
				isActive: user.isActive
			};

			const response = await apiService.updateUser(user.id, request);
			if (response.success && response.data) {
				const index = users.findIndex((u) => u.id === user.id);
				if (index !== -1) {
					users[index] = response.data;
				}
				notifications.add({ title: 'Success', message: 'User updated successfully', type: 'success' });
				showEditDialog = false;
				selectedUser = null;
			} else {
				notifications.add({ title: 'Error', message: 'Failed to update user', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error updating user', type: 'error' });
		} finally {
			loading = false;
		}
	}

	async function toggleUserStatus(user: User) {
		const newIsActive = user.status === 'Active' ? false : true;
		await updateUser({ ...user, isActive: newIsActive });
	}

	function requestDeleteUser(user: User) {
		pendingDeleteUser = user;
		showDeleteConfirmDialog = true;
	}

	async function confirmDeleteUser() {
		if (!pendingDeleteUser) return;
		const user = pendingDeleteUser;
		showDeleteConfirmDialog = false;
		pendingDeleteUser = null;

		try {
			loading = true;
			const response = await apiService.deleteUser(user.id);
			if (response.success) {
				users = users.filter((u) => u.id !== user.id);
				notifications.add({ title: 'Success', message: 'User deleted successfully', type: 'success' });
			} else {
				notifications.add({ title: 'Error', message: 'Failed to delete user', type: 'error' });
			}
		} catch {
			notifications.add({ title: 'Error', message: 'Error deleting user', type: 'error' });
		} finally {
			loading = false;
		}
	}

	function editUser(user: User) {
		selectedUser = { ...user };
		showEditDialog = true;
	}

	function toggleSelectAll() {
		if (allSelected) {
			selectedUserIds = new Set();
		} else {
			selectedUserIds = new Set(selectableUsers.map((u) => u.id));
		}
	}

	function toggleSelectUser(userId: string) {
		const newSelected = new Set(selectedUserIds);
		if (newSelected.has(userId)) {
			newSelected.delete(userId);
		} else {
			newSelected.add(userId);
		}
		selectedUserIds = newSelected;
	}

	function clearSelection() {
		selectedUserIds = new Set();
	}

	function initiateBulkAction(action: BulkAction) {
		if (selectedUserIds.size === 0) {
			notifications.add({ title: 'Warning', message: 'No users selected', type: 'warning' });
			return;
		}
		pendingBulkAction = action;
		showBulkConfirmDialog = true;
	}

	async function executeBulkAction() {
		if (!pendingBulkAction || selectedUserIds.size === 0) return;

		showBulkConfirmDialog = false;
		bulkActionInProgress = true;
		bulkProgress = 0;

		const userIds = Array.from(selectedUserIds);
		const total = userIds.length;
		let successCount = 0;
		let failCount = 0;

		try {
			if (pendingBulkAction === 'delete') {
				const response = await apiService.bulkDeleteUsers(userIds);
				if (response.success && response.data) {
					successCount = response.data.successful;
					failCount = response.data.failed;
					users = users.filter(
						(u) => !userIds.includes(u.id) || response.data!.errors.some((e) => e.includes(u.id))
					);
				} else {
					failCount = total;
				}
				bulkProgress = 100;
			} else {
				for (let i = 0; i < userIds.length; i++) {
					const userId = userIds[i];
					const user = users.find((u) => u.id === userId);
					if (!user) continue;

					try {
						let success = false;

						if (pendingBulkAction === 'enable' || pendingBulkAction === 'disable') {
							const isActive = pendingBulkAction === 'enable';
							const response = await apiService.updateUser(userId, { isActive });
							success = response.success;
							if (success && response.data) {
								const index = users.findIndex((u) => u.id === userId);
								if (index !== -1) {
									users[index] = response.data;
								}
							}
						} else if (pendingBulkAction === 'lock') {
							const response = await apiService.lockUser(userId);
							success = response.success;
							if (success) {
								const index = users.findIndex((u) => u.id === userId);
								if (index !== -1) {
									users[index] = { ...users[index], status: 'Disabled', isActive: false };
								}
							}
						} else if (pendingBulkAction === 'unlock') {
							const response = await apiService.unlockUser(userId);
							success = response.success;
							if (success) {
								const index = users.findIndex((u) => u.id === userId);
								if (index !== -1) {
									users[index] = { ...users[index], status: 'Active', isActive: true };
								}
							}
						}

						if (success) {
							successCount++;
						} else {
							failCount++;
						}
					} catch {
						failCount++;
					}

					bulkProgress = Math.round(((i + 1) / total) * 100);
				}
			}

			if (failCount === 0) {
				notifications.add({
					title: 'Success',
					message: `Bulk ${pendingBulkAction} completed: ${successCount} users processed successfully`,
					type: 'success'
				});
			} else if (successCount === 0) {
				notifications.add({
					title: 'Error',
					message: `Bulk ${pendingBulkAction} failed for all ${failCount} users`,
					type: 'error'
				});
			} else {
				notifications.add({
					title: 'Partial Success',
					message: `Bulk ${pendingBulkAction}: ${successCount} succeeded, ${failCount} failed`,
					type: 'warning'
				});
			}

			clearSelection();
			await loadUsers();
		} catch (error) {
			notifications.add({
				title: 'Error',
				message: `Bulk ${pendingBulkAction} operation failed`,
				type: 'error'
			});
			logger.error('Bulk operation error:', error);
		} finally {
			bulkActionInProgress = false;
			bulkProgress = 0;
			pendingBulkAction = null;
		}
	}

	function openResetPasswordDialog(user: User) {
		resetPasswordUser = user;
		newPassword = '';
		confirmPassword = '';
		showResetPasswordDialog = true;
	}

	async function resetUserPassword() {
		if (!resetPasswordUser) return;

		if (!newPassword) {
			notifications.add({ title: 'Error', message: 'Please enter a new password', type: 'error' });
			return;
		}

		if (newPassword !== confirmPassword) {
			notifications.add({ title: 'Error', message: 'Passwords do not match', type: 'error' });
			return;
		}

		if (newPassword.length < 8) {
			notifications.add({ title: 'Error', message: 'Password must be at least 8 characters', type: 'error' });
			return;
		}

		try {
			resetPasswordLoading = true;
			const response = await apiService.resetUserPassword(resetPasswordUser.id, newPassword);
			if (response.success) {
				notifications.add({
					title: 'Success',
					message: `Password reset successfully for ${resetPasswordUser.firstName} ${resetPasswordUser.lastName}`,
					type: 'success'
				});
				showResetPasswordDialog = false;
				resetPasswordUser = null;
				newPassword = '';
				confirmPassword = '';
			} else {
				notifications.add({ title: 'Error', message: response.error || 'Failed to reset password', type: 'error' });
			}
		} catch (error) {
			notifications.add({ title: 'Error', message: 'Error resetting password', type: 'error' });
			logger.error('Password reset error:', error);
		} finally {
			resetPasswordLoading = false;
		}
	}

	async function sendPasswordResetEmail(user: User) {
		try {
			loading = true;
			const response = await apiService.sendPasswordResetEmail(user.id);
			if (response.success) {
				notifications.add({
					title: 'Success',
					message: `Password reset email sent to ${user.email}`,
					type: 'success'
				});
			} else {
				notifications.add({
					title: 'Error',
					message: response.error || 'Failed to send password reset email',
					type: 'error'
				});
			}
		} catch (error) {
			notifications.add({ title: 'Error', message: 'Error sending password reset email', type: 'error' });
			logger.error('Send password reset email error:', error);
		} finally {
			loading = false;
		}
	}

	function exportUsers() {
		const exportData = users.map((u) => ({
			email: u.email,
			firstName: u.firstName,
			lastName: u.lastName,
			roles: u.roles,
			status: u.status,
			createdDate: u.createdDate,
			lastLoginDate: u.lastLoginDate
		}));

		const blob = new Blob([JSON.stringify(exportData, null, 2)], { type: 'application/json' });
		const url = URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = `users-export-${new Date().toISOString().split('T')[0]}.json`;
		document.body.appendChild(a);
		a.click();
		document.body.removeChild(a);
		URL.revokeObjectURL(url);

		notifications.add({ title: 'Export', message: `Exported ${exportData.length} users`, type: 'success' });
	}
</script>

<svelte:head>
	<title>Users & roles — SailNexus</title>
</svelte:head>

<div data-testid="user-management">
	<AdminPage
		title="Users & roles"
		description={`${users.length} total · ${filteredUsers.length} shown${selectedCount > 0 ? ` · ${selectedCount} selected` : ''}`}
	>
		{#snippet actions()}
			<Button
				variant="outline"
				onclick={() => loadUsers()}
				disabled={loading}
				aria-label="Reload users"
			>
				<RefreshCw class="h-4 w-4 {loading ? 'animate-spin' : ''}" />
			</Button>
			<Button variant="outline" onclick={exportUsers} data-testid="export-users-btn">
				<Download class="h-4 w-4 sm:mr-2" />
				<span class="hidden sm:inline">Export</span>
			</Button>
			<CreateUserDialog
				bind:open={showCreateDialog}
				bind:newUser
				{availableRoles}
				{lockedRoles}
				onCreate={createUser}
				onCancel={() => (showCreateDialog = false)}
			/>
		{/snippet}

	{#if selectedCount > 0}
		<BulkActionsBar
			{selectedCount}
			{bulkActionInProgress}
			{bulkProgress}
			onClearSelection={clearSelection}
			onInitiate={initiateBulkAction}
		/>
	{/if}

	<UsersFilters
		bind:searchTerm
		bind:selectedRole
		bind:selectedStatus
		bind:activeFilter
		bind:hasAlertsFilter
		onClearAll={() => {
			activeFilter = null;
			hasAlertsFilter = null;
			selectedRole = 'all';
			selectedStatus = 'all';
			searchTerm = '';
		}}
	/>

	<UsersTable
		{pagedUsers}
		{selectedUserIds}
		{allSelected}
		{someSelected}
		{sortField}
		{sortOrder}
		{isSuperAdmin}
		currentUserId={authStore.user?.id}
		onCycleSort={cycleSort}
		onToggleSelectAll={toggleSelectAll}
		onToggleSelectUser={toggleSelectUser}
		onOpenDetail={openDetail}
		onEditUser={editUser}
		onResetPassword={openResetPasswordDialog}
		onSendResetEmail={sendPasswordResetEmail}
		onOpenLoginHistory={openLoginHistory}
		onImpersonate={requestImpersonate}
		onToggleStatus={toggleUserStatus}
		onRequestDelete={requestDeleteUser}
		{formatDate}
		{getRoleColor}
		{getStatusColor}
		{getUserDisplayRole}
	/>

	<UsersPagination
		{currentPage}
		{pageSize}
		{totalPages}
		totalItems={sortedUsers.length}
		pageSizeOptions={PAGE_SIZE_OPTIONS}
		onPageChange={(p) => (currentPage = p)}
		onPageSizeChange={(s) => {
			pageSize = s;
			currentPage = 1;
		}}
	/>

	<UserDetailDialog bind:open={showDetailDialog} user={detailUser} />

	<EditUserDialog
		bind:open={showEditDialog}
		bind:user={selectedUser}
		{availableRoles}
		{lockedRoles}
		onSave={updateUser}
		onCancel={() => (showEditDialog = false)}
	/>

	<BulkConfirmDialog
		bind:open={showBulkConfirmDialog}
		{pendingBulkAction}
		{selectedCount}
		{users}
		{selectedUserIds}
		onCancel={() => (showBulkConfirmDialog = false)}
		onConfirm={executeBulkAction}
	/>

	<AlertDialog.Root bind:open={showDeleteConfirmDialog}>
		<AlertDialog.Content>
			<AlertDialog.Header>
				<AlertDialog.Title>Delete User</AlertDialog.Title>
				<AlertDialog.Description>
					Are you sure you want to delete {pendingDeleteUser?.firstName}
					{pendingDeleteUser?.lastName}? This action cannot be undone.
				</AlertDialog.Description>
			</AlertDialog.Header>
			<AlertDialog.Footer>
				<AlertDialog.Cancel
					onclick={() => {
						showDeleteConfirmDialog = false;
						pendingDeleteUser = null;
					}}>Cancel</AlertDialog.Cancel
				>
				<AlertDialog.Action
					class="bg-destructive text-destructive-foreground hover:bg-destructive/90"
					onclick={confirmDeleteUser}>Delete</AlertDialog.Action
				>
			</AlertDialog.Footer>
		</AlertDialog.Content>
	</AlertDialog.Root>

	<AlertDialog.Root bind:open={showImpersonateConfirm}>
		<AlertDialog.Content>
			<AlertDialog.Header>
				<AlertDialog.Title>Impersonate user?</AlertDialog.Title>
				<AlertDialog.Description>
					You are about to log in as
					<span class="font-semibold">{impersonateTarget?.email}</span>. A 30-minute impersonation token
					will be issued and an audit log entry will be recorded. Use the persistent banner at the top
					of the page to stop impersonating when finished.
				</AlertDialog.Description>
			</AlertDialog.Header>
			<AlertDialog.Footer>
				<AlertDialog.Cancel
					onclick={() => {
						showImpersonateConfirm = false;
						impersonateTarget = null;
					}}
					disabled={impersonating}>Cancel</AlertDialog.Cancel
				>
				<AlertDialog.Action
					onclick={confirmImpersonate}
					disabled={impersonating}
					data-testid="impersonate-confirm"
				>
					{impersonating ? 'Issuing token…' : 'Impersonate'}
				</AlertDialog.Action>
			</AlertDialog.Footer>
		</AlertDialog.Content>
	</AlertDialog.Root>

	<LoginHistoryDialog
		bind:open={showLoginHistoryDialog}
		user={loginHistoryUser}
		entries={loginHistory}
		loading={loginHistoryLoading}
		error={loginHistoryError}
	/>

	<ResetPasswordDialog
		bind:open={showResetPasswordDialog}
		user={resetPasswordUser}
		bind:newPassword
		bind:confirmPassword
		loading={resetPasswordLoading}
		onSubmit={resetUserPassword}
		onCancel={() => {
			showResetPasswordDialog = false;
			resetPasswordUser = null;
			newPassword = '';
			confirmPassword = '';
		}}
	/>
	</AdminPage>
</div>
