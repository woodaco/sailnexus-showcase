<script lang="ts">
	import Card from '$lib/components/ui/Card.svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import Input from '$lib/components/ui/Input.svelte';
	import { MfaSetup } from '$lib/components/auth';
	import ConnectedAccountsPanel from '$lib/components/auth/ConnectedAccountsPanel.svelte';
	import SessionsList from '$lib/components/settings/SessionsList.svelte';
	import { Check, X } from '@lucide/svelte';

	type PasswordData = {
		currentPassword: string;
		newPassword: string;
		confirmPassword: string;
	};

	type PasswordStrength = {
		score: number;
		label: string;
		color: string;
	};

	type Props = {
		passwordData: PasswordData;
		passwordErrors: Record<string, string>;
		passwordStrength: PasswordStrength;
		showCurrentPassword: boolean;
		showNewPassword: boolean;
		showConfirmPassword: boolean;
		isSaving: boolean;
		isRevokingSessions: boolean;
		onChangePassword: () => void;
		onSignOutOtherSessions: () => void;
	};

	let {
		passwordData = $bindable(),
		passwordErrors,
		passwordStrength,
		showCurrentPassword,
		showNewPassword,
		showConfirmPassword,
		isSaving,
		isRevokingSessions,
		onChangePassword,
		onSignOutOtherSessions
	}: Props = $props();
</script>

<div data-testid="security-section">
	<Card>
		<div data-testid="security-settings">
			<MfaSetup />
		</div>
	</Card>

	<div class="mt-6" data-testid="connected-accounts-panel">
		<ConnectedAccountsPanel />
	</div>

	<Card class="mt-6">
		<h2 class="text-xl font-semibold text-neutral-900 dark:text-white mb-6">Change Password</h2>

		<form
			onsubmit={(e) => {
				e.preventDefault();
				onChangePassword();
			}}
			class="space-y-4"
			data-testid="change-password-form"
		>
			<Input
				label="Current Password"
				type={showCurrentPassword ? 'text' : 'password'}
				bind:value={passwordData.currentPassword}
				error={passwordErrors.currentPassword}
				fullWidth
				data-testid="current-password"
			/>

			<Input
				label="New Password"
				type={showNewPassword ? 'text' : 'password'}
				bind:value={passwordData.newPassword}
				error={passwordErrors.newPassword}
				fullWidth
				data-testid="new-password"
			/>

			{#if passwordData.newPassword}
				<div data-testid="password-strength-meter">
					<div class="flex items-center justify-between mb-1">
						<span class="text-xs text-neutral-600 dark:text-neutral-400">Password Strength</span>
						<span
							class="text-xs font-medium {passwordStrength.score <= 2
								? 'text-red-500'
								: passwordStrength.score <= 3
									? 'text-yellow-500'
									: 'text-seafoam-600'}"
						>
							{passwordStrength.label}
						</span>
					</div>
					<div class="w-full h-2 bg-neutral-200 dark:bg-neutral-700 rounded-full overflow-hidden">
						<div
							class="h-full rounded-full transition-all duration-300 {passwordStrength.color}"
							style="width: {(passwordStrength.score / 5) * 100}%"
						></div>
					</div>
				</div>
			{/if}

			<Input
				label="Confirm New Password"
				type={showConfirmPassword ? 'text' : 'password'}
				bind:value={passwordData.confirmPassword}
				error={passwordErrors.confirmPassword}
				fullWidth
				data-testid="confirm-new-password"
			/>

			<div class="text-sm text-neutral-600 dark:text-neutral-400">
				<p class="font-medium mb-2">Password must:</p>
				<ul class="space-y-1">
					<li class="flex items-center">
						{#if passwordData.newPassword.length >= 8}
							<Check class="w-4 h-4 text-seafoam-500 mr-2" />
						{:else}
							<X class="w-4 h-4 text-neutral-300 dark:text-neutral-700 mr-2" />
						{/if}
						Be at least 8 characters long
					</li>
					<li class="flex items-center">
						{#if /[A-Z]/.test(passwordData.newPassword)}
							<Check class="w-4 h-4 text-seafoam-500 mr-2" />
						{:else}
							<X class="w-4 h-4 text-neutral-300 dark:text-neutral-700 mr-2" />
						{/if}
						Include an uppercase letter
					</li>
					<li class="flex items-center">
						{#if /[0-9]/.test(passwordData.newPassword)}
							<Check class="w-4 h-4 text-seafoam-500 mr-2" />
						{:else}
							<X class="w-4 h-4 text-neutral-300 dark:text-neutral-700 mr-2" />
						{/if}
						Include a number
					</li>
					<li class="flex items-center">
						{#if /[^A-Za-z0-9]/.test(passwordData.newPassword)}
							<Check class="w-4 h-4 text-seafoam-500 mr-2" />
						{:else}
							<X class="w-4 h-4 text-neutral-300 dark:text-neutral-700 mr-2" />
						{/if}
						Include a special character
					</li>
				</ul>
			</div>

			<Button
				type="submit"
				disabled={isSaving}
				loading={isSaving}
				loadingText="Changing..."
				variant="primary"
				fullWidth
				class="active:scale-[0.97] transition-transform duration-150"
				data-testid="change-password-button"
			>
				Change Password
			</Button>
		</form>
	</Card>

	<Card class="mt-6">
		<h3 class="text-lg font-semibold text-neutral-900 dark:text-white mb-4">Session Management</h3>
		<p class="text-sm text-neutral-600 dark:text-neutral-400 mb-4">
			Sign out of all other browser sessions. Your current session will remain active.
		</p>
		<Button
			onclick={onSignOutOtherSessions}
			variant="outline"
			disabled={isRevokingSessions}
			loading={isRevokingSessions}
			loadingText="Signing out..."
			class="active:scale-[0.97] transition-transform duration-150"
			data-testid="sign-out-other-sessions-btn"
		>
			Sign Out All Other Sessions
		</Button>
	</Card>

	<SessionsList />
</div>
