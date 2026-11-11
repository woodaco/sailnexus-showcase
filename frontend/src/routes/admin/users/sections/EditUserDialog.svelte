<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import * as Select from '$lib/components/ui/select';
	import { Dialog, DialogContent, DialogHeader, DialogTitle } from '$lib/components/ui/dialog';
	import type { User } from '$lib/types/user';

	type Props = {
		open: boolean;
		user: User | null;
		availableRoles: string[];
		/** Roles the current admin may not grant or revoke (S17); shown but disabled. */
		lockedRoles?: string[];
		onSave: (user: User) => void;
		onCancel: () => void;
	};

	let {
		open = $bindable(),
		user = $bindable(),
		availableRoles,
		lockedRoles = [],
		onSave,
		onCancel
	}: Props = $props();
</script>

<Dialog bind:open>
	<DialogContent class="sm:max-w-lg">
		<DialogHeader>
			<DialogTitle>Edit User</DialogTitle>
		</DialogHeader>
		{#if user}
			<div class="space-y-4">
				<div class="grid grid-cols-2 gap-4">
					<div class="space-y-2">
						<Label>First Name</Label>
						<Input bind:value={user.firstName} />
					</div>
					<div class="space-y-2">
						<Label>Last Name</Label>
						<Input bind:value={user.lastName} />
					</div>
				</div>
				<div class="space-y-2">
					<Label>Email</Label>
					<Input type="email" bind:value={user.email} />
				</div>
				<div class="space-y-2">
					<Label>Roles</Label>
					{#each availableRoles as role}
						<div class="flex items-center space-x-2">
							<input
								type="checkbox"
								id="role-{role}"
								checked={user.roles.includes(role)}
								disabled={lockedRoles.includes(role)}
								title={lockedRoles.includes(role) ? 'Only a SuperAdmin can grant or revoke this role' : undefined}
								onchange={(e) => {
									if (user) {
										if (e.currentTarget.checked) {
											user.roles = [...user.roles, role];
										} else {
											user.roles = user.roles.filter((r) => r !== role);
										}
									}
								}}
							/>
							<label for="role-{role}">{role}</label>
						</div>
					{/each}
				</div>
				<div class="space-y-2">
					<Label>Status</Label>
					<Select.Root
						type="single"
						value={user.isActive ? 'Active' : 'Disabled'}
						onValueChange={(value: string) => user && (user.isActive = value === 'Active')}
					>
						<Select.Trigger>
							<Select.Value placeholder="Select status" />
						</Select.Trigger>
						<Select.Content>
							<Select.Item value="Active">Active</Select.Item>
							<Select.Item value="Disabled">Disabled</Select.Item>
						</Select.Content>
					</Select.Root>
				</div>
				<div class="flex justify-end gap-2">
					<Button variant="outline" onclick={onCancel}>Cancel</Button>
					<Button onclick={() => user && onSave(user)}>Save Changes</Button>
				</div>
			</div>
		{/if}
	</DialogContent>
</Dialog>
