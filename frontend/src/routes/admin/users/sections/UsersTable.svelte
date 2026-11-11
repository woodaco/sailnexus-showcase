<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import {
		Edit,
		Trash2,
		UserCheck,
		UserX,
		Key,
		Mail,
		ShieldCheck,
		ShieldOff,
		Eye,
		UserCog,
		History
	} from '@lucide/svelte';
	import type { User } from '$lib/types/user';
	import { DataTable, type DataTableColumn, type DataTableSort } from '$lib/components/admin/shell';

	export type SortField = 'name' | 'email' | 'createdAt' | 'lastLogin' | 'status';

	type Props = {
		pagedUsers: User[];
		selectedUserIds: Set<string>;
		allSelected: boolean;
		someSelected: boolean;
		sortField: SortField | 'none';
		sortOrder: 'asc' | 'desc';
		isSuperAdmin: boolean;
		currentUserId: string | undefined;
		onCycleSort: (field: SortField) => void;
		onToggleSelectAll: () => void;
		onToggleSelectUser: (userId: string) => void;
		onOpenDetail: (user: User) => void;
		onEditUser: (user: User) => void;
		onResetPassword: (user: User) => void;
		onSendResetEmail: (user: User) => void;
		onOpenLoginHistory: (user: User) => void;
		onImpersonate: (user: User) => void;
		onToggleStatus: (user: User) => void;
		onRequestDelete: (user: User) => void;
		formatDate: (date: string) => string;
		getRoleColor: (role: string) => string;
		getStatusColor: (status: string) => string;
		getUserDisplayRole: (roles: string[]) => string;
	};

	let {
		pagedUsers,
		selectedUserIds,
		sortField,
		sortOrder,
		isSuperAdmin,
		currentUserId,
		onCycleSort,
		onToggleSelectUser,
		onOpenDetail,
		onEditUser,
		onResetPassword,
		onSendResetEmail,
		onOpenLoginHistory,
		onImpersonate,
		onToggleStatus,
		onRequestDelete,
		formatDate,
		getRoleColor,
		getStatusColor,
		getUserDisplayRole
	}: Props = $props();

	const sort = $derived<DataTableSort | null>(
		sortField === 'none' ? null : { key: sortField, dir: sortOrder }
	);

	const SORT_FIELDS = new Set<SortField>(['name', 'email', 'createdAt', 'lastLogin', 'status']);

	function handleSortChange(next: DataTableSort | null) {
		// The page owns the sort state machine (cycle asc → desc → none).
		// Delegate to its `onCycleSort` with the requested field. If the
		// caller asked to clear sort (next === null), the page's cycle will
		// move out of asc/desc naturally on the next click — for now,
		// re-emit the current field to keep parity with the page's contract.
		const targetKey = next?.key ?? (sortField === 'none' ? undefined : sortField);
		if (!targetKey || !SORT_FIELDS.has(targetKey as SortField)) return;
		onCycleSort(targetKey as SortField);
	}

	function selectableForRow(user: User): boolean {
		return !user.roles.includes('SuperAdmin');
	}

	function handleSelectionChange(next: Set<string>) {
		// Determine the delta from the current set and forward each change to
		// the per-row toggle (the page already exposes `onToggleSelectUser`).
		const current = selectedUserIds;
		const allIds = new Set([...current, ...next]);
		for (const id of allIds) {
			const wasSelected = current.has(id);
			const isSelected = next.has(id);
			if (wasSelected !== isSelected) onToggleSelectUser(id);
		}
	}

	const columns: DataTableColumn<User>[] = [
		{
			key: 'name',
			header: 'Name',
			sortable: true,
			priority: 'always',
			accessor: (u) => `${u.firstName ?? ''} ${u.lastName ?? ''}`.trim() || '—'
		},
		{
			key: 'email',
			header: 'Email',
			sortable: true,
			priority: 'always',
			accessor: (u) => u.email
		},
		{
			key: 'role',
			header: 'Role',
			priority: 'sm'
		},
		{
			key: 'status',
			header: 'Status',
			sortable: true,
			priority: 'sm'
		},
		{
			key: '2fa',
			header: '2FA',
			priority: 'md'
		},
		{
			key: 'lastLogin',
			header: 'Last login',
			sortable: true,
			priority: 'lg',
			accessor: (u) => formatDate(u.lastLoginDate)
		},
		{
			key: 'createdAt',
			header: 'Created',
			sortable: true,
			priority: 'xl',
			accessor: (u) => formatDate(u.createdDate)
		}
	];
</script>

<div data-testid="user-list">
	<DataTable
		label="Users"
		rows={pagedUsers}
		{columns}
		rowId={(u) => u.id}
		selectable
		selected={selectedUserIds}
		onSelectionChange={handleSelectionChange}
		{sort}
		onSortChange={handleSortChange}
		emptyTitle="No users match the current filters"
		emptyDescription="Adjust filters or create a new user to get started."
		rowTestId="user-item"
	>
		{#snippet cell(user: User, col: DataTableColumn<User>)}
			{#if col.key === 'name'}
				<span class="font-medium text-cyan-50" data-testid="user-name">
					{user.firstName ?? ''} {user.lastName ?? ''}
				</span>
			{:else if col.key === 'email'}
				<span data-testid="user-email">{user.email}</span>
			{:else if col.key === 'role'}
				<Badge class={getRoleColor(getUserDisplayRole(user.roles))} data-testid="user-role">
					{getUserDisplayRole(user.roles)}
				</Badge>
			{:else if col.key === 'status'}
				<Badge class={getStatusColor(user.status)} data-testid="user-status">
					{user.status}
				</Badge>
			{:else if col.key === '2fa'}
				{#if user.twoFactorEnabled}
					<ShieldCheck class="h-4 w-4 text-emerald-400" data-testid="user-2fa" aria-label="2FA enabled" />
				{:else}
					<ShieldOff class="h-4 w-4 text-cyan-300/40" data-testid="user-2fa" aria-label="2FA disabled" />
				{/if}
			{:else if col.key === 'lastLogin'}
				{formatDate(user.lastLoginDate)}
			{:else if col.key === 'createdAt'}
				{formatDate(user.createdDate)}
			{:else}
				{col.accessor?.(user) ?? '—'}
			{/if}
		{/snippet}
		{#snippet rowActions(user: User)}
			<div class="flex flex-wrap items-center justify-end gap-1">
				<Button
					variant="outline"
					size="sm"
					onclick={() => onOpenDetail(user)}
					title="View user details"
					data-testid="view-user-details"
				>
					<Eye class="h-3 w-3" />
				</Button>
				<Button
					variant="outline"
					size="sm"
					onclick={() => onEditUser(user)}
					title="Edit user"
					data-testid="edit-user"
				>
					<Edit class="h-3 w-3" />
				</Button>
				<Button
					variant="outline"
					size="sm"
					onclick={() => onResetPassword(user)}
					title="Reset password"
					data-testid="reset-password-btn"
				>
					<Key class="h-3 w-3" />
				</Button>
				<Button
					variant="outline"
					size="sm"
					onclick={() => onSendResetEmail(user)}
					title="Send password reset email"
					data-testid="send-reset-email-btn"
				>
					<Mail class="h-3 w-3" />
				</Button>
				<Button
					variant="outline"
					size="sm"
					onclick={() => onOpenLoginHistory(user)}
					title="View login history"
					data-testid="login-history-btn"
				>
					<History class="h-3 w-3" />
				</Button>
				{#if isSuperAdmin && user.id !== currentUserId && !user.roles.includes('SuperAdmin')}
					<Button
						variant="outline"
						size="sm"
						onclick={() => onImpersonate(user)}
						title="Impersonate user"
						data-testid="impersonate-btn"
					>
						<UserCog class="h-3 w-3" />
					</Button>
				{/if}
				{#if selectableForRow(user)}
					<Button
						variant="outline"
						size="sm"
						onclick={() => onToggleStatus(user)}
						title={user.status === 'Active' ? 'Disable user' : 'Enable user'}
						data-testid={user.status === 'Active' ? 'disable-user' : 'enable-user'}
					>
						{#if user.status === 'Active'}
							<UserX class="h-3 w-3" />
						{:else}
							<UserCheck class="h-3 w-3" />
						{/if}
					</Button>
				{/if}
				{#if selectableForRow(user)}
					<Button
						variant="destructive"
						size="sm"
						onclick={() => onRequestDelete(user)}
						title="Delete user"
						data-testid="delete-user-btn"
					>
						<Trash2 class="h-3 w-3" />
					</Button>
				{/if}
			</div>
		{/snippet}

		{#snippet mobileCard(user: User)}
			<!-- Test ids live on the desktop cells above; this card is the
			     sm:hidden twin of the same row and must not duplicate them. -->
			<div class="flex flex-col gap-1.5">
				<div class="flex items-start justify-between gap-2">
					<div class="min-w-0">
						<div class="truncate font-medium text-cyan-50">
							{user.firstName ?? ''} {user.lastName ?? ''}
						</div>
						<div class="truncate text-xs text-cyan-300/70">
							{user.email}
						</div>
					</div>
					{#if user.twoFactorEnabled}
						<ShieldCheck class="h-4 w-4 flex-shrink-0 text-emerald-400" aria-label="2FA enabled" />
					{:else}
						<ShieldOff class="h-4 w-4 flex-shrink-0 text-cyan-300/40" aria-label="2FA disabled" />
					{/if}
				</div>
				<div class="flex flex-wrap items-center gap-1.5">
					<Badge class={getRoleColor(getUserDisplayRole(user.roles))}>
						{getUserDisplayRole(user.roles)}
					</Badge>
					<Badge class={getStatusColor(user.status)}>
						{user.status}
					</Badge>
					<span class="text-[11px] text-cyan-300/60">
						Last login {formatDate(user.lastLoginDate)}
					</span>
				</div>
			</div>
		{/snippet}
	</DataTable>
</div>
