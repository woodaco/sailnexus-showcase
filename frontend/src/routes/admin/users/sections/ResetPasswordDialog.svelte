<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Dialog, DialogContent, DialogHeader, DialogTitle } from '$lib/components/ui/dialog';
	import { Alert, AlertDescription } from '$lib/components/ui/alert';
	import { AlertTriangle, RefreshCw, Key } from '@lucide/svelte';
	import type { User } from '$lib/types/user';

	type Props = {
		open: boolean;
		user: User | null;
		newPassword: string;
		confirmPassword: string;
		loading: boolean;
		onSubmit: () => void;
		onCancel: () => void;
	};

	let {
		open = $bindable(),
		user,
		newPassword = $bindable(),
		confirmPassword = $bindable(),
		loading,
		onSubmit,
		onCancel
	}: Props = $props();
</script>

<Dialog bind:open>
	<DialogContent class="sm:max-w-lg">
		<DialogHeader>
			<DialogTitle>Reset Password</DialogTitle>
		</DialogHeader>
		{#if user}
			<div class="space-y-4">
				<div class="p-3 bg-gray-100 dark:bg-gray-800 rounded-md">
					<p class="text-sm">
						<span class="font-medium">User:</span>
						{user.firstName}
						{user.lastName}
					</p>
					<p class="text-sm text-gray-600 dark:text-gray-400">
						{user.email}
					</p>
				</div>

				<div class="space-y-2">
					<Label for="new-password">New Password</Label>
					<Input
						id="new-password"
						type="password"
						bind:value={newPassword}
						placeholder="Enter new password"
						autocomplete="new-password"
					/>
					<p class="text-xs text-gray-500">Minimum 8 characters</p>
				</div>

				<div class="space-y-2">
					<Label for="confirm-password">Confirm Password</Label>
					<Input
						id="confirm-password"
						type="password"
						bind:value={confirmPassword}
						placeholder="Confirm new password"
						autocomplete="new-password"
					/>
				</div>

				{#if newPassword && confirmPassword && newPassword !== confirmPassword}
					<Alert variant="destructive">
						<AlertTriangle class="h-4 w-4" />
						<AlertDescription>Passwords do not match</AlertDescription>
					</Alert>
				{/if}

				<div class="flex justify-end gap-2">
					<Button variant="outline" onclick={onCancel}>Cancel</Button>
					<Button onclick={onSubmit} disabled={loading || !newPassword || newPassword !== confirmPassword}>
						{#if loading}
							<RefreshCw class="h-4 w-4 mr-2 animate-spin" />
							Resetting...
						{:else}
							<Key class="h-4 w-4 mr-2" />
							Reset Password
						{/if}
					</Button>
				</div>
			</div>
		{/if}
	</DialogContent>
</Dialog>
