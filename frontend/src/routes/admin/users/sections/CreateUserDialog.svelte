<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogTrigger } from '$lib/components/ui/dialog';
	import { Plus } from '@lucide/svelte';

	interface NewUser {
		firstName: string;
		lastName: string;
		email: string;
		password: string;
		roles: string[];
		sendInvitation: boolean;
	}

	type Props = {
		open: boolean;
		newUser: NewUser;
		availableRoles: string[];
		/** Roles the current admin may not grant (S17); shown but disabled. */
		lockedRoles?: string[];
		onCreate: () => void;
		onCancel: () => void;
	};

	let {
		open = $bindable(),
		newUser = $bindable(),
		availableRoles,
		lockedRoles = [],
		onCreate,
		onCancel
	}: Props = $props();
</script>

<Dialog bind:open>
	<DialogTrigger>
		<Button>
			<Plus class="h-4 w-4 mr-2" />
			Add User
		</Button>
	</DialogTrigger>
	<DialogContent class="sm:max-w-lg">
		<DialogHeader>
			<DialogTitle>Create New User</DialogTitle>
		</DialogHeader>
		<div class="space-y-4">
			<div class="grid grid-cols-2 gap-4">
				<div class="space-y-2">
					<Label>First Name</Label>
					<Input bind:value={newUser.firstName} placeholder="John" />
				</div>
				<div class="space-y-2">
					<Label>Last Name</Label>
					<Input bind:value={newUser.lastName} placeholder="Doe" />
				</div>
			</div>
			<div class="space-y-2">
				<Label>Email</Label>
				<Input type="email" bind:value={newUser.email} placeholder="john.doe@example.com" />
			</div>
			<div class="space-y-2">
				<Label>Password</Label>
				<Input type="password" bind:value={newUser.password} placeholder="Password" />
			</div>
			<div class="space-y-2">
				<Label>Roles</Label>
				{#each availableRoles as role}
					<div class="flex items-center space-x-2">
						<input
							type="checkbox"
							id="new-role-{role}"
							checked={newUser.roles.includes(role)}
							disabled={lockedRoles.includes(role)}
							title={lockedRoles.includes(role) ? 'Only a SuperAdmin can grant this role' : undefined}
							onchange={(e) => {
								if (e.currentTarget.checked) {
									newUser.roles = [...newUser.roles, role];
								} else {
									newUser.roles = newUser.roles.filter((r) => r !== role);
								}
							}}
						/>
						<label for="new-role-{role}">{role}</label>
					</div>
				{/each}
			</div>
			<div class="flex items-center space-x-2">
				<input type="checkbox" id="send-invitation" bind:checked={newUser.sendInvitation} />
				<Label for="send-invitation">Send invitation email</Label>
			</div>
			<div class="flex justify-end gap-2">
				<Button variant="outline" onclick={onCancel}>Cancel</Button>
				<Button onclick={onCreate}>Create User</Button>
			</div>
		</div>
	</DialogContent>
</Dialog>
